using OddsAndAngles.Core.Combat;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Tests.TestHelpers;
using Xunit;

namespace OddsAndAngles.Tests;

public sealed class DiceResolverTests
{
    [Fact]
    public void RollExplodingD6_ChainsOnSixes_AndStopsOnNonSix()
    {
        var rng = new ScriptedRandomSource([6, 6, 4]);
        var result = DiceResolver.RollExplodingD6(rng, maxChains: 5);

        Assert.True(result.Exploded);
        Assert.Equal([6, 6, 4], result.Chain);
        Assert.Equal(16, result.Total);
    }

    [Fact]
    public void RollExplodingD6_RespectsMaxFiveChainsCap()
    {
        var rng = new ScriptedRandomSource([6, 6, 6, 6, 6, 6, 6, 6]);
        var result = DiceResolver.RollExplodingD6(rng, maxChains: 5);

        Assert.True(result.Exploded);
        Assert.Equal(6, result.Chain.Count);
        Assert.Equal(36, result.Total);
    }

    [Fact]
    public void RollPool_EnforcesMinimumOneDieFloor()
    {
        var rng = new ScriptedRandomSource([4, 2, 1]);
        var rollsZero = DiceResolver.RollPool(0, rng);
        var rollsNegative = DiceResolver.RollPool(-3, rng);

        Assert.Single(rollsZero);
        Assert.Equal(4, rollsZero[0].Total);
        Assert.Single(rollsNegative);
        Assert.Equal(2, rollsNegative[0].Total);
    }

    [Fact]
    public void ResolveClash_HighestSingleDieWins_NotSum()
    {
        // Attacker has 2d6 -> [4, 4] (best 4, sum 8); Defender has 1d6 -> [5] (best 5).
        var rng = new ScriptedRandomSource([4, 4, 5]);
        var atkPool = new DicePoolBreakdown(2, 0, 0, 0, 0, 2, 2, false, false);
        var defPool = new DicePoolBreakdown(1, 0, 0, 0, 0, 1, 1, false, false);

        var outcome = DiceResolver.ResolveClash(
            atkPool,
            defPool,
            Side.Attackers,
            Side.Defenders,
            attackerUsedSniperWithoutQuickSwitch: false,
            defenderUsedSniperWithoutQuickSwitch: false,
            rng);

        Assert.Equal(4, outcome.AttackerBest);
        Assert.Equal(5, outcome.DefenderBest);
        Assert.Equal(Side.Defenders, outcome.Winner);
    }

    [Fact]
    public void ResolveClash_RerollsExactTies_AndAwardsDefenderAfterMaxRerolls()
    {
        // 11 consecutive ties (initial + 10 rerolls) of 3 vs 3 -> defender wins tie-break.
        var ties = Enumerable.Repeat(3, 22);
        var rng = new ScriptedRandomSource(ties);
        var pool = new DicePoolBreakdown(1, 0, 0, 0, 0, 1, 1, false, false);

        var outcome = DiceResolver.ResolveClash(
            pool,
            pool,
            Side.Attackers,
            Side.Defenders,
            attackerUsedSniperWithoutQuickSwitch: false,
            defenderUsedSniperWithoutQuickSwitch: false,
            rng,
            maxExplodeChains: 5,
            maxTieRerolls: 10);

        Assert.Equal(10, outcome.TieRerolls);
        Assert.Equal(Side.Defenders, outcome.Winner);
    }
}
