using System.Text.Json;
using OddsAndAngles.AI;
using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Engine;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rng;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Core.Serialization;
using OddsAndAngles.Core.State;

namespace OddsAndAngles.Console;

internal static class AgentModeRunner
{
    public static int Run(Side agentSide, int roundsToWin, int seed)
    {
        var jsonOptions = JsonOptionsFactory.CreateDefault(indented: false);
        var config = new MatchConfig(RoundsToWin: roundsToWin);
        var engineRng = new SeededRandomSource(seed);
        var botRng = new SeededRandomSource(unchecked(seed * 997 + 13));
        var engine = new GameEngine(config, engineRng);
        var bot = new HeuristicBot();
        Side botSide = agentSide == Side.Attackers ? Side.Defenders : Side.Attackers;

        WriteEvents(engine.InitialEvents, jsonOptions);

        while (engine.Phase != GamePhase.MatchOver)
        {
            if (engine.NeedsCommandFrom(botSide))
            {
                var botView = engine.GetPlayerView(botSide);
                var botCmd = bot.ChooseCommand(botView, engine.Map, engine.Config, botRng);
                var botRes = engine.SubmitCommand(botCmd);
                if (!botRes.Accepted)
                {
                    WriteError($"Internal bot error: {botRes.Error}", jsonOptions);
                    return 1;
                }
                if (botRes.Events.Count > 0)
                {
                    WriteEvents(botRes.Events, jsonOptions);
                }
            }

            if (engine.Phase == GamePhase.MatchOver || !engine.NeedsCommandFrom(agentSide))
            {
                continue;
            }

            var view = engine.GetPlayerView(agentSide);
            WriteDecision(view, engine, jsonOptions);

            string? line = System.Console.ReadLine();
            if (line is null)
            {
                // EOF reached cleanly.
                return 0;
            }
            if (string.IsNullOrWhiteSpace(line))
            {
                WriteError("Empty input line; expected GameCommand JSON.", jsonOptions);
                continue;
            }

            GameCommand? command;
            try
            {
                command = JsonSerializer.Deserialize<GameCommand>(line, jsonOptions);
            }
            catch (JsonException ex)
            {
                WriteError($"Malformed JSON command: {ex.Message}", jsonOptions);
                continue;
            }

            if (command is null)
            {
                WriteError("Deserialized command was null.", jsonOptions);
                continue;
            }

            var result = engine.SubmitCommand(command);
            if (!result.Accepted)
            {
                WriteError(result.Error ?? "Command rejected.", jsonOptions);
                continue;
            }

            if (result.Events.Count > 0)
            {
                WriteEvents(result.Events, jsonOptions);
            }
        }

        var matchOver = new
        {
            type = "match_over",
            winner = engine.MatchWinner,
            attackersScore = engine.GetPlayerView(Side.Attackers).FriendlyTeam.Score,
            defendersScore = engine.GetPlayerView(Side.Defenders).FriendlyTeam.Score,
            totalRounds = engine.RoundNumber
        };
        System.Console.WriteLine(JsonSerializer.Serialize(matchOver, jsonOptions));
        return 0;
    }

    private static void WriteEvents(IReadOnlyList<GameEvent> events, JsonSerializerOptions options)
    {
        if (events.Count == 0) return;
        var msg = new { type = "events", events };
        System.Console.WriteLine(JsonSerializer.Serialize(msg, options));
    }

    private static void WriteDecision(PlayerView view, GameEngine engine, JsonSerializerOptions options)
    {
        var msg = new
        {
            type = "decision",
            side = view.Perspective,
            phase = view.Phase,
            round = view.RoundNumber,
            turn = view.TurnNumber,
            view,
            legalOptions = BuildLegalOptions(view, engine)
        };
        System.Console.WriteLine(JsonSerializer.Serialize(msg, options));
    }

    private static void WriteError(string message, JsonSerializerOptions options)
    {
        var msg = new { type = "error", message };
        System.Console.WriteLine(JsonSerializer.Serialize(msg, options));
    }

    private static object BuildLegalOptions(PlayerView view, GameEngine engine)
    {
        return view.Phase switch
        {
            GamePhase.Buy => new
            {
                weapons = RuleCatalog.Weapons.Values
                    .Where(w => w.Type != WeaponType.StarterPistol)
                    .Select(w => new { weapon = w.Type, cost = w.Cost, isSecondary = w.IsSecondary }),
                utilities = RuleCatalog.Utilities.Values
                    .Select(u => new { utility = u.Type, cost = u.Cost, owned = view.FriendlyTeam.Utilities[u.Type], max = engine.Config.MaxUtilityPerType })
            },
            GamePhase.Deploy => new
            {
                allowedNodes = view.Perspective == Side.Attackers
                    ? new[] { NodeId.AttackerBase }
                    : new[] { NodeId.AlphaZone, NodeId.BravoZone, NodeId.DefenderBase },
                unitIds = view.FriendlyTeam.Units.Where(u => u.IsAlive).Select(u => u.UnitId)
            },
            GamePhase.Commit => new
            {
                unitOptions = view.FriendlyTeam.Units.Where(u => u.IsAlive).Select(u => new
                {
                    unitId = u.UnitId,
                    node = u.Node,
                    actions = BuildLegalUnitOrders(u, view, engine)
                })
            },
            GamePhase.Reaction => new
            {
                canPass = true,
                ownedUtilities = view.FriendlyTeam.Utilities.Where(kv => kv.Value > 0).Select(kv => new { utility = kv.Key, count = kv.Value }),
                legalTargetNodes = Enum.GetValues<NodeId>().Where(n =>
                    view.FriendlyTeam.Units.Any(u => u.IsAlive && !u.WasAmbushed && engine.Map.IsWithinSoundRadius(n, u.Node)))
            },
            _ => new { }
        };
    }

    private static List<UnitActionOrder> BuildLegalUnitOrders(UnitView unit, PlayerView view, GameEngine engine)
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
}
