# Diamond Crush — working list

The live list of what is open, grouped by area. If this and `GameExplanation.md` disagree, trust
this file. Finished work is summarised in **Done** at the bottom, one line per item.

Legend: `[ ]` open · `[x]` done · **(owner)** = the owner's to do or decide · **(backend)** = waiting
on the backend team.

**This project is Aladdin's Treasure's client (SL-AT) being converted to Diamond Crush (SL-DCR)**,
a 6 × 6 cascading match game (`GameExplanation.md`, "The game"). The code is still AT's, unchanged.
The docs come first (2026-12-04).

---

## Next up

- [ ] **(owner) Put the backend's settings back** after the captures: the reel weights, and the
      free-games cap (set to 10 for log 2; the game's is 100).
- [ ] **(owner) Two small captures, any time** — one spin at a higher bet index (does `meterBet`
      follow the bet?), and a `game:init` sent mid-round (reload the page during free games: does it
      carry the round's state?). Same as before: save the log to a file, send the path.
- [ ] **(owner) Describe the game** — how it looks and plays: a cascade step, the meter, the wilds,
      watermarks, the Persisting Wild, the free games. The rules are confirmed by the spins
      (`GameExplanation.md`, "The game"); the description is for the look.
- [ ] **(owner) Delete the retired docs**, with their `.meta`: `Docs/ATFreeGamesBonus.md`,
      `Docs/BonusFreeSpins.md`. What still matters is in `GameExplanation.md` §6. (`SpriteGlyphTable.md`
      stays — needed for Diamond Crush's number fonts.)

## Backend

- [ ] **`gameData.matrix` `{x, y}`** — x = columns, y = rows? Both are 6, so no capture can tell (if
      the board is ever not square, it matters).
- [ ] (nice to have) A Persisting Wild hit by another wild's explosion; `paysOnMeter` false or a wild
      leaving without exploding, if they can happen at all.

## Rules to settle (owner / backend)

- [ ] **Platform jackpot** — the init sends the four tiers' values (mini / minor / major / grand, as
      strings), already shown by `UIManager.UpdateJackpotDisplay`. Same buttons and overlay as AT?
- [ ] **The meter's display** — `displayValueAtReferenceBet` (the value at bet 1) or the amount at the
      current bet (`meterBet`)? And past slice 204 — the meter is full, but symbols keep paying.
- [ ] **The board after the cascade limit** — when a game hits 30 refills, its last screen destroys
      cells that are never refilled (log 2: 18). Leave the holes, or show the last screen as it was?

## Conversion (code) — order to agree with the owner

Following `GameExplanation.md` §13. Nothing started.
- [ ] Bind the `game:init` (`GameDataModels`, `GameConfig`; shape in `GameExplanation.md` §3):
      6 × 6 from `matrix`, 14 symbols by `type` (cross-checked against the feature blocks' ids), the
      meter, wilds, wild pairs, watermarks, `maxCascades`, `minGroupSize`, free-games awards. The bet
      multiplier is 1 (confirmed by spin 1): drop AT's `creditDivisor` fallback of 50 (it would show
      25.00 at the lowest bet).
      Today's converter loads this init but gets every figure wrong (§3 lists how).
- [ ] Bind the `result` (shape in `GameExplanation.md` §3): the top-level `matrix` is the **first**
      screen, not the final board; `steps[]` with groups, pay steps (destroyed cells with their meter
      slice and win), explosions, `matrixAfterCascade` and `refill` per column; the end meter and
      `bonusDestroyed`; `meterBet`; the watermarks (`activeWatermarks` / `newWatermarks`),
      `wildPairs`, `transformedToPersisting`, a cell's `watermarks` / `multiplier`; the `freeGames`
      block (the round ends when `inFreeGames` turns false). A loss is one step with every list
      empty. Every shape is known.
- [ ] The board: a 6 × 6 grid in `SlotView` (or a new view), drop, destroy, fall and refill.
- [ ] The cascade in the round (`GameManager`, between landing and `PresentSpinOutcome` — §4).
- [ ] The meter view.
- [ ] Wild explosions, watermarks, the Persisting Wild.
- [ ] Diamond Crush's free games, reusing AT's plumbing where it fits (§6).
- [ ] Remove AT-only code: `FramesView`, the frames / orbs flow, the ways-win walk, the BlueOrb
      anticipation, the end orbs' Spine fields.
- [ ] **(protected — ask first)** `SocketIOManager.GenerateRandomMatrix` — the opening board must be
      6 × 6 and must not show the wilds / Bonus (it keeps only the Wild and `scatterSymbolId` off today).
- [ ] Info page: paytable texts (`UIManager.paytableTexts`, wired for AT's 7 rows), "27 WAYS TO
      WIN", the line-count label (243) — Diamond Crush pays through the meter.
- [ ] **Number fonts** — Diamond Crush's digit sheets each need their glyph table set up
      (`SpriteGlyphTable.md`). Its measuring script is Windows PowerShell (System.Drawing); this
      machine is macOS, so it needs a macOS route (e.g. a Python / Pillow equivalent) when the time comes.
- [ ] `SymbolInfoCard`'s scatter text ("3 or more Bonus symbols…") — Diamond Crush needs 4 destroyed.

## Names (SL-AT → SL-DCR, as code is touched)

- [ ] Code comments citing `ATFreeGamesBonus.md` §… (`GameDataModels`, `GameManager`, `SlotView`,
      `FramesView`, `FreeGameView`, `FeaturePopupView`, `UIManager`) — rewrite as each part is
      converted, keeping the lesson (`GameExplanation.md` §9).
- [ ] `AudioManager`'s header "Audio Clips - Aladdin's Treasure"; `GameManager`'s header "Free Games
      Timings (ATFreeGamesBonus.md)"; `Tools > SL-AT > …` in `SlotView` / `FramesView` comments and
      a tooltip (the editor scripts are gone).

## Carried over from Aladdin's Treasure (still relevant to reused parts)

- [ ] **A failed `result` (`success: false`)** is only logged — the reels spin forever. Surface it.
- [ ] **(owner, later) `BigWinAmount`: font, size and position** — if the big-win popup is reused: it
      sits at y −100; AT's Spine panel is at about y −230.
- [ ] **(later) `FreeGamesTransition`'s draw order** — if the transition is reused: the bottom and top
      bars must draw over it; CONGRATULATIONS must not. Today it is the last child of
      `SlotBG/FreeGames`, so `FeaturePopupView` draws over it.
- [ ] **Jackpots in landscape** (unverified since Wild Jokers) — `jackpotButtons` may still list the
      portrait buttons; the landscape ones are `LandScapeObj/PotentialPayouts/Left|Right/…Button`,
      and the four `…JackpotText` fields exist only as portrait.
- [ ] **Reconnecting mid-feature** — never handled; the init carried no round state in AT.
- [ ] **(owner) Optional cleanup:** `BG/BlackFlim`, the `WheelSpin` audio object,
      `SlotObject/SpinWinAnimation` (+ `SpinWinText`, never switched on), WJ's leftovers
      (`Audio/WildJokers`, `Graphics/Animations/WildJokers`, `MYSTERY RESPIN.png`), the
      `GoldenDynasty` / `WildJokers` font sprites, `MainCanvas/TestText (TMP)`. Then AT's assets once
      Diamond Crush's replace them.

---

## Done

- [x] **2026-12-07 — Log 2 documented** (`GameExplanation.md` §3): 23 results, two full free-games
      rounds and the base games after them, 248 screens checked by script, no mismatch. Settled: how a
      round ends (`inFreeGames` false, `remaining` 0; `totalFreeGamesWin` = the round's total;
      `grandTotalWin` stays per game); the cascade limit (`maxCascadesReached`, last screen not
      refilled); a Persisting Wild in no group explodes, is paid and leaves; two watermark colours on
      one cell both apply; `jackpot:sync` comes now and then. Log 2 ran with the cap at 10 (owner): each
      trigger awarded 10, and a capped retrigger shows `triggered` false.
- [x] **2026-12-07 — The log documented** (`GameExplanation.md` §3, "The game"): a loss, a
      free-games trigger and two free games, played with raised weights; all 31 screens checked by
      script, no mismatch. Settled: every `[]` field's shape; the `freeGames` block; watermarks (one
      screen, by position, Pink's pay step, Green as wild, Blue ×10); pairs (side by side, left to
      right, a wild in one pair); the Persisting Wild (made in place, falls, leaves from the bottom
      row, paid); ×10 / ×100; all 12 meter sections and the overflow; the meter resetting per free
      game, which pays at the trigger's bet; retriggers and the 100-game cap; wilds standing in for
      the Bonus / Premium10X; an idle wild caught by an explosion is destroyed, not exploded.
- [x] **2026-12-04 — Mock spins 2–4 documented** (`GameExplanation.md` §3, "The game"), back to back,
      all checked by script: **the meter resets every spin**; a loss is one step; the Unstable and
      Shattering Wilds' patterns; wilds count toward a group, chain groups and join several; activated
      wilds immune; a wild in no group does nothing; wilds' steps bottom row first; a landed Bonus
      doesn't count; sections 1–4 confirmed.
- [x] **2026-12-04 — Mock spin 1 documented** (`GameExplanation.md` §3, "The game"): the `result`
      shape (a list of screens), the fall and refill rule, pay order per cell, the meter across a spin,
      all checked by script. **Total bet = the bet** (balance 6457.93 → 6457.97 = − 0.50 + 0.54). A
      wild in a group pays when spent; a Bonus destroyed by an explosion counts.
- [x] **2026-12-04 — `game:init` captured and documented** (`GameExplanation.md` §3, and the rules'
      source table in "The game"): its shape, what it doesn't send, and what today's converter makes
      of it. Not bound. `SpriteGlyphTable.md` kept (its asset paths now `SL-DCR`).
- [x] **2026-12-04 — Docs rewritten for Diamond Crush:** `GameExplanation.md` (the game from the
      config, the code as it stands marked AT where AT-specific, macOS build check, Wild Jokers
      history cut) and this list (AT's and WJ's lists dropped; what still applies carried over).
- [x] **2026-12-04 — Docs versioned:** `.gitignore` no longer ignores `Scripts/Docs`; its `.claude`
      and `Editor` rules point at `Assets/SL-DCR`.
- [x] **Before the copy (AT):** the big-win threshold is back to 10 in the scene; the info page's
      `paytableTexts` are wired.

---

## Later

- [ ] **Split `GameManager` by feature with partial-class files** (owner: not now). Each feature's
      controller code in its own file (`Managers/GameManager.FreeGames.cs`, …), each
      `public partial class GameManager { … }`. Still one component: no new wiring. The owner creates
      the empty files; Unity's template must be emptied first.
