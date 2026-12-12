using System.Text.Json.Serialization;
using OddsAndAngles.Core.Models;

namespace OddsAndAngles.Core.Commands;

public sealed record WeaponPurchase(string UnitId, WeaponType Weapon);

public sealed record UtilityPurchase(UtilityType Utility, int Quantity);

public sealed record UnitActionOrder(
    string UnitId,
    ActionCardType Action,
    NodeId? TargetNode = null);

public sealed record UtilityReactionOrder(
    UtilityType Utility,
    NodeId TargetNode);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(SubmitBuyCommand), "SubmitBuy")]
[JsonDerivedType(typeof(SubmitDeployCommand), "SubmitDeploy")]
[JsonDerivedType(typeof(SubmitCommitCommand), "SubmitCommit")]
[JsonDerivedType(typeof(SubmitReactionCommand), "SubmitReaction")]
public abstract record GameCommand(Side Side);

public sealed record SubmitBuyCommand(
    Side Side,
    IReadOnlyList<WeaponPurchase> WeaponPurchases,
    IReadOnlyList<UtilityPurchase> UtilityPurchases) : GameCommand(Side);

public sealed record SubmitDeployCommand(
    Side Side,
    IReadOnlyDictionary<string, NodeId> Placements,
    string? BombCarrierUnitId = null) : GameCommand(Side);

public sealed record SubmitCommitCommand(
    Side Side,
    IReadOnlyList<UnitActionOrder> Orders) : GameCommand(Side);

public sealed record SubmitReactionCommand(
    Side Side,
    UtilityReactionOrder? Reaction) : GameCommand(Side);
