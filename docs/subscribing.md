# Subscribing

Subscriptions are `IDisposable`. Keep the token and dispose it when your
subscriber is torn down.

There are three handler shapes; the compiler picks the right one from your lambda:

```csharp
// Synchronous
bus.Subscribe<CounterIncremented>(e => _value = e.NewValue);

// Asynchronous
bus.Subscribe<UserLoggedIn>(async e => await _audit.RecordAsync(e));

// Asynchronous, with the publisher's cancellation token
bus.Subscribe<UserLoggedIn>(async (e, ct) => await _audit.RecordAsync(e, ct));
```

## In a plain service (constructor injection)

```csharp
public sealed class AuditService : IDisposable
{
    private readonly IDisposable _subscription;

    public AuditService(IEventBus bus)
        => _subscription = bus.Subscribe<UserLoggedIn>(OnUserLoggedIn);

    private void OnUserLoggedIn(UserLoggedIn e) { /* ... */ }

    public void Dispose() => _subscription.Dispose();
}
```

## In a Blazor component

```csharp
@implements IDisposable
@inject IEventBus EventBus

private IDisposable? _subscription;
private int _value;

protected override void OnInitialized()
{
    _subscription = EventBus.Subscribe<CounterIncremented>(OnCounterIncremented);
}

private Task OnCounterIncremented(CounterIncremented e) => InvokeAsync(() =>
{
    _value = e.NewValue;
    StateHasChanged();
});

public void Dispose() => _subscription?.Dispose();
```

Returning the `InvokeAsync` task lets the bus await the update and surface any exception. `InvokeAsync`
itself matters with a singleton bus, where the publisher may be another user's circuit.

## Disposal and lifetime

- **Subscription**: `IDisposable`. Dispose it to stop receiving events. Safe
  to dispose multiple times. If a publish is already running, the handler can
  still be called once more for that event, so a handler that touches disposed
  state should check for it.
- **Bus**: disposed automatically by the DI container when its scope ends
  (scoped) or when the application shuts down (singleton). After disposal,
  `Subscribe` and `PublishAsync` throw `ObjectDisposedException`. A publish
  already in flight finishes against the snapshot it took.

**Always dispose your subscriptions** — otherwise the bus holds a strong
reference to the subscriber for the lifetime of the bus. With a singleton bus
that means the lifetime of the application, so disposal discipline matters more.
