using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Models;

namespace OddsAndAngles.Core.State;

internal sealed class UnitState
{
    public UnitState(string id, Side side)
    {
        Id = id;
        Side = side;
        PrimaryWeapon = WeaponType.StarterPistol;
        Node = side == Side.Attackers ? NodeId.AttackerBase : NodeId.DefenderBase;
    }

    public string Id { get; }
    public Side Side { get; }
    public bool IsAlive { get; set; } = true;
    public NodeId Node { get; set; }
    public WeaponType PrimaryWeapon { get; set; }
    public bool HasSidearm { get; set; }

    public UnitActionOrder? CurrentOrder { get; set; }
    public bool HoldAngleActive { get; set; }
    public bool OffAngleGraceAvailable { get; set; }
    public bool IsExposed { get; set; }
    public int ClashesFoughtThisTurn { get; set; }
    public bool IsBlinded { get; set; }
    public bool WasAmbushed { get; set; }
    public bool BlockedByFireGrenade { get; set; }
    public bool HasMovedThisTurn { get; set; }

    public void ResetForNewRound(bool survivedPreviousRound)
    {
        IsAlive = true;
        Node = Side == Side.Attackers ? NodeId.AttackerBase : NodeId.DefenderBase;
        if (!survivedPreviousRound)
        {
            PrimaryWeapon = WeaponType.StarterPistol;
            HasSidearm = false;
        }
        ResetTurnState();
    }

    public void ResetTurnState()
    {
        CurrentOrder = null;
        HoldAngleActive = false;
        OffAngleGraceAvailable = false;
        IsExposed = false;
        ClashesFoughtThisTurn = 0;
        IsBlinded = false;
        WasAmbushed = false;
        BlockedByFireGrenade = false;
        HasMovedThisTurn = false;
    }
}

internal sealed class TeamState
{
    public TeamState(Side side, int startingCash, int squadSize)
    {
        Side = side;
        Cash = startingCash;
        string prefix = side == Side.Attackers ? "ATK" : "DEF";
        Units = Enumerable.Range(1, squadSize)
            .Select(i => new UnitState($"{prefix}-{i}", side))
            .ToList();

        Utilities = new Dictionary<UtilityType, int>
        {
            [UtilityType.FlashGrenade] = 0,
            [UtilityType.FireGrenade] = 0,
            [UtilityType.SmokeGrenade] = 0,
            [UtilityType.TacticalRetreat] = 0
        };
    }

    public Side Side { get; }
    public int Cash { get; set; }
    public int Score { get; set; }
    public int ConsecutiveLosses { get; set; }
    public List<UnitState> Units { get; }
    public Dictionary<UtilityType, int> Utilities { get; }
    public List<FootstepsAlert> LastFootsteps { get; } = [];
    public List<EnemyContactView> LastContacts { get; } = [];
}

internal sealed class BombState
{
    public BombStatus Status { get; set; } = BombStatus.Carried;
    public NodeId Node { get; set; } = NodeId.AttackerBase;
    public string? CarrierUnitId { get; set; }
    public int TurnsRemaining { get; set; }
    public int PlantedOnTurn { get; set; } = -1;

    public void ResetForNewRound(string carrierUnitId)
    {
        Status = BombStatus.Carried;
        Node = NodeId.AttackerBase;
        CarrierUnitId = carrierUnitId;
        TurnsRemaining = 0;
        PlantedOnTurn = -1;
    }
}
