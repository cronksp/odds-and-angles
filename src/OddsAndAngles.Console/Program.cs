using OddsAndAngles.Core.Models;

namespace OddsAndAngles.Console;

internal static class Program
{
    public static int Main(string[] args)
    {
        bool playMode = false;
        bool agentMode = false;
        int? simCount = null;
        bool jsonOutput = false;
        Side humanSide = Side.Attackers;
        int roundsToWin = 5;
        int seed = 42;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--play":
                    playMode = true;
                    break;
                case "--agent":
                    agentMode = true;
                    break;
                case "--sim":
                    if (i + 1 >= args.Length || !int.TryParse(args[++i], out int parsedCount) || parsedCount <= 0)
                    {
                        System.Console.Error.WriteLine("Invalid --sim <count>. Must be a positive integer.");
                        return 1;
                    }
                    simCount = parsedCount;
                    break;
                case "--side":
                    if (i + 1 >= args.Length || !TryParseSide(args[++i], out humanSide))
                    {
                        System.Console.Error.WriteLine("Invalid --side. Use Attackers or Defenders.");
                        return 1;
                    }
                    break;
                case "--rounds":
                    if (i + 1 >= args.Length || !int.TryParse(args[++i], out roundsToWin) || roundsToWin <= 0)
                    {
                        System.Console.Error.WriteLine("Invalid --rounds <n>. Must be a positive integer.");
                        return 1;
                    }
                    break;
                case "--seed":
                    if (i + 1 >= args.Length || !int.TryParse(args[++i], out seed))
                    {
                        System.Console.Error.WriteLine("Invalid --seed <n>. Must be an integer.");
                        return 1;
                    }
                    break;
                case "--json":
                    jsonOutput = true;
                    break;
                case "--help":
                case "-h":
                    PrintUsage();
                    return 0;
                default:
                    System.Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    PrintUsage();
                    return 1;
            }
        }

        int modeCount = (playMode ? 1 : 0) + (agentMode ? 1 : 0) + (simCount.HasValue ? 1 : 0);
        if (modeCount == 0)
        {
            PrintUsage();
            return 0;
        }
        if (modeCount > 1)
        {
            System.Console.Error.WriteLine("Specify exactly one of --play, --sim <count>, or --agent.");
            return 1;
        }

        if (simCount.HasValue)
        {
            return SimModeRunner.Run(simCount.Value, roundsToWin, seed, jsonOutput);
        }

        if (agentMode)
        {
            return AgentModeRunner.Run(humanSide, roundsToWin, seed);
        }

        return PlayModeRunner.Run(humanSide, roundsToWin, seed);
    }

    private static bool TryParseSide(string value, out Side side)
    {
        if (value.Equals("Attackers", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("ATK", StringComparison.OrdinalIgnoreCase))
        {
            side = Side.Attackers;
            return true;
        }

        if (value.Equals("Defenders", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("DEF", StringComparison.OrdinalIgnoreCase))
        {
            side = Side.Defenders;
            return true;
        }

        side = default;
        return false;
    }

    private static void PrintUsage()
    {
        System.Console.WriteLine("Odds & Angles (v0.1 Console POC)");
        System.Console.WriteLine("Usage:");
        System.Console.WriteLine("  --play  [--side Attackers|Defenders] [--rounds 5] [--seed 42]");
        System.Console.WriteLine("  --sim   <count> [--rounds 5] [--seed 42] [--json]");
        System.Console.WriteLine("  --agent [--side Attackers|Defenders] [--rounds 5] [--seed 42]");
    }
}
