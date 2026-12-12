using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Map;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rng;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Core.State;

namespace OddsAndAngles.AI;

public sealed class HeuristicBot : IBotController
{
    public GameCommand ChooseCommand(PlayerView view, MapGraph map, MatchConfig config, IRandomSource rng)
    {
        return view.Phase switch
        {
            GamePhase.Buy => DecideBuy(view, config, rng),
            GamePhase.Deploy => DecideDeploy(view, rng),
            GamePhase.Commit => DecideCommit(view, map, rng),
            GamePhase.Reaction => DecideReaction(view, map, rng),
            _ => throw new InvalidOperationException($"Bot cannot act in phase {view.Phase}.")
        };
    }

    private static SubmitBuyCommand DecideBuy(PlayerView view, MatchConfig config, IRandomSource rng)
    {
        int cash = view.FriendlyTeam.Cash;
        var units = view.FriendlyTeam.Units.Where(u => u.IsAlive).ToList();
        var weaponPurchases = new List<WeaponPurchase>();
        var utilityCounts = new Dictionary<UtilityType, int>(view.FriendlyTeam.Utilities);
        var utilityBuys = new Dictionary<UtilityType, int>();

        void TryBuyUtility(UtilityType util)
        {
            int cost = RuleCatalog.GetUtility(util).Cost;
            if (cash >= cost && utilityCounts[util] < config.MaxUtilityPerType)
            {
                cash -= cost;
                utilityCounts[util]++;
                utilityBuys[util] = utilityBuys.GetValueOrDefault(util) + 1;
            }
        }

        // Round 1 pistol round buys: Sidearm or utility depending on side.
        if (view.RoundNumber == 1)
        {
            if (view.Perspective == Side.Attackers)
            {
                if (units.Count > 0 && !units[0].HasSidearm && cash >= RuleCatalog.GetWeapon(WeaponType.Sidearm).Cost)
                {
                    cash -= RuleCatalog.GetWeapon(WeaponType.Sidearm).Cost;
                    weaponPurchases.Add(new WeaponPurchase(units[0].UnitId, WeaponType.Sidearm));
                }
                TryBuyUtility(UtilityType.FlashGrenade);
            }
            else
            {
                TryBuyUtility(UtilityType.FireGrenade);
                TryBuyUtility(UtilityType.TacticalRetreat);
                TryBuyUtility(UtilityType.FlashGrenade);
            }
        }
        else
        {
            int gunCount = units.Count(u => u.PrimaryWeapon != WeaponType.StarterPistol);
            bool shouldSave = cash < 2000 && gunCount == 0 && view.FriendlyTeam.ConsecutiveLosses == 0;

            if (!shouldSave)
            {
                // Consider buying one Sniper if rich and none owned yet.
                bool teamHasSniper = units.Any(u => u.PrimaryWeapon == WeaponType.Sniper);
                var sniperCandidate = units.LastOrDefault(u => u.PrimaryWeapon == WeaponType.StarterPistol)
                    ?? units.LastOrDefault(u => u.PrimaryWeapon == WeaponType.SMG);
                if (!teamHasSniper && sniperCandidate is not null && cash >= 4750 && rng.NextInt(0, 100) < 40)
                {
                    int sniperCost = RuleCatalog.GetWeapon(WeaponType.Sniper).Cost;
                    cash -= sniperCost;
                    weaponPurchases.Add(new WeaponPurchase(sniperCandidate.UnitId, WeaponType.Sniper));

                    if (!sniperCandidate.HasSidearm && cash >= RuleCatalog.GetWeapon(WeaponType.Sidearm).Cost)
                    {
                        cash -= RuleCatalog.GetWeapon(WeaponType.Sidearm).Cost;
                        weaponPurchases.Add(new WeaponPurchase(sniperCandidate.UnitId, WeaponType.Sidearm));
                    }
                }

                // Upgrade StarterPistol units to Rifle, or SMG if mid-economy.
                foreach (var unit in units)
                {
                    if (weaponPurchases.Any(w => w.UnitId == unit.UnitId && !RuleCatalog.GetWeapon(w.Weapon).IsSecondary))
                    {
                        continue;
                    }

                    if (unit.PrimaryWeapon == WeaponType.StarterPistol)
                    {
                        int rifleCost = RuleCatalog.GetWeapon(WeaponType.Rifle).Cost;
                        int smgCost = RuleCatalog.GetWeapon(WeaponType.SMG).Cost;

                        if (cash >= rifleCost)
                        {
                            cash -= rifleCost;
                            weaponPurchases.Add(new WeaponPurchase(unit.UnitId, WeaponType.Rifle));
                        }
                        else if (cash >= smgCost)
                        {
                            cash -= smgCost;
                            weaponPurchases.Add(new WeaponPurchase(unit.UnitId, WeaponType.SMG));
                        }
                    }
                    else if (unit.PrimaryWeapon == WeaponType.SMG && cash >= 3600)
                    {
                        int rifleCost = RuleCatalog.GetWeapon(WeaponType.Rifle).Cost;
                        cash -= rifleCost;
                        weaponPurchases.Add(new WeaponPurchase(unit.UnitId, WeaponType.Rifle));
                    }
                }

                // Buy Sidearm for Sniper/Rifle holders if excess cash.
                foreach (var unit in units)
                {
                    if (unit.HasSidearm || weaponPurchases.Any(w => w.UnitId == unit.UnitId && w.Weapon == WeaponType.Sidearm))
                    {
                        continue;
                    }

                    var effectivePrimary = weaponPurchases
                        .FirstOrDefault(w => w.UnitId == unit.UnitId && !RuleCatalog.GetWeapon(w.Weapon).IsSecondary)?.Weapon
                        ?? unit.PrimaryWeapon;

                    if (effectivePrimary is WeaponType.Sniper or WeaponType.Rifle && cash >= 1100)
                    {
                        cash -= RuleCatalog.GetWeapon(WeaponType.Sidearm).Cost;
                        weaponPurchases.Add(new WeaponPurchase(unit.UnitId, WeaponType.Sidearm));
                    }
                }

                // Buy tactical grenades/utility.
                if (view.Perspective == Side.Attackers)
                {
                    TryBuyUtility(UtilityType.FlashGrenade);
                    TryBuyUtility(UtilityType.SmokeGrenade);
                    TryBuyUtility(UtilityType.FlashGrenade);
                    TryBuyUtility(UtilityType.TacticalRetreat);
                }
                else
                {
                    TryBuyUtility(UtilityType.FireGrenade);
                    TryBuyUtility(UtilityType.TacticalRetreat);
                    TryBuyUtility(UtilityType.FlashGrenade);
                    TryBuyUtility(UtilityType.SmokeGrenade);
                }
            }
            else if (cash >= 600)
            {
                TryBuyUtility(view.Perspective == Side.Attackers ? UtilityType.FlashGrenade : UtilityType.FireGrenade);
            }
        }

        var utilityPurchases = utilityBuys
            .Select(kv => new UtilityPurchase(kv.Key, kv.Value))
            .ToList();

        return new SubmitBuyCommand(view.Perspective, weaponPurchases, utilityPurchases);
    }

    private static SubmitDeployCommand DecideDeploy(PlayerView view, IRandomSource rng)
    {
        var units = view.FriendlyTeam.Units.Where(u => u.IsAlive).ToList();
        var placements = new Dictionary<string, NodeId>();

        if (view.Perspective == Side.Attackers)
        {
            foreach (var unit in units)
            {
                placements[unit.UnitId] = NodeId.AttackerBase;
            }
            string carrierId = units[0].UnitId;
            return new SubmitDeployCommand(Side.Attackers, placements, carrierId);
        }

        // Defenders spread across AlphaZone, BravoZone, and DefenderBase (with Sniper preferring DefenderBase).
        var slots = new List<NodeId> { NodeId.AlphaZone, NodeId.BravoZone, NodeId.DefenderBase };
        if (rng.NextInt(0, 2) == 1)
        {
            slots = [NodeId.BravoZone, NodeId.AlphaZone, NodeId.DefenderBase];
        }

        var sniperUnit = units.FirstOrDefault(u => u.PrimaryWeapon == WeaponType.Sniper);
        if (sniperUnit is not null)
        {
            placements[sniperUnit.UnitId] = NodeId.DefenderBase;
        }

        int slotIdx = 0;
        foreach (var unit in units)
        {
            if (placements.ContainsKey(unit.UnitId))
            {
                continue;
            }

            NodeId chosen = slots[slotIdx % slots.Count];
            if (chosen == NodeId.DefenderBase && placements.ContainsValue(NodeId.DefenderBase) && units.Count >= 3)
            {
                slotIdx++;
                chosen = slots[slotIdx % slots.Count];
            }

            placements[unit.UnitId] = chosen;
            slotIdx++;
        }

        return new SubmitDeployCommand(Side.Defenders, placements);
    }

    private static SubmitCommitCommand DecideCommit(PlayerView view, MapGraph map, IRandomSource rng)
    {
        var orders = view.Perspective == Side.Attackers
            ? DecideAttackersCommit(view, map, rng)
            : DecideDefendersCommit(view, map, rng);

        return new SubmitCommitCommand(view.Perspective, orders);
    }

    private static List<UnitActionOrder> DecideAttackersCommit(PlayerView view, MapGraph map, IRandomSource rng)
    {
        var living = view.FriendlyTeam.Units.Where(u => u.IsAlive).ToList();
        var orders = new List<UnitActionOrder>(living.Count);

        var contactNodes = view.KnownContacts.Where(c => c.IsAlive).Select(c => c.Node).ToHashSet();
        var soundNodes = view.FootstepsAlerts.Select(f => f.Node).ToHashSet();

        // Pick target objective zone based on current carrier position or round split.
        var carrier = living.FirstOrDefault(u => u.IsBombCarrier);
        NodeId targetZone = NodeId.AlphaZone;
        if (carrier is not null)
        {
            if (carrier.Node is NodeId.EastLane or NodeId.BravoZone)
            {
                targetZone = NodeId.BravoZone;
            }
            else if (carrier.Node is NodeId.WestLane or NodeId.AlphaZone)
            {
                targetZone = NodeId.AlphaZone;
            }
            else
            {
                targetZone = (view.RoundNumber + rng.NextInt(0, 2)) % 2 == 0
                    ? NodeId.AlphaZone
                    : NodeId.BravoZone;
            }
        }

        if (view.Bomb.Status == BombStatus.Planted && view.Bomb.VisibleNode is { } plantedZone)
        {
            targetZone = plantedZone;
        }
        else if (view.Bomb.Status == BombStatus.Dropped && view.Bomb.VisibleNode is { } droppedNode)
        {
            targetZone = droppedNode;
        }

        bool urgentClock = view.TurnNumber >= view.MaxTurnsPerRound - 3;

        for (int i = 0; i < living.Count; i++)
        {
            var unit = living[i];

            // 1. Bomb planted: defend the site.
            if (view.Bomb.Status == BombStatus.Planted && view.Bomb.VisibleNode is { } site)
            {
                if (unit.Node == site)
                {
                    if (contactNodes.Contains(unit.Node))
                    {
                        orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.WidePeek, unit.Node));
                    }
                    else
                    {
                        var action = rng.NextInt(0, 100) < 65 ? ActionCardType.HoldAngle : ActionCardType.OffAngle;
                        orders.Add(new UnitActionOrder(unit.UnitId, action, unit.Node));
                    }
                }
                else
                {
                    orders.Add(MoveToward(unit, site, map, aggressive: true, rng));
                }
                continue;
            }

            // 2. Carrier on bomb site -> PlantBomb if clear or supported.
            if (unit.IsBombCarrier && map.IsBombSite(unit.Node) && view.Bomb.Status == BombStatus.Carried)
            {
                bool enemyOnSite = contactNodes.Contains(unit.Node);
                bool hasTeammateOnSite = living.Any(o => o.UnitId != unit.UnitId && o.Node == unit.Node);
                if (!enemyOnSite || hasTeammateOnSite || urgentClock)
                {
                    orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.PlantBomb, unit.Node));
                }
                else
                {
                    orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.WidePeek, unit.Node));
                }
                continue;
            }

            // 3. Dropped bomb -> closest unit recovers it.
            if (view.Bomb.Status == BombStatus.Dropped && view.Bomb.VisibleNode is { } dropNode && i == 0)
            {
                orders.Add(MoveToward(unit, dropNode, map, aggressive: true, rng));
                continue;
            }

            // 4. Enemy on current node -> engage.
            if (contactNodes.Contains(unit.Node))
            {
                orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.WidePeek, unit.Node));
                continue;
            }

            // 5. Sniper/Rifle sightline peek if footsteps heard or Turn 1 CenterLane contest.
            if (unit.PrimaryWeapon is WeaponType.Sniper or WeaponType.Rifle)
            {
                var sightTargets = map.GetSightlineTargets(unit.Node);
                var hotSight = sightTargets.FirstOrDefault(s => soundNodes.Contains(s) || contactNodes.Contains(s));
                if (hotSight != default && rng.NextInt(0, 100) < 60 && !unit.IsBombCarrier)
                {
                    orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.WidePeek, hotSight));
                    continue;
                }
            }

            // 6. Coordinated site push (with occasional split lurk through CenterLane).
            NodeId unitGoal = targetZone;
            bool isFlanker = !unit.IsBombCarrier && i == living.Count - 1 && living.Count >= 2 && rng.NextInt(0, 100) < 35;
            if (isFlanker && unit.Node == NodeId.AttackerBase)
            {
                orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Lurk, NodeId.CenterLane));
                continue;
            }

            bool aggressive = urgentClock || map.IsBombSite(unitGoal) && map.AreAdjacent(unit.Node, unitGoal);
            orders.Add(MoveToward(unit, unitGoal, map, aggressive, rng));
        }

        return orders;
    }

    private static List<UnitActionOrder> DecideDefendersCommit(PlayerView view, MapGraph map, IRandomSource rng)
    {
        var living = view.FriendlyTeam.Units.Where(u => u.IsAlive).ToList();
        var orders = new List<UnitActionOrder>(living.Count);

        var contactNodes = view.KnownContacts.Where(c => c.IsAlive).Select(c => c.Node).ToHashSet();
        var soundNodes = view.FootstepsAlerts.Select(f => f.Node).ToHashSet();

        foreach (var unit in living)
        {
            // 1. Bomb planted -> retake and defuse.
            if (view.Bomb.Status == BombStatus.Planted && view.Bomb.VisibleNode is { } plantedSite)
            {
                if (unit.Node == plantedSite)
                {
                    bool enemyOnSite = contactNodes.Contains(plantedSite);
                    bool teammateOnSite = living.Any(o => o.UnitId != unit.UnitId && o.Node == plantedSite);
                    if (!enemyOnSite || teammateOnSite || view.Bomb.TurnsRemaining <= 1)
                    {
                        orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.DefuseBomb, unit.Node));
                    }
                    else
                    {
                        orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.WidePeek, unit.Node));
                    }
                }
                else
                {
                    orders.Add(MoveToward(unit, plantedSite, map, aggressive: true, rng));
                }
                continue;
            }

            // 2. Enemy on current node -> clear or hold off-angle.
            if (contactNodes.Contains(unit.Node))
            {
                var action = rng.NextInt(0, 100) < 70 ? ActionCardType.WidePeek : ActionCardType.OffAngle;
                orders.Add(new UnitActionOrder(unit.UnitId, action, unit.Node));
                continue;
            }

            // 3. Sightline duel if footsteps/contact across sightline.
            var sightTargets = map.GetSightlineTargets(unit.Node);
            var hotSight = sightTargets.FirstOrDefault(s => soundNodes.Contains(s) || contactNodes.Contains(s));
            if (hotSight != default && unit.PrimaryWeapon is WeaponType.Sniper or WeaponType.Rifle && rng.NextInt(0, 100) < 55)
            {
                orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.WidePeek, hotSight));
                continue;
            }

            // 4. React to footsteps on a bomb site if unit is at DefenderBase or opposite site with teammates.
            bool alphaHot = soundNodes.Contains(NodeId.AlphaZone) || soundNodes.Contains(NodeId.WestLane);
            bool bravoHot = soundNodes.Contains(NodeId.BravoZone) || soundNodes.Contains(NodeId.EastLane);

            if (unit.Node == NodeId.DefenderBase)
            {
                if (alphaHot && !bravoHot)
                {
                    orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Lurk, NodeId.AlphaZone));
                    continue;
                }
                if (bravoHot && !alphaHot)
                {
                    orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Lurk, NodeId.BravoZone));
                    continue;
                }
            }
            else if (unit.Node == NodeId.AlphaZone && bravoHot && !alphaHot && !soundNodes.Contains(NodeId.CenterLane))
            {
                orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Rotate, NodeId.BravoZone));
                continue;
            }
            else if (unit.Node == NodeId.BravoZone && alphaHot && !bravoHot && !soundNodes.Contains(NodeId.CenterLane))
            {
                orders.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Rotate, NodeId.AlphaZone));
                continue;
            }

            // 5. Default site anchor: mix HoldAngle and OffAngle (OffAngle resists trade penalty & FlashGrenade HoldAngle loss).
            var holdAction = rng.NextInt(0, 100) < 55 ? ActionCardType.HoldAngle : ActionCardType.OffAngle;
            orders.Add(new UnitActionOrder(unit.UnitId, holdAction, unit.Node));
        }

        return orders;
    }

    private static UnitActionOrder MoveToward(
        UnitView unit,
        NodeId target,
        MapGraph map,
        bool aggressive,
        IRandomSource rng)
    {
        if (unit.Node == target)
        {
            var hold = rng.NextInt(0, 100) < 60 ? ActionCardType.HoldAngle : ActionCardType.OffAngle;
            return new UnitActionOrder(unit.UnitId, hold, unit.Node);
        }

        var path = map.FindShortestPath(unit.Node, target);
        if (path.Count == 0)
        {
            return new UnitActionOrder(unit.UnitId, ActionCardType.HoldAngle, unit.Node);
        }

        if (path.Count >= 2 && !aggressive && rng.NextInt(0, 100) < 40)
        {
            return new UnitActionOrder(unit.UnitId, ActionCardType.Rotate, path[1]);
        }

        NodeId nextStep = path[0];
        bool useRush = aggressive || rng.NextInt(0, 100) < 65;
        return new UnitActionOrder(unit.UnitId, useRush ? ActionCardType.Rush : ActionCardType.Lurk, nextStep);
    }

    private static SubmitReactionCommand DecideReaction(PlayerView view, MapGraph map, IRandomSource rng)
    {
        var authorizingUnits = view.FriendlyTeam.Units
            .Where(u => u.IsAlive && !u.WasAmbushed)
            .ToList();

        if (authorizingUnits.Count == 0)
        {
            return new SubmitReactionCommand(view.Perspective, null);
        }

        var legalNodes = Enum.GetValues<NodeId>()
            .Where(n => authorizingUnits.Any(u => map.IsWithinSoundRadius(n, u.Node)))
            .ToList();

        if (legalNodes.Count == 0)
        {
            return new SubmitReactionCommand(view.Perspective, null);
        }

        var utils = view.FriendlyTeam.Utilities;
        var hotNodes = view.FootstepsAlerts
            .Select(f => f.Node)
            .Concat(view.KnownContacts.Where(c => c.IsAlive).Select(c => c.Node))
            .Where(legalNodes.Contains)
            .Distinct()
            .ToList();

        // If Attackers have units rushing into a legal node, support them with FlashGrenade or SmokeGrenade.
        if (view.Perspective == Side.Attackers)
        {
            var rushTargets = authorizingUnits
                .Where(u => u.CommittedOrder?.Action == ActionCardType.Rush && u.CommittedOrder.TargetNode is not null)
                .Select(u => u.CommittedOrder!.TargetNode!.Value)
                .Where(legalNodes.Contains)
                .Distinct()
                .ToList();

            var priorityNode = rushTargets.FirstOrDefault(map.IsBombSite);
            if (priorityNode == default && rushTargets.Count > 0)
            {
                priorityNode = rushTargets[0];
            }

            if (priorityNode != default)
            {
                if (utils.GetValueOrDefault(UtilityType.FlashGrenade) > 0)
                {
                    return new SubmitReactionCommand(view.Perspective, new UtilityReactionOrder(UtilityType.FlashGrenade, priorityNode));
                }
                if (utils.GetValueOrDefault(UtilityType.SmokeGrenade) > 0 && rng.NextInt(0, 100) < 60)
                {
                    return new SubmitReactionCommand(view.Perspective, new UtilityReactionOrder(UtilityType.SmokeGrenade, priorityNode));
                }
            }
        }

        if (hotNodes.Count > 0)
        {
            var target = hotNodes.FirstOrDefault(map.IsBombSite);
            if (target == default)
            {
                target = hotNodes[0];
            }

            if (view.Perspective == Side.Defenders && utils.GetValueOrDefault(UtilityType.FireGrenade) > 0)
            {
                return new SubmitReactionCommand(view.Perspective, new UtilityReactionOrder(UtilityType.FireGrenade, target));
            }
            if (utils.GetValueOrDefault(UtilityType.FlashGrenade) > 0)
            {
                return new SubmitReactionCommand(view.Perspective, new UtilityReactionOrder(UtilityType.FlashGrenade, target));
            }
            if (utils.GetValueOrDefault(UtilityType.TacticalRetreat) > 0 && authorizingUnits.Any(u => u.Node == target))
            {
                return new SubmitReactionCommand(view.Perspective, new UtilityReactionOrder(UtilityType.TacticalRetreat, target));
            }
            if (utils.GetValueOrDefault(UtilityType.SmokeGrenade) > 0)
            {
                return new SubmitReactionCommand(view.Perspective, new UtilityReactionOrder(UtilityType.SmokeGrenade, target));
            }
        }

        return new SubmitReactionCommand(view.Perspective, null);
    }
}
