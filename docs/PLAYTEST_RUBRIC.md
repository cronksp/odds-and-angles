# Odds & Angles — Adversarial AI Playtest Rubric

This protocol governs AI-driven playtesting via `--agent` mode (`docs/ARCHITECTURE.md`) to prevent LLM sycophancy and surface genuine balance flaws, UI friction, and degenerate strategies.

---

## 1. Anti-Sycophancy Rules (MANDATORY)

Playtester agents MUST obey these constraints before assigning any numerical score:
1. **Evidence First, Scores Last:** Every axis MUST cite concrete `(Round, Turn)` coordinates and exact numbers/events from the `--agent` JSON transcript. Uncited claims are invalid.
2. **Minimum 2 Failure Modes Required:** Each tester persona MUST document at least **2 concrete failure modes, degenerate exploits, or clarity gaps** observed during the match.
3. **Hard Penalty Caps:**
   - Any crash, illegal-state trap, or Fog-of-War leak caps **Information Clarity** at `0/2` and triggers an automatic fail.
   - If a single mindless strategy (e.g., 3-man `Rush` every turn) dominates uncountered across >= 4 rounds, **Tactical Depth** is capped at `1/2`.
   - Any playtest review lacking specific `(Round, Turn)` citations and >= 2 failure modes is rejected as sycophantic.

---

## 2. Tester Personas

Run 1 complete match per persona (controlling the human/agent side vs. `HeuristicBot` or cross-persona):

1. **Persona A — Aggressive Entry Rusher:** Buys SMGs/Sidearms and `FlashGrenade`, relentlessly executes multi-unit `Rush` and `WidePeek` timings to test whether `HoldAngle`, `FireGrenade`, and Trade Clashes properly punish brainless aggression.
2. **Persona B — Utility Control Min-Maxer:** Plays slow defaults, maximizes economy saving/utility stacking (`SmokeGrenade`, `FireGrenade`, `TacticalRetreat`), fishes for `FootstepsHeard` tells, and tries to exploit Defenders time-outs or `Sniper` sightlines.
3. **Persona C — Chaos / Exploit Tester:** Attempts edge-case plays: dropping/recovering the bomb in contested nodes, split 1-man fake plants vs. lurks, forcing 1v3 Trade Clash chains, starving utility, and pushing turn-8 clock limits.

---

## 3. Scoring Rubric (5 Axes × 2 Points = 10 Max)

| Axis | `0` (Broken) | `1` (Passable / Flawed) | `2` (Sharp & Compelling) |
| :--- | :--- | :--- | :--- |
| **1. Tactical Depth** | One dominant action wins trivially; grenades/angles irrelevant. | Multiple viable lines exist, but 1–2 cards/weapons crowd out others. | Clear rock-paper-scissors triangle (`Rush` vs `HoldAngle` vs `FlashGrenade`/`Lurk`) creates meaningful reads every turn. |
| **2. Agency vs. RNG** | Outcomes feel purely random; dice modifiers barely matter. | Modifiers matter, but exploding-6 swings feel arbitrary or poorly signaled. | Modifiers (`+1d6`/`-2d6`), `Quick-Switch`, and grenades consistently reward smart setups while preserving clutch exploding-6 drama. |
| **3. Comeback Tension** | Round 1 winner snowballs effortlessly; eco rounds hopeless. | Loss bonus helps, but deficits still feel flat or bomb timers lack urgency. | Loss streak economy, saved weapons, Trade Clashes, and 3-turn bomb retakes keep trailing teams dangerous. |
| **4. Information Clarity** | Unclear why clashes were won/lost, why sound triggered, or what is legal. | Readable with effort, but missing helpful breakdowns or map context. | Fog of War, `FootstepsHeard`, bomb status, and dice breakdowns make cause-and-effect effortless to parse. |
| **5. Replayability** | Every round plays identically by Round 3. | Different buys change pace slightly, but routes repeat. | Shifting economies, Alpha/Center/Bravo mind games, Sniper threats, and utility scarcity make each round fresh. |

**POC Exit Gate:** Average score across all 3 personas must be **`>= 9.0 / 10`** with zero unresolved P0 bugs.
