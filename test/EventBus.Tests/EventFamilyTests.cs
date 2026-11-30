#if NET11_0_OR_GREATER
// Union types and closed hierarchies (C# 15) need runtime types that first ship in
// .NET 11, so these tests only build for the net11.0 target.

namespace EventBus.Tests;

// A family of events modelled as a C# union.
public sealed record ItemAdded(string Sku, decimal Price);
public sealed record ItemRemoved(string Sku, decimal Price);
public union CartChanged(ItemAdded, ItemRemoved);

// The same idea modelled as a closed hierarchy.
public closed record OrderEvent(string OrderId);
public sealed record OrderPlaced(string OrderId) : OrderEvent(OrderId);
public sealed record OrderShipped(string OrderId) : OrderEvent(OrderId);
public sealed record OrderCancelled(string OrderId) : OrderEvent(OrderId);

/// <summary>
/// Routing is on the exact compile-time event type, so a subscriber that wants a
/// whole family of events subscribes to a union or to the base of a closed
/// hierarchy, and the publisher names that type. These tests pin down that both
/// shapes work end to end, and that the subscriber's <c>switch</c> needs no
/// fallback arm because the compiler knows every case.
/// </summary>
public sealed class EventFamilyTests : IDisposable
{
    private readonly EventBus _bus = new();

    public void Dispose() => _bus.Dispose();

    [Fact]
    public async Task UnionEvent_PublishedAsUnion_ReachesUnionSubscriber_ForEveryCase()
    {
        decimal total = 0;

        using IDisposable _ = _bus.Subscribe<CartChanged>(e => total += e switch
        {
            ItemAdded added => added.Price,
            ItemRemoved removed => -removed.Price,
        });

        await _bus.PublishAsync<CartChanged>(new ItemAdded("apple", 10m), TestContext.Current.CancellationToken);
        await _bus.PublishAsync<CartChanged>(new ItemAdded("pear", 5m), TestContext.Current.CancellationToken);
        await _bus.PublishAsync<CartChanged>(new ItemRemoved("apple", 10m), TestContext.Current.CancellationToken);

        Assert.Equal(5m, total);
    }

    [Fact]
    public async Task UnionEvent_CasePublishedDirectly_ReachesOnlyCaseSubscribers()
    {
        var unionHits = 0;
        var caseHits = 0;

        using IDisposable s1 = _bus.Subscribe<CartChanged>(_ => unionHits++);
        using IDisposable s2 = _bus.Subscribe<ItemAdded>(_ => caseHits++);

        // TEvent is inferred as ItemAdded, not CartChanged.
        await _bus.PublishAsync(new ItemAdded("apple", 10m), TestContext.Current.CancellationToken);

        Assert.Equal(0, unionHits);
        Assert.Equal(1, caseHits);
    }

    [Fact]
    public async Task UnionEvent_AsyncHandler_ReceivesTheCase()
    {
        object? received = null;

        using IDisposable _ = _bus.Subscribe<CartChanged>(async (e, _) =>
        {
            await Task.Yield();
            received = e.Value;
        });

        var removed = new ItemRemoved("apple", 10m);
        await _bus.PublishAsync<CartChanged>(removed, TestContext.Current.CancellationToken);

        Assert.Same(removed, received);
    }

    [Fact]
    public async Task ClosedHierarchyEvent_PublishedAsBase_ReachesBaseSubscriber_ForEveryDerivedType()
    {
        List<string> log = [];

        using IDisposable _ = _bus.Subscribe<OrderEvent>(e => log.Add(e switch
        {
            OrderPlaced placed => $"placed {placed.OrderId}",
            OrderShipped shipped => $"shipped {shipped.OrderId}",
            OrderCancelled cancelled => $"cancelled {cancelled.OrderId}",
        }));

        await _bus.PublishAsync<OrderEvent>(new OrderPlaced("1"), TestContext.Current.CancellationToken);
        await _bus.PublishAsync<OrderEvent>(new OrderShipped("1"), TestContext.Current.CancellationToken);
        await _bus.PublishAsync<OrderEvent>(new OrderCancelled("2"), TestContext.Current.CancellationToken);

        Assert.Equal(["placed 1", "shipped 1", "cancelled 2"], log);
    }

    [Fact]
    public async Task ClosedHierarchyEvent_DerivedPublishedDirectly_ReachesOnlyDerivedSubscribers()
    {
        var baseHits = 0;
        var derivedHits = 0;

        using IDisposable s1 = _bus.Subscribe<OrderEvent>(_ => baseHits++);
        using IDisposable s2 = _bus.Subscribe<OrderPlaced>(_ => derivedHits++);

        await _bus.PublishAsync(new OrderPlaced("1"), TestContext.Current.CancellationToken);

        Assert.Equal(0, baseHits);
        Assert.Equal(1, derivedHits);
    }
}
#endif
