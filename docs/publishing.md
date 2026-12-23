# Publishing

Publishing is always asynchronous — see
[design decisions](design-decisions.md#publishing-is-async-only) for why.

```csharp
private readonly IEventBus _bus;
private int _count;

private async Task IncrementAsync()
{
    _count++;
    await _bus.PublishAsync(new CounterIncremented(_count));
}
```

## Handler execution

`PublishAsync` is the single publish entry point.

| Handler kind | Behavior |
| ------------ | -------- |
| `Action<TEvent>` | Invoked inline |
| `Func<TEvent, Task>` | Awaited before the next handler runs |
| `Func<TEvent, CancellationToken, Task>` | Awaited before the next handler runs, receives the publisher's token |

Handlers run **sequentially**, in subscription order, for deterministic
ordering. If a handler throws, every other handler still runs; the exceptions are
aggregated into an `AggregateException`. A handler that throws stays subscribed.

**Routing is on the compile-time type.** `PublishAsync` dispatches on
`TEvent`, not on `eventData.GetType()`. Publishing through a base-typed variable
reaches only subscribers of that base type:

```csharp
BaseEvent e = new DerivedEvent(...);
await bus.PublishAsync(e);              // TEvent is BaseEvent — DerivedEvent subscribers do NOT fire
await bus.PublishAsync(new DerivedEvent(...));  // TEvent is DerivedEvent — these do
```

**Every handler runs on the publisher's context.** If you publish from a UI thread
(WPF, WinForms, MAUI) or a Blazor component, each handler runs there too, including
the ones after a handler that awaited something. Where there is no such context, as
in ASP.NET Core or a console app, a handler may resume on any thread-pool thread.

That also means you should `await` the publish. Blocking on it from a UI thread, with
`.Wait()` or `.Result`, deadlocks as soon as a handler suspends, because the rest of the
publish is waiting for the thread you are blocking.

A handler that publishes its own event type recurses and will exhaust the stack.

## Cancellation

`PublishAsync` accepts an optional `CancellationToken`:

```csharp
await bus.PublishAsync(new UserLoggedIn(id, DateTimeOffset.UtcNow), ct);
```

The token is checked before each handler and flowed to every handler that asks
for one. When it is signalled, `PublishAsync` throws `OperationCanceledException`
and the remaining handlers do not run.

If handlers had already thrown before the cancellation was observed, those
exceptions are **not** discarded — they are attached as an inner
`AggregateException`:

```csharp
catch (OperationCanceledException ex) when (ex.InnerException is AggregateException failures)
{
    // handlers that failed before the publish was cancelled
}
```

## Concurrency

The bus is safe for concurrent use:

- `PublishAsync` takes a lock-free snapshot before iterating, so handlers that
  subscribe/unsubscribe during publication don't corrupt the iteration.
- Subscribers added *during* a publish will see subsequent events but may not
  see the publish already in flight — the usual event-aggregator guarantee.
- Likewise, a subscription disposed *during* a publish can still receive that one
  event, because the snapshot includes it. See
  [Subscribing](subscribing.md#disposal-and-lifetime).
