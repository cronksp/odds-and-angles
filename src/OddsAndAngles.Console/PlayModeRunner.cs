using OddsAndAngles.AI;
using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Engine;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rng;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Core.State;

namespace OddsAndAngles.Console;

internal static class PlayModeRunner
{
    public static int Run(Side humanSide, int roundsToWin, int seed)
    {
        var config = new MatchConfig(RoundsToWin: roundsToWin);
        var engineRng = new SeededRandomSource(seed);
        var botRng = new SeededRandomSource(unchecked(seed * 997 + 13));
        var engine = new GameEngine(config, engineRng);
        var bot = new HeuristicBot();
        Side botSide = humanSide == Side.Attackers ? Side.Defenders : Side.Attackers;

        System.Console.WriteLine("============================================================");
        System.Console.WriteLine($" ODDS & ANGLES — {humanSide} vs HeuristicBot ({botSide})");
        System.Console.WriteLine($" First to {roundsToWin} Rounds | Seed {seed}");
        System.Console.WriteLine("============================================================");

        while (engine.Phase != GamePhase.MatchOver)
        {
            // Bot submits automatically if needed so simultaneous phases flow smoothly.
            if (engine.NeedsCommandFrom(botSide))
            {
                var botView = engine.GetPlayerView(botSide);
                var botCmd = bot.ChooseCommand(botView, engine.Map, engine.Config, botRng);
                var botRes = engine.SubmitCommand(botCmd);
                if (botRes.Accepted && botRes.Events.Count > 0)
                {
                    PrintEvents(botRes.Events, humanSide);
                }
            }

            if (engine.Phase == GamePhase.MatchOver || !engine.NeedsCommandFrom(humanSide))
            {
                continue;
            }

            var view = engine.GetPlayerView(humanSide);
            RenderBoard(view);

            GameCommand cmd = view.Phase switch
            {
                GamePhase.Buy => PromptBuy(view),
                GamePhase.Deploy => PromptDeploy(view),
                GamePhase.Commit => PromptCommit(view, engine),
                GamePhase.Reaction => PromptReaction(view, engine),
                _ => throw new InvalidOperationException($"Unexpected phase {view.Phase}")
            };

            var result = engine.SubmitCommand(cmd);
            if (!result.Accepted)
            {
                System.Console.WriteLine($"[INVALID] {result.Error}");
                continue;
            }

            if (result.Events.Count > 0)
            {
                PrintEvents(result.Events, humanSide);
            }
        }

        System.Console.WriteLine($"Match Over! Winner: {engine.MatchWinner}");
        return 0;
    }

    private static void RenderBoard(PlayerView view)
    {
        System.Console.WriteLine();
        System.Console.WriteLine("------------------------------------------------------------");
        string scoreLine = view.Perspective == Side.Attackers
            ? $"Attackers {view.FriendlyTeam.Score} - {view.EnemyScore} Defenders"
            : $"Attackers {view.EnemyScore} - {view.FriendlyTeam.Score} Defenders";

        System.Console.WriteLine($"Round {view.RoundNumber} | Turn {view.TurnNumber}/{view.MaxTurnsPerRound} | Phase: {view.Phase} | {scoreLine}");
        System.Console.WriteLine($"Cash: ${view.FriendlyTeam.Cash} | Loss Streak: {view.FriendlyTeam.ConsecutiveLosses} | Enemies Alive: {view.EnemyAliveCount}");

        string bombInfo = view.Bomb.Status switch
        {
            BombStatus.Planted => $"PLANTED at {view.Bomb.VisibleNode} ({view.Bomb.TurnsRemaining} turns left!)",
            BombStatus.Dropped => view.Bomb.VisibleNode is { } dn ? $"DROPPED at {dn}" : "DROPPED (unknown location)",
            BombStatus.Carried => view.Bomb.CarrierUnitId is { } cid ? $"Carried by {cid} at {view.Bomb.VisibleNode}" : "Carried by Attackers",
            _ => view.Bomb.Status.ToString()
        };
        System.Console.WriteLine($"Bomb: {bombInfo}");

        var utilSummary = string.Join(", ", view.FriendlyTeam.Utilities.Select(kv => $"{kv.Key}:{kv.Value}"));
        System.Console.WriteLine($"Utility: {utilSummary}");
        System.Console.WriteLine();

        string Tag(NodeId node)
        {
            var friends = view.FriendlyTeam.Units.Where(u => u.IsAlive && u.Node == node).Select(u => u.IsBombCarrier ? $"{u.UnitId}*" : u.UnitId).ToList();
            bool sound = view.FootstepsAlerts.Any(f => f.Node == node);
            var contacts = view.KnownContacts.Where(c => c.IsAlive && c.Node == node).Select(c => c.UnitId).ToList();
            string parts = friends.Count > 0 ? string.Join(",", friends) : "-";
            if (sound) parts += " (!)";
            if (contacts.Count > 0) parts += $" [X:{contacts.Count}]";
            return parts;
        }

        System.Console.WriteLine("  [3-Lane Arena]  (== Long Sightline, (!) Footsteps, [X] Enemy Contact)");
        System.Console.WriteLine($"           [WestLane: {Tag(NodeId.WestLane)}] ═══ [AlphaZone: {Tag(NodeId.AlphaZone)}]");
        System.Console.WriteLine($"          /                            /            \\");
        System.Console.WriteLine($"  [AttackerBase: {Tag(NodeId.AttackerBase)}] ══ [CenterLane: {Tag(NodeId.CenterLane)}] ══ [DefenderBase: {Tag(NodeId.DefenderBase)}]");
        System.Console.WriteLine($"          \\                            \\            /");
        System.Console.WriteLine($"           [EastLane: {Tag(NodeId.EastLane)}] ═══ [BravoZone: {Tag(NodeId.BravoZone)}]");
        System.Console.WriteLine();

        System.Console.WriteLine("Squad:");
        foreach (var u in view.FriendlyTeam.Units)
        {
            string status = u.IsAlive ? $"{u.Node,-13}" : "ELIMINATED   ";
            string sidearm = u.HasSidearm ? "+Sidearm" : "";
            string flags = (u.IsBombCarrier ? " [BOMB]" : "") + (u.WasAmbushed ? " [AMBUSHED]" : "") + (u.IsBlinded ? " [BLINDED]" : "");
            System.Console.WriteLine($"  {u.UnitId,-6} | {status} | {u.PrimaryWeapon,-13} {sidearm,-8}{flags}");
        }
        System.Console.WriteLine("------------------------------------------------------------");
    }

    private static SubmitBuyCommand PromptBuy(PlayerView view)
    {
        int cash = view.FriendlyTeam.Cash;
        var weaponBuys = new List<WeaponPurchase>();
        var utilityCounts = new Dictionary<UtilityType, int>(view.FriendlyTeam.Utilities);
        var utilityBuys = new Dictionary<UtilityType, int>();
        var living = view.FriendlyTeam.Units.Where(u => u.IsAlive).ToList();

        while (true)
        {
            System.Console.WriteLine($"[BUY PHASE] Cash remaining: ${cash}");
            System.Console.WriteLine("  1) Buy Rifle ($2700)   2) Buy SMG ($1200)   3) Buy Sniper ($4750)   4) Buy Sidearm ($500)");
            System.Console.WriteLine("  5) Buy Utility/Grenade   0) Finish Buy");
            int choice = ReadInt("Choice: ", 0, 5);
            if (choice == 0) break;

            if (choice is >= 1 and <= 4)
            {
                WeaponType weapon = choice switch
                {
                    1 => WeaponType.Rifle,
                    2 => WeaponType.SMG,
                    3 => WeaponType.Sniper,
                    _ => WeaponType.Sidearm
                };
                int cost = RuleCatalog.GetWeapon(weapon).Cost;
                if (cash < cost)
                {
                    System.Console.WriteLine($"Not enough cash (${cash} < ${cost}).");
                    continue;
                }

                for (int i = 0; i < living.Count; i++)
                {
                    var u = living[i];
                    System.Console.WriteLine($"  {i + 1}) {u.UnitId} ({u.PrimaryWeapon}{(u.HasSidearm ? "+Sidearm" : "")})");
                }
                int unitIdx = ReadInt("Select unit (0 to cancel): ", 0, living.Count);
                if (unitIdx == 0) continue;

                var selected = living[unitIdx - 1];
                if (weapon == WeaponType.Sidearm && (selected.HasSidearm || weaponBuys.Any(w => w.UnitId == selected.UnitId && w.Weapon == WeaponType.Sidearm)))
                {
                    System.Console.WriteLine($"{selected.UnitId} already has a Sidearm.");
                    continue;
                }
                if (weapon != WeaponType.Sidearm && (selected.PrimaryWeapon == weapon || weaponBuys.Any(w => w.UnitId == selected.UnitId && w.Weapon != WeaponType.Sidearm)))
                {
                    System.Console.WriteLine($"{selected.UnitId} already has that weapon or a pending primary buy.");
                    continue;
                }

                cash -= cost;
                weaponBuys.Add(new WeaponPurchase(selected.UnitId, weapon));
            }
            else if (choice == 5)
            {
                var utils = Enum.GetValues<UtilityType>();
                for (int i = 0; i < utils.Length; i++)
                {
                    var spec = RuleCatalog.GetUtility(utils[i]);
                    System.Console.WriteLine($"  {i + 1}) {utils[i]} (${spec.Cost}) [Owned: {utilityCounts[utils[i]]}/2] — {spec.Summary}");
                }
                int utilIdx = ReadInt("Select utility (0 to cancel): ", 0, utils.Length);
                if (utilIdx == 0) continue;

                var util = utils[utilIdx - 1];
                int cost = RuleCatalog.GetUtility(util).Cost;
                if (cash < cost || utilityCounts[util] >= 2)
                {
                    System.Console.WriteLine("Cannot purchase (insufficient cash or already at 2/2 cap).");
                    continue;
                }

                cash -= cost;
                utilityCounts[util]++;
                utilityBuys[util] = utilityBuys.GetValueOrDefault(util) + 1;
            }
        }

        return new SubmitBuyCommand(
            view.Perspective,
            weaponBuys,
            utilityBuys.Select(kv => new UtilityPurchase(kv.Key, kv.Value)).ToList());
    }

    private static SubmitDeployCommand PromptDeploy(PlayerView view)
    {
        var living = view.FriendlyTeam.Units.Where(u => u.IsAlive).ToList();
        var placements = new Dictionary<string, NodeId>();

        if (view.Perspective == Side.Attackers)
        {
            foreach (var u in living) placements[u.UnitId] = NodeId.AttackerBase;
            System.Console.WriteLine("[DEPLOY] Attackers start at AttackerBase. Choose Bomb Carrier:");
            for (int i = 0; i < living.Count; i++)
            {
                System.Console.WriteLine($"  {i + 1}) {living[i].UnitId} ({living[i].PrimaryWeapon})");
            }
            int idx = ReadInt("Carrier: ", 1, living.Count);
            return new SubmitDeployCommand(Side.Attackers, placements, living[idx - 1].UnitId);
        }

        var defNodes = new[] { NodeId.AlphaZone, NodeId.BravoZone, NodeId.DefenderBase };
        System.Console.WriteLine("[DEPLOY] Place Defenders at AlphaZone (1), BravoZone (2), or DefenderBase (3):");
        foreach (var u in living)
        {
            int idx = ReadInt($"  {u.UnitId} ({u.PrimaryWeapon}) -> ", 1, defNodes.Length);
            placements[u.UnitId] = defNodes[idx - 1];
        }
        return new SubmitDeployCommand(Side.Defenders, placements);
    }

    private static SubmitCommitCommand PromptCommit(PlayerView view, GameEngine engine)
    {
        var living = view.FriendlyTeam.Units.Where(u => u.IsAlive).ToList();
        var orders = new List<UnitActionOrder>(living.Count);

        System.Console.WriteLine("[COMMIT] Assign Action Card to each living unit:");
        foreach (var unit in living)
        {
            var legal = GetLegalOrders(unit, view, engine);
            System.Console.WriteLine($"  Unit {unit.UnitId} at {unit.Node} ({unit.PrimaryWeapon}{(unit.IsBombCarrier ? ", BOMB" : "")}):");
            for (int i = 0; i < legal.Count; i++)
            {
                var o = legal[i];
                var spec = RuleCatalog.GetAction(o.Action);
                string targetLabel = o.TargetNode is { } tn && tn != unit.Node ? $" -> {tn}" : "";
                System.Console.WriteLine($"    {i + 1}) {o.Action}{targetLabel} [{spec.Tempo}, {(spec.IsLoud ? "Loud" : "Quiet")}]");
            }
            int idx = ReadInt("  Select action: ", 1, legal.Count);
            orders.Add(legal[idx - 1]);
        }

        return new SubmitCommitCommand(view.Perspective, orders);
    }

    private static SubmitReactionCommand PromptReaction(PlayerView view, GameEngine engine)
    {
        var authorizing = view.FriendlyTeam.Units.Where(u => u.IsAlive && !u.WasAmbushed).ToList();
        var ownedUtils = view.FriendlyTeam.Utilities.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();

        if (authorizing.Count == 0 || ownedUtils.Count == 0)
        {
            System.Console.WriteLine("[REACTION] No available reactions (no utility or all units ambushed). Passing.");
            return new SubmitReactionCommand(view.Perspective, null);
        }

        if (view.FootstepsAlerts.Count > 0)
        {
            System.Console.WriteLine($"[SOUND ALERTS] Footsteps heard at: {string.Join(", ", view.FootstepsAlerts.Select(f => f.Node))}");
        }

        System.Console.WriteLine("[REACTION] Use a Utility/Grenade card?");
        System.Console.WriteLine("  0) Pass (save utility)");
        for (int i = 0; i < ownedUtils.Count; i++)
        {
            var u = ownedUtils[i];
            System.Console.WriteLine($"  {i + 1}) {u} (x{view.FriendlyTeam.Utilities[u]}) — {RuleCatalog.GetUtility(u).Summary}");
        }

        int utilChoice = ReadInt("Choice: ", 0, ownedUtils.Count);
        if (utilChoice == 0)
        {
            return new SubmitReactionCommand(view.Perspective, null);
        }

        var chosenUtil = ownedUtils[utilChoice - 1];
        var legalNodes = Enum.GetValues<NodeId>()
            .Where(n => authorizing.Any(u => engine.Map.IsWithinSoundRadius(n, u.Node)))
            .ToList();

        System.Console.WriteLine("  Target node (within 1 edge of a non-ambushed unit):");
        for (int i = 0; i < legalNodes.Count; i++)
        {
            System.Console.WriteLine($"    {i + 1}) {legalNodes[i]}");
        }
        int nodeChoice = ReadInt("  Target: ", 1, legalNodes.Count);
        return new SubmitReactionCommand(view.Perspective, new UtilityReactionOrder(chosenUtil, legalNodes[nodeChoice - 1]));
    }

    private static List<UnitActionOrder> GetLegalOrders(UnitView unit, PlayerView view, GameEngine engine)
    {
        var list = new List<UnitActionOrder>
        {
            new(unit.UnitId, ActionCardType.HoldAngle, unit.Node),
            new(unit.UnitId, ActionCardType.OffAngle, unit.Node),
            new(unit.UnitId, ActionCardType.WidePeek, unit.Node)
        };

        foreach (var sight in engine.Map.GetSightlineTargets(unit.Node))
        {
            list.Add(new UnitActionOrder(unit.UnitId, ActionCardType.WidePeek, sight));
        }
        foreach (var adj in engine.Map.GetAdjacent(unit.Node))
        {
            list.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Rush, adj));
            list.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Lurk, adj));
        }
        foreach (var twoStep in engine.Map.GetNodesWithinSteps(unit.Node, 2))
        {
            list.Add(new UnitActionOrder(unit.UnitId, ActionCardType.Rotate, twoStep));
        }

        if (unit.Side == Side.Attackers && unit.IsBombCarrier && view.Bomb.Status == BombStatus.Carried && engine.Map.IsBombSite(unit.Node))
        {
            list.Add(new UnitActionOrder(unit.UnitId, ActionCardType.PlantBomb, unit.Node));
        }
        if (unit.Side == Side.Defenders && view.Bomb.Status == BombStatus.Planted && view.Bomb.VisibleNode == unit.Node)
        {
            list.Add(new UnitActionOrder(unit.UnitId, ActionCardType.DefuseBomb, unit.Node));
        }

        return list;
    }

    private static void PrintEvents(IReadOnlyList<GameEvent> events, Side humanSide)
    {
        foreach (var evt in events)
        {
            switch (evt)
            {
                case FootstepsHeardEvent fh when fh.ListenerSide == humanSide:
                    System.Console.WriteLine($"  [SOUND] Footsteps heard near {fh.Node}!");
                    break;
                case UtilityUsedEvent uu:
                    System.Console.WriteLine($"  [UTILITY] {uu.Side} used {uu.Utility} on {uu.TargetNode}.");
                    break;
                case UnitMovedEvent um when um.WasBlocked:
                    System.Console.WriteLine($"  [BLOCKED] {um.UnitId} Rush blocked by FireGrenade at {um.FromNode}!");
                    break;
                case ClashResolvedEvent cr:
                    string kind = cr.IsAmbush ? "AMBUSH" : cr.IsSightlineClash ? $"SIGHTLINE->{cr.SightlineTargetNode}" : cr.IsTradeClash ? $"TRADE#{cr.ClashNumberForDefender}" : "CLASH";
                    System.Console.WriteLine($"  [{kind} @ {cr.Node}] {cr.AttackerUnitId} ({cr.AttackerWeapon}) vs {cr.DefenderUnitId} ({cr.DefenderWeapon})");
                    System.Console.WriteLine($"    {cr.AttackerUnitId} Pool: {FormatPool(cr.AttackerPool)} -> Rolls: {FormatRolls(cr.Outcome.AttackerRolls)} (Best {cr.Outcome.AttackerBest})");
                    System.Console.WriteLine($"    {cr.DefenderUnitId} Pool: {FormatPool(cr.DefenderPool)} -> Rolls: {FormatRolls(cr.Outcome.DefenderRolls)} (Best {cr.Outcome.DefenderBest})");
                    System.Console.WriteLine($"    Winner: {cr.WinnerUnitId}{(cr.Outcome.TieRerolls > 0 ? $" (after {cr.Outcome.TieRerolls} tie reroll(s))" : "")}{(cr.Outcome.TriggeredCollateral ? " **COLLATERAL 11+!**" : "")}");
                    break;
                case UnitEliminatedEvent ue:
                    System.Console.WriteLine($"  [ELIMINATED] {ue.EliminatedUnitId} eliminated at {ue.Node} by {ue.KillerUnitId} ({ue.KillerWeapon}){(ue.IsCollateral ? " [COLLATERAL]" : "")}");
                    break;
                case TacticalRetreatEvent tr:
                    System.Console.WriteLine($"  [RETREAT] {tr.UnitId} used TacticalRetreat: {tr.FromNode} -> {tr.ToNode}");
                    break;
                case BombPlantedEvent bp:
                    System.Console.WriteLine($"  [BOMB PLANTED] {bp.PlanterUnitId} planted at {bp.Site}! Timer: {bp.TurnsRemaining} turns (+${bp.AttackersPlantBonusCash})");
                    break;
                case BombDefusedEvent bd:
                    System.Console.WriteLine($"  [BOMB DEFUSED] {bd.DefuserUnitId} defused at {bd.Site}!");
                    break;
                case BombTimerTickedEvent bt:
                    System.Console.WriteLine($"  [BOMB TIMER] {bt.Site}: {bt.TurnsRemaining} turn(s) remaining!");
                    break;
                case RoundEndedEvent re:
                    System.Console.WriteLine($"  === ROUND {re.Round} WON BY {re.Winner} ({re.Reason}) | Score: ATK {re.AttackersScore} - {re.DefendersScore} DEF ===");
                    break;
            }
        }
    }

    private static string FormatPool(Core.Combat.DicePoolBreakdown p) =>
        $"{p.FinalDice}d6 (base:{p.BaseDice}, stance:{p.StanceModifier:+#;-#;0}, wpn/sight:{p.SightlineOrWeaponModifier:+#;-#;0}, util:{p.UtilityModifier:+#;-#;0}, trade:{p.TradeModifier:+#;-#;0}{(p.QuickSwitchUsed ? ", QuickSwitch" : "")}{(p.OffAngleIgnoredPenalty ? ", OffAngleSaved" : "")})";

    private static string FormatRolls(IReadOnlyList<Core.Combat.DieRollResult> rolls) =>
        string.Join(", ", rolls.Select(r => r.Exploded ? $"[{string.Join("+", r.Chain)}={r.Total}!]" : $"{r.Total}"));

    private static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            System.Console.Write(prompt);
            string? input = System.Console.ReadLine();
            if (int.TryParse(input, out int val) && val >= min && val <= max)
            {
                return val;
            }
            System.Console.WriteLine($"Please enter a number between {min} and {max}.");
        }
    }
}
