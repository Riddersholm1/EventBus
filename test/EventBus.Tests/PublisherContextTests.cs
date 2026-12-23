using System.Collections.Concurrent;

namespace EventBus.Tests;

/// <summary>
/// Pins the documented guarantee that every handler runs on the publisher's context, not only the ones
/// that happen to come before the first handler that suspends.
/// </summary>
/// <remarks>
/// UI frameworks depend on this. In WPF, WinForms, MAUI and Blazor Server a handler that touches the UI
/// off the context throws, and it would do so only when some <em>other</em> subscriber, registered
/// earlier, happened to await something incomplete.
/// </remarks>
public sealed class PublisherContextTests
{
    [Fact]
    public async Task PublishAsync_HandlersAfterOneThatSuspends_StayOnThePublishersContext()
    {
        using var bus = new EventBus();
        using var context = new SingleThreadContext();

        SynchronizationContext? syncHandlerContext = null;
        SynchronizationContext? asyncHandlerContext = null;
        var syncHandlerThread = 0;

        bus.Subscribe<CounterIncremented>(async (_, ct) => await Task.Delay(10, ct));
        bus.Subscribe<CounterIncremented>(_ =>
        {
            syncHandlerContext = SynchronizationContext.Current;
            syncHandlerThread = Environment.CurrentManagedThreadId;
        });
        bus.Subscribe<CounterIncremented>(_ =>
        {
            asyncHandlerContext = SynchronizationContext.Current;
            return Task.CompletedTask;
        });

        await context.RunAsync(() => bus.PublishAsync(new CounterIncremented(1), TestContext.Current.CancellationToken));

        Assert.Same(context, syncHandlerContext);
        Assert.Equal(context.ThreadId, syncHandlerThread);
        Assert.Same(context, asyncHandlerContext);
    }

    [Fact]
    public async Task PublishAsync_HandlerThatLeavesTheContextItself_DoesNotTakeLaterHandlersWithIt()
    {
        using var bus = new EventBus();
        using var context = new SingleThreadContext();
        SynchronizationContext? observed = null;

        bus.Subscribe<CounterIncremented>(async (_, ct) => await Task.Delay(10, ct).ConfigureAwait(false));
        bus.Subscribe<CounterIncremented>(_ => { observed = SynchronizationContext.Current; });

        await context.RunAsync(() => bus.PublishAsync(new CounterIncremented(1), TestContext.Current.CancellationToken));

        Assert.Same(context, observed);
    }

    /// <summary>A UI-style context: one thread, running posted work in order.</summary>
    private sealed class SingleThreadContext : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _work = [];
        private readonly Thread _thread;

        public SingleThreadContext()
        {
            _thread = new Thread(Run) { IsBackground = true };
            _thread.Start();
        }

        public int ThreadId => _thread.ManagedThreadId;

        public override void Post(SendOrPostCallback d, object? state) => _work.Add((d, state));

        public Task RunAsync(Func<Task> action)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Post(_ => action().ContinueWith(
                task => completion.SetFromTask(task),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default), null);
            return completion.Task;
        }

        public void Dispose()
        {
            _work.CompleteAdding();
            _thread.Join();
            _work.Dispose();
        }

        private void Run()
        {
            SetSynchronizationContext(this);
            foreach ((SendOrPostCallback callback, object? state) in _work.GetConsumingEnumerable())
            {
                callback(state);
            }
        }
    }
}
