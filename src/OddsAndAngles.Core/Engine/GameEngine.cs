using OddsAndAngles.Core.Combat;
using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Map;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rng;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Core.State;

namespace OddsAndAngles.Core.Engine;

public sealed class GameEngine : IGameEngine
{
    private readonly IRandomSource _rng;
    private readonly TeamState _attackersTeam;
    private readonly TeamState _defendersTeam;
    private readonly BombState _bomb;
    private readonly List<GameEvent> _eventHistory = [];
    private readonly List<GameEvent> _initialEvents = [];

    private SubmitBuyCommand? _pendingAttackersBuy;
    private SubmitBuyCommand? _pendingDefendersBuy;
    private SubmitDeployCommand? _pendingAttackersDeploy;
    private SubmitDeployCommand? _pendingDefendersDeploy;
    private SubmitCommitCommand? _pendingAttackersCommit;
    private SubmitCommitCommand? _pendingDefendersCommit;
    private SubmitReactionCommand? _pendingAttackersReaction;
    private SubmitReactionCommand? _pendingDefendersReaction;

    public GameEngine(MatchConfig? config = null, IRandomSource? rng = null)
    {
        Config = config ?? new MatchConfig();
        _rng = rng ?? new SeededRandomSource(42);
        Map = MapGraph.CreateThreeLaneArena();

        _attackersTeam = new TeamState(Side.Attackers, Config.StartingCash, Config.SquadSize);
        _defendersTeam = new TeamState(Side.Defenders, Config.StartingCash, Config.SquadSize);
        _bomb = new BombState();
        _bomb.ResetForNewRound(_attackersTeam.Units[0].Id);

        RoundNumber = 1;
        TurnNumber = 0;
        Phase = GamePhase.Buy;

        EmitInitial(new MatchStartedEvent(RoundNumber, TurnNumber, Config.RoundsToWin, Config.SquadSize));
        EmitInitial(new RoundStartedEvent(
            RoundNumber,
            TurnNumber,
            _attackersTeam.Cash,
            _defendersTeam.Cash,
            _attackersTeam.Score,
            _defendersTeam.Score));
        EmitInitial(new PhaseChangedEvent(RoundNumber, TurnNumber, Phase));
    }

    public GamePhase Phase { get; private set; }
    public int RoundNumber { get; private set; }
    public int TurnNumber { get; private set; }
    public Side? MatchWinner { get; private set; }
    public MatchConfig Config { get; }
    public MapGraph Map { get; }
    public IReadOnlyList<GameEvent> EventHistory => _eventHistory;
    public IReadOnlyList<GameEvent> InitialEvents => _initialEvents;

    public bool NeedsCommandFrom(Side side) => Phase switch
    {
        GamePhase.Buy => side == Side.Attackers ? _pendingAttackersBuy is null : _pendingDefendersBuy is null,
        GamePhase.Deploy => side == Side.Attackers ? _pendingAttackersDeploy is null : _pendingDefendersDeploy is null,
        GamePhase.Commit => side == Side.Attackers ? _pendingAttackersCommit is null : _pendingDefendersCommit is null,
        GamePhase.Reaction => side == Side.Attackers ? _pendingAttackersReaction is null : _pendingDefendersReaction is null,
        GamePhase.MatchOver => false,
        _ => false
    };

    public PlayerView GetPlayerView(Side side)
    {
        var friendly = GetTeam(side);
        var enemy = GetTeam(Opponent(side));

        var unitViews = friendly.Units
            .Select(u => new UnitView(
                u.Id,
                u.Side,
                u.IsAlive,
                u.Node,
                u.PrimaryWeapon,
                u.HasSidearm,
                _bomb.Status == BombStatus.Carried && _bomb.CarrierUnitId == u.Id,
                u.WasAmbushed,
                u.IsBlinded,
                u.HoldAngleActive,
                u.CurrentOrder))
            .ToList()
            .AsReadOnly();

        var teamView = new TeamView(
            friendly.Side,
            friendly.Cash,
            friendly.Score,
            friendly.ConsecutiveLosses,
            new Dictionary<UtilityType, int>(friendly.Utilities),
            unitViews);

        NodeId? visibleBombNode = _bomb.Status switch
        {
            BombStatus.Planted or BombStatus.Defused or BombStatus.Detonated => _bomb.Node,
            BombStatus.Carried => side == Side.Attackers ? _bomb.Node : null,
            BombStatus.Dropped => side == Side.Attackers || friendly.Units.Any(u => u.IsAlive && u.Node == _bomb.Node)
                ? _bomb.Node
                : null,
            _ => null
        };

        var bombView = new BombView(
            _bomb.Status,
            visibleBombNode,
            side == Side.Attackers ? _bomb.CarrierUnitId : null,
            _bomb.TurnsRemaining);

        return new PlayerView(
            side,
            Phase,
            RoundNumber,
            TurnNumber,
            Config.MaxTurnsPerRound,
            Config.RoundsToWin,
            teamView,
            enemy.Units.Count(u => u.IsAlive),
            enemy.Score,
            bombView,
            friendly.LastFootsteps.ToList().AsReadOnly(),
            friendly.LastContacts.ToList().AsReadOnly(),
            MatchWinner);
    }

    public CommandResult SubmitCommand(GameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (Phase == GamePhase.MatchOver)
        {
            return Reject("Match is already over.");
        }

        if (!NeedsCommandFrom(command.Side))
        {
            return Reject($"Side {command.Side} has already submitted or does not act in phase {Phase}.");
        }

        var events = new List<GameEvent>();

        switch (Phase, command)
        {
            case (GamePhase.Buy, SubmitBuyCommand buy):
                return HandleBuy(buy, events);
            case (GamePhase.Deploy, SubmitDeployCommand deploy):
                return HandleDeploy(deploy, events);
            case (GamePhase.Commit, SubmitCommitCommand commit):
                return HandleCommit(commit, events);
            case (GamePhase.Reaction, SubmitReactionCommand reaction):
                return HandleReaction(reaction, events);
            default:
                return Reject($"Invalid command {command.GetType().Name} for phase {Phase}.");
        }
    }

    private CommandResult HandleBuy(SubmitBuyCommand cmd, List<GameEvent> events)
    {
        var team = GetTeam(cmd.Side);
        int totalCost = 0;

        var seenPrimaryUnits = new HashSet<string>();
        var seenSidearmUnits = new HashSet<string>();

        foreach (var wp in cmd.WeaponPurchases)
        {
            var unit = team.Units.FirstOrDefault(u => u.Id == wp.UnitId && u.IsAlive);
            if (unit is null)
            {
                return Reject($"Unit '{wp.UnitId}' does not exist or is not alive on {cmd.Side}.");
            }

            if (wp.Weapon == WeaponType.StarterPistol)
            {
                return Reject("StarterPistol cannot be purchased.");
            }

            var spec = RuleCatalog.GetWeapon(wp.Weapon);
            if (spec.IsSecondary)
            {
                if (!seenSidearmUnits.Add(wp.UnitId))
                {
                    return Reject($"Duplicate Sidearm purchase for unit '{wp.UnitId}'.");
                }
                if (unit.HasSidearm)
                {
                    return Reject($"Unit '{wp.UnitId}' already owns a Sidearm.");
                }
            }
            else
            {
                if (!seenPrimaryUnits.Add(wp.UnitId))
                {
                    return Reject($"Duplicate primary weapon purchase for unit '{wp.UnitId}'.");
                }
                if (unit.PrimaryWeapon == wp.Weapon)
                {
                    return Reject($"Unit '{wp.UnitId}' already owns {wp.Weapon}.");
                }
            }

            totalCost += spec.Cost;
        }

        var utilityTotals = new Dictionary<UtilityType, int>(team.Utilities);
        foreach (var up in cmd.UtilityPurchases)
        {
            if (up.Quantity <= 0)
            {
                return Reject($"Utility purchase quantity must be positive (got {up.Quantity}).");
            }

            int newCount = utilityTotals[up.Utility] + up.Quantity;
            if (newCount > Config.MaxUtilityPerType)
            {
                return Reject($"Cannot hold more than {Config.MaxUtilityPerType} of {up.Utility}.");
            }

            utilityTotals[up.Utility] = newCount;
            totalCost += RuleCatalog.GetUtility(up.Utility).Cost * up.Quantity;
        }

        if (totalCost > team.Cash)
        {
            return Reject($"Insufficient cash for {cmd.Side}: cost ${totalCost}, available ${team.Cash}.");
        }

        if (cmd.Side == Side.Attackers)
        {
            _pendingAttackersBuy = cmd;
        }
        else
        {
            _pendingDefendersBuy = cmd;
        }

        if (_pendingAttackersBuy is not null && _pendingDefendersBuy is not null)
        {
            ApplyBuy(_pendingAttackersBuy, events);
            ApplyBuy(_pendingDefendersBuy, events);
            _pendingAttackersBuy = null;
            _pendingDefendersBuy = null;

            Phase = GamePhase.Deploy;
            Emit(events, new PhaseChangedEvent(RoundNumber, TurnNumber, Phase));
        }

        return Accept(events);
    }

    private void ApplyBuy(SubmitBuyCommand cmd, List<GameEvent> events)
    {
        var team = GetTeam(cmd.Side);

        foreach (var wp in cmd.WeaponPurchases)
        {
            var unit = team.Units.First(u => u.Id == wp.UnitId);
            var spec = RuleCatalog.GetWeapon(wp.Weapon);
            team.Cash -= spec.Cost;
            if (spec.IsSecondary)
            {
                unit.HasSidearm = true;
            }
            else
            {
                unit.PrimaryWeapon = wp.Weapon;
            }

            Emit(events, new ItemPurchasedEvent(
                RoundNumber,
                TurnNumber,
                cmd.Side,
                unit.Id,
                wp.Weapon,
                null,
                1,
                spec.Cost,
                team.Cash));
        }

        foreach (var up in cmd.UtilityPurchases)
        {
            var spec = RuleCatalog.GetUtility(up.Utility);
            int cost = spec.Cost * up.Quantity;
            team.Cash -= cost;
            team.Utilities[up.Utility] += up.Quantity;

            Emit(events, new ItemPurchasedEvent(
                RoundNumber,
                TurnNumber,
                cmd.Side,
                null,
                null,
                up.Utility,
                up.Quantity,
                cost,
                team.Cash));
        }
    }

    private CommandResult HandleDeploy(SubmitDeployCommand cmd, List<GameEvent> events)
    {
        var team = GetTeam(cmd.Side);
        var livingIds = team.Units.Where(u => u.IsAlive).Select(u => u.Id).ToHashSet();

        if (cmd.Placements.Count != livingIds.Count || !livingIds.All(cmd.Placements.ContainsKey))
        {
            return Reject($"Deploy placements for {cmd.Side} must include every living unit exactly once.");
        }

        foreach (var (unitId, node) in cmd.Placements)
        {
            if (cmd.Side == Side.Attackers && node != NodeId.AttackerBase)
            {
                return Reject($"Attackers units must deploy on AttackerBase (got {node} for {unitId}).");
            }

            if (cmd.Side == Side.Defenders && node is not (NodeId.DefenderBase or NodeId.AlphaZone or NodeId.BravoZone))
            {
                return Reject($"Defenders units must deploy on DefenderBase, AlphaZone, or BravoZone (got {node} for {unitId}).");
            }
        }

        if (cmd.Side == Side.Attackers && cmd.BombCarrierUnitId is not null && !livingIds.Contains(cmd.BombCarrierUnitId))
        {
            return Reject($"BombCarrierUnitId '{cmd.BombCarrierUnitId}' is not a living Attackers unit.");
        }

        if (cmd.Side == Side.Attackers)
        {
            _pendingAttackersDeploy = cmd;
        }
        else
        {
            _pendingDefendersDeploy = cmd;
        }

        if (_pendingAttackersDeploy is not null && _pendingDefendersDeploy is not null)
        {
            ApplyDeploy(_pendingAttackersDeploy, events);
            ApplyDeploy(_pendingDefendersDeploy, events);
            _pendingAttackersDeploy = null;
            _pendingDefendersDeploy = null;

            TurnNumber = 1;
            Phase = GamePhase.Commit;
            Emit(events, new PhaseChangedEvent(RoundNumber, TurnNumber, Phase));
            Emit(events, new TurnStartedEvent(
                RoundNumber,
                TurnNumber,
                _bomb.Status,
                _bomb.Status == BombStatus.Planted ? _bomb.Node : null,
                _bomb.TurnsRemaining));
        }

        return Accept(events);
    }

    private void ApplyDeploy(SubmitDeployCommand cmd, List<GameEvent> events)
    {
        var team = GetTeam(cmd.Side);
        string? carrierId = null;

        if (cmd.Side == Side.Attackers)
        {
            carrierId = cmd.BombCarrierUnitId ?? team.Units.First(u => u.IsAlive).Id;
            _bomb.ResetForNewRound(carrierId);
        }

        foreach (var unit in team.Units.Where(u => u.IsAlive))
        {
            var node = cmd.Placements[unit.Id];
            unit.Node = node;
            bool isCarrier = cmd.Side == Side.Attackers && unit.Id == carrierId;
            Emit(events, new UnitDeployedEvent(RoundNumber, TurnNumber, cmd.Side, unit.Id, node, isCarrier));
        }
    }

    private CommandResult HandleCommit(SubmitCommitCommand cmd, List<GameEvent> events)
    {
        var team = GetTeam(cmd.Side);
        var livingUnits = team.Units.Where(u => u.IsAlive).ToDictionary(u => u.Id);

        if (cmd.Orders.Count != livingUnits.Count)
        {
            return Reject($"Commit orders for {cmd.Side} must include every living unit exactly once.");
        }

        var seenUnits = new HashSet<string>();
        var normalizedOrders = new List<UnitActionOrder>(cmd.Orders.Count);

        foreach (var order in cmd.Orders)
        {
            if (!livingUnits.TryGetValue(order.UnitId, out var unit))
            {
                return Reject($"Unit '{order.UnitId}' is not a living unit on {cmd.Side}.");
            }

            if (!seenUnits.Add(order.UnitId))
            {
                return Reject($"Duplicate commit order for unit '{order.UnitId}'.");
            }

            var validationError = ValidateOrder(unit, order, out var normalized);
            if (validationError is not null)
            {
                return Reject(validationError);
            }

            normalizedOrders.Add(normalized);
        }

        var cleanCommand = new SubmitCommitCommand(cmd.Side, normalizedOrders);

        if (cmd.Side == Side.Attackers)
        {
            _pendingAttackersCommit = cleanCommand;
        }
        else
        {
            _pendingDefendersCommit = cleanCommand;
        }

        if (_pendingAttackersCommit is not null && _pendingDefendersCommit is not null)
        {
            ApplyCommitAndSoundReveal(_pendingAttackersCommit, _pendingDefendersCommit, events);
            _pendingAttackersCommit = null;
            _pendingDefendersCommit = null;

            Phase = GamePhase.Reaction;
            Emit(events, new PhaseChangedEvent(RoundNumber, TurnNumber, Phase));
        }

        return Accept(events);
    }

    private string? ValidateOrder(UnitState unit, UnitActionOrder order, out UnitActionOrder normalized)
    {
        normalized = order;

        switch (order.Action)
        {
            case ActionCardType.Rush:
                if (order.TargetNode is null || !Map.AreAdjacent(unit.Node, order.TargetNode.Value))
                {
                    return $"Rush for {unit.Id} at {unit.Node} requires an adjacent TargetNode.";
                }
                return null;

            case ActionCardType.WidePeek:
                var peekTarget = order.TargetNode ?? unit.Node;
                if (peekTarget != unit.Node && !Map.HasSightline(unit.Node, peekTarget))
                {
                    return $"WidePeek for {unit.Id} at {unit.Node} cannot target {peekTarget} (not same node or Long Sightline).";
                }
                normalized = order with { TargetNode = peekTarget };
                return null;

            case ActionCardType.HoldAngle:
            case ActionCardType.OffAngle:
                if (order.TargetNode is not null && order.TargetNode.Value != unit.Node)
                {
                    return $"{order.Action} for {unit.Id} cannot target another node.";
                }
                normalized = order with { TargetNode = unit.Node };
                return null;

            case ActionCardType.Lurk:
                if (order.TargetNode is null || !Map.AreAdjacent(unit.Node, order.TargetNode.Value))
                {
                    return $"Lurk for {unit.Id} at {unit.Node} requires an adjacent TargetNode.";
                }
                return null;

            case ActionCardType.Rotate:
                if (order.TargetNode is null || order.TargetNode.Value == unit.Node)
                {
                    return $"Rotate for {unit.Id} requires a different TargetNode within 2 steps.";
                }
                var path = Map.FindShortestPath(unit.Node, order.TargetNode.Value);
                if (path.Count is < 1 or > 2)
                {
                    return $"Rotate target {order.TargetNode.Value} is not within 2 steps of {unit.Node}.";
                }
                return null;

            case ActionCardType.PlantBomb:
                if (unit.Side != Side.Attackers)
                {
                    return "Only Attackers units can PlantBomb.";
                }
                if (_bomb.Status != BombStatus.Carried || _bomb.CarrierUnitId != unit.Id)
                {
                    return $"Unit {unit.Id} is not carrying the bomb.";
                }
                if (!Map.IsBombSite(unit.Node))
                {
                    return $"Unit {unit.Id} must be on AlphaZone or BravoZone to PlantBomb (at {unit.Node}).";
                }
                if (order.TargetNode is not null && order.TargetNode.Value != unit.Node)
                {
                    return "PlantBomb cannot target another node.";
                }
                normalized = order with { TargetNode = unit.Node };
                return null;

            case ActionCardType.DefuseBomb:
                if (unit.Side != Side.Defenders)
                {
                    return "Only Defenders units can DefuseBomb.";
                }
                if (_bomb.Status != BombStatus.Planted)
                {
                    return "Bomb is not currently planted.";
                }
                if (unit.Node != _bomb.Node)
                {
                    return $"Unit {unit.Id} must be on planted zone {_bomb.Node} to DefuseBomb.";
                }
                if (order.TargetNode is not null && order.TargetNode.Value != unit.Node)
                {
                    return "DefuseBomb cannot target another node.";
                }
                normalized = order with { TargetNode = unit.Node };
                return null;

            default:
                return $"Unknown action {order.Action}.";
        }
    }

    private void ApplyCommitAndSoundReveal(
        SubmitCommitCommand attackersCommit,
        SubmitCommitCommand defendersCommit,
        List<GameEvent> events)
    {
        _attackersTeam.LastFootsteps.Clear();
        _defendersTeam.LastFootsteps.Clear();
        _attackersTeam.LastContacts.Clear();
        _defendersTeam.LastContacts.Clear();

        foreach (var unit in AllLivingUnits())
        {
            unit.ResetTurnState();
        }

        AssignOrders(_attackersTeam, attackersCommit);
        AssignOrders(_defendersTeam, defendersCommit);

        MarkFastVsSlowAmbushes(_attackersTeam, _defendersTeam);
        MarkFastVsSlowAmbushes(_defendersTeam, _attackersTeam);

        RevealLocalSound(_attackersTeam, _defendersTeam, events);
        RevealLocalSound(_defendersTeam, _attackersTeam, events);
    }

    private static void AssignOrders(TeamState team, SubmitCommitCommand commit)
    {
        foreach (var order in commit.Orders)
        {
            var unit = team.Units.First(u => u.Id == order.UnitId);
            unit.CurrentOrder = order;
            unit.HoldAngleActive = order.Action == ActionCardType.HoldAngle;
            unit.OffAngleGraceAvailable = order.Action == ActionCardType.OffAngle;
        }
    }

    private void MarkFastVsSlowAmbushes(TeamState slowTeam, TeamState fastTeam)
    {
        var fastTargetNodes = new HashSet<NodeId>();
        foreach (var fastUnit in fastTeam.Units.Where(u => u.IsAlive && u.CurrentOrder is not null))
        {
            var order = fastUnit.CurrentOrder!;
            if (order.Action is ActionCardType.Rush or ActionCardType.WidePeek && order.TargetNode is { } target)
            {
                fastTargetNodes.Add(target);
            }
        }

        foreach (var slowUnit in slowTeam.Units.Where(u => u.IsAlive && u.CurrentOrder is not null))
        {
            var order = slowUnit.CurrentOrder!;
            if (order.Action == ActionCardType.Lurk)
            {
                if (fastTargetNodes.Contains(slowUnit.Node))
                {
                    slowUnit.WasAmbushed = true;
                }
            }
            else if (order.Action == ActionCardType.Rotate && order.TargetNode is { } dest)
            {
                var path = Map.FindShortestPath(slowUnit.Node, dest);
                bool caughtAtOrigin = fastTargetNodes.Contains(slowUnit.Node);
                bool caughtMidMove = path.Count == 2 && fastTargetNodes.Contains(path[0]);
                if (caughtAtOrigin || caughtMidMove)
                {
                    slowUnit.WasAmbushed = true;
                }
            }
        }
    }

    private void RevealLocalSound(TeamState actorTeam, TeamState listenerTeam, List<GameEvent> events)
    {
        var heardNodes = new HashSet<NodeId>();

        foreach (var unit in actorTeam.Units.Where(u => u.IsAlive && u.CurrentOrder is not null))
        {
            var order = unit.CurrentOrder!;
            var spec = RuleCatalog.GetAction(order.Action);
            if (!spec.IsLoud)
            {
                continue;
            }

            NodeId soundNode = order.TargetNode ?? unit.Node;
            if (listenerTeam.Units.Any(lu => lu.IsAlive && Map.IsWithinSoundRadius(soundNode, lu.Node)))
            {
                heardNodes.Add(soundNode);
            }
        }

        foreach (var node in heardNodes.OrderBy(n => n))
        {
            listenerTeam.LastFootsteps.Add(new FootstepsAlert(node, TurnNumber));
            Emit(events, new FootstepsHeardEvent(RoundNumber, TurnNumber, listenerTeam.Side, node));
        }
    }

    private CommandResult HandleReaction(SubmitReactionCommand cmd, List<GameEvent> events)
    {
        var team = GetTeam(cmd.Side);

        if (cmd.Reaction is { } reaction)
        {
            if (team.Utilities[reaction.Utility] <= 0)
            {
                return Reject($"{cmd.Side} does not own any {reaction.Utility}.");
            }

            bool hasAuthorizingUnit = team.Units.Any(u =>
                u.IsAlive &&
                !u.WasAmbushed &&
                Map.IsWithinSoundRadius(reaction.TargetNode, u.Node));

            if (!hasAuthorizingUnit)
            {
                return Reject($"{cmd.Side} has no living, non-ambushed unit within 1 node of {reaction.TargetNode} to use {reaction.Utility}.");
            }
        }

        if (cmd.Side == Side.Attackers)
        {
            _pendingAttackersReaction = cmd;
        }
        else
        {
            _pendingDefendersReaction = cmd;
        }

        if (_pendingAttackersReaction is not null && _pendingDefendersReaction is not null)
        {
            ResolveTurn(_pendingAttackersReaction, _pendingDefendersReaction, events);
            _pendingAttackersReaction = null;
            _pendingDefendersReaction = null;
        }

        return Accept(events);
    }

    private void ResolveTurn(
        SubmitReactionCommand attackersReaction,
        SubmitReactionCommand defendersReaction,
        List<GameEvent> events)
    {
        var smokedNodes = new HashSet<NodeId>();
        var fireGrenadeBlocks = new Dictionary<(Side Owner, NodeId Node), int>();
        var flashNodes = new Dictionary<Side, HashSet<NodeId>>
        {
            [Side.Attackers] = [],
            [Side.Defenders] = []
        };
        var retreatNodes = new Dictionary<Side, HashSet<NodeId>>
        {
            [Side.Attackers] = [],
            [Side.Defenders] = []
        };

        ApplyReaction(attackersReaction, smokedNodes, fireGrenadeBlocks, flashNodes, retreatNodes, events);
        ApplyReaction(defendersReaction, smokedNodes, fireGrenadeBlocks, flashNodes, retreatNodes, events);

        // SmokeGrenade cancels HoldAngle on smoked nodes.
        foreach (var unit in AllLivingUnits().Where(u => smokedNodes.Contains(u.Node)))
        {
            unit.HoldAngleActive = false;
        }

        // FlashGrenade blinds enemy units currently on target node OR rushing into target node.
        ApplyFlashEffects(Side.Attackers, flashNodes[Side.Attackers], fireGrenadeBlocks);
        ApplyFlashEffects(Side.Defenders, flashNodes[Side.Defenders], fireGrenadeBlocks);

        // Step 1: Execute Rush moves (unless blocked by enemy FireGrenade).
        ExecuteRushMoves(fireGrenadeBlocks, events);

        // Step 2: Fast vs Slow ambushes resolve before normal movement/clashes.
        var preventSlowAdvance = new HashSet<string>();
        var widePeekSpent = new HashSet<string>();
        ResolveFastVsSlowAmbushes(
            flashNodes,
            smokedNodes,
            retreatNodes,
            preventSlowAdvance,
            widePeekSpent,
            events);

        // Step 3: Execute surviving Lurk and Rotate moves.
        ExecuteSlowMoves(preventSlowAdvance, events);

        // Step 4: Resolve contested nodes sequentially (Trade Clashes).
        ResolveContestedNodes(flashNodes, smokedNodes, retreatNodes, events);

        // Step 5: Resolve remaining WidePeek sightline clashes.
        ResolveWidePeekSightlines(flashNodes, smokedNodes, retreatNodes, widePeekSpent, events);

        // Step 6: Bomb Plant & Defuse resolution.
        ResolveBombActions(events);

        // Step 7: Bomb timer tick (if planted on an earlier turn).
        if (_bomb.Status == BombStatus.Planted && TurnNumber > _bomb.PlantedOnTurn)
        {
            _bomb.TurnsRemaining--;
            Emit(events, new BombTimerTickedEvent(RoundNumber, TurnNumber, _bomb.Node, _bomb.TurnsRemaining));
            if (_bomb.TurnsRemaining <= 0)
            {
                _bomb.Status = BombStatus.Detonated;
            }
        }

        // Step 8: Record known enemy contacts for Fog-of-War view.
        RecordSharedNodeContacts();

        // Step 9: Check Round End or advance turn.
        var roundOutcome = EvaluateRoundEnd();
        if (roundOutcome is { } outcome)
        {
            EndRound(outcome.Winner, outcome.Reason, events);
        }
        else
        {
            TurnNumber++;
            Phase = GamePhase.Commit;
            Emit(events, new PhaseChangedEvent(RoundNumber, TurnNumber, Phase));
            Emit(events, new TurnStartedEvent(
                RoundNumber,
                TurnNumber,
                _bomb.Status,
                _bomb.Status == BombStatus.Planted ? _bomb.Node : null,
                _bomb.TurnsRemaining));
        }
    }

    private void ApplyReaction(
        SubmitReactionCommand cmd,
        HashSet<NodeId> smokedNodes,
        Dictionary<(Side Owner, NodeId Node), int> fireGrenadeBlocks,
        Dictionary<Side, HashSet<NodeId>> flashNodes,
        Dictionary<Side, HashSet<NodeId>> retreatNodes,
        List<GameEvent> events)
    {
        if (cmd.Reaction is not { } reaction)
        {
            return;
        }

        var team = GetTeam(cmd.Side);
        team.Utilities[reaction.Utility]--;

        switch (reaction.Utility)
        {
            case UtilityType.SmokeGrenade:
                smokedNodes.Add(reaction.TargetNode);
                Emit(events, new UtilityUsedEvent(RoundNumber, TurnNumber, cmd.Side, reaction.Utility, reaction.TargetNode));
                break;

            case UtilityType.FireGrenade:
                var key = (cmd.Side, reaction.TargetNode);
                fireGrenadeBlocks[key] = fireGrenadeBlocks.GetValueOrDefault(key) + 1;
                Emit(events, new UtilityUsedEvent(RoundNumber, TurnNumber, cmd.Side, reaction.Utility, reaction.TargetNode, BlockedCount: 1));
                break;

            case UtilityType.FlashGrenade:
                flashNodes[cmd.Side].Add(reaction.TargetNode);
                Emit(events, new UtilityUsedEvent(RoundNumber, TurnNumber, cmd.Side, reaction.Utility, reaction.TargetNode));
                break;

            case UtilityType.TacticalRetreat:
                retreatNodes[cmd.Side].Add(reaction.TargetNode);
                Emit(events, new UtilityUsedEvent(RoundNumber, TurnNumber, cmd.Side, reaction.Utility, reaction.TargetNode));
                break;
        }
    }

    private void ApplyFlashEffects(
        Side ownerSide,
        HashSet<NodeId> flashedNodes,
        Dictionary<(Side Owner, NodeId Node), int> fireGrenadeBlocks)
    {
        if (flashedNodes.Count == 0)
        {
            return;
        }

        var enemyTeam = GetTeam(Opponent(ownerSide));
        foreach (var enemy in enemyTeam.Units.Where(u => u.IsAlive))
        {
            bool atFlashedNode = flashedNodes.Contains(enemy.Node);
            bool rushingFlashedNode = enemy.CurrentOrder is { Action: ActionCardType.Rush, TargetNode: { } rushDest }
                && flashedNodes.Contains(rushDest)
                && fireGrenadeBlocks.GetValueOrDefault((ownerSide, rushDest)) <= 0;

            if (atFlashedNode || rushingFlashedNode)
            {
                enemy.IsBlinded = true;
                enemy.HoldAngleActive = false;
            }
        }
    }

    private void ExecuteRushMoves(
        Dictionary<(Side Owner, NodeId Node), int> fireGrenadeBlocks,
        List<GameEvent> events)
    {
        foreach (var unit in AllLivingUnitsInOrder().Where(u => u.CurrentOrder?.Action == ActionCardType.Rush))
        {
            var origin = unit.Node;
            var dest = unit.CurrentOrder!.TargetNode!.Value;
            var enemyFireKey = (Opponent(unit.Side), dest);

            if (fireGrenadeBlocks.TryGetValue(enemyFireKey, out int blocks) && blocks > 0)
            {
                fireGrenadeBlocks[enemyFireKey] = blocks - 1;
                unit.BlockedByFireGrenade = true;
                Emit(events, new UnitMovedEvent(RoundNumber, TurnNumber, unit.Side, unit.Id, origin, origin, ActionCardType.Rush, WasBlocked: true));
                continue;
            }

            unit.Node = dest;
            unit.HasMovedThisTurn = true;
            Emit(events, new UnitMovedEvent(RoundNumber, TurnNumber, unit.Side, unit.Id, origin, dest, ActionCardType.Rush, WasBlocked: false));
            TryAutoPickupDroppedBomb(unit, events);
        }
    }

    private void ResolveFastVsSlowAmbushes(
        Dictionary<Side, HashSet<NodeId>> flashNodes,
        HashSet<NodeId> smokedNodes,
        Dictionary<Side, HashSet<NodeId>> retreatNodes,
        HashSet<string> preventSlowAdvance,
        HashSet<string> widePeekSpent,
        List<GameEvent> events)
    {
        var slowUnits = AllLivingUnitsInOrder()
            .Where(u => u.WasAmbushed && u.CurrentOrder is { Action: ActionCardType.Lurk or ActionCardType.Rotate })
            .ToList();

        foreach (var slowUnit in slowUnits)
        {
            if (!slowUnit.IsAlive)
            {
                continue;
            }

            var slowOrder = slowUnit.CurrentOrder!;
            NodeId? rotateStep1 = null;
            if (slowOrder.Action == ActionCardType.Rotate && slowOrder.TargetNode is { } dest)
            {
                var path = Map.FindShortestPath(slowUnit.Node, dest);
                if (path.Count == 2)
                {
                    rotateStep1 = path[0];
                }
            }

            var fastEnemy = FindAmbusherForSlowUnit(slowUnit, rotateStep1, widePeekSpent);
            if (fastEnemy is null)
            {
                continue;
            }

            bool isSightlineAmbush = false;
            NodeId clashNode = slowUnit.Node;

            if (fastEnemy.CurrentOrder!.Action == ActionCardType.Rush)
            {
                if (rotateStep1 is { } s1 && fastEnemy.Node == s1 && slowUnit.Node != s1)
                {
                    var from = slowUnit.Node;
                    slowUnit.Node = s1;
                    slowUnit.HasMovedThisTurn = true;
                    Emit(events, new UnitMovedEvent(RoundNumber, TurnNumber, slowUnit.Side, slowUnit.Id, from, s1, ActionCardType.Rotate));
                    TryAutoPickupDroppedBomb(slowUnit, events);
                }

                clashNode = fastEnemy.Node;
                preventSlowAdvance.Add(slowUnit.Id);
            }
            else if (fastEnemy.CurrentOrder.Action == ActionCardType.WidePeek)
            {
                var peekTarget = fastEnemy.CurrentOrder.TargetNode!.Value;
                if (rotateStep1 is { } s1 && peekTarget == s1 && slowUnit.Node != s1)
                {
                    var from = slowUnit.Node;
                    slowUnit.Node = s1;
                    slowUnit.HasMovedThisTurn = true;
                    Emit(events, new UnitMovedEvent(RoundNumber, TurnNumber, slowUnit.Side, slowUnit.Id, from, s1, ActionCardType.Rotate));
                    TryAutoPickupDroppedBomb(slowUnit, events);
                }

                clashNode = slowUnit.Node;
                isSightlineAmbush = fastEnemy.Node != slowUnit.Node;
                if (isSightlineAmbush)
                {
                    widePeekSpent.Add(fastEnemy.Id);
                }
                else
                {
                    preventSlowAdvance.Add(slowUnit.Id);
                }
            }

            ResolveSingleClash(
                attacker: fastEnemy,
                defender: slowUnit,
                node: clashNode,
                sightlineTarget: isSightlineAmbush ? clashNode : null,
                isSightline: isSightlineAmbush,
                isAmbush: true,
                flashNodes,
                smokedNodes,
                retreatNodes,
                events);
        }
    }

    private UnitState? FindAmbusherForSlowUnit(
        UnitState slowUnit,
        NodeId? rotateStep1,
        HashSet<string> widePeekSpent)
    {
        var enemyTeam = GetTeam(Opponent(slowUnit.Side));

        foreach (var enemy in enemyTeam.Units.Where(u => u.IsAlive && u.CurrentOrder is not null).OrderBy(u => u.Id, StringComparer.Ordinal))
        {
            var eo = enemy.CurrentOrder!;
            if (eo.Action == ActionCardType.Rush && !enemy.BlockedByFireGrenade)
            {
                if (enemy.Node == slowUnit.Node || (rotateStep1 is { } s1 && enemy.Node == s1))
                {
                    return enemy;
                }
            }
        }

        foreach (var enemy in enemyTeam.Units.Where(u => u.IsAlive && u.CurrentOrder is not null).OrderBy(u => u.Id, StringComparer.Ordinal))
        {
            var eo = enemy.CurrentOrder!;
            if (eo.Action == ActionCardType.WidePeek && !widePeekSpent.Contains(enemy.Id))
            {
                var target = eo.TargetNode ?? enemy.Node;
                if (target == slowUnit.Node || (rotateStep1 is { } s1 && target == s1))
                {
                    return enemy;
                }
            }
        }

        return null;
    }

    private void ExecuteSlowMoves(HashSet<string> preventSlowAdvance, List<GameEvent> events)
    {
        foreach (var unit in AllLivingUnitsInOrder())
        {
            if (unit.CurrentOrder is not { } order || preventSlowAdvance.Contains(unit.Id))
            {
                continue;
            }

            if (order.Action == ActionCardType.Lurk)
            {
                var from = unit.Node;
                var to = order.TargetNode!.Value;
                unit.Node = to;
                unit.HasMovedThisTurn = true;
                Emit(events, new UnitMovedEvent(RoundNumber, TurnNumber, unit.Side, unit.Id, from, to, ActionCardType.Lurk));
                TryAutoPickupDroppedBomb(unit, events);
            }
            else if (order.Action == ActionCardType.Rotate)
            {
                var dest = order.TargetNode!.Value;
                var path = Map.FindShortestPath(unit.Node, dest);
                var from = unit.Node;

                foreach (var step in path.Take(2))
                {
                    unit.Node = step;
                    unit.HasMovedThisTurn = true;
                    TryAutoPickupDroppedBomb(unit, events);

                    if (HasLivingOnNode(Opponent(unit.Side), step))
                    {
                        break;
                    }
                }

                if (unit.Node != from)
                {
                    Emit(events, new UnitMovedEvent(RoundNumber, TurnNumber, unit.Side, unit.Id, from, unit.Node, ActionCardType.Rotate));
                }
            }
        }
    }

    private void ResolveContestedNodes(
        Dictionary<Side, HashSet<NodeId>> flashNodes,
        HashSet<NodeId> smokedNodes,
        Dictionary<Side, HashSet<NodeId>> retreatNodes,
        List<GameEvent> events)
    {
        foreach (var node in Enum.GetValues<NodeId>())
        {
            while (HasLivingOnNode(Side.Attackers, node) && HasLivingOnNode(Side.Defenders, node))
            {
                var (attacker, defender) = SelectNodePair(node);
                ResolveSingleClash(
                    attacker,
                    defender,
                    node,
                    sightlineTarget: null,
                    isSightline: false,
                    isAmbush: false,
                    flashNodes,
                    smokedNodes,
                    retreatNodes,
                    events);
            }
        }
    }

    private (UnitState Attacker, UnitState Defender) SelectNodePair(NodeId node)
    {
        var attackerUnits = _attackersTeam.Units.Where(u => u.IsAlive && u.Node == node).ToList();
        var defenderUnits = _defendersTeam.Units.Where(u => u.IsAlive && u.Node == node).ToList();

        bool attackersHolding = attackerUnits.Any(u => !u.HasMovedThisTurn || u.HoldAngleActive);
        bool defendersHolding = defenderUnits.Any(u => !u.HasMovedThisTurn || u.HoldAngleActive);

        Side defenderSide = (defendersHolding && !attackersHolding) ? Side.Defenders
            : (attackersHolding && !defendersHolding) ? Side.Attackers
            : Side.Defenders;

        var defenderCandidates = defenderSide == Side.Defenders ? defenderUnits : attackerUnits;
        var attackerCandidates = defenderSide == Side.Defenders ? attackerUnits : defenderUnits;

        var defender = defenderCandidates
            .OrderByDescending(u => u.ClashesFoughtThisTurn > 0)
            .ThenByDescending(u => u.HoldAngleActive)
            .ThenByDescending(u => !u.HasMovedThisTurn)
            .ThenBy(u => u.Id, StringComparer.Ordinal)
            .First();

        var attacker = attackerCandidates
            .OrderByDescending(u => u.CurrentOrder?.Action is ActionCardType.Rush or ActionCardType.WidePeek)
            .ThenBy(u => u.Id, StringComparer.Ordinal)
            .First();

        return (attacker, defender);
    }

    private void ResolveWidePeekSightlines(
        Dictionary<Side, HashSet<NodeId>> flashNodes,
        HashSet<NodeId> smokedNodes,
        Dictionary<Side, HashSet<NodeId>> retreatNodes,
        HashSet<string> widePeekSpent,
        List<GameEvent> events)
    {
        foreach (var peeker in AllLivingUnitsInOrder())
        {
            if (!peeker.IsAlive || widePeekSpent.Contains(peeker.Id))
            {
                continue;
            }

            if (peeker.CurrentOrder is not { Action: ActionCardType.WidePeek, TargetNode: { } target } || target == peeker.Node)
            {
                continue;
            }

            var enemyTeam = GetTeam(Opponent(peeker.Side));
            var targetEnemy = enemyTeam.Units
                .Where(u => u.IsAlive && u.Node == target)
                .OrderByDescending(u => u.CurrentOrder?.Action == ActionCardType.WidePeek && u.CurrentOrder.TargetNode == peeker.Node)
                .ThenByDescending(u => u.HoldAngleActive)
                .ThenBy(u => u.Id, StringComparer.Ordinal)
                .FirstOrDefault();

            if (targetEnemy is null)
            {
                continue;
            }

            widePeekSpent.Add(peeker.Id);
            if (targetEnemy.CurrentOrder is { Action: ActionCardType.WidePeek, TargetNode: { } oppTarget } && oppTarget == peeker.Node)
            {
                widePeekSpent.Add(targetEnemy.Id);
            }

            ResolveSingleClash(
                attacker: peeker,
                defender: targetEnemy,
                node: peeker.Node,
                sightlineTarget: target,
                isSightline: true,
                isAmbush: false,
                flashNodes,
                smokedNodes,
                retreatNodes,
                events);
        }
    }

    private void ResolveSingleClash(
        UnitState attacker,
        UnitState defender,
        NodeId node,
        NodeId? sightlineTarget,
        bool isSightline,
        bool isAmbush,
        Dictionary<Side, HashSet<NodeId>> flashNodes,
        HashSet<NodeId> smokedNodes,
        Dictionary<Side, HashSet<NodeId>> retreatNodes,
        List<GameEvent> events)
    {
        bool isSmoked = smokedNodes.Contains(node) || (sightlineTarget is { } st && smokedNodes.Contains(st));
        bool isTradeClash = defender.ClashesFoughtThisTurn > 0;
        int defenderClashNumber = defender.ClashesFoughtThisTurn + 1;

        var attackerPool = BuildDicePool(
            attacker,
            opponent: defender,
            isAttacker: true,
            isSightline,
            isAmbush,
            isSmoked,
            flashNodes[attacker.Side]);

        var defenderPool = BuildDicePool(
            defender,
            opponent: attacker,
            isAttacker: false,
            isSightline,
            isAmbush,
            isSmoked,
            flashNodes[defender.Side]);

        bool attackerSniper = attacker.PrimaryWeapon == WeaponType.Sniper && !attackerPool.QuickSwitchUsed;
        bool defenderSniper = defender.PrimaryWeapon == WeaponType.Sniper && !defenderPool.QuickSwitchUsed;

        var outcome = DiceResolver.ResolveClash(
            attackerPool,
            defenderPool,
            attacker.Side,
            defender.Side,
            attackerSniper,
            defenderSniper,
            _rng,
            Config.MaxExplodeChains,
            Config.MaxTieRerolls);

        var winner = outcome.Winner == attacker.Side ? attacker : defender;
        var loser = outcome.Winner == attacker.Side ? defender : attacker;

        attacker.ClashesFoughtThisTurn++;
        defender.ClashesFoughtThisTurn++;
        attacker.HoldAngleActive = false;
        defender.HoldAngleActive = false;
        attacker.IsExposed = true;
        defender.IsExposed = true;

        RecordContact(attacker, defender);
        RecordContact(defender, attacker);

        Emit(events, new ClashResolvedEvent(
            RoundNumber,
            TurnNumber,
            node,
            sightlineTarget,
            isSightline,
            isAmbush,
            isTradeClash,
            defenderClashNumber,
            attacker.Id,
            attacker.Side,
            attackerPool.QuickSwitchUsed ? WeaponType.Sidearm : attacker.PrimaryWeapon,
            defender.Id,
            defender.Side,
            defenderPool.QuickSwitchUsed ? WeaponType.Sidearm : defender.PrimaryWeapon,
            attackerPool,
            defenderPool,
            outcome,
            winner.Id,
            loser.Id));

        WeaponType killerWeapon = (winner == attacker ? attackerPool.QuickSwitchUsed : defenderPool.QuickSwitchUsed)
            ? WeaponType.Sidearm
            : winner.PrimaryWeapon;

        NodeId loserNode = loser.Node;
        EliminateUnit(loser, winner, killerWeapon, isCollateral: false, events);

        if (outcome.TriggeredCollateral)
        {
            var extraEnemy = GetTeam(loser.Side).Units
                .Where(u => u.IsAlive && u.Node == loserNode)
                .OrderBy(u => u.Id, StringComparer.Ordinal)
                .FirstOrDefault();

            if (extraEnemy is not null)
            {
                EliminateUnit(extraEnemy, winner, WeaponType.Sniper, isCollateral: true, events);
            }
        }

        // TacticalRetreat check after Clash 1 on target node.
        if (winner.IsAlive && winner.ClashesFoughtThisTurn == 1)
        {
            NodeId checkNode = winner.Node;
            if (retreatNodes[winner.Side].Contains(checkNode))
            {
                TryTacticalRetreat(winner, retreatNodes[winner.Side], events);
            }
        }
    }

    private DicePoolBreakdown BuildDicePool(
        UnitState unit,
        UnitState opponent,
        bool isAttacker,
        bool isSightline,
        bool isAmbush,
        bool isSmoked,
        HashSet<NodeId> friendlyFlashNodes)
    {
        bool isExposed = unit.ClashesFoughtThisTurn > 0;
        var primarySpec = RuleCatalog.GetWeapon(unit.PrimaryWeapon);

        bool quickSwitchUsed = false;
        bool offAngleIgnoredPenalty = false;
        int baseDice;
        int tradeModifier = 0;
        int sightlineOrWeaponModifier = 0;

        if (isExposed && unit.HasSidearm)
        {
            quickSwitchUsed = true;
            baseDice = RuleCatalog.GetWeapon(WeaponType.Sidearm).BaseDice;
        }
        else
        {
            baseDice = primarySpec.BaseDice;

            if (isExposed && primarySpec.TradePenalty < 0)
            {
                if (unit.OffAngleGraceAvailable)
                {
                    offAngleIgnoredPenalty = true;
                    unit.OffAngleGraceAvailable = false;
                }
                else
                {
                    tradeModifier = primarySpec.TradePenalty;
                }
            }

            if (!isSmoked)
            {
                if (unit.PrimaryWeapon == WeaponType.Sniper && (isSightline || unit.ClashesFoughtThisTurn == 0))
                {
                    sightlineOrWeaponModifier = 1;
                }
                else if (unit.PrimaryWeapon == WeaponType.Rifle && isSightline)
                {
                    sightlineOrWeaponModifier = 1;
                }
            }
        }

        int stanceModifier = 0;
        if (isAmbush)
        {
            stanceModifier = isAttacker ? 1 : -1;
        }
        else
        {
            bool opponentFast = opponent.CurrentOrder?.Action is ActionCardType.Rush or ActionCardType.WidePeek;
            bool unitFast = unit.CurrentOrder?.Action is ActionCardType.Rush or ActionCardType.WidePeek;
            bool unitHoldValid = unit.HoldAngleActive && !unit.IsBlinded && !isSmoked;
            bool opponentHoldValid = opponent.HoldAngleActive && !opponent.IsBlinded && !isSmoked;

            if (unitHoldValid && opponentFast)
            {
                stanceModifier += 1;
            }
            if (unitFast && opponentHoldValid)
            {
                stanceModifier -= 1;
            }
        }

        int utilityModifier = 0;
        if (unit.IsBlinded)
        {
            utilityModifier -= 2;
        }
        if (opponent.IsBlinded && friendlyFlashNodes.Count > 0)
        {
            utilityModifier += 1;
        }

        int rawTotal = baseDice + stanceModifier + sightlineOrWeaponModifier + utilityModifier + tradeModifier;
        int finalDice = Math.Max(1, rawTotal);

        return new DicePoolBreakdown(
            baseDice,
            stanceModifier,
            sightlineOrWeaponModifier,
            utilityModifier,
            tradeModifier,
            rawTotal,
            finalDice,
            quickSwitchUsed,
            offAngleIgnoredPenalty);
    }

    private void TryTacticalRetreat(
        UnitState unit,
        HashSet<NodeId> activeNodes,
        List<GameEvent> events)
    {
        var origin = unit.Node;
        var enemySide = Opponent(unit.Side);

        var safeDestination = Map.GetAdjacent(origin)
            .OrderBy(n => HasLivingOnNode(enemySide, n) ? 1 : 0)
            .ThenByDescending(n => HasLivingOnNode(unit.Side, n) ? 1 : 0)
            .ThenBy(n => n)
            .FirstOrDefault();

        if (!HasLivingOnNode(enemySide, safeDestination))
        {
            activeNodes.Remove(origin);
            unit.Node = safeDestination;
            unit.HasMovedThisTurn = true;
            Emit(events, new TacticalRetreatEvent(RoundNumber, TurnNumber, unit.Side, unit.Id, origin, safeDestination));
            TryAutoPickupDroppedBomb(unit, events);
        }
    }

    private void EliminateUnit(
        UnitState victim,
        UnitState killer,
        WeaponType killerWeapon,
        bool isCollateral,
        List<GameEvent> events)
    {
        if (!victim.IsAlive)
        {
            return;
        }

        victim.IsAlive = false;
        var killerTeam = GetTeam(killer.Side);
        killerTeam.Cash += Config.KillReward;

        Emit(events, new UnitEliminatedEvent(
            RoundNumber,
            TurnNumber,
            victim.Id,
            victim.Side,
            victim.Node,
            killer.Id,
            killer.Side,
            killerWeapon,
            isCollateral,
            Config.KillReward));

        if (_bomb.Status == BombStatus.Carried && _bomb.CarrierUnitId == victim.Id)
        {
            _bomb.Status = BombStatus.Dropped;
            _bomb.Node = victim.Node;
            _bomb.CarrierUnitId = null;
            Emit(events, new BombDroppedEvent(RoundNumber, TurnNumber, victim.Node, victim.Id));

            var teammateOnNode = _attackersTeam.Units
                .Where(u => u.IsAlive && u.Node == _bomb.Node)
                .OrderBy(u => u.Id, StringComparer.Ordinal)
                .FirstOrDefault();
            if (teammateOnNode is not null)
            {
                TryAutoPickupDroppedBomb(teammateOnNode, events);
            }
        }
    }

    private void TryAutoPickupDroppedBomb(UnitState unit, List<GameEvent> events)
    {
        if (unit.Side != Side.Attackers || !unit.IsAlive)
        {
            return;
        }

        if (_bomb.Status == BombStatus.Dropped && _bomb.Node == unit.Node)
        {
            _bomb.Status = BombStatus.Carried;
            _bomb.CarrierUnitId = unit.Id;
            Emit(events, new BombPickedUpEvent(RoundNumber, TurnNumber, unit.Node, unit.Id));
        }

        if (_bomb.Status == BombStatus.Carried && _bomb.CarrierUnitId == unit.Id)
        {
            _bomb.Node = unit.Node;
        }
    }

    private void ResolveBombActions(List<GameEvent> events)
    {
        var planter = _attackersTeam.Units.FirstOrDefault(u =>
            u.IsAlive &&
            u.CurrentOrder?.Action == ActionCardType.PlantBomb &&
            _bomb.Status == BombStatus.Carried &&
            _bomb.CarrierUnitId == u.Id &&
            Map.IsBombSite(u.Node));

        if (planter is not null && !HasLivingOnNode(Side.Defenders, planter.Node))
        {
            _bomb.Status = BombStatus.Planted;
            _bomb.Node = planter.Node;
            _bomb.CarrierUnitId = null;
            _bomb.TurnsRemaining = Config.BombTimerTurns;
            _bomb.PlantedOnTurn = TurnNumber;
            _attackersTeam.Cash += Config.BombPlantReward;

            Emit(events, new BombPlantedEvent(
                RoundNumber,
                TurnNumber,
                _bomb.Node,
                planter.Id,
                _bomb.TurnsRemaining,
                Config.BombPlantReward));
        }

        var defuser = _defendersTeam.Units.FirstOrDefault(u =>
            u.IsAlive &&
            u.CurrentOrder?.Action == ActionCardType.DefuseBomb &&
            _bomb.Status == BombStatus.Planted &&
            u.Node == _bomb.Node);

        if (defuser is not null && !HasLivingOnNode(Side.Attackers, defuser.Node))
        {
            _bomb.Status = BombStatus.Defused;
            Emit(events, new BombDefusedEvent(RoundNumber, TurnNumber, _bomb.Node, defuser.Id));
        }
    }

    private void RecordSharedNodeContacts()
    {
        foreach (var node in Enum.GetValues<NodeId>())
        {
            var livingAttackers = _attackersTeam.Units.Where(u => u.IsAlive && u.Node == node).ToList();
            var livingDefenders = _defendersTeam.Units.Where(u => u.IsAlive && u.Node == node).ToList();

            if (livingAttackers.Count > 0 && livingDefenders.Count > 0)
            {
                foreach (var def in livingDefenders) RecordContact(_attackersTeam, def);
                foreach (var atk in livingAttackers) RecordContact(_defendersTeam, atk);
            }
        }
    }

    private void RecordContact(UnitState observer, UnitState observed)
    {
        RecordContact(GetTeam(observer.Side), observed);
    }

    private void RecordContact(TeamState observerTeam, UnitState observed)
    {
        observerTeam.LastContacts.RemoveAll(c => c.UnitId == observed.Id);
        observerTeam.LastContacts.Add(new EnemyContactView(
            observed.Id,
            observed.Node,
            observed.PrimaryWeapon,
            observed.IsAlive,
            TurnNumber));
    }

    private (Side Winner, RoundEndReason Reason)? EvaluateRoundEnd()
    {
        if (_bomb.Status == BombStatus.Defused)
        {
            return (Side.Defenders, RoundEndReason.BombDefused);
        }

        if (_bomb.Status == BombStatus.Detonated)
        {
            return (Side.Attackers, RoundEndReason.BombDetonated);
        }

        if (!_defendersTeam.Units.Any(u => u.IsAlive))
        {
            return (Side.Attackers, RoundEndReason.DefendersEliminated);
        }

        if (!_attackersTeam.Units.Any(u => u.IsAlive) && _bomb.Status != BombStatus.Planted)
        {
            return (Side.Defenders, RoundEndReason.AttackersEliminated);
        }

        if (TurnNumber >= Config.MaxTurnsPerRound && _bomb.Status != BombStatus.Planted)
        {
            return (Side.Defenders, RoundEndReason.TimeExpired);
        }

        return null;
    }

    private void EndRound(Side winner, RoundEndReason reason, List<GameEvent> events)
    {
        var winnerTeam = GetTeam(winner);
        var loserTeam = GetTeam(Opponent(winner));

        int winCash = Config.RoundWinReward;
        int lossCash = Math.Min(
            Config.RoundLossRewardCap,
            Config.RoundLossBaseReward + (loserTeam.ConsecutiveLosses * Config.ConsecutiveLossBonus));

        winnerTeam.Cash += winCash;
        winnerTeam.Score++;
        winnerTeam.ConsecutiveLosses = 0;

        loserTeam.Cash += lossCash;
        loserTeam.ConsecutiveLosses++;

        int attackersAwarded = winner == Side.Attackers ? winCash : lossCash;
        int defendersAwarded = winner == Side.Defenders ? winCash : lossCash;

        Emit(events, new RoundEndedEvent(
            RoundNumber,
            TurnNumber,
            winner,
            reason,
            _attackersTeam.Score,
            _defendersTeam.Score,
            attackersAwarded,
            defendersAwarded,
            _attackersTeam.Cash,
            _defendersTeam.Cash));

        if (_attackersTeam.Score >= Config.RoundsToWin || _defendersTeam.Score >= Config.RoundsToWin)
        {
            MatchWinner = _attackersTeam.Score >= Config.RoundsToWin ? Side.Attackers : Side.Defenders;
            Phase = GamePhase.MatchOver;
            Emit(events, new MatchEndedEvent(RoundNumber, TurnNumber, MatchWinner.Value, _attackersTeam.Score, _defendersTeam.Score));
            Emit(events, new PhaseChangedEvent(RoundNumber, TurnNumber, Phase));
            return;
        }

        RoundNumber++;
        TurnNumber = 0;
        foreach (var unit in _attackersTeam.Units) unit.ResetForNewRound(unit.IsAlive);
        foreach (var unit in _defendersTeam.Units) unit.ResetForNewRound(unit.IsAlive);
        _bomb.ResetForNewRound(_attackersTeam.Units[0].Id);
        _attackersTeam.LastFootsteps.Clear();
        _defendersTeam.LastFootsteps.Clear();
        _attackersTeam.LastContacts.Clear();
        _defendersTeam.LastContacts.Clear();

        Phase = GamePhase.Buy;
        Emit(events, new RoundStartedEvent(
            RoundNumber,
            TurnNumber,
            _attackersTeam.Cash,
            _defendersTeam.Cash,
            _attackersTeam.Score,
            _defendersTeam.Score));
        Emit(events, new PhaseChangedEvent(RoundNumber, TurnNumber, Phase));
    }

    private TeamState GetTeam(Side side) => side == Side.Attackers ? _attackersTeam : _defendersTeam;

    private static Side Opponent(Side side) => side == Side.Attackers ? Side.Defenders : Side.Attackers;

    private IEnumerable<UnitState> AllLivingUnits() =>
        _attackersTeam.Units.Where(u => u.IsAlive).Concat(_defendersTeam.Units.Where(u => u.IsAlive));

    private IEnumerable<UnitState> AllLivingUnitsInOrder() =>
        _attackersTeam.Units.Where(u => u.IsAlive).OrderBy(u => u.Id, StringComparer.Ordinal)
            .Concat(_defendersTeam.Units.Where(u => u.IsAlive).OrderBy(u => u.Id, StringComparer.Ordinal));

    private bool HasLivingOnNode(Side side, NodeId node) =>
        GetTeam(side).Units.Any(u => u.IsAlive && u.Node == node);

    private CommandResult Reject(string error) => new(false, error, Array.Empty<GameEvent>());

    private static CommandResult Accept(List<GameEvent> events) => new(true, null, events.AsReadOnly());

    private void EmitInitial(GameEvent evt)
    {
        _initialEvents.Add(evt);
        _eventHistory.Add(evt);
    }

    private void Emit(List<GameEvent> turnEvents, GameEvent evt)
    {
        turnEvents.Add(evt);
        _eventHistory.Add(evt);
    }
}
