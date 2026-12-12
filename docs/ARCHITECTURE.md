# Odds & Angles — Architecture

## Target Runtime & Dependencies

- **Target Framework:** `.NET 10.0` (`net10.0`, verified with SDK `10.0.402`).
- **Zero-Dependency Core:** `OddsAndAngles.Core` uses only the .NET BCL and `System.Text.Json`. No third-party NuGet packages, no `System.Console`, no file I/O, and no `System.Random`.

### Project Dependency Graph

```text
OddsAndAngles.Console  ──▶  OddsAndAngles.AI  ──▶  OddsAndAngles.Core
         │                                                ▲
         └────────────────────────────────────────────────┤
                                                          │
OddsAndAngles.Tests    ──▶  OddsAndAngles.AI  ────────────┘
```

---

## Core Engine Contracts (`OddsAndAngles.Core`)

### 1. `IGameEngine` (`Engine/IGameEngine.cs`)
- Exposes read-only metadata (`Phase`, `RoundNumber`, `TurnNumber`, `MatchWinner`, `Config`, `Map`, `EventHistory`).
- `bool NeedsCommandFrom(Side side)`: returns whether `side` still owes a command in the current phase.
- `PlayerView GetPlayerView(Side side)`: returns an immutable **Fog-of-War-safe** snapshot for `side`. Hidden enemy unit positions, cash, utility inventory, and unrevealed orders are excluded at the type level.
- `CommandResult SubmitCommand(GameCommand command)`: validates and buffers commands; when required sides have submitted for a phase, deterministically advances state and returns newly emitted `IReadOnlyList<GameEvent>`.

### 2. Command In -> Immutable `GameEvent` Stream Out
- **Commands (`Commands/GameCommand.cs`):**
  - `SubmitBuyCommand(Side, WeaponPurchases, UtilityPurchases)`
  - `SubmitDeployCommand(Side, Placements, BombCarrierUnitId)`
  - `SubmitCommitCommand(Side, Orders)`
  - `SubmitReactionCommand(Side, Reaction)`
- **Events (`Events/GameEvent.cs`):**
  - `MatchStartedEvent`, `RoundStartedEvent`, `PhaseChangedEvent`, `ItemPurchasedEvent`, `UnitDeployedEvent`, `TurnStartedEvent`, `FootstepsHeardEvent`, `UtilityUsedEvent`, `UnitMovedEvent`, `ClashResolvedEvent`, `UnitEliminatedEvent`, `TacticalRetreatEvent`, `BombDroppedEvent`, `BombPickedUpEvent`, `BombPlantedEvent`, `BombDefusedEvent`, `BombTimerTickedEvent`, `RoundEndedEvent`, `MatchEndedEvent`.
- `ClashResolvedEvent` carries full `DicePoolBreakdown` and `ClashRollOutcome` records (base dice, stance, sightline/weapon, utility, trade penalty, raw exploding chains, tie rerolls, Collateral flag) so UIs and logs display exact cause-and-effect.

### 3. Deterministic Seeded RNG (`Rng/IRandomSource.cs`)
- `IRandomSource` defines `NextInt(int minInclusive, int maxExclusive)` and `RollD6()`.
- `SeededRandomSource` uses SplitMix64 initialization + XorShift64* state progression, guaranteeing identical outcomes across operating systems and architectures for a given `int` seed.

### 4. Binding a Future Godot or MonoGame Frontend
A graphical frontend (Godot C# or MonoGame) simply:
1. Instantiates `GameEngine(config, new SeededRandomSource(seed))`.
2. Renders board/HUD from `GetPlayerView(localSide)` and animates strictly from the returned `IReadOnlyList<GameEvent>` (footstep pings, muzzle flashes, exploding-6 roll popups, smoke/fire grenade VFX).
3. Sends user clicks as `GameCommand` records into `SubmitCommand(...)` with **zero rule rewrites**.

---

## `--agent` Mode NDJSON Protocol (`OddsAndAngles.Console`)

`--agent` communicates via **newline-delimited JSON (NDJSON)** over `stdout` (engine -> agent) and `stdin` (agent -> engine), using enum string names and `$type` discriminators for polymorphic records.

### Engine -> Agent (`stdout`)

1. **`events` message:** Emitted whenever the engine produces new events.
   ```json
   {"type":"events","events":[{"$type":"RoundStarted","round":1,"turn":0,"attackersCash":800,"defendersCash":800,"attackersScore":0,"defendersScore":0}]}
   ```
2. **`decision` message:** Emitted whenever the agent side owes a command.
   ```json
   {"type":"decision","side":"Attackers","phase":"Commit","round":1,"turn":1,"view":{...},"legalOptions":{...}}
   ```
   - `view`: serialized `PlayerView` for the agent's side (strictly Fog-of-War filtered).
   - `legalOptions`: enumerated valid purchases, deploy nodes, per-unit legal action cards + target nodes, and legal grenade/utility reaction targets so external agents never have to guess valid IDs.
3. **`match_over` message:** Final match summary (`winner`, `attackersScore`, `defendersScore`, `totalRounds`).
4. **`error` message:** Returned on malformed JSON or illegal `GameCommand`, followed immediately by a re-prompting `decision` message.

### Agent -> Engine (`stdin`)

Send one JSON object per line matching `GameCommand` with `$type` discriminator:
- `{"$type":"SubmitBuy","side":"Attackers","weaponPurchases":[{"unitId":"ATK-1","weapon":"Rifle"}],"utilityPurchases":[{"utility":"FlashGrenade","quantity":1}]}`
- `{"$type":"SubmitDeploy","side":"Attackers","placements":{"ATK-1":"AttackerBase","ATK-2":"AttackerBase","ATK-3":"AttackerBase"},"bombCarrierUnitId":"ATK-1"}`
- `{"$type":"SubmitCommit","side":"Attackers","orders":[{"unitId":"ATK-1","action":"Rush","targetNode":"CenterLane"}]}`
- `{"$type":"SubmitReaction","side":"Attackers","reaction":{"utility":"FlashGrenade","targetNode":"CenterLane"}}` (or `"reaction":null` to pass)
