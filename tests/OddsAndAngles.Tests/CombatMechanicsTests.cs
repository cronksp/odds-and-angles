using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Engine;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Tests.TestHelpers;
using Xunit;

namespace OddsAndAngles.Tests;

public sealed class CombatMechanicsTests
{
    private static GameEngine CreateEngineWithCash(int startingCash, IEnumerable<int> rolls, int squadSize = 3)
    {
        var config = new MatchConfig(StartingCash: startingCash, SquadSize: squadSize);
        return new GameEngine(config, new ScriptedRandomSource(rolls));
    }

    [Fact]
    public void Sniper_GetsClash1Bonus_AndTriggersCollateralOnExploding11Plus()
    {
        // 2 Attackers (ATK-1, ATK-2) rush into AlphaZone where 1 Sniper Defender (DEF-1) holds.
        // DEF-1 has Sniper (2 base + 1 Clash-1 + 1 HoldAngle = 4d6).
        // ATK-1 rushes into HoldAngle (1 base - 1 vs HoldAngle -> floor 1d6).
        // Rolls: ATK-1 rolls 4; DEF-1 rolls [6, 5, 2, 1] -> 6+5=11! Collateral eliminates ATK-2 too!
        var engine = CreateEngineWithCash(
            5000,
            rolls: [4, 6, 5, 2, 1, 1],
            squadSize: 2);

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [new WeaponPurchase("DEF-1", WeaponType.Sniper)], [])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase, ["ATK-2"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.AlphaZone, ["DEF-2"] = NodeId.BravoZone })).Accepted);

        // Turn 1: Move Attackers to WestLane, Defenders hold.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.WestLane),
            new UnitActionOrder("ATK-2", ActionCardType.Rush, NodeId.WestLane)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: Both ATK-1 and ATK-2 Rush AlphaZone into DEF-1's Sniper HoldAngle!
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.AlphaZone),
            new UnitActionOrder("ATK-2", ActionCardType.Rush, NodeId.AlphaZone)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.True(res.Accepted);

        var clash = res.Events.OfType<ClashResolvedEvent>().Single();
        Assert.Equal(1, clash.DefenderPool.SightlineOrWeaponModifier);
        Assert.Equal(4, clash.DefenderPool.FinalDice);
        Assert.Equal(1, clash.AttackerPool.FinalDice);
        Assert.Equal(11, clash.Outcome.DefenderBest);
        Assert.True(clash.Outcome.TriggeredCollateral);

        var eliminations = res.Events.OfType<UnitEliminatedEvent>().ToList();
        Assert.Equal(2, eliminations.Count);
        Assert.Contains(eliminations, e => e.EliminatedUnitId == "ATK-1" && !e.IsCollateral);
        Assert.Contains(eliminations, e => e.EliminatedUnitId == "ATK-2" && e.IsCollateral);
    }

    [Fact]
    public void TradeClashes_ApplyExposedPenalties_SidearmQuickSwitch_AndOffAngleGrace()
    {
        // DEF-1 (Sniper + Sidearm) holds AlphaZone vs 2 Attackers -> Clash 2 uses Sidearm Quick-Switch (2d6, 0 trade penalty).
        // DEF-2 (Rifle, OffAngle) holds BravoZone vs 2 Attackers -> Clash 2 ignores -1 Rifle Exposed penalty via OffAngle.
        var engine = CreateEngineWithCash(
            10000,
            rolls: [
                // AlphaZone Clash 1 (ATK-1 1d6 vs DEF-1 4d6): ATK-1=2, DEF-1=[5,4,3,2] -> DEF-1 wins
                2, 5, 4, 3, 2,
                // AlphaZone Clash 2 (ATK-2 1d6 vs DEF-1 QuickSwitch 2d6): ATK-2=1, DEF-1=[4,3] -> DEF-1 wins
                1, 4, 3,
                // BravoZone Clash 1 (ATK-3 1d6 vs DEF-2 Rifle 2d6): ATK-3=1, DEF-2=[5,2] -> DEF-2 wins
                1, 5, 2
            ],
            squadSize: 3);

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [
            new WeaponPurchase("DEF-1", WeaponType.Sniper),
            new WeaponPurchase("DEF-1", WeaponType.Sidearm),
            new WeaponPurchase("DEF-2", WeaponType.Rifle)
        ], [])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId>
            {
                ["ATK-1"] = NodeId.AttackerBase,
                ["ATK-2"] = NodeId.AttackerBase,
                ["ATK-3"] = NodeId.AttackerBase
            })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId>
            {
                ["DEF-1"] = NodeId.AlphaZone,
                ["DEF-2"] = NodeId.BravoZone,
                ["DEF-3"] = NodeId.DefenderBase
            })).Accepted);

        // Turn 1: ATK-1, ATK-2 move to WestLane; ATK-3 moves to EastLane.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Lurk, NodeId.WestLane),
            new UnitActionOrder("ATK-2", ActionCardType.Lurk, NodeId.WestLane),
            new UnitActionOrder("ATK-3", ActionCardType.Lurk, NodeId.EastLane)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.OffAngle),
            new UnitActionOrder("DEF-3", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: ATK-1 & ATK-2 Rush AlphaZone; ATK-3 Rushes BravoZone.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.AlphaZone),
            new UnitActionOrder("ATK-2", ActionCardType.Rush, NodeId.AlphaZone),
            new UnitActionOrder("ATK-3", ActionCardType.Rush, NodeId.BravoZone)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-2", ActionCardType.OffAngle),
            new UnitActionOrder("DEF-3", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.True(res.Accepted);

        var alphaClashes = res.Events.OfType<ClashResolvedEvent>().Where(c => c.Node == NodeId.AlphaZone).ToList();
        Assert.Equal(2, alphaClashes.Count);
        Assert.False(alphaClashes[0].IsTradeClash);
        Assert.False(alphaClashes[0].DefenderPool.QuickSwitchUsed);
        Assert.True(alphaClashes[1].IsTradeClash);
        Assert.True(alphaClashes[1].DefenderPool.QuickSwitchUsed);
        Assert.Equal(2, alphaClashes[1].DefenderPool.FinalDice);
        Assert.Equal(WeaponType.Sidearm, alphaClashes[1].DefenderWeapon);
        Assert.False(alphaClashes[1].Outcome.TriggeredCollateral);
    }

    [Fact]
    public void OffAngle_IgnoresFirstRifleTradePenalty_AndSmgIsImmuneToExposed()
    {
        var engine = CreateEngineWithCash(
            5000,
            rolls: [
                // Clash 1: ATK-1 (1d6=1) vs DEF-1 Rifle OffAngle (2d6=[5,4]) -> DEF-1 wins
                1, 5, 4,
                // Clash 2: ATK-2 (1d6=2) vs DEF-1 Rifle OffAngle (2d6=[4,3], penalty ignored!) -> DEF-1 wins
                2, 4, 3,
                // Clash 3: ATK-3 (1d6=1) vs DEF-1 Rifle Exposed (-1d6 -> 1d6=[5])
                1, 5
            ],
            squadSize: 3);

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [
            new WeaponPurchase("DEF-1", WeaponType.Rifle),
            new WeaponPurchase("DEF-2", WeaponType.SMG)
        ], [])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId>
            {
                ["ATK-1"] = NodeId.AttackerBase,
                ["ATK-2"] = NodeId.AttackerBase,
                ["ATK-3"] = NodeId.AttackerBase
            })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId>
            {
                ["DEF-1"] = NodeId.DefenderBase,
                ["DEF-2"] = NodeId.AlphaZone,
                ["DEF-3"] = NodeId.BravoZone
            })).Accepted);

        // Turn 1: DEF-1 moves to CenterLane while Attackers hold in AttackerBase.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.HoldAngle),
            new UnitActionOrder("ATK-2", ActionCardType.HoldAngle),
            new UnitActionOrder("ATK-3", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.Lurk, NodeId.CenterLane),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-3", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: All 3 Attackers rush CenterLane into DEF-1 (Rifle + OffAngle).
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [
            new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.CenterLane),
            new UnitActionOrder("ATK-2", ActionCardType.Rush, NodeId.CenterLane),
            new UnitActionOrder("ATK-3", ActionCardType.Rush, NodeId.CenterLane)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [
            new UnitActionOrder("DEF-1", ActionCardType.OffAngle),
            new UnitActionOrder("DEF-2", ActionCardType.HoldAngle),
            new UnitActionOrder("DEF-3", ActionCardType.HoldAngle)
        ])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.True(res.Accepted);

        var clashes = res.Events.OfType<ClashResolvedEvent>().ToList();
        Assert.Equal(3, clashes.Count);
        Assert.Equal(2, clashes[0].DefenderPool.FinalDice);
        Assert.True(clashes[1].DefenderPool.OffAngleIgnoredPenalty);
        Assert.Equal(0, clashes[1].DefenderPool.TradeModifier);
        Assert.Equal(2, clashes[1].DefenderPool.FinalDice);
        Assert.False(clashes[2].DefenderPool.OffAngleIgnoredPenalty);
        Assert.Equal(-1, clashes[2].DefenderPool.TradeModifier);
        Assert.Equal(1, clashes[2].DefenderPool.FinalDice);
    }

    [Fact]
    public void FastRush_BeatsSlowLurk_WithAmbushBonus_AndBlocksVictimReaction()
    {
        // DEF-1 owns FlashGrenade, is at CenterLane, commits Lurk -> AttackerBase (Slow).
        // ATK-1 commits Rush -> CenterLane (Fast).
        // Fast beats Slow: DEF-1 is marked WasAmbushed=true, cannot authorize FlashGrenade on CenterLane,
        // and suffers -1d6 while ATK-1 gets +1d6 ambush bonus.
        var engine = CreateEngineWithCash(2000, rolls: [5, 4, 2], squadSize: 1);

        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Attackers, [new WeaponPurchase("ATK-1", WeaponType.SMG)], [])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitBuyCommand(Side.Defenders, [new WeaponPurchase("DEF-1", WeaponType.SMG)], [new UtilityPurchase(UtilityType.FlashGrenade, 1)])).Accepted);

        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Attackers,
            new Dictionary<string, NodeId> { ["ATK-1"] = NodeId.AttackerBase })).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitDeployCommand(
            Side.Defenders,
            new Dictionary<string, NodeId> { ["DEF-1"] = NodeId.DefenderBase })).Accepted);

        // Turn 1: DEF-1 rotates/lurks to CenterLane while ATK-1 holds.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.HoldAngle)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.Lurk, NodeId.CenterLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null)).Accepted);

        // Turn 2: ATK-1 Rushes CenterLane; DEF-1 Lurks AttackerBase.
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Attackers, [new UnitActionOrder("ATK-1", ActionCardType.Rush, NodeId.CenterLane)])).Accepted);
        Assert.True(engine.SubmitCommand(new SubmitCommitCommand(Side.Defenders, [new UnitActionOrder("DEF-1", ActionCardType.Lurk, NodeId.AttackerBase)])).Accepted);

        var defView = engine.GetPlayerView(Side.Defenders);
        Assert.True(defView.FriendlyTeam.Units.Single().WasAmbushed);

        // Reaction by ambushed DEF-1 must be rejected!
        var rejected = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, new UtilityReactionOrder(UtilityType.FlashGrenade, NodeId.CenterLane)));
        Assert.False(rejected.Accepted);

        Assert.True(engine.SubmitCommand(new SubmitReactionCommand(Side.Attackers, null)).Accepted);
        var res = engine.SubmitCommand(new SubmitReactionCommand(Side.Defenders, null));
        Assert.True(res.Accepted);

        var clash = res.Events.OfType<ClashResolvedEvent>().Single();
        Assert.True(clash.IsAmbush);
        Assert.Equal(1, clash.AttackerPool.StanceModifier);
        Assert.Equal(3, clash.AttackerPool.FinalDice);
        Assert.Equal(-1, clash.DefenderPool.StanceModifier);
        Assert.Equal(1, clash.DefenderPool.FinalDice);
    }
}
