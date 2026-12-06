# Riddersholm.EventBus

[![Build](https://img.shields.io/github/actions/workflow/status/Riddersholm1/EventBus/pipeline.yml?branch=main&logo=github&label=build)](https://github.com/Riddersholm1/EventBus/actions/workflows/pipeline.yml)
[![Coverage](https://img.shields.io/codecov/c/github/Riddersholm1/EventBus?logo=codecov&label=coverage)](https://codecov.io/gh/Riddersholm1/EventBus)
[![NuGet](https://img.shields.io/nuget/v/Riddersholm.EventBus?logo=nuget&label=nuget)](https://www.nuget.org/packages/Riddersholm.EventBus)
[![Downloads](https://img.shields.io/nuget/dt/Riddersholm.EventBus?logo=nuget&label=downloads)](https://www.nuget.org/packages/Riddersholm.EventBus)
[![.NET](https://img.shields.io/badge/.NET-10%20%7C%2011-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download)
[![License](https://img.shields.io/github/license/Riddersholm1/EventBus?label=license)](https://github.com/Riddersholm1/EventBus/blob/main/LICENSE)

A lightweight, in-process event aggregator for .NET 10 and .NET 11 — loosely coupled publish/subscribe
between components that don't know about each other.

```csharp
using IDisposable subscription = bus.Subscribe<UserLoggedIn>(async (e, ct) => await audit.RecordAsync(e, ct));

await bus.PublishAsync(new UserLoggedIn("alice", DateTimeOffset.UtcNow));
```

## Features

- **Configurable DI lifetime** — scoped (per Blazor circuit or web request) or singleton (app-wide).
- **Sync and async handlers** behind a single async-first `PublishAsync`.
- **Deterministic** — handlers run sequentially, in subscription order; every exception is surfaced.
- **Thread-safe** under concurrent publish, subscribe and dispose.
- **Disposable subscriptions** — dispose the token, stop receiving events.
- **No boxing** of value-type events, including C# 15 union types.
- **AOT- and trim-compatible**; no dependencies on .NET 11, only the DI abstractions on .NET 10.

Works in Blazor, .NET MAUI, WPF/WinForms, ASP.NET Core, worker services and console apps — anywhere
with `Microsoft.Extensions.DependencyInjection`.

## Installation

```sh
dotnet add package Riddersholm.EventBus
```

The package targets `net10.0` and `net11.0`; the .NET 11 build uses runtime async.

## Quick start

Register the bus once. `Scoped` isolates users in Blazor Server; `Singleton` broadcasts app-wide.

```csharp
using EventBus;

builder.Services.AddEventBus(ServiceLifetime.Scoped);
```

Define events as plain immutable types, subscribe, and dispose the subscription when the subscriber is
torn down:

```csharp
public sealed record CounterIncremented(int NewValue);

public sealed class CounterView : IDisposable
{
    private readonly IDisposable _subscription;

    public CounterView(IEventBus bus) =>
        _subscription = bus.Subscribe<CounterIncremented>(e => Value = e.NewValue);

    public int Value { get; private set; }

    public void Dispose() => _subscription.Dispose();
}
```

Publish from anywhere the bus is injected:

```csharp
await bus.PublishAsync(new CounterIncremented(42));
```

## Documentation

| Topic | Description |
|---|---|
| [Registration](https://github.com/Riddersholm1/EventBus/blob/main/docs/registration.md) | Choosing a lifetime for each kind of host |
| [Subscribing](https://github.com/Riddersholm1/EventBus/blob/main/docs/subscribing.md) | Handler shapes, Blazor components, disposal |
| [Publishing](https://github.com/Riddersholm1/EventBus/blob/main/docs/publishing.md) | Ordering, exceptions, routing, cancellation, concurrency |
| [Event families](https://github.com/Riddersholm1/EventBus/blob/main/docs/event-families.md) | Union types and closed hierarchies on .NET 11 |
| [Design decisions](https://github.com/Riddersholm1/EventBus/blob/main/docs/design-decisions.md) | Why async-only, type-exact routing, strong references |
| [Changelog](https://github.com/Riddersholm1/EventBus/blob/main/CHANGELOG.md) | Release notes and upgrade guides |

## Contributing

Contributions are welcome — see [CONTRIBUTING.md](https://github.com/Riddersholm1/EventBus/blob/main/CONTRIBUTING.md).
Please report security issues privately, as described in [SECURITY.md](https://github.com/Riddersholm1/EventBus/blob/main/SECURITY.md).
This project follows a [Code of Conduct](https://github.com/Riddersholm1/EventBus/blob/main/CODE_OF_CONDUCT.md).

## License

[MIT](https://github.com/Riddersholm1/EventBus/blob/main/LICENSE) © 2026 Jesper Bruhn Riddersholm
