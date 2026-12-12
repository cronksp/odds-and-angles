using System.Text.Json.Serialization;
using OddsAndAngles.Core.Combat;
using OddsAndAngles.Core.Models;

namespace OddsAndAngles.Core.Events;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(MatchStartedEvent), "MatchStarted")]
[JsonDerivedType(typeof(RoundStartedEvent), "RoundStarted")]
[JsonDerivedType(typeof(PhaseChangedEvent), "PhaseChanged")]
[JsonDerivedType(typeof(ItemPurchasedEvent), "ItemPurchased")]
[JsonDerivedType(typeof(UnitDeployedEvent), "UnitDeployed")]
[JsonDerivedType(typeof(TurnStartedEvent), "TurnStarted")]
[JsonDerivedType(typeof(FootstepsHeardEvent), "FootstepsHeard")]
[JsonDerivedType(typeof(UtilityUsedEvent), "UtilityUsed")]
[JsonDerivedType(typeof(UnitMovedEvent), "UnitMoved")]
[JsonDerivedType(typeof(ClashResolvedEvent), "ClashResolved")]
[JsonDerivedType(typeof(UnitEliminatedEvent), "UnitEliminated")]
[JsonDerivedType(typeof(TacticalRetreatEvent), "TacticalRetreat")]
[JsonDerivedType(typeof(BombDroppedEvent), "BombDropped")]
[JsonDerivedType(typeof(BombPickedUpEvent), "BombPickedUp")]
[JsonDerivedType(typeof(BombPlantedEvent), "BombPlanted")]
[JsonDerivedType(typeof(BombDefusedEvent), "BombDefused")]
[JsonDerivedType(typeof(BombTimerTickedEvent), "BombTimerTicked")]
[JsonDerivedType(typeof(RoundEndedEvent), "RoundEnded")]
[JsonDerivedType(typeof(MatchEndedEvent), "MatchEnded")]
public abstract record GameEvent(int Round, int Turn);

public sealed record MatchStartedEvent(
    int Round,
    int Turn,
    int RoundsToWin,
    int SquadSize) : GameEvent(Round, Turn);

public sealed record RoundStartedEvent(
    int Round,
    int Turn,
    int AttackersCash,
    int DefendersCash,
    int AttackersScore,
    int DefendersScore) : GameEvent(Round, Turn);

public sealed record PhaseChangedEvent(
    int Round,
    int Turn,
    GamePhase Phase) : GameEvent(Round, Turn);

public sealed record ItemPurchasedEvent(
    int Round,
    int Turn,
    Side Side,
    string? UnitId,
    WeaponType? Weapon,
    UtilityType? Utility,
    int Quantity,
    int TotalCost,
    int RemainingCash) : GameEvent(Round, Turn);

public sealed record UnitDeployedEvent(
    int Round,
    int Turn,
    Side Side,
    string UnitId,
    NodeId Node,
    bool IsBombCarrier) : GameEvent(Round, Turn);

public sealed record TurnStartedEvent(
    int Round,
    int Turn,
    BombStatus BombStatus,
    NodeId? BombNode,
    int BombTurnsRemaining) : GameEvent(Round, Turn);

public sealed record FootstepsHeardEvent(
    int Round,
    int Turn,
    Side ListenerSide,
    NodeId Node) : GameEvent(Round, Turn);

public sealed record UtilityUsedEvent(
    int Round,
    int Turn,
    Side Side,
    UtilityType Utility,
    NodeId TargetNode,
    int BlockedCount = 0) : GameEvent(Round, Turn);

public sealed record UnitMovedEvent(
    int Round,
    int Turn,
    Side Side,
    string UnitId,
    NodeId FromNode,
    NodeId ToNode,
    ActionCardType Action,
    bool WasBlocked = false) : GameEvent(Round, Turn);

public sealed record ClashResolvedEvent(
    int Round,
    int Turn,
    NodeId Node,
    NodeId? SightlineTargetNode,
    bool IsSightlineClash,
    bool IsAmbush,
    bool IsTradeClash,
    int ClashNumberForDefender,
    string AttackerUnitId,
    Side AttackerSide,
    WeaponType AttackerWeapon,
    string DefenderUnitId,
    Side DefenderSide,
    WeaponType DefenderWeapon,
    DicePoolBreakdown AttackerPool,
    DicePoolBreakdown DefenderPool,
    ClashRollOutcome Outcome,
    string WinnerUnitId,
    string LoserUnitId) : GameEvent(Round, Turn);

public sealed record UnitEliminatedEvent(
    int Round,
    int Turn,
    string EliminatedUnitId,
    Side EliminatedSide,
    NodeId Node,
    string? KillerUnitId,
    Side? KillerSide,
    WeaponType? KillerWeapon,
    bool IsCollateral,
    int KillRewardCash) : GameEvent(Round, Turn);

public sealed record TacticalRetreatEvent(
    int Round,
    int Turn,
    Side Side,
    string UnitId,
    NodeId FromNode,
    NodeId ToNode) : GameEvent(Round, Turn);

public sealed record BombDroppedEvent(
    int Round,
    int Turn,
    NodeId Node,
    string PreviousCarrierId) : GameEvent(Round, Turn);

public sealed record BombPickedUpEvent(
    int Round,
    int Turn,
    NodeId Node,
    string NewCarrierId) : GameEvent(Round, Turn);

public sealed record BombPlantedEvent(
    int Round,
    int Turn,
    NodeId Site,
    string PlanterUnitId,
    int TurnsRemaining,
    int AttackersPlantBonusCash) : GameEvent(Round, Turn);

public sealed record BombDefusedEvent(
    int Round,
    int Turn,
    NodeId Site,
    string DefuserUnitId) : GameEvent(Round, Turn);

public sealed record BombTimerTickedEvent(
    int Round,
    int Turn,
    NodeId Site,
    int TurnsRemaining) : GameEvent(Round, Turn);

public sealed record RoundEndedEvent(
    int Round,
    int Turn,
    Side Winner,
    RoundEndReason Reason,
    int AttackersScore,
    int DefendersScore,
    int AttackersCashAwarded,
    int DefendersCashAwarded,
    int AttackersCashAfter,
    int DefendersCashAfter) : GameEvent(Round, Turn);

public sealed record MatchEndedEvent(
    int Round,
    int Turn,
    Side Winner,
    int AttackersScore,
    int DefendersScore) : GameEvent(Round, Turn);
