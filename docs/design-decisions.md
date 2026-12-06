# Design decisions

The reasoning behind choices that are easy to question. Disagreeing is welcome — argue the decision in
an issue rather than routing around it.

## Publishing is async-only

There is a single async-first publish API and no synchronous `Publish`. A sync publish would have to
block on (or fire-and-forget) any registered async handler — the classic sync-over-async footgun that
risks deadlocks and swallows exceptions. `PublishAsync` invokes both sync and async handlers correctly,
and when every handler is synchronous it completes synchronously, without a thread hop (the returned
task is already completed when it comes back).

## Handlers run sequentially

Handlers run one at a time, in subscription order, so ordering is deterministic. Running them in
parallel would give that up. A handler that throws does not stop the others; every exception is
surfaced to the publisher in an `AggregateException` rather than logged and swallowed.

## Routing is type-exact

Subscribing to `BaseEvent` does not pick up `DerivedEvent : BaseEvent`, and `PublishAsync` routes on the
compile-time `TEvent`, not on `eventData.GetType()`. This keeps routing fast and the semantics obvious.
To handle a family of events in one subscriber, publish them as a union type or as the base of a closed
hierarchy — see [Event families](event-families.md).

## Subscribers are held by strong references

There are no weak references — matching the standard event-aggregator pattern. A forgotten
subscription keeps its subscriber alive for the lifetime of the bus, so always dispose your
subscriptions.

## Handlers return `Task`, not `ValueTask`

Handlers return `Task`. If you have a hot-path use case for `ValueTask`, open an issue.
