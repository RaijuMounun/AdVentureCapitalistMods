using System.Collections.Generic;
using AC.Logic;
using Xunit;

public class UnownedCacheTests
{
    private static readonly object ServiceA = new object();
    private static readonly object ServiceB = new object();

    [Fact]
    public void KeepsOrder_DropsOwned()
    {
        var cache = new UnownedCache<string>(x => x);
        Assert.Equal(new[] { "a", "c" }, cache.Get(ServiceA, new[] { "a", "b", "c" }, new[] { "b" }));
    }

    [Fact]
    public void NothingOwned_All() => Assert.Equal(new[] { "a", "b" }, new UnownedCache<string>(x => x).Get(ServiceA, new[] { "a", "b" }, new string[0]));

    [Fact]
    public void Unchanged_SameList()
    {
        var cache = new UnownedCache<string>(x => x);
        var first = cache.Get(ServiceA, new[] { "a", "b" }, new[] { "b" });
        Assert.Same(first, cache.Get(ServiceA, new[] { "a", "b" }, new[] { "b" }));
    }

    [Fact]
    public void OwnedCountChanged_Rebuilt()
    {
        var cache = new UnownedCache<string>(x => x);
        cache.Get(ServiceA, new[] { "a", "b", "c" }, new[] { "b" });
        Assert.Equal(new[] { "c" }, cache.Get(ServiceA, new[] { "a", "b", "c" }, new[] { "b", "a" }));
    }

    [Fact]
    public void AllCountChanged_Rebuilt()
    {
        var cache = new UnownedCache<string>(x => x);
        cache.Get(ServiceA, new[] { "a" }, new string[0]);
        Assert.Equal(new[] { "a", "b" }, cache.Get(ServiceA, new[] { "a", "b" }, new string[0]));
    }

    // A planet switch brings another upgrade service, maybe with the same counts.
    [Fact]
    public void OtherSource_Rebuilt()
    {
        var cache = new UnownedCache<string>(x => x);
        cache.Get(ServiceA, new[] { "a", "b" }, new[] { "a" });
        Assert.Equal(new[] { "a" }, cache.Get(ServiceB, new[] { "a", "b" }, new[] { "b" }));
    }

    [Fact]
    public void Invalidate_Rebuilt()
    {
        var cache = new UnownedCache<string>(x => x);
        var owned = new List<string> { "a" };
        cache.Get(ServiceA, new[] { "a", "b" }, owned);
        owned[0] = "b"; // same count, different item (a reset that swapped one)
        cache.Invalidate();
        Assert.Equal(new[] { "a" }, cache.Get(ServiceA, new[] { "a", "b" }, owned));
    }
}
