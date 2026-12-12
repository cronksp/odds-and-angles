# Odds & Angles — Day-1 Proof of Concept (POC)

## High-Level Concept

**Odds & Angles** is a turn-based tactical tabletop game: *"Tactical squad combat meets Chess with plastic army men, action cards, and exploding-6 dice pools."*

Two 3-unit squads (**Attackers** vs. **Defenders**) clash over a compact 7-node three-lane tactical arena. Each round flows from a tight **Buy Phase** and **Deploy Phase** into simultaneous **Commit** action cards, asymmetric **Local Sound Reveals**, paused **Grenade / Utility Reactions**, and transparent **Exploding-6 Dice Pool** clashes with **Trade Clash** momentum.

## Design Pillars

1. **Side-Monitor Friendly:** Turn-based, deterministic pacing with crisp ASCII board state and fast numbered inputs. Easy to play alongside work without twitch reflexes.
2. **Cause-and-Effect Mind Games:** Simultaneous hidden commitments create genuine tactical reads—rushing into a held angle gets punished, slow lurks beat quiet setups unless caught by a fast rush, and local footsteps force reactive grenade decisions.
3. **Rigged RNG (Transparent Hype):** Every clash prints the full dice pool arithmetic (`Base + Stance + Sightline/Weapon + Utility + Trade`), raw die rolls, and **Exploding 6** chains (`11+` Sniper Collaterals!), making variance feel dramatic and legible rather than opaque.
4. **Headless-First Architecture:** All game rules live inside a pure, deterministic `.NET 10.0` library (`OddsAndAngles.Core`) speaking strictly `GameCommand` in and immutable `GameEvent` stream out—ready to drop into Godot, MonoGame, or headless AI harnesses with zero rule rewrites.

## POC Deliverables

| Deliverable | CLI Mode | Purpose |
| :--- | :--- | :--- |
| Interactive ASCII Match | `--play [--side Attackers\|Defenders] [--rounds 5] [--seed 42]` | Human vs. `HeuristicBot` tactical play with 7-node map, sound alerts, and dice breakdown logs. |
| Headless Telemetry Harness | `--sim <count> [--seed 42] [--json]` | Fast `HeuristicBot` vs. `HeuristicBot` balance and crash-testing across hundreds/thousands of matches. |
| External Agent Protocol | `--agent [--side Attackers\|Defenders] [--rounds 5] [--seed 42]` | Newline-delimited JSON (NDJSON) over stdin/stdout for adversarial LLM playtesting (`docs/PLAYTEST_RUBRIC.md`). |

## POC Exit Gate

The Day-1 POC graduates to frontend prototyping only when:
- **Stability:** **0 crashes / unhandled exceptions** across 1,000 simulated matches.
- **Side Balance:** **45%–55% Attackers vs. Defenders win-rate balance** under competent play without degenerate rush/camp dominance.
- **Playtest Quality:** Minimum **9.0 / 10** score across adversarial AI playtester personas following `docs/PLAYTEST_RUBRIC.md`.

## Explicit Non-Goals (v0.1 POC)

- **No Graphics Engine:** No Godot, MonoGame, Unity, or GUI windowing in this milestone.
- **No Multiplayer / Networking:** Local human vs. bot, bot vs. bot, or stdin/stdout agent harness only.
- **No Steamworks / Persistence / Meta-Progression:** Single-match lifecycle only.
- **1 Map Only:** Canonical 7-node 3-lane tactical arena.
