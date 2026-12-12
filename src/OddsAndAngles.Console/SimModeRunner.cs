using System.Text.Json;
using OddsAndAngles.AI;
using OddsAndAngles.Core.Engine;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rng;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Core.Serialization;

namespace OddsAndAngles.Console;

internal static class SimModeRunner
{
    public static int Run(int matchCount, int roundsToWin, int baseSeed, bool jsonOutput)
    {
        var config = new MatchConfig(RoundsToWin: roundsToWin);
        var attackersBot = new HeuristicBot();
        var defendersBot = new HeuristicBot();

        int attackersMatchWins = 0;
        int defendersMatchWins = 0;
        int totalRounds = 0;
        int attackersRoundWins = 0;
        int defendersRoundWins = 0;
        int totalTurns = 0;
        int bombsPlanted = 0;
        int bombsDefused = 0;
        int bombsDetonated = 0;
        int totalClashes = 0;
        int tradeClashes = 0;
        int quickSwitches = 0;
        int collaterals = 0;
        int explodingSixes = 0;
        int exceptions = 0;

        var roundEndCounts = Enum.GetValues<RoundEndReason>().ToDictionary(r => r, _ => 0);
        var killsByWeapon = Enum.GetValues<WeaponType>().ToDictionary(w => w, _ => 0);
        var utilityUses = Enum.GetValues<UtilityType>().ToDictionary(u => u, _ => 0);

        for (int i = 0; i < matchCount; i++)
        {
            int seed = unchecked(baseSeed + i);
            try
            {
                var engineRng = new SeededRandomSource(seed);
                var atkRng = new SeededRandomSource(unchecked(seed * 397 + 1));
                var defRng = new SeededRandomSource(unchecked(seed * 397 + 2));
                var engine = new GameEngine(config, engineRng);

                int safetySteps = 0;
                while (engine.Phase != GamePhase.MatchOver)
                {
                    if (++safetySteps > 1000)
                    {
                        throw new InvalidOperationException($"Match {i} exceeded safety step limit.");
                    }

                    if (engine.NeedsCommandFrom(Side.Attackers))
                    {
                        var view = engine.GetPlayerView(Side.Attackers);
                        var cmd = attackersBot.ChooseCommand(view, engine.Map, engine.Config, atkRng);
                        var res = engine.SubmitCommand(cmd);
                        if (!res.Accepted)
                        {
                            throw new InvalidOperationException($"Attackers bot rejected at match {i}: {res.Error}");
                        }
                    }

                    if (engine.Phase != GamePhase.MatchOver && engine.NeedsCommandFrom(Side.Defenders))
                    {
                        var view = engine.GetPlayerView(Side.Defenders);
                        var cmd = defendersBot.ChooseCommand(view, engine.Map, engine.Config, defRng);
                        var res = engine.SubmitCommand(cmd);
                        if (!res.Accepted)
                        {
                            throw new InvalidOperationException($"Defenders bot rejected at match {i}: {res.Error}");
                        }
                    }
                }

                if (engine.MatchWinner == Side.Attackers) attackersMatchWins++;
                else if (engine.MatchWinner == Side.Defenders) defendersMatchWins++;

                foreach (var evt in engine.EventHistory)
                {
                    switch (evt)
                    {
                        case RoundEndedEvent re:
                            totalRounds++;
                            totalTurns += re.Turn;
                            if (re.Winner == Side.Attackers) attackersRoundWins++;
                            else defendersRoundWins++;
                            roundEndCounts[re.Reason]++;
                            break;

                        case BombPlantedEvent:
                            bombsPlanted++;
                            break;

                        case BombDefusedEvent:
                            bombsDefused++;
                            break;

                        case BombTimerTickedEvent bt when bt.TurnsRemaining == 0:
                            bombsDetonated++;
                            break;

                        case ClashResolvedEvent cr:
                            totalClashes++;
                            if (cr.IsTradeClash) tradeClashes++;
                            if (cr.AttackerPool.QuickSwitchUsed) quickSwitches++;
                            if (cr.DefenderPool.QuickSwitchUsed) quickSwitches++;
                            if (cr.Outcome.TriggeredCollateral) collaterals++;
                            explodingSixes += cr.Outcome.AttackerRolls.Count(r => r.Exploded);
                            explodingSixes += cr.Outcome.DefenderRolls.Count(r => r.Exploded);
                            break;

                        case UnitEliminatedEvent ue when ue.KillerWeapon is { } weapon:
                            killsByWeapon[weapon]++;
                            break;

                        case UtilityUsedEvent uu:
                            utilityUses[uu.Utility]++;
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                exceptions++;
                if (!jsonOutput)
                {
                    System.Console.Error.WriteLine($"[SIM ERROR] Match {i} (seed {seed}): {ex.Message}");
                }
            }
        }

        int totalKills = killsByWeapon.Values.Sum();
        double atkMatchPct = matchCount > 0 ? 100.0 * attackersMatchWins / matchCount : 0;
        double defMatchPct = matchCount > 0 ? 100.0 * defendersMatchWins / matchCount : 0;
        double atkRoundPct = totalRounds > 0 ? 100.0 * attackersRoundWins / totalRounds : 0;
        double defRoundPct = totalRounds > 0 ? 100.0 * defendersRoundWins / totalRounds : 0;
        double avgTurnsPerRound = totalRounds > 0 ? (double)totalTurns / totalRounds : 0;
        double plantRate = totalRounds > 0 ? 100.0 * bombsPlanted / totalRounds : 0;
        double defuseRate = bombsPlanted > 0 ? 100.0 * bombsDefused / bombsPlanted : 0;
        double detonateRate = bombsPlanted > 0 ? 100.0 * bombsDetonated / bombsPlanted : 0;

        if (jsonOutput)
        {
            var payload = new
            {
                matches = matchCount,
                baseSeed,
                roundsToWin,
                exceptions,
                attackersMatchWins,
                defendersMatchWins,
                attackersMatchWinPct = Math.Round(atkMatchPct, 2),
                defendersMatchWinPct = Math.Round(defMatchPct, 2),
                totalRounds,
                attackersRoundWins,
                defendersRoundWins,
                attackersRoundWinPct = Math.Round(atkRoundPct, 2),
                defendersRoundWinPct = Math.Round(defRoundPct, 2),
                avgTurnsPerRound = Math.Round(avgTurnsPerRound, 2),
                bombsPlanted,
                bombPlantRatePct = Math.Round(plantRate, 2),
                bombsDefused,
                bombDefuseRatePct = Math.Round(defuseRate, 2),
                bombsDetonated,
                bombDetonateRatePct = Math.Round(detonateRate, 2),
                totalClashes,
                tradeClashes,
                quickSwitches,
                collaterals,
                explodingSixes,
                totalKills,
                killsByWeapon = killsByWeapon.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
                roundEndReasons = roundEndCounts.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
                utilityUses = utilityUses.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value)
            };
            System.Console.WriteLine(JsonSerializer.Serialize(payload, JsonOptionsFactory.CreateDefault(indented: true)));
            return exceptions == 0 ? 0 : 1;
        }

        System.Console.WriteLine("============================================================");
        System.Console.WriteLine($" ODDS & ANGLES — HEADLESS SIMULATION ({matchCount} Matches, Seed {baseSeed})");
        System.Console.WriteLine("============================================================");
        System.Console.WriteLine($"Exceptions:             {exceptions}");
        System.Console.WriteLine($"Match Win Split:        Attackers {attackersMatchWins} ({atkMatchPct:F1}%) | Defenders {defendersMatchWins} ({defMatchPct:F1}%)");
        System.Console.WriteLine($"Total Rounds Played:    {totalRounds} (Avg {avgTurnsPerRound:F2} turns/round)");
        System.Console.WriteLine($"Round Win Split:        Attackers {attackersRoundWins} ({atkRoundPct:F1}%) | Defenders {defendersRoundWins} ({defRoundPct:F1}%)");
        System.Console.WriteLine($"Bomb Planted:           {bombsPlanted}/{totalRounds} ({plantRate:F1}% of rounds)");
        System.Console.WriteLine($"Post-Plant Outcomes:    Defused {bombsDefused} ({defuseRate:F1}%) | Detonated {bombsDetonated} ({detonateRate:F1}%)");
        System.Console.WriteLine($"Clashes & Highlights:   Total {totalClashes} | Trade Clashes {tradeClashes} | Quick-Switches {quickSwitches} | Sniper Collaterals {collaterals} | Exploding-6 Dice {explodingSixes}");
        System.Console.WriteLine("------------------------------------------------------------");
        System.Console.WriteLine("Round End Reasons:");
        foreach (var kv in roundEndCounts)
        {
            double pct = totalRounds > 0 ? 100.0 * kv.Value / totalRounds : 0;
            System.Console.WriteLine($"  {kv.Key,-22} {kv.Value,5} ({pct:F1}%)");
        }
        System.Console.WriteLine("Kills by Weapon:");
        foreach (var kv in killsByWeapon)
        {
            double pct = totalKills > 0 ? 100.0 * kv.Value / totalKills : 0;
            System.Console.WriteLine($"  {kv.Key,-22} {kv.Value,5} ({pct:F1}%)");
        }
        System.Console.WriteLine("Utility / Grenades Used:");
        foreach (var kv in utilityUses)
        {
            System.Console.WriteLine($"  {kv.Key,-22} {kv.Value,5}");
        }
        System.Console.WriteLine("============================================================");

        return exceptions == 0 ? 0 : 1;
    }
}
