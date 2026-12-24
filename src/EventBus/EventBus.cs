using System.Collections.Concurrent;
using System.Collections.Immutable;

namespace EventBus;

/// <summary>
/// Default <see cref="IEventBus"/> implementation backed by a
/// <see cref="ConcurrentDictionary{TKey, TValue}"/> of
/// <see cref="ImmutableArray{T}"/> subscriptions.
/// <see cref="PublishAsync{TEvent}"/> reads a snapshot of the array without
/// locking, so handlers can subscribe or unsubscribe while other handlers are
/// running without corrupting iteration.
/// </summary>
/// <remarks>
/// <para>
/// Each subscription is strongly typed to its event (<c>Subscription&lt;TEvent&gt;</c>),
/// so an event is handed to its handlers as its own type, never as
/// <see cref="object"/>: value-type events, including C# union types, are delivered
/// without boxing.
/// </para>
/// <para>
/// An array rather than an <see cref="ImmutableList{T}"/>, because a bus publishes far more
/// often than it subscribes. Walking the list's tree made a publish take roughly twice as long.
/// The price is that subscribing and unsubscribing copy the array, which only shows with
/// thousands of live subscribers to one event type.
/// </para>
/// <para>
/// This type is internal; consume the bus through <see cref="IEventBus"/>.
/// It is made visible to the test assembly via <c>InternalsVisibleTo</c>
/// for white-box testing of disposal semantics.
/// </para>
/// </remarks>
internal sealed class EventBus : IEventBus, IDisposable
{
    private readonly ConcurrentDictionary<Type, ImmutableArray<Subscription>> _subscriptions = new();
    private int _disposed;

    /// <inheritdoc />
    public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddSubscription<TEvent>(handler);
    }

    /// <inheritdoc />
    public IDisposable Subscribe<TEvent>(Func<TEvent, Task> handler) where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddSubscription<TEvent>(handler);
    }

    /// <inheritdoc />
    public IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, Task> handler) where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddSubscription<TEvent>(handler);
    }

    /// <inheritdoc />
    public async Task PublishAsync<TEvent>(TEvent eventData, CancellationToken cancellationToken = default) where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(eventData);
        ThrowIfDisposed();

        if (!_subscriptions.TryGetValue(typeof(TEvent), out ImmutableArray<Subscription> snapshot))
        {
            return;
        }

        List<Exception>? errors = null;
        foreach (Subscription entry in snapshot)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw Cancelled(errors, cancellationToken);
            }

            // Only AddSubscription<TEvent> writes under typeof(TEvent), so every entry
            // here is a Subscription<TEvent> and the cast cannot fail. It is what lets
            // the event reach the handler unboxed.
            var subscription = (Subscription<TEvent>)entry;

            try
            {
                // Deliberately no ConfigureAwait(false). The usual library advice assumes
                // nothing after the await cares where it runs, but what follows here is the
                // next handler, which is the caller's code. Leaving the context would run it
                // on a pool thread whenever an earlier, unrelated handler suspended, and a
                // handler that touches the UI would then throw.
                await subscription.InvokeAsync(eventData, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested && errors is null)
            {
                // Nothing has failed yet, so the handler's own exception is the
                // most informative thing we can surface. Preserve its stack.
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw Cancelled(errors, cancellationToken);
            }
            catch (Exception ex)
            {
                (errors ??= []).Add(ex);
            }
        }

        if (errors is { Count: > 0 })
        {
            throw new AggregateException(errors);
        }
    }

    /// <summary>
    /// Releases all subscriptions. Called automatically by the DI container when the
    /// owning scope ends (or when the application shuts down, for a singleton
    /// registration); rarely needs to be called by user code.
    /// </summary>
    /// <remarks>
    /// A publish already in flight keeps running against the snapshot it took, so
    /// disposing the bus does not abort handlers that have already started.
    /// Disposal is idempotent and safe to call concurrently.
    /// </remarks>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _subscriptions.Clear();
    }

    /// <summary>
    /// Builds the exception thrown when <paramref name="token"/> is cancelled
    /// mid-publish. Handler failures collected before the cancellation was
    /// observed are carried along as an inner <see cref="AggregateException"/>
    /// rather than discarded, so a cancelled publish never silently loses
    /// diagnostics.
    /// </summary>
    private static OperationCanceledException Cancelled(List<Exception>? errors, CancellationToken token)
        => errors is { Count: > 0 }
            ? new OperationCanceledException(
                "The publish operation was cancelled after one or more handlers had already thrown. " +
                "See the inner AggregateException for those failures.",
                new AggregateException(errors),
                token)
            : new OperationCanceledException(token);

    /// <summary>
    /// Creates and adds a subscription, throwing <see cref="ObjectDisposedException"/>
    /// if the bus was disposed concurrently. The disposed check is repeated
    /// after insertion so that a concurrent <see cref="IDisposable.Dispose"/>
    /// that cleared the dictionary between the check and the insert cannot
    /// silently leak a subscription.
    /// </summary>
    /// <remarks>
    /// Each <c>Subscribe</c> overload passes its delegate straight through; the
    /// implicit union conversion picks the matching <see cref="Handler{TEvent}"/> case.
    /// </remarks>
    private Subscription<TEvent> AddSubscription<TEvent>(Handler<TEvent> handler) where TEvent : notnull
    {
        ThrowIfDisposed();

        var subscription = new Subscription<TEvent>(this, handler);
        _subscriptions.AddOrUpdate(
            typeof(TEvent),
            static (_, state) => [state],
            static (_, existing, state) => existing.Add(state),
            subscription);

        // If Dispose() ran between ThrowIfDisposed and AddOrUpdate, the
        // subscription was re-added to an already-cleared dictionary.
        // Detect that, roll back, and report the disposal.
        if (Volatile.Read(ref _disposed) == 1)
        {
            _subscriptions.Clear();
            ThrowIfDisposed();
        }

        return subscription;
    }

    private void RemoveSubscription(Type eventType, Subscription subscription)
    {
        // If the bus is disposed, the dictionary is already empty — don't
        // resurrect a key via AddOrUpdate. Use a TryUpdate CAS loop instead.
        while (_subscriptions.TryGetValue(eventType, out ImmutableArray<Subscription> current))
        {
            ImmutableArray<Subscription> updated = current.Remove(subscription);

            // ImmutableArray equality is identity of the underlying array, which is what makes
            // it usable here and in the compare-and-swap operations below.
            if (updated == current)
            {
                return; // Subscription already removed
            }

            // Remove the key entirely when the last subscriber unsubscribes,
            // so empty arrays don't accumulate over the circuit lifetime.
            if (updated.IsEmpty)
            {
                // TryRemove only if nobody else replaced the array since our read.
                if (_subscriptions.TryRemove(KeyValuePair.Create(eventType, current)))
                {
                    return;
                }
            }
            else if (_subscriptions.TryUpdate(eventType, updated, current))
            {
                return;
            }

            // CAS failed — another thread mutated first; retry.
        }
    }

    private void ThrowIfDisposed()
    {
        // Volatile so the check can't be hoisted or reused across the
        // check → insert → recheck sequence in AddSubscription on weak memory
        // models (ARM64: MAUI, Apple silicon, ARM servers).
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) == 1, this);
    }

    /// <summary>
    /// The three handler shapes a subscriber can register. A handler is exactly
    /// one of them.
    /// </summary>
    /// <remarks>
    /// Being a C# union, every <c>switch</c> over it is checked for exhaustiveness: a
    /// new handler shape (a <see cref="ValueTask"/>-returning one, say) cannot be
    /// added here without the compiler flagging
    /// <see cref="Subscription{TEvent}.InvokeAsync"/> until it handles it.
    /// </remarks>
    private union Handler<TEvent>(
        Action<TEvent>,
        Func<TEvent, Task>,
        Func<TEvent, CancellationToken, Task>) where TEvent : notnull;

    /// <summary>
    /// Untyped base of <see cref="Subscription{TEvent}"/>, so subscriptions for
    /// every event type can share one dictionary. Disposing a subscription
    /// removes it from the owning <see cref="EventBus"/>.
    /// </summary>
    private abstract class Subscription(EventBus bus) : IDisposable
    {
        private int _disposed;

        protected abstract Type EventType { get; }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
            {
                return;
            }

            bus.RemoveSubscription(EventType, this);
        }
    }

    private sealed class Subscription<TEvent>(EventBus bus, Handler<TEvent> handler)
        : Subscription(bus) where TEvent : notnull
    {
        protected override Type EventType => typeof(TEvent);

        /// <summary>
        /// Runs the handler. A synchronous handler runs inline and yields an
        /// already-completed task, so a publish with only synchronous handlers
        /// completes synchronously.
        /// </summary>
        public Task InvokeAsync(TEvent eventData, CancellationToken cancellationToken) => handler switch
        {
            Action<TEvent> sync => InvokeSync(sync, eventData),
            Func<TEvent, Task> task => task(eventData) ?? throw NullTask(),
            Func<TEvent, CancellationToken, Task> taskWithToken =>
                taskWithToken(eventData, cancellationToken) ?? throw NullTask(),
        };

        private static Task InvokeSync(Action<TEvent> handler, TEvent eventData)
        {
            handler(eventData);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Creates the exception thrown when a <see cref="Task"/>-returning handler hands back
        /// <see langword="null"/> — almost always an unstubbed mock. Without
        /// this the caller would see an opaque <see cref="NullReferenceException"/>
        /// with no indication of which handler was at fault.
        /// </summary>
        private static InvalidOperationException NullTask()
            => new($"An asynchronous handler for event type '{typeof(TEvent)}' returned a null Task. " +
                   "Handlers must return a non-null Task; a null return usually means the handler " +
                   "is an unconfigured test double.");
    }
}
