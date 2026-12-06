# Event families (C# 15, .NET 11)

Because routing is type-exact, a subscriber that wants to handle a whole family
of related events subscribes to a type that *is* the family, and the publisher
names that type. C# 15 gives you two such types, and with either one the
subscriber's `switch` is checked for exhaustiveness — no fallback arm, and a
compile-time warning if a new event joins the family but a subscriber doesn't
handle it.

**A union type** groups otherwise unrelated event records:

```csharp
public sealed record ItemAdded(string Sku, decimal Price);
public sealed record ItemRemoved(string Sku, decimal Price);
public union CartChanged(ItemAdded, ItemRemoved);

bus.Subscribe<CartChanged>(e => _total += e switch
{
    ItemAdded added => added.Price,
    ItemRemoved removed => -removed.Price,
});

await bus.PublishAsync<CartChanged>(new ItemAdded("apple", 10m));
```

**A closed hierarchy** does the same for events that share a base record:

```csharp
public closed record OrderEvent(string OrderId);
public sealed record OrderPlaced(string OrderId) : OrderEvent(OrderId);
public sealed record OrderShipped(string OrderId) : OrderEvent(OrderId);

bus.Subscribe<OrderEvent>(e => Log(e switch
{
    OrderPlaced placed => $"placed {placed.OrderId}",
    OrderShipped shipped => $"shipped {shipped.OrderId}",
}));

await bus.PublishAsync<OrderEvent>(new OrderPlaced("42"));
```

Name the family type explicitly when publishing (`PublishAsync<CartChanged>(…)`).
Letting it be inferred — `PublishAsync(new ItemAdded(…))` — routes to
`ItemAdded` subscribers only, exactly as for any other type. Both features need
the .NET 11 SDK and runtime in *your* project; the bus itself needs nothing
special to carry them.
