# Registering the bus

Choose the lifetime that matches the boundary you want events to stay inside:

```csharp
// Program.cs
using EventBus;

// Blazor Server / per-request web apps — one isolated bus per scope:
builder.Services.AddEventBus(ServiceLifetime.Scoped);

// Desktop (MAUI/WPF), worker services, or app-wide messaging — one shared bus:
builder.Services.AddEventBus(ServiceLifetime.Singleton);
```

| Host | Lifetime | Why |
| ---- | -------- | --- |
| **Blazor Server** | `Scoped` | A scope = one circuit = one user. Keeps events isolated per user. Singleton here leaks events between users. |
| **Blazor WebAssembly** | Either | One scope per app; scoped and singleton behave identically. |
| **ASP.NET Core** | `Singleton` (usually) | Scoped = per request. Use singleton for cross-request / background-service messaging. |
| **MAUI / WPF / WinForms** | `Singleton` | One user, app-lifetime view models, no natural scope. |
| **Worker / Console** | `Singleton` | Hosted services are singletons; no scope to attach to. |

Rule of thumb: multi-user server-side (Blazor Server) → `Scoped` for isolation; single-user or
app-wide broadcast (desktop, workers, cross-request) → `Singleton`.

`IEventBus` is now resolvable wherever you inject it.

Register the bus **once**. `AddEventBus` is additive-once: a second call is
ignored, *including its lifetime*, so calling it with `Scoped` and later with
`Singleton` silently leaves the bus scoped.
