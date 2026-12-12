namespace OddsAndAngles.Core.Rng;

/// <summary>
/// Platform-independent deterministic PRNG using SplitMix64 seeding and XorShift64*.
/// </summary>
public sealed class SeededRandomSource : IRandomSource
{
    private ulong _state;

    public SeededRandomSource(int seed)
    {
        ulong z = unchecked((ulong)(long)seed) + 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        _state = z == 0 ? 0x9E3779B97F4A7C15UL : z;
    }

    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (minInclusive >= maxExclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
        }

        ulong range = (ulong)(maxExclusive - minInclusive);
        ulong threshold = ulong.MaxValue - (ulong.MaxValue % range);

        ulong value;
        do
        {
            value = NextUInt64();
        } while (value >= threshold);

        return minInclusive + (int)(value % range);
    }

    public int RollD6() => NextInt(1, 7);

    private ulong NextUInt64()
    {
        ulong x = _state;
        x ^= x >> 12;
        x ^= x << 25;
        x ^= x >> 27;
        _state = x;
        return x * 0x2545F4914F6CDD1DUL;
    }
}
