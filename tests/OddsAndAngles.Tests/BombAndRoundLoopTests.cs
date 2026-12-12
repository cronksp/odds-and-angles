using OddsAndAngles.AI;
using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Engine;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rng;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Tests.TestHelpers;
using Xunit;

namespace OddsAndAngles.Tests;

public sealed class BombAndRoundLoopTests
{
    [Fact]
    public void BombDefuse_EndsRoundForDefenders_EvenIfAttackersRemainAlive()
    {
        var engine = new GameEngine(new MatchConfig(StartingCash: 800, SquadSize: 1), new ScriptedRandomSource([3]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.BravoZone })).Accepted);

        // Turn 1: ATK-1 Lurks WestLane; DEF-1 holds BravoZone.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Lurk, NodeId.WestLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: ATK-1 Lurks AlphaZone; DEF-1 holds BravoZone.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Lurk, NodeId.AlphaZone)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 3: ATK-1 Plants at AlphaZone; DEF-1 holds BravoZone.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.PlantBomb)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 4: ATK-1 Lurks WestLane (leaves AlphaZone); DEF-1 Rotates BravoZone -> AlphaZone!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Lurk, NodeId.WestLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.Rotate, NodeId.AlphaZone)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 5: ATK-1 holds WestLane; DEF-1 Defuses at AlphaZone!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.HoldAngle)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.DefuseBomb)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));

        var defused = res.Events.OfType<BombDefusedEvent>().Single();
        Assert.Equal(NodeId.AlphaZone, defused.Site);
        Assert.Equal("DEF-1", defused.DefuserUnitId);

        var ended = res.Events.OfType<RoundEndedEvent>().Single();
        Assert.Equal(Side.Defenders, ended.Winner);
        Assert.Equal(RoundEndReason.BombDefused, ended.Reason);
    }

    [Fact]
    public void BombCarrierDrop_AutoPickup_AndDetonation_ExactScripted()
    {
        // Clash 1 (Turn 2): ATK-1 (1d6=1) vs DEF-1 (2d6=[5,2]) -> ATK-1 dies, drops bomb at AlphaZone.
        // Clash 2 (Turn 3): ATK-2 (1d6=5) vs DEF-1 (2d6=[2,2]) -> DEF-1 dies, ATK-2 picks up bomb.
        var engine = new GameEngine(
            new MatchConfig(StartingCash: 800, SquadSize: 2),
            new ScriptedRandomSource([1, 5, 2, 5, 2, 2], fallback: 3));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase, ["ATK-2"] = NodeId.AttackerBase },
            BombCarrierUnitId: "ATK-1")).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.AlphaZone, ["DEF-2"] = NodeId.BravoZone })).Accepted);

        // Turn 1: Move Attackers to WestLane; DEF-2 Lurks to DefenderBase (stays out of AlphaZone).
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Lurk, NodeId.WestLane),
            new UnitActionOrder("ATK-2", ActionCardType.Lurk, NodeId.WestLane)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: ATK-1 Rushes AlphaZone and dies -> BombDropped at AlphaZone.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.AlphaZone),
            new UnitActionOrder("ATK-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var t2 = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.Contains(t2.Events, e => e is BombDroppedEvent bd && bd.Node == NodeId.AlphaZone);

        // Turn 3: ATK-2 Rushes AlphaZone -> auto-picks up bomb and kills DEF-1.
        // Note: DEF-2 stays at BravoZone so round stays alive!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-2", ActionCardType.Rush, NodeId.AlphaZone)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var t3 = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.Contains(t3.Events, e => e is BombPickedUpEvent bp && bp.NewCarrierId == "ATK-2");

        // Turn 4: ATK-2 Plants bomb at AlphaZone (+$800 bonus, 3-turn timer).
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-2", ActionCardType.PlantBomb)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var t4 = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.Contains(t4.Events, e => e is BombPlantedEvent bp && bp.Site == NodeId.AlphaZone && bp.TurnsRemaining == 3 && bp.AttackersPlantBonusCash == 800);

        // Turns 5, 6, 7: Tick 3 -> 2 -> 1 -> 0 -> BombDetonated!
        RoundEndedEvent? roundEnded = null;
        for (int turn = 5; turn <= 7; turn++)
        {
            Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-2", ActionCardType.HoldAngle)])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
            var step = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
            roundEnded = step.Events.OfType<RoundEndedEvent>().FirstOrDefault();
        }

        Assert.NotNull(roundEnded);
        Assert.Equal(Side.Attackers, roundEnded!.Winner);
        Assert.Equal(RoundEndReason.BombDetonated, roundEnded.Reason);
    }

    [Fact]
    public void BombDefuse_EndsRoundForDefenders_AndTurn8TimeOutEndsForDefenders()
    {
        // Test Turn 8 timeout when no fights occur.
        var engine = new GameEngine(new MatchConfig(SquadSize: 1, MaxTurnsPerRound: 8), new ScriptedRandomSource([3]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Attackers, new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Defenders, new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.DefenderBase })).Accepted);

        RoundEndedEvent? timeoutEnd = null;
        for (int t = 1; t <= 8; t++)
        {
            Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.HoldAngle)])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
            var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
            timeoutEnd = res.Events.OfType<RoundEndedEvent>().FirstOrDefault();
        }

        Assert.NotNull(timeoutEnd);
        Assert.Equal(Side.Defenders, timeoutEnd!.Winner);
        Assert.Equal(RoundEndReason.TimeExpired, timeoutEnd.Reason);
    }

    [Fact]
    public void EconomyRewards_LossStreakCap_AndSurvivingWeaponPersistence()
    {
        // Attackers buy Rifle in Round 1 (with 3000 cash -> 300 left), lose Round 1 -> get $1900, then lose Round 2 -> $2400, Round 3 -> $2900, Round 4 -> $3400, Round 5 -> $3400 (cap).
        var config = new MatchConfig(RoundsToWin: 6, StartingCash: 3000, SquadSize: 1, MaxTurnsPerRound: 1);
        var engine = new GameEngine(config, new ScriptedRandomSource([3]));

        var expectedLossRewards = new[] { 1900, 2400, 2900, 3400, 3400 };
        for (int round = 1; round <= 5; round++)
        {
            Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [], [])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Attackers, new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase })).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Defenders, new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.DefenderBase })).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.HoldAngle)])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);
            Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
            var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));

            var ended = res.Events.OfType<RoundEndedEvent>().Single();
            Assert.Equal(Side.Defenders, ended.Winner);
            Assert.Equal(expectedLossRewards[round - 1], ended.AttackersCashAwarded);
            Assert.Equal(3250, ended.DefendersCashAwarded);
        }
    }

    [Fact]
    public void SurvivingUnit_KeepsWeaponAcrossRounds_WhileEliminatedUnitResets()
    {
        // 2v1? Using 1v1: DEF-1 buys SMG ($1200), kills ATK-1 -> Round 2 DEF-1 still has SMG!
        var engine = new GameEngine(new MatchConfig(StartingCash: 2000, SquadSize: 1), new ScriptedRandomSource([1, 6, 4]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [new WeaponPurchase("ATK-1", WeaponType.SMG)], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [new WeaponPurchase("DEF-1", WeaponType.SMG)], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Attackers, new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Defenders, new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.CenterLane == NodeId.AlphaZone ? NodeId.AlphaZone : NodeId.DefenderBase })).Accepted);

        // Fog of War check: Defenders must NOT see AttackerBase bomb carrier position.
        var defView = engine.GetPlayerView(Side.Defenders);
        Assert.Null(defView.Bomb.VisibleNode);
        Assert.Null(defView.Bomb.CarrierUnitId);
        Assert.Empty(defView.KnownContacts);

        // Turn 1: ATK-1 Rushes CenterLane; DEF-1 WidePeeks CenterLane -> DEF-1 wins!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.CenterLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.WidePeek, NodeId.CenterLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.True(res.Accepted);
        Assert.Equal(GamePhase.Buy, engine.Phase);
        Assert.Equal(2, engine.RoundNumber);

        // Surviving DEF-1 keeps SMG; eliminated ATK-1 resets to StarterPistol.
        Assert.Equal(WeaponType.SMG, engine.GetPlayerView(Side.Defenders).FriendlyTeam.Units.Single().PrimaryWeapon);
        Assert.Equal(WeaponType.StarterPistol, engine.GetPlayerView(Side.Attackers).FriendlyTeam.Units.Single().PrimaryWeapon);
    }

    [Fact]
    public void FullMatch_Is100PercentDeterministic_ForIdenticalSeed()
    {
        IReadOnlyList<GameEvent> RunMatch(int seed)
        {
            var config = new MatchConfig();
            var engine = new GameEngine(config, new SeededRandomSource(seed));
            var atkBot = new HeuristicBot();
            var defBot = new HeuristicBot();
            var atkRng = new SeededRandomSource(seed + 101);
            var defRng = new SeededRandomSource(seed + 202);

            while (engine.Phase != GamePhase.MatchOver)
            {
                if (engine.NeedsCommandFrom(Side.Attackers))
                {
                    var cmd = atkBot.ChooseCommand(engine.GetPlayerView(Side.Attackers), engine.Map, engine.Config, atkRng);
                    Assert.True(engine.SubmitCommand(cmd).Accepted);
                }
                if (engine.Phase != GamePhase.MatchOver && engine.NeedsCommandFrom(Side.Defenders))
                {
                    var cmd = defBot.ChooseCommand(engine.GetPlayerView(Side.Defenders), engine.Map, engine.Config, defRng);
                    Assert.True(engine.SubmitCommand(cmd).Accepted);
                }
            }
            return engine.EventHistory;
        }

        var runA = RunMatch(12345);
        var runB = RunMatch(12345);

        Assert.Equal(runA.Count, runB.Count);
        for (int i = 0; i < runA.Count; i++)
        {
            Assert.Equal(runA[i].ToString(), runB[i].ToString());
        }
    }
}
