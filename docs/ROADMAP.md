# Odds & Angles — Roadmap & Session Log

## Vertical Milestones

### Milestone 1: Core Rules & Tests (M1)
- [x] 7-node 3-lane `MapGraph` with movement edges, Long Sightlines, and Local Sound Radius
- [x] Deterministic `IRandomSource` / `SeededRandomSource`
- [x] Exploding-6 dice pools (`1d6` floor, 5-chain cap, 10 tie rerolls, defender tie-break)
- [x] Combat mechanics: `Sniper` Clash-1/Sightline & `11+` Collateral, `Sidearm` Quick-Switch, Trade Clash `Exposed`, `HoldAngle`, `OffAngle`, Fast-beats-Slow ambush
- [x] Grenade & utility reactions (`FlashGrenade`, `FireGrenade`, `SmokeGrenade`, `TacticalRetreat`) and Local Sound Reveal
- [x] xUnit test coverage for all M1 mechanics (`20/20` passing)

### Milestone 2: Full Round & Economy Loop (M2)
- [x] Buy Phase, cash rewards (`$800` start, `+$3250` win, `+$1900`–`$3400` loss streak, `+$300` kill, `+$800` plant), weapon persistence, utility cap (`2`)
- [x] Deploy Phase, Bomb Carrier assignment, death drop & auto-pickup
- [x] Plant, 3-turn Bomb Timer, Defuse, 8-turn Defenders timeout, and 5-round Match End loop
- [x] Fog-of-War `PlayerView` isolation & full-match seed replay determinism tests

### Milestone 3: Playable CLI + Heuristic AI (M3)
- [x] Fog-of-War-compliant `HeuristicBot` for `Attackers` & `Defenders`
- [x] `--play` interactive ASCII CLI (callout map, sound alerts, numbered prompts, dice breakdown logs)
- [x] `--sim` headless telemetry runner
- [x] `--agent` NDJSON stdin/stdout protocol

### Milestone 4: Balance Telemetry & 9/10 Playtest Loop (M4)
- [x] 200-match baseline simulation with 0 crashes
- [ ] 1,000-match exit-gate stability & 45%–55% Attackers/Defenders balance verification
- [ ] Adversarial 3-persona AI playtests (`docs/PLAYTEST_RUBRIC.md`) scoring >= 9.0 / 10

---

## Session Log

### 2026-12-12 — Day-1 Console POC Implemented & Verified
- **Build:** `dotnet build --no-restore` -> **0 errors, 0 warnings** across all 4 projects on `.NET 10.0` (`net10.0`).
- **Tests:** `dotnet test --no-restore --no-build` -> **20/20 passing** (`DiceResolverTests`, `CombatMechanicsTests`, `SoundAndReactionsTests`, `BombAndRoundLoopTests`).
- **200-Match Baseline Simulation (`--sim 200 --seed 42`):**
  - Exceptions: `0`
  - Match Win Split: `Attackers 103 (51.5%) | Defenders 97 (48.5%)`
  - Total Rounds Played: `1405` (`Avg 3.27 turns/round`)
  - Round Win Split: `Attackers 717 (51.0%) | Defenders 688 (49.0%)`
  - Bomb Planted: `469/1405 (33.4% of rounds)` | Defused: `77 (16.4%)` | Detonated: `3 (0.6%)`
  - Clashes: `5704` | Trade Clashes: `1115` | Quick-Switches: `203` | Sniper Collaterals: `27` | Exploding-6 Dice: `3494`
  - Kills by Weapon: `StarterPistol 1948 (34.1%)`, `SMG 1781 (31.2%)`, `Rifle 1709 (29.9%)`, `Sniper 150 (2.6%)`, `Sidearm 127 (2.2%)`
  - Utility Used: `FlashGrenade 2316`, `FireGrenade 788`, `SmokeGrenade 436`, `TacticalRetreat 766`
