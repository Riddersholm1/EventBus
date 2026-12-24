# Changelog

All notable changes to this project are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.3.0] — 2026-12-24

The public API is unchanged. Upgrade from 1.2.0 or 1.2.1 if you use Blazor WebAssembly on .NET 11.

### Fixed

- **`PublishAsync` works in Blazor WebAssembly on .NET 11 again.** In 1.2.0 and 1.2.1 the first publish
  threw `InvalidProgramException`. Their `net11.0` build was compiled with .NET 11 runtime async, which
  Mono, the runtime behind Blazor WebAssembly, cannot execute. The library no longer uses it. .NET 10
  apps, and .NET 11 apps on the ordinary runtime, were not affected.
- **Every handler runs on the publisher's context, as documented.** Once a handler had suspended, the
  ones after it ran on a thread-pool thread, so a handler that updated the UI in WPF, WinForms, MAUI or
  Blazor Server could throw because an unrelated subscriber had awaited something. See *Upgrading* below.

### Changed

- **Publishing is roughly twice as fast.** The bus iterates an array instead of a tree-shaped
  `ImmutableList`. Subscribing and unsubscribing now copy that array, which costs more only with
  thousands of live subscribers to one event type.
- The documentation says that a subscription disposed during a publish can still receive that event, and
  the Blazor example returns its `InvokeAsync` task, so the bus awaits it and surfaces its exceptions.

### Upgrading to 1.3.0

If you *block* on a publish from a UI thread, with `.Wait()` or `.Result`, change it to `await`. It
could already deadlock when a handler awaited without `ConfigureAwait(false)`; now it does whenever any
handler suspends. Code that awaits the publish, and code with no synchronization context (ASP.NET Core,
workers, console apps), needs no change.

## [1.2.1] — 2026-12-06

No change to the library: this release ships the new package page and icon to nuget.org.

### Added

- A package icon, in the same style as the other Riddersholm packages.

### Changed

- The README is a short overview, which is also the nuget.org package page. Reference material moved
  to [docs/](docs/), the former FAQ to [docs/design-decisions.md](docs/design-decisions.md), and the
  upgrade guides into this changelog.
- The package's release notes link to this changelog.

## [1.2.0] — 2026-11-30

A drop-in upgrade: the public API is unchanged (package validation checks it against 1.1.0 on every
build), and so is the behaviour of every handler shape.

### Added

- **A `net11.0` build alongside `net10.0`.** It is compiled with
  [runtime async](https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/runtime), so
  `PublishAsync` is suspended and resumed by the runtime rather than by a compiler-generated state
  machine. It has no package dependencies at all: .NET 11 ships
  `Microsoft.Extensions.DependencyInjection.Abstractions` in its shared framework.
- **Event families on .NET 11.** Union types and closed hierarchies can be published as one event type,
  with exhaustive `switch`es in the subscriber. See [docs/event-families.md](docs/event-families.md).

### Changed

- **Value-type events are no longer boxed.** On both targets a value-type event is handed to each
  handler without being boxed, so publishing a `struct` event to synchronous handlers no longer
  allocates per handler.
- The `net10.0` build depends on the 10.0 line of `Microsoft.Extensions.DependencyInjection.Abstractions`
  (10.0.15), so adding or upgrading this package never pulls a .NET 10 app onto 11.x abstractions.
- Microsoft.SourceLink.GitHub is no longer referenced; the SDK bundles it.
- The repository builds with the .NET 11 SDK (`global.json` 11.0.100) and CI tests on both runtimes.

## [1.1.0] — 2026-09-15

### Added

- A `Subscribe<TEvent>(Func<TEvent, Task>)` overload, with a default implementation on `IEventBus`.

### Changed

- Hardened the event aggregator for production use.
- Releases publish to NuGet with trusted publishing.

### Upgrading to 1.1.0

The new overload is binary-compatible, but it changes which overload some source binds to when you
**recompile**:

- `Subscribe<T>(async e => …)` previously bound to `Action<T>`, making it an `async void` handler — never
  awaited, and its exceptions unobservable (in Blazor Server, enough to tear down the circuit). It now
  binds to `Func<T, Task>` and is awaited properly. This is the point of the change.
- `Subscribe<T>(e => SomeTaskReturningMethod(e))` moves the same way, from fire-and-forget to awaited.
- Statement lambdas that return nothing (`e => { _value = e.N; }`) and the two-parameter form
  (`async (e, ct) => …`) are unaffected.

If you were relying on a handler *not* being awaited, start it explicitly inside a synchronous handler
instead.

## [1.0.0] — 2026-08-01

The first release in this repository.

[Unreleased]: https://github.com/Riddersholm1/EventBus/compare/v1.3.0...HEAD
[1.3.0]: https://github.com/Riddersholm1/EventBus/compare/v1.2.1...v1.3.0
[1.2.1]: https://github.com/Riddersholm1/EventBus/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/Riddersholm1/EventBus/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/Riddersholm1/EventBus/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/Riddersholm1/EventBus/releases/tag/v1.0.0
