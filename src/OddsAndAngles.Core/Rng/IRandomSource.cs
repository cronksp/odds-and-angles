namespace OddsAndAngles.Core.Rng;

public interface IRandomSource
{
    int NextInt(int minInclusive, int maxExclusive);
    int RollD6();
}
