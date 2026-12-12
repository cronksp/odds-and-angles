using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Models;

namespace OddsAndAngles.Core.State;

public sealed record UnitView(
    string UnitId,
    Side Side,
    bool IsAlive,
    NodeId Node,
    WeaponType PrimaryWeapon,
    bool HasSidearm,
    bool IsBombCarrier,
    bool WasAmbushed,
    bool IsBlinded,
    bool HoldAngleActive,
    UnitActionOrder? CommittedOrder);

public sealed record TeamView(
    Side Side,
    int Cash,
    int Score,
    int ConsecutiveLosses,
    IReadOnlyDictionary<UtilityType, int> Utilities,
    IReadOnlyList<UnitView> Units);

public sealed record EnemyContactView(
    string UnitId,
    NodeId Node,
    WeaponType PrimaryWeapon,
    bool IsAlive,
    int TurnObserved);

public sealed record FootstepsAlert(
    NodeId Node,
    int Turn);

public sealed record BombView(
    BombStatus Status,
    NodeId? VisibleNode,
    string? CarrierUnitId,
    int TurnsRemaining);

public sealed record PlayerView(
    Side Perspective,
    GamePhase Phase,
    int RoundNumber,
    int TurnNumber,
    int MaxTurnsPerRound,
    int RoundsToWin,
    TeamView FriendlyTeam,
    int EnemyAliveCount,
    int EnemyScore,
    BombView Bomb,
    IReadOnlyList<FootstepsAlert> FootstepsAlerts,
    IReadOnlyList<EnemyContactView> KnownContacts,
    Side? MatchWinner);
