using OddsAndAngles.Core.Commands;
using OddsAndAngles.Core.Map;
using OddsAndAngles.Core.Rng;
using OddsAndAngles.Core.Rules;
using OddsAndAngles.Core.State;

namespace OddsAndAngles.AI;

public interface IBotController
{
    GameCommand ChooseCommand(PlayerView view, MapGraph map, MatchConfig config, IRandomSource rng);
}
