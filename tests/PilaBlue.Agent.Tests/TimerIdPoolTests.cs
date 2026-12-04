namespace PilaBlue.Agent.Tests;

public class TimerIdPoolTests
{
    [Fact]
    public void SameKey_KeepsItsId()
    {
        var pool = new TimerIdPool(100, 4);
        Assert.Equal(pool.Acquire("a"), pool.Acquire("a"));
    }

    [Fact]
    public void ActiveKeys_NeverShareAnId()
    {
        var pool = new TimerIdPool(100, 64);
        var ids = Enumerable.Range(0, 64).Select(i => pool.Acquire($"g{i}")!.Value).ToList();
        Assert.Equal(64, ids.Distinct().Count());
        Assert.All(ids, id => Assert.InRange(id, 100u, 163u));
    }

    [Fact]
    public void ReleasedIds_AreReused_SoManyGroupsOverTimeNeverCollide()
    {
        var pool = new TimerIdPool(100, 2);
        for (int i = 0; i < 200; i++)
        {
            var a = pool.Acquire($"x{i}");
            var b = pool.Acquire($"y{i}");
            Assert.NotEqual(a, b);
            pool.Release($"x{i}");
            pool.Release($"y{i}");
        }
    }

    [Fact]
    public void Exhausted_ReturnsNull()
    {
        var pool = new TimerIdPool(100, 1);
        Assert.NotNull(pool.Acquire("a"));
        Assert.Null(pool.Acquire("b"));
    }
}
