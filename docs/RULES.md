# Odds & Angles — Canonical Ruleset (v0.1)

This document is the single source of truth for **Odds & Angles** v0.1 mechanics implemented in `OddsAndAngles.Core`.

---

## 1. Match & Squad Scope

- **Match Win Condition:** First side to **5 round wins** (configurable via `MatchConfig.RoundsToWin`).
- **Squad Size:** **3v3** (`ATK-1`, `ATK-2`, `ATK-3` vs. `DEF-1`, `DEF-2`, `DEF-3`; configurable via `MatchConfig.SquadSize`).
- **Round Turn Limit:** Maximum **8 turns** per round (`MatchConfig.MaxTurnsPerRound`). If Turn 8 ends without a bomb plant, **Defenders win** (`TimeExpired`).
- **Bomb Timer:** **3 turns** (`MatchConfig.BombTimerTurns`) once planted.

---

## 2. 7-Node 3-Lane Tactical Map

| Node | Role | Bidirectional Edges | Long Sightline Connections |
| :--- | :--- | :--- | :--- |
| `AttackerBase` | Attackers Deploy Zone | `WestLane`, `CenterLane`, `EastLane` | `CenterLane` |
| `WestLane` | West Lane | `AttackerBase`, `AlphaZone` | `AlphaZone` |
| `CenterLane` | Center Lane | `AttackerBase`, `AlphaZone`, `BravoZone`, `DefenderBase` | `AttackerBase`, `DefenderBase` |
| `EastLane` | East Lane | `AttackerBase`, `BravoZone` | `BravoZone` |
| `AlphaZone` | Objective Zone | `WestLane`, `CenterLane`, `DefenderBase` | `WestLane` |
| `BravoZone` | Objective Zone | `EastLane`, `CenterLane`, `DefenderBase` | `EastLane` |
| `DefenderBase` | Defenders Deploy Zone | `CenterLane`, `AlphaZone`, `BravoZone` | `CenterLane` |

- **Local Sound Radius:** **Same node (`0` edges) OR `1` movement edge away.**

---

## 3. Economy & Weapons (Buy Phase — Once per Round)

### Cash & Rewards
- **Round 1 Starting Cash:** `$800` per team.
- **Round Win:** `+$3250`
- **Round Loss:** `+$1900` base + `+$500` per consecutive loss, capped at `$3400` (streak 0 -> `$1900`, 1 -> `$2400`, 2 -> `$2900`, 3+ -> `$3400`).
- **Kill Bonus:** `+$300` immediately per enemy eliminated.
- **Bomb Plant Bonus:** `+$800` immediately to **Attackers** on successful plant.
- **Weapon Persistence:** Surviving units keep their primary weapon and `Sidearm` into the next round. Eliminated units reset to `StarterPistol` with no `Sidearm`.
- **Team Utility Inventory:** Shared per team, persists across rounds, capped at **2 per utility/grenade type**.

### Weapon Archetypes

| Weapon | Cost | Slot | Base Dice | Sightline / Clash-1 Bonus | Trade Clash (`Exposed`) Modifier | Special Passives |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `StarterPistol` | `$0` | Primary | `1d6` | `0` | `0` | Default fallback weapon; cannot be purchased. |
| `Sidearm` | `$500` | Secondary | `—` | `—` | Replaces primary trade penalty with **`2d6` (`0` penalty)** | **Quick-Switch (Heavy Sidearm):** Used automatically during Trade Clash follow-ups (Clash 2+). |
| `SMG` | `$1200` | Primary | `2d6` | `0` | `0` (Immune) | Immune to `Exposed` Trade Clash penalty; no sightline bonus. |
| `Rifle` | `$2700` | Primary | `2d6` | `+1d6` along Long Sightlines | `-1d6` | Standard primary rifle. |
| `Sniper` | `$4750` | Primary | `2d6` | `+1d6` on Clash 1 OR along Long Sightlines (non-stacking) | `-2d6` bolt-cycle (unless unit owns `Sidearm` -> Quick-Switch `2d6`) | **Collateral:** If winning die explodes to `11+` (using Sniper, not Quick-Switch), eliminates a second enemy in the same node if present. |

---

## 4. Deploy Phase (Once per Round)

- **Attackers:** Place all 3 units on `AttackerBase`. One unit is designated **Bomb Carrier** (defaults to `ATK-1`). If the Bomb Carrier dies, the bomb drops on that node; any living Attackers unit entering or starting a turn on that node automatically picks it up.
- **Defenders:** Distribute their 3 units across `DefenderBase`, `AlphaZone`, and `BravoZone`.

---

## 5. Repeating Turn Loop

Each turn executes four sequential steps until a Round End condition is triggered:

### Step 1: Commit Phase (Simultaneous & Hidden)
Every living unit selects **1 Action Card** and an optional target node:

| Action Card | Tempo | Noise | Target Rule | Mechanics |
| :--- | :--- | :--- | :--- | :--- |
| `Rush` | **Fast** | **Loud** | Adjacent node (`1` edge) | Move 1 node and engage. Beats `Slow` enemy actions in/crossing that node before Reaction window (`+1d6` ambush bonus; victim gets `-1d6` and cannot authorize reactions). `-1d6` if running into `HoldAngle`. |
| `WidePeek` | **Fast** | **Loud** | Current node OR adjacent Long Sightline node | Engage enemies on current node or across an adjacent Long Sightline without moving (`+0d6` neutral, `-1d6` vs `HoldAngle`). |
| `HoldAngle` | **Standard** | **Quiet** | None (stay) | Stay in current node; `+1d6` on Clash 1 vs `Rush` or `WidePeek`. Consumed after Clash 1. |
| `OffAngle` | **Standard** | **Quiet** | None (stay) | Stay in current node; no `+1d6` bonus, but ignores the first `Exposed` / bolt-cycle penalty suffered this turn. |
| `Lurk` | **Slow** | **Quiet** | Adjacent node (`1` edge) | Move 1 node silently. Hidden during Local Sound Reveal. Caught off guard (`-1d6`) if intercepted by a `Fast` action. |
| `Rotate` | **Slow** | **Quiet** | Any node within `2` edges | Move up to 2 nodes along shortest path silently. Vulnerable (`-1d6`, no reaction) if intercepted mid-move or at origin by a `Fast` action. |
| `PlantBomb` | **Standard** | **Loud** | None (stay) | Attackers Bomb Carrier on `AlphaZone` or `BravoZone` only. Plants bomb if zone is uncontested (or after surviving/winning zone clashes), starting a **3-turn Bomb Timer**. |
| `DefuseBomb` | **Standard** | **Loud** | None (stay) | Defenders on the planted objective zone only. Defuses bomb and wins round immediately if uncontested (or after surviving/winning zone clashes). |

### Step 2: Local Sound Reveal
- Every **Loud** play (`Rush` at destination, `WidePeek` at target node, `PlantBomb` / `DefuseBomb` at current node) emits a `FootstepsHeard` event **ONLY** to the opposing side if the opponent has at least one living unit on that node or within `1` adjacent edge.
- **Quiet** plays (`HoldAngle`, `OffAngle`, `Lurk`, `Rotate`) emit no sound alerts.

### Step 3: Reaction Window (Paused)
- Each side may spend at most **1 Utility / Grenade Card** per turn (or pass), **ONLY IF**:
  1. The team owns at least 1 charge of that utility in its inventory, **AND**
  2. The team has a living unit on or `1` edge adjacent to `TargetNode` that was **not** ambushed by Fast-beats-Slow this turn.

| Utility / Grenade | Cost | Effect (1 Turn) |
| :--- | :--- | :--- |
| `FlashGrenade` | `$200` | Enemy units on or rushing into `TargetNode` become `Blinded`: cancels `HoldAngle`, applies `-2d6` to the blinded unit, and grants `+1d6` to friendly units clashing them. |
| `FireGrenade` | `$400` | Blocks `1` enemy `Rush` into `TargetNode` this turn (attacker is stalled back at origin node; no clash occurs). |
| `SmokeGrenade` | `$300` | Cancels `Sniper` sightline/Clash-1 bonuses (and `Rifle` sightline bonuses) on `TargetNode` (and sightlines involving `TargetNode`) this turn, and cancels `HoldAngle` on `TargetNode`. |
| `TacticalRetreat` | `$200` | After resolving Clash 1 on `TargetNode`, the surviving friendly unit immediately retreats `1` safe adjacent node (avoiding Follow-Up Trade Clash 2). |

### Step 4: Resolve Phase (Dice Pool & Trade Clashes)
1. **Apply Utility & Smoke:** Activate Reactions; `SmokeGrenade` cancels `HoldAngle` on smoked nodes.
2. **Execute `Rush` Moves:** Move `Rush` units (unless blocked by `FireGrenade`). Attackers entering a node with a dropped bomb pick it up.
3. **Fast-vs-Slow Ambushes:** Resolve `Fast` (`Rush` / `WidePeek` in node) vs. `Slow` (`Lurk` / `Rotate` caught at origin or mid-Rotate) before normal clashes (`Fast` `+1d6`, `Slow` `-1d6`).
4. **Execute Remaining `Lurk` & `Rotate` Moves:** Surviving `Slow` movers advance to their destinations (auto-picking up dropped bomb if applicable).
5. **Contested Node Clashes & Trade Clashes:**
   - Resolve contested nodes sequentially. When multiple attackers engage one defender in a node, resolve clashes one at a time.
   - After Clash 1, if the defender survives, `HoldAngle` is consumed and the defender becomes **`Exposed`** for Clash 2+ (`-1d6` for `Rifle`, `-2d6` for `Sniper` unless `Sidearm` Quick-Switch replaces the pool with `2d6`, `0` for `SMG`/`StarterPistol`, ignored once by `OffAngle`).
   - If the surviving unit has `TacticalRetreat` active on that node, it immediately retreats 1 safe adjacent node (preferring enemy-free adjacent nodes) and avoids Clash 2.
6. **Sightline `WidePeek` Clashes:** Resolve remaining `WidePeek` engagements across Long Sightlines (`Rifle` and `Sniper` gain `+1d6` unless smoked).
7. **Dice Pool & Roll Math:**
   - **Floor:** `FinalDice = Math.Max(1, Base + Stance + SightlineOrWeapon + Utility + Trade)`.
   - **Exploding 6s:** Roll `FinalDice` d6s. Any die rolling `6` rolls again and adds to that die's total, chaining on consecutive `6`s up to **5 chains** (`max 6 dice = 36` per die).
   - **Clash Winner:** Highest **single die total** wins. Exact ties re-roll up to **10 times**; if still tied, the defender wins.
   - **Sniper Collateral:** If the winner used a `Sniper` (without Quick-Switch) and their winning die total is **`11+`**, an additional living enemy in the same node is eliminated immediately (`+$300` kill bonus).
8. **Bomb Plant, Defuse & Timer:**
   - Uncontested `PlantBomb` (or surviving/winning zone clash) plants the bomb (`3`-turn timer, `+$800` to Attackers).
   - Uncontested `DefuseBomb` (or surviving/winning zone clash) defuses the bomb immediately.
   - If the bomb was already planted prior to this turn, decrement the timer by `1`. At `0`, the bomb detonates.

### Step 5: Round End Priority
1. Bomb Defused -> **Defenders win** (`BombDefused`)
2. Bomb Detonated -> **Attackers win** (`BombDetonated`)
3. All Defenders eliminated -> **Attackers win** (`DefendersEliminated`)
4. All Attackers eliminated (and bomb NOT planted) -> **Defenders win** (`AttackersEliminated`)
5. Turn 8 complete (and bomb NOT planted) -> **Defenders win** (`TimeExpired`)

*(Note: If the bomb is planted and all Attackers die, Defenders must still defuse before the 3-turn bomb timer hits 0.)*
