# Diamond Crush — the free games

The free games feature: how it plays (the rules), how it looks (the owner's description,
2026-12-19), what the server sends for each moment, and what Aladdin's Treasure's code already has.
**The data is bound; nothing on screen is built.** A trigger today runs Aladdin's Treasure's flow,
which doesn't fit (below, and `ToDo.md`, "The free games" → "Where it stands"). The base game comes
first (owner). The rules in full, with the captures that confirm them, are in `GameExplanation.md`
("The game" → "Free games", and "The rules page").

---

## The rules, in short

- **4 or more Bonus (the penguin, id 9) destroyed in one game** trigger the free games. Destroyed in a
  group or by an explosion both count; a Bonus that only lands doesn't. Wilds standing in for a Bonus,
  and non-Bonus symbols on a Green watermark, don't count.
- **4 → 8 games, 5 → 10, 6 → 15, 7 → 20, +5 for every Bonus after 7** (the init's award table).
- **One trigger's games are capped at 100**, retriggers included (the server's; the rules page
  doesn't say so).
- Free games use **another reel set**, cost nothing, and **pay at the triggering game's bet**. Each is
  a whole game: its own cascades, and its meter starts again from the bottom.
- **4+ Bonus in a free game add games** the same way, to those remaining.

---

## How it looks (the owner's description, 2026-12-19)

### During the triggering game — the penguins fly to the tree

1. A Bonus about to burst **pulses first**, like every other symbol in the base game.
2. It then **spins about its vertical (y) axis** (owner: "I think").
3. Then it **floats over to the tree on the right** of the board.
4. The tree has **7 main spots and one spot on top**. Each penguin takes the next spot and **replaces
   what is printed there** (blank, or the label); **the tree fills with blue** as the penguins fill
   it. **From the 8th on, each penguin flies to the top spot and disappears** (owner, 2026-12-19).
5. **The cascade waits for the penguins**: the next screen's fall starts once the flight has landed
   (owner, 2026-12-19).

The spots, bottom to top (the mock's labels):

| Spot | Penguins | Label | Games |
|---|---|---|---|
| 1–3 | 1st – 3rd | (blank) | — |
| 4 | 4th | 8 | 8 |
| 5 | 5th | 10 | 10 |
| 6 | 6th | 15 | 15 |
| 7 | 7th | 20 | 20 |
| top | 8th and every one after | +5 | +5 each |

The labels should come from the init's award table (`freeGamesAwards`, `freeGamesExtraPerBonus`), not
be typed into the scene, so a backend change carries through.

### The start

6. **The free games begin once the triggering game is over**: its last cascade has ended and all its
   gems have burst.
7. **The penguins disappear from the tree**, and the **blue drains down** to the tree's base (empty).
8. **Text appears on the board: "8" / "Free Games Awarded"** — the number of games won. **It shrinks
   back down before the free games begin** (owner, 2026-12-19).
9. **On the left of the board, above the animated penguin, a small board fades in: "8 FREE SPINS
   REMAINING".** It is **the only count** of the games remaining.

### The free games

10. **The free games spin on their own** — no SPIN press, no START (owner, 2026-12-19). The left
    board's count **drops as each free game starts**.
11. **The penguins fly to the tree in the free games too** (owner, 2026-12-19), and **the tree starts
    empty each free game**.
12. **A retrigger** (4+ penguins in one free game) **looks like the trigger** — the penguins fill the
    tree, then disappear and the blue drains, and "N / Free Games Awarded" appears and shrinks away —
    **except the left board doesn't fade in again: N is added to its count** (owner, 2026-12-19; no
    reference art for it).

### The end

13. After the last free game, **a popup: "You Are Awesome!" / the amount / "Total Win"**, with a
    **TAKE** button.
14. **The balance is credited only when the player presses TAKE.** The amount is the server's
    `totalFreeGamesWin` as sent — the triggering game's own win is not added (owner, 2026-12-19).
15. Then **the board on the left fades away** (and the popup closes), and the base game returns.

### As built (2026-12-24, from the free-games reference, measured frame by frame)

- **Trigger:** the tree empties (penguins vanish, the blue drains). 0.33 s on, "N / Free Games
  Awarded" grows from tiny to full (~0.22 s, even speed) as **the board's wash** comes on: the
  board's own background over the gems at ~65% (built as a copy of the frame image, so the frame
  looks unchanged). The left board fades in once the text is up (~0.3 s). The text holds ~3.5 s,
  then shrinks away (~0.2 s) as the wash goes. The first game starts 0.5 s later (the reference waits
  for START here).
- **Games:** the count drops as each starts. Each plays as a base game; the win box runs from 0
  across the round (the reference starts it at the triggering win — owner: not included). ~0.6 s
  between games.
- **End:** the button turns to TAKE ~0.35 s after the last game; "You Are / Awesome! / total / Total
  Win" grows in with the wash (~0.4 s); the tree empties. The left board stays (0). On TAKE: the
  balance takes the pay, the win box shows GOOD LUCK!, the button SPIN; the text, the wash and the
  left board fade out together (~0.4 s). The last free game's board stays.
- **The texts' look** (placeholders): yellow "8" and total, pink "Free Games Awarded", green "You
  Are" and "Total Win", pale yellow "Awesome!" — each with a dark outline in its colour and a cyan
  outer glow, as the phase total.

---

## What the server sends for each moment

Field names are the wire's (`GameExplanation.md` §3); `SpinResult.freeGames` (`FreeGamesData`) carries
them on the client.

| Moment | Data | Notes |
|---|---|---|
| A penguin bursts | a destroyed cell with `symbolId` 9, in each screen's `destroyed` / `paySteps`, in pay order | **Checked on log 2: counting these cells gives exactly `bonusDestroyed`**, per screen and per game (23 games, 0 differences). So the tree can take one penguin per burst cell, in pay order, and end on the server's count. One screen burst 8 at once, and one game 30 (log 2 ran with raised Bonus weights) — several penguins fly together, and the top spot takes many |
| The tree's count | `payload.bonusDestroyed` at the end of the game | the check figure |
| A trigger | `freeGames.triggered` true on the game that awarded games | absent on other base games. `triggered` means "games were awarded", not "4+ Bonus destroyed": with the cap reached, 4+ Bonus award 0 and `triggered` is false |
| "N Free Games Awarded" | `freeGames.awarded` | **after the cap**, so it can be fewer than the tree's label (log 2, cap set to 10: 30 Bonus, 10 awarded) |
| "N FREE SPINS REMAINING" (the left board) | `freeGames.remaining` | also `total` (all awarded this round) and `played`. The count for the game being played: `remaining` arrives with that game's result — show it when the game starts, or when it ends (open, below) |
| A free game | `payload.isFreeGame` true; `totalBetAmount` 0; `meterBet` = the triggering game's bet | the client sends the same `SPIN` request; the server knows it is a free game |
| A retrigger | `freeGames.triggered` true, `awarded` > 0 on a free game | `remaining` already includes the new games |
| The last free game | `freeGames.inFreeGames` false, `remaining` 0 | there is no "completed" flag |
| "Total Win" | `freeGames.totalFreeGamesWin` | the free games' wins only — the triggering game's own win is not in it, and is not added (owner) |
| The balance | `player.balance` | **the server has already paid each free game when it answers.** Showing it only after TAKE means holding the displayed balance through the round, as AT does (`GameManager.DisplayBalance` / `balanceHeld`) |

---

## What Aladdin's Treasure's code already has

AT's Free Games Bonus is built and wired (never play-tested end to end). `GameExplanation.md` §6 has
the full map. For Diamond Crush:

| Need | AT's piece | Fit |
|---|---|---|
| The round's flow: trigger → games → end | `GameManager.PlayFreeGamesTrigger` / `PlayFreeGame` / `PlayFreeGamesEnd` | the pattern; the content changes (no orbs, no frames) |
| Balance shown only after TAKE | `DisplayBalance` / `balanceHeld` | as is |
| Free games playing on their own | AT's free games start each game by themselves after the START press | drop the START press (owner) |
| Autoplay parked during the round | `SuspendAutoPlayForFeature` / `ResumeAutoPlay` | as is |
| Buttons locked during the round | `UIManager.SetFeatureButtonLock`, `BeginFeatureSession` | as is |
| "N Free Games Awarded" | `FeaturePopupView` ("N FREE GAMES": pop in, hold, pop out) | restyle |
| "You Are Awesome!" + TAKE | `FeaturePopupView` (CONGRATULATIONS: count-up, COLLECT greyed until it ends) | restyle; COLLECT → TAKE |
| "N FREE SPINS REMAINING" | `FreeGameView`'s top panel (REMAINING / LAST SPIN / FEATURE COMPLETE) | moves to the board on the left |
| The win box's count-up | `UIManager.CountWinDisplay` | as is |
| — | `FramesView`, the orbs, the end prizes | **no Diamond Crush counterpart** |

**What doesn't fit in AT's flow** (`GameManager`, "Free Games" region): the START press (drop it);
every `SlotView` call — `LoopSymbolCells`, `SetFreeGamesFiller`, `ClearWinPresentation`, and
`RestoreBoard`, which puts back AT's triggering board instead of the grid's; the frames, Orange hits
and end orbs (no data — remove); the FEATURE COMPLETE hold and the per-game big win (not in the
description above).

**New for Diamond Crush:** the Bonus tree (`BonusTreeView`, built 2026-12-24 — `GameExplanation.md` §5),
the penguin's flight from its cell to the tree (it plays on the tree's own layer, after the board in
the scene, so it is outside the board's mask and over it), the tree's drain, and the left board. The
penguins fly and the fall waits for them, and the flow is built (2026-12-24, "As built" above):
`GameManager`'s "Free Games" region and `FeaturePopupView`, rewritten as Diamond Crush's screens. The
table above is AT's pieces as they were: the balance hold, the autoplay park and the button lock are
kept; the popups, the START press, the transition, `SlotView`, the frames and the orbs are no longer
used.

Every feature view must fall straight through to its callback when something is unwired: a round
must never stall waiting on a callback that cannot fire (`GameExplanation.md` §6).

---

## Decided (owner, 2026-12-19)

1. **The penguins fly to the tree in the free games too.**
2. **The free games spin on their own** — no SPIN, no START.
3. **"N / Free Games Awarded" shrinks away before the free games begin**; **only the left board**
   counts the games remaining.
4. **"Total Win" is the server's `totalFreeGamesWin`**; the triggering game's win is not added.
   Re-confirmed 2026-12-24, although the reference adds it (its win box starts the round at the
   triggering win, 0.68, and "Total Win" shows 2.70 with it).
5. **The cascade waits for the penguins** to land on the tree before the next fall.
6. **The tree starts empty each free game.**
7. **A retrigger looks like the trigger**, except the left board stays and N is added to its count.
8. **The left board's count drops as each free game starts.**
9. **Penguins replace what is printed on their spot**; from the 8th on, each flies to the top spot
   and disappears.
10. **Every figure shown is the server's** — the games awarded (after the cap), the remaining count,
    the total win. The client never works them out, so it can't drift from the backend.
11. **The free games change the background and the music** (what they change to: art / audio, below).
12. **The tree empties as every game starts, the base game too** (owner, 2026-12-24): the penguins
    vanish and the blue drains (the reference: about 1.2 s, top down).
13. **Many penguins at once** (owner, 2026-12-24): as in the reference, each leaves as the one before
    lands (a flight is ~0.3 s), but those flying to the crown 0.1 s apart without waiting, so a burst
    of many doesn't hold the board for long. Quick spin halves the
    tree's timings; STOP doesn't reach the penguins (it is for the landing only, and they fly after it).

## Still needed — art, audio and scene

Nothing here blocks the base game. What the free games need that the project doesn't have yet:

- [ ] **The Bonus tree** (right of the board): the tree with its 8 spots (3 blank, 8, 10, 15, 20, +5)
      and **the blue fill** that rises as it fills and drains at the start — as separate pieces, so
      the fill can be animated.
- [ ] **The flying penguin**: the Bonus symbol spun on its y axis and flown to the tree — the Bonus
      sprite (`Wilds/penguin icon`) may be enough; a spin sequence if the art team makes one.
- [ ] **"N / Free Games Awarded"**: the centre text, with its number font.
- [ ] **"N FREE SPINS REMAINING"**: the small board on the left, above the penguin character.
- [ ] **"You Are Awesome!" / amount / "Total Win"** with a **TAKE** button: the end popup.
- [ ] **The free games' background** and **music**.
