using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rng;

namespace OddsAndAngles.Core.Combat;

public sealed record DieRollResult(
    IReadOnlyList<int> Chain,
    int Total,
    bool Exploded);

public sealed record DicePoolBreakdown(
    int BaseDice,
    int StanceModifier,
    int SightlineOrWeaponModifier,
    int UtilityModifier,
    int TradeModifier,
    int RawTotalDice,
    int FinalDice,
    bool QuickSwitchUsed,
    bool OffAngleIgnoredPenalty);

public sealed record ClashRollOutcome(
    IReadOnlyList<DieRollResult> AttackerRolls,
    IReadOnlyList<DieRollResult> DefenderRolls,
    int AttackerBest,
    int DefenderBest,
    int TieRerolls,
    Side Winner,
    bool TriggeredCollateral);

public static class DiceResolver
{
    public static DieRollResult RollExplodingD6(IRandomSource rng, int maxChains = 5)
    {
        var chain = new List<int>(2);
        int total = 0;
        int chains = 0;

        while (true)
        {
            int roll = rng.RollD6();
            chain.Add(roll);
            total += roll;

            if (roll != 6 || chains >= maxChains)
            {
                break;
            }

            chains++;
        }

        return new DieRollResult(chain.AsReadOnly(), total, chain.Count > 1);
    }

    public static IReadOnlyList<DieRollResult> RollPool(int finalDiceCount, IRandomSource rng, int maxChains = 5)
    {
        int clamped = Math.Max(1, finalDiceCount);
        var rolls = new List<DieRollResult>(clamped);
        for (int i = 0; i < clamped; i++)
        {
            rolls.Add(RollExplodingD6(rng, maxChains));
        }
        return rolls.AsReadOnly();
    }

    public static ClashRollOutcome ResolveClash(
        DicePoolBreakdown attackerPool,
        DicePoolBreakdown defenderPool,
        Side attackerSide,
        Side defenderSide,
        bool attackerUsedSniperWithoutQuickSwitch,
        bool defenderUsedSniperWithoutQuickSwitch,
        IRandomSource rng,
        int maxExplodeChains = 5,
        int maxTieRerolls = 10)
    {
        int tieRerolls = 0;
        IReadOnlyList<DieRollResult> attackerRolls;
        IReadOnlyList<DieRollResult> defenderRolls;
        int attackerBest;
        int defenderBest;

        while (true)
        {
            attackerRolls = RollPool(attackerPool.FinalDice, rng, maxExplodeChains);
            defenderRolls = RollPool(defenderPool.FinalDice, rng, maxExplodeChains);

            attackerBest = attackerRolls.Max(r => r.Total);
            defenderBest = defenderRolls.Max(r => r.Total);

            if (attackerBest != defenderBest || tieRerolls >= maxTieRerolls)
            {
                break;
            }

            tieRerolls++;
        }

        // Ties after maxTieRerolls go to the defender.
        Side winner = attackerBest > defenderBest ? attackerSide : defenderSide;
        int winnerBest = winner == attackerSide ? attackerBest : defenderBest;
        bool winnerUsedSniper = winner == attackerSide
            ? attackerUsedSniperWithoutQuickSwitch
            : defenderUsedSniperWithoutQuickSwitch;

        bool triggeredCollateral = winnerUsedSniper && winnerBest >= 11;

        return new ClashRollOutcome(
            attackerRolls,
            defenderRolls,
            attackerBest,
            defenderBest,
            tieRerolls,
            winner,
            triggeredCollateral);
    }
}
