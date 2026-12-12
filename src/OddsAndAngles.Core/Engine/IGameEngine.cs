using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Events;
using OddsAndAngles.Core.Map;
using OddsAndAngles.Core.Models;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Core.State;

namespace OddsAndAngles.Core.Engine;

public sealed record CommandResult(
    bool Accepted,
    string? Error,
    IReadOnlyList<GameEvent> Events);

public interface IGameEngine
{
    GamePhase Phase { get; }
    int RoundNumber { get; }
    int TurnNumber { get; }
    Side? MatchWinner { get; }
    MatchConfig Config { get; }
    MapGraph Map { get; }
    IReadOnlyList<GameEvent> EventHistory { get; }
    IReadOnlyList<GameEvent> InitialEvents { get; }

    bool NeedsCommandFrom(Side side);
    PlayerView GetPlayerView(Side side);
    CommandResult SubmitCommand(GameCommand command);
}
