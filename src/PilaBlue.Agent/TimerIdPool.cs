namespace PilaBlue.Agent;

/// <summary>
/// Hands out window-timer ids from a fixed range, one per key while it is in use, so two keys never
/// share a timer (a shared id would make one callback replace the other).
/// </summary>
internal sealed class TimerIdPool(nuint first, int count)
{
    private readonly Dictionary<string, nuint> inUse = new(StringComparer.Ordinal);
    private readonly Stack<nuint> free = new(Enumerable.Range(0, count).Reverse().Select(i => first + (nuint)i));

    /// <summary>The key's id (the same one while held), or <c>null</c> when every id is taken.</summary>
    public nuint? Acquire(string key)
    {
        if (inUse.TryGetValue(key, out var id)) return id;
        if (free.Count == 0) return null;
        id = free.Pop();
        inUse[key] = id;
        return id;
    }

    public void Release(string key)
    {
        if (inUse.Remove(key, out var id)) free.Push(id);
    }
}
