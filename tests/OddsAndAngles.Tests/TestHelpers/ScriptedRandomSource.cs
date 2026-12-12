using OddsAndAngles.Core.Rng;

namespace OddsAndAngles.Tests.TestHelpers;

internal sealed class ScriptedRandomSource : IRandomSource
{
    private readonly Queue<int> _d6Queue;
    private readonly int _fallback;

    public ScriptedRandomSource(IEnumerable<int> d6Rolls, int fallback = 3)
    {
        _d6Queue = new Queue<int>(d6Rolls);
        _fallback = fallback;
    }

    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (minInclusive == 1 && maxExclusive == 7)
        {
            return RollD6();
        }
        return minInclusive;
    }

    public int RollD6() => _d6Queue.Count > 0 ? _d6Queue.Dequeue() : _fallback;
}
