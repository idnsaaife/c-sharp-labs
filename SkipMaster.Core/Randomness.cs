namespace SkipMaster.Core;
public interface IRandomSource
{
    int Next(int maxExclusive);

    bool NextBool();
}

public sealed class SystemRandomSource : IRandomSource
{
    private readonly Random _random;

    public SystemRandomSource(int? seed = null) =>
        _random = seed is null ? new Random() : new Random(seed.Value);

    public int Next(int maxExclusive) => _random.Next(maxExclusive);

    public bool NextBool() => _random.Next(2) == 1;
}

public sealed class SeededRandomSource(int seed) : IRandomSource
{
    private ulong _state = unchecked((ulong)(long)seed);

    public int Next(int maxExclusive)
    {
        if (maxExclusive <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxExclusive));

        return (int)(NextUInt64() % (uint)maxExclusive);
    }

    public bool NextBool() => Next(2) == 1;

    private ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15;
        var value = _state;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EB;
        return value ^ (value >> 31);
    }
}
