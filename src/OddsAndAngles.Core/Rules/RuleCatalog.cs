using OddsAndAngles.Core.Models;

namespace OddsAndAngles.Core.Rules;

public sealed record MatchConfig(
    int RoundsToWin = 5,
    int SquadSize = 3,
    int MaxTurnsPerRound = 8,
    int BombTimerTurns = 3,
    int StartingCash = 800,
    int RoundWinReward = 3250,
    int RoundLossBaseReward = 1900,
    int ConsecutiveLossBonus = 500,
    int RoundLossRewardCap = 3400,
    int KillReward = 300,
    int BombPlantReward = 800,
    int MaxUtilityPerType = 2,
    int MaxExplodeChains = 5,
    int MaxTieRerolls = 10);

public sealed record WeaponSpec(
    WeaponType Type,
    int Cost,
    bool IsSecondary,
    int BaseDice,
    int TradePenalty,
    bool HasSightlineBonus,
    bool HasClash1Bonus,
    bool CanCollateral);

public sealed record UtilitySpec(
    UtilityType Type,
    int Cost,
    string Summary);

public sealed record ActionCardSpec(
    ActionCardType Type,
    ActionTempo Tempo,
    bool IsLoud,
    string Summary);

public static class RuleCatalog
{
    private static readonly IReadOnlyDictionary<WeaponType, WeaponSpec> _weapons =
        new Dictionary<WeaponType, WeaponSpec>
        {
            [WeaponType.StarterPistol] = new(
                WeaponType.StarterPistol,
                Cost: 0,
                IsSecondary: false,
                BaseDice: 1,
                TradePenalty: 0,
                HasSightlineBonus: false,
                HasClash1Bonus: false,
                CanCollateral: false),
            [WeaponType.Sidearm] = new(
                WeaponType.Sidearm,
                Cost: 500,
                IsSecondary: true,
                BaseDice: 2,
                TradePenalty: 0,
                HasSightlineBonus: false,
                HasClash1Bonus: false,
                CanCollateral: false),
            [WeaponType.SMG] = new(
                WeaponType.SMG,
                Cost: 1200,
                IsSecondary: false,
                BaseDice: 2,
                TradePenalty: 0,
                HasSightlineBonus: false,
                HasClash1Bonus: false,
                CanCollateral: false),
            [WeaponType.Rifle] = new(
                WeaponType.Rifle,
                Cost: 2700,
                IsSecondary: false,
                BaseDice: 2,
                TradePenalty: -1,
                HasSightlineBonus: true,
                HasClash1Bonus: false,
                CanCollateral: false),
            [WeaponType.Sniper] = new(
                WeaponType.Sniper,
                Cost: 4750,
                IsSecondary: false,
                BaseDice: 2,
                TradePenalty: -2,
                HasSightlineBonus: true,
                HasClash1Bonus: true,
                CanCollateral: true)
        };

    private static readonly IReadOnlyDictionary<UtilityType, UtilitySpec> _utilities =
        new Dictionary<UtilityType, UtilitySpec>
        {
            [UtilityType.FlashGrenade] = new(
                UtilityType.FlashGrenade,
                Cost: 200,
                Summary: "Blinds enemies on target node (-2d6, cancels HoldAngle, +1d6 to friendly attackers)."),
            [UtilityType.FireGrenade] = new(
                UtilityType.FireGrenade,
                Cost: 400,
                Summary: "Blocks 1 enemy Rush into target node this turn (stalled at origin)."),
            [UtilityType.SmokeGrenade] = new(
                UtilityType.SmokeGrenade,
                Cost: 300,
                Summary: "Cancels Sniper/Rifle sightline and Sniper Clash-1 bonuses and HoldAngle on target node."),
            [UtilityType.TacticalRetreat] = new(
                UtilityType.TacticalRetreat,
                Cost: 200,
                Summary: "After Clash 1 on target node, surviving friendly unit retreats 1 safe edge.")
        };

    private static readonly IReadOnlyDictionary<ActionCardType, ActionCardSpec> _actions =
        new Dictionary<ActionCardType, ActionCardSpec>
        {
            [ActionCardType.Rush] = new(
                ActionCardType.Rush,
                ActionTempo.Fast,
                IsLoud: true,
                Summary: "Move 1 node and engage. +1d6 ambush vs Slow; -1d6 vs HoldAngle."),
            [ActionCardType.WidePeek] = new(
                ActionCardType.WidePeek,
                ActionTempo.Fast,
                IsLoud: true,
                Summary: "Engage current node or adjacent Sightline without moving. -1d6 vs HoldAngle."),
            [ActionCardType.HoldAngle] = new(
                ActionCardType.HoldAngle,
                ActionTempo.Standard,
                IsLoud: false,
                Summary: "Stay put. +1d6 on Clash 1 vs Rush or WidePeek (consumed after Clash 1)."),
            [ActionCardType.OffAngle] = new(
                ActionCardType.OffAngle,
                ActionTempo.Standard,
                IsLoud: false,
                Summary: "Stay put. Ignores the first Exposed or bolt-cycle trade penalty this turn."),
            [ActionCardType.Lurk] = new(
                ActionCardType.Lurk,
                ActionTempo.Slow,
                IsLoud: false,
                Summary: "Move 1 node silently. -1d6 if intercepted by Fast action."),
            [ActionCardType.Rotate] = new(
                ActionCardType.Rotate,
                ActionTempo.Slow,
                IsLoud: false,
                Summary: "Move up to 2 nodes silently. -1d6 and no reaction if intercepted by Fast action."),
            [ActionCardType.PlantBomb] = new(
                ActionCardType.PlantBomb,
                ActionTempo.Standard,
                IsLoud: true,
                Summary: "Attackers Bomb Carrier on AlphaZone/BravoZone plants bomb (3-turn timer)."),
            [ActionCardType.DefuseBomb] = new(
                ActionCardType.DefuseBomb,
                ActionTempo.Standard,
                IsLoud: true,
                Summary: "Defenders on planted zone defuse bomb and win round.")
        };

    public static IReadOnlyDictionary<WeaponType, WeaponSpec> Weapons => _weapons;
    public static IReadOnlyDictionary<UtilityType, UtilitySpec> Utilities => _utilities;
    public static IReadOnlyDictionary<ActionCardType, ActionCardSpec> Actions => _actions;

    public static WeaponSpec GetWeapon(WeaponType type) => _weapons[type];
    public static UtilitySpec GetUtility(UtilityType type) => _utilities[type];
    public static ActionCardSpec GetAction(ActionCardType type) => _actions[type];
}
