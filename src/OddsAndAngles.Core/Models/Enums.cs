namespace OddsAndAngles.Core.Models;

public enum Side
{
    Attackers,
    Defenders
}

public enum NodeId
{
    AttackerBase,
    WestLane,
    CenterLane,
    EastLane,
    AlphaZone,
    BravoZone,
    DefenderBase
}

public enum WeaponType
{
    StarterPistol,
    Sidearm,
    SMG,
    Rifle,
    Sniper
}

public enum UtilityType
{
    FlashGrenade,
    FireGrenade,
    SmokeGrenade,
    TacticalRetreat
}

public enum ActionCardType
{
    Rush,
    WidePeek,
    HoldAngle,
    OffAngle,
    Lurk,
    Rotate,
    PlantBomb,
    DefuseBomb
}

public enum ActionTempo
{
    Fast,
    Standard,
    Slow
}

public enum GamePhase
{
    Buy,
    Deploy,
    Commit,
    Reaction,
    MatchOver
}

public enum RoundEndReason
{
    AttackersEliminated,
    DefendersEliminated,
    BombDetonated,
    BombDefused,
    TimeExpired
}

public enum BombStatus
{
    Carried,
    Dropped,
    Planted,
    Defused,
    Detonated
}
