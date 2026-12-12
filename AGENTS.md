# AGENTS.md — Instructions for Coding Agents

Welcome to **Odds & Angles**, a deterministic, headless-first turn-based tactical tabletop game ("Tactical squad combat meets Chess with plastic army men, action cards, and exploding-6 dice pools.") built on `.NET 10.0`.

## Build, Test, and Simulation Commands

Run all commands from the repository root (`/Users/shanecronk/Documents/dev/repos/games/odds-and-angles`):

```bash
# Restore NuGet packages (only OddsAndAngles.Tests has external packages)
dotnet restore

# Build entire solution (Core must compile with 0 warnings)
dotnet build --no-restore

# Run full xUnit test suite
dotnet test --no-restore

# Run 200-match headless AI vs AI telemetry simulation
dotnet run --no-restore --project src/OddsAndAngles.Console -- --sim 200 --seed 42

# Play interactive human vs HeuristicBot match
dotnet run --no-restore --project src/OddsAndAngles.Console -- --play --side Attackers --rounds 5 --seed 42

# Run newline-delimited JSON stdin/stdout agent harness
dotnet run --no-restore --project src/OddsAndAngles.Console -- --agent --side Defenders --rounds 5 --seed 42
```

## Terminology Discipline

- **No Counter-Strike terminology:** Always use canonical project terms (`Attackers`, `Defenders`, `Sniper`, `Sidearm`, `FlashGrenade`, `FireGrenade`, `SmokeGrenade`, `TacticalRetreat`, `AttackerBase`, `WestLane`, `CenterLane`, `EastLane`, `AlphaZone`, `BravoZone`, `DefenderBase`, `Trade Clash`).

## Strict Architectural & Headless Boundaries

1. **`OddsAndAngles.Core` MUST remain 100% headless and pure:**
   - NEVER reference `System.Console`, `System.IO` file/stream APIs, `Environment.Exit`, or any GUI/game engine (`Godot`, `MonoGame`, etc.).
   - ZERO third-party NuGet packages in `OddsAndAngles.Core` (pure BCL + `System.Text.Json` only).
   - NEVER call `System.Random.Shared` or `new Random()` inside `OddsAndAngles.Core`. All randomness MUST go through the injected `IRandomSource`.
   - Follow **Command In -> Immutable `GameEvent` Stream Out** via `IGameEngine.SubmitCommand`.
   - Never leak mutable internal state or hidden enemy orders into `PlayerView` (Fog of War must hold at the type boundary).
2. **`OddsAndAngles.AI` MUST respect Fog of War:**
   - `IBotController` / `HeuristicBot` may ONLY read `PlayerView` and its own `IRandomSource`. Never inspect opponent state directly.
3. **`OddsAndAngles.Console` owns all I/O:**
   - All terminal rendering, stdin/stdout NDJSON serialization, and telemetry formatting belong strictly in `OddsAndAngles.Console`.

## Single-Source-of-Truth Discipline

- `docs/RULES.md` is the canonical rules reference. Whenever you modify any game rule, economy number, map edge, card effect, or dice modifier in `OddsAndAngles.Core`, you MUST update `docs/RULES.md` in the same change.
- Update `docs/ARCHITECTURE.md` if you alter `GameCommand`, `GameEvent`, `PlayerView`, or the `--agent` NDJSON schema.
- Record completed milestones and simulation baseline metrics in `docs/ROADMAP.md`.

## C# Coding Conventions

- Target framework: `net10.0` with `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>`.
- File-scoped namespaces (`namespace OddsAndAngles.Core.Engine;`).
- `PascalCase` for public types, properties, methods, and enum members.
- `camelCase` for local variables and parameters.
- `_underscoreCamelCase` for private instance fields.
- Prefer immutable `record` types for commands, events, config, specs, and Fog-of-War views.

## Definition of Done Checklist

Before considering any task complete:
1. `dotnet build --no-restore` succeeds with **0 errors** and **0 warnings** in `OddsAndAngles.Core`.
2. `dotnet test --no-restore` passes **100%** of tests with no skipped or relaxed assertions.
3. `dotnet run --no-restore --project src/OddsAndAngles.Console -- --sim 200 --seed 42` completes **200 matches with 0 exceptions**.
4. `docs/RULES.md` and `docs/ROADMAP.md` reflect the current code and verified telemetry.
