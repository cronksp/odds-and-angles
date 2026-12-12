using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Engine;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Tests.TestHelpers;
using Xunit;

namespace OddsAndAngles.Tests;

public sealed class SoundAndReactionsTests
{
    [Fact]
    public void LocalSoundRadius_HearsWithinOneEdge_SilentAtTwoEdges_AndQuietActionsSilent()
    {
        var engine = new GameEngine(new MatchConfig(SquadSize: 1), new ScriptedRandomSource([3, 4, 3, 4]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Attackers, new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(Side.Defenders, new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.BravoZone })).Accepted);

        // Turn 1: ATK-1 Rushes WestLane (2 edges from BravoZone) -> Defenders at BravoZone do NOT hear footsteps.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.WestLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);

        var defViewTurn1 = engine.GetPlayerView(Side.Defenders);
        Assert.Empty(defViewTurn1.FootstepsAlerts);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: ATK-1 Lurks (Quiet!) into AlphaZone (adjacent to BravoZone? No, AlphaZone <-> DefenderBase/CenterLane/WestLane, wait:
        // Let's have ATK-1 WidePeek WestLane -> AlphaZone? Let's move DEF-1 to CenterLane first or test Rush into AlphaZone when DEF-1 is at CenterLane!)
        // Wait: Turn 2: ATK-1 Lurks AlphaZone (Quiet) while DEF-1 Lurks CenterLane (Quiet) -> no footsteps!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Lurk, NodeId.AlphaZone)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.Lurk, NodeId.CenterLane)])).Accepted);

        Assert.Empty(engine.GetPlayerView(Side.Defenders).FootstepsAlerts);
        Assert.Empty(engine.GetPlayerView(Side.Attackers).FootstepsAlerts);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 3: ATK-1 Rushes CenterLane (same node as DEF-1) -> Loud, DEF-1 hears Footsteps at CenterLane!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.PlantBomb)])).Accepted); // Wait: at AlphaZone!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);

        // PlantBomb is Loud at AlphaZone, which is 1 edge from CenterLane -> DEF-1 hears it!
        var defViewTurn3 = engine.GetPlayerView(Side.Defenders);
        Assert.Single(defViewTurn3.FootstepsAlerts);
        Assert.Equal(NodeId.AlphaZone, defViewTurn3.FootstepsAlerts[0].Node);
    }

    [Fact]
    public void FireGrenade_BlocksOneRush_AndStallsAttackerAtOrigin()
    {
        var engine = new GameEngine(new MatchConfig(StartingCash: 2000, SquadSize: 2), new ScriptedRandomSource([3, 3, 3]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [], [new UtilityPurchase(UtilityType.FireGrenade, 1)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase, ["ATK-2"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.AlphaZone, ["DEF-2"] = NodeId.BravoZone })).Accepted);

        // Turn 1: ATK-1 Rushes CenterLane while DEF-1 throws FireGrenade on CenterLane (within 1 edge of AlphaZone).
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.CenterLane),
            new UnitActionOrder("ATK-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, new UtilityReactionOrder(UtilityType.FireGrenade, NodeId.CenterLane)));
        Assert.True(res.Accepted);

        var blockedMove = res.Events.OfType<UnitMovedEvent>().Single(m => m.UnitId == "ATK-1");
        Assert.True(blockedMove.WasBlocked);
        Assert.Equal(NodeId.AttackerBase, blockedMove.ToNode);
        Assert.Empty(res.Events.OfType<ClashResolvedEvent>());
    }

    [Fact]
    public void SmokeGrenade_CancelsSniperSightlineAndClash1Bonus()
    {
        var engine = new GameEngine(new MatchConfig(StartingCash: 5000, SquadSize: 2), new ScriptedRandomSource([5, 5, 5, 2, 4, 4, 4]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(
            Side.Attackers,
            [new WeaponPurchase("ATK-1", WeaponType.SMG)],
            [new UtilityPurchase(UtilityType.SmokeGrenade, 1)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(
            Side.Defenders,
            [new WeaponPurchase("DEF-1", WeaponType.Sniper)],
            [])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase, ["ATK-2"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.DefenderBase, ["DEF-2"] = NodeId.AlphaZone })).Accepted);

        // Turn 1: ATK-1 Rushes CenterLane (from AttackerBase), DEF-1 WidePeeks CenterLane (from DefenderBase) + Attackers Smoke CenterLane.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.CenterLane),
            new UnitActionOrder("ATK-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.WidePeek, NodeId.CenterLane),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, new UtilityReactionOrder(UtilityType.SmokeGrenade, NodeId.CenterLane))).Accepted);
        var turn1Res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.True(turn1Res.Accepted);

        var sightClash = turn1Res.Events.OfType<ClashResolvedEvent>().Single();
        // Defender Sniper sightline/Clash-1 bonus MUST be 0 because CenterLane is smoked!
        Assert.Equal(0, sightClash.DefenderPool.SightlineOrWeaponModifier);
    }

    [Fact]
    public void TacticalRetreat_EvacuatesWinnerAfterClash1_AvoidingTradeClash2()
    {
        // 2 Attackers (ATK-1, ATK-2) Rush AlphaZone where DEF-1 holds with TacticalRetreat.
        // DEF-1 wins Clash 1 and immediately retreats 1 safe adjacent node (DefenderBase), avoiding ATK-2 Clash 2!
        var engine = new GameEngine(new MatchConfig(StartingCash: 3000, SquadSize: 2), new ScriptedRandomSource([2, 5, 4, 3]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(
            Side.Defenders,
            [new WeaponPurchase("DEF-1", WeaponType.SMG)],
            [new UtilityPurchase(UtilityType.TacticalRetreat, 1)])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase, ["ATK-2"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.AlphaZone, ["DEF-2"] = NodeId.DefenderBase })).Accepted);

        // Turn 1: Move Attackers to WestLane.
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

        // Turn 2: ATK-1 and ATK-2 Rush AlphaZone; DEF-1 pops TacticalRetreat(AlphaZone).
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.AlphaZone),
            new UnitActionOrder("ATK-2", ActionCardType.Rush, NodeId.AlphaZone)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, new UtilityReactionOrder(UtilityType.TacticalRetreat, NodeId.AlphaZone)));
        Assert.True(res.Accepted);

        // Only 1 clash occurred (Clash 2 avoided)!
        Assert.Single(res.Events.OfType<ClashResolvedEvent>());
        var retreat = res.Events.OfType<TacticalRetreatEvent>().Single();
        Assert.Equal("DEF-1", retreat.UnitId);
        Assert.Equal(NodeId.AlphaZone, retreat.FromNode);
        Assert.NotEqual(NodeId.AlphaZone, retreat.ToNode);
    }

    [Fact]
    public void FlashGrenade_BlindsTarget_CancelsHoldAngle_AndBuffsAttacker()
    {
        var engine = new GameEngine(new MatchConfig(StartingCash: 3000, SquadSize: 1), new ScriptedRandomSource([5, 4, 2]));

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(
            Side.Attackers,
            [new WeaponPurchase("ATK-1", WeaponType.SMG)],
            [new UtilityPurchase(UtilityType.FlashGrenade, 1)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(
            Side.Defenders,
            [new WeaponPurchase("DEF-1", WeaponType.Rifle)],
            [])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.AlphaZone })).Accepted);

        // Turn 1: ATK-1 Lurks WestLane.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Lurk, NodeId.WestLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: ATK-1 Rushes AlphaZone + FlashGrenade(AlphaZone); DEF-1 HoldAngle.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.AlphaZone)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.HoldAngle)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, new UtilityReactionOrder(UtilityType.FlashGrenade, NodeId.AlphaZone))).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.True(res.Accepted);

        var clash = res.Events.OfType<ClashResolvedEvent>().Single();
        // HoldAngle cancelled: Attacker Stance = 0 (no -1 penalty), Utility = +1 (FlashGrenade buff).
        Assert.Equal(0, clash.AttackerPool.StanceModifier);
        Assert.Equal(1, clash.AttackerPool.UtilityModifier);
        Assert.Equal(3, clash.AttackerPool.FinalDice);
        // Defender Blinded: Stance = 0 (HoldAngle cancelled), Utility = -2 -> Raw 0 -> Floor 1d6.
        Assert.Equal(0, clash.DefenderPool.StanceModifier);
        Assert.Equal(-2, clash.DefenderPool.UtilityModifier);
        Assert.Equal(0, clash.DefenderPool.RawTotalDice);
        Assert.Equal(1, clash.DefenderPool.FinalDice);
    }
}
