# Diamond Crush — working list

The live list of what is open. If this and `GameExplanation.md` disagree, trust this file. Finished
work is in **Done** at the bottom, one line each; the detail is in `GameExplanation.md`.

Legend: `[ ]` open · `[x]` done · **(owner)** = the owner's to do or decide · **(backend)** = waiting
on the backend team · **(art)** = waiting on the art team.

**This project is Aladdin's Treasure's client (SL-AT) being converted to Diamond Crush (SL-DCR)**, a
6 × 6 cascading match game. **The base game's code is converted and its board is in the scene**; the
free games are still AT's, deferred until the base game works (owner). Docs: `GameExplanation.md`
(how it works), `FreeGames.md` (the free games), this file (what is open).

---

## Next up

- [ ] **(owner) Decide: a free-games trigger while testing the base game.** A trigger still runs
      AT's free-games flow (`GameManager.PlayFreeGamesTrigger`), which expects AT's reels and frames
      and will misbehave. Hold the trigger back in the client for now, lower the Bonus weight on the
      backend, or just avoid it?
- [ ] **(owner) Fix the symbol sprites on the `GridView`** — **id 11 ShatteringWild is a missing
      reference** (`shellter shield.png` is gone; use `Wilds/star shine change Artboard 1400.png`, the
      same picture, as the rules page does); **id 1 PinkHexagon** shows `pink gem` (octagonal) — the
      new `pink hexagon   Artboard 1400.png`. `BoardSetup`'s pre-fill paths are out of date the same
      way: updating them (offered) lets "Set symbol sprites" fix both.
- [ ] **(owner) The meter in the scene** — a `MeterView` with its **12 `sections`, bottom first**,
      each a Filled image (vertical, origin bottom) and a value label, and `valueDisplay`; perhaps on
      `SlotBG/LeftScoreTree`. Then `GameManager.meterView`. Without it the game plays with no meter.
- [ ] **(owner) The first playtest** — play (with or without the meter), check there is no
      `[InitDataConverter]` error on connecting, and send the console log.

## The base game

**Decisions (owner):**
- [ ] **A running win** during the screens? The server sends no running figure and the rule is
      "never sum" (Sweet Bonanza summed the steps' wins client-side).
- [ ] **Turbo and Quick Spin** — one quick pace for both (as now), or should Quick Spin also slam every
      game?
- [ ] **`fallStyle`** — Together or Survivors First (both built, `GridView`).
- [ ] **Tune** the buffer size (6 per column now) and the spin's speed and times.
- [ ] **The symbol info card** (tap a symbol) — keep it (it needs a tap handler for the new board) or
      drop it. If kept, its scatter text ("3 or more Bonus symbols…") needs 4 destroyed.

**Code:**
- [ ] **The old paytable texts** — `UIManager.paytableTexts` still names AT's 7 old paytable texts (not
      on the new rules page) and logs a warning for each at start-up and on every bet change: empty
      the list (owner, scene) or stop the code filling it. The line-count label (243 / "0 LINES")
      goes too — Diamond Crush pays through the meter.

**Scene (owner):**
- [ ] **`glassEffectFrames`** on the `GridView` — the burst (art, below). Without it, destroyed symbols
      pop and shrink with no burst.
- [ ] **`CellView.prefab`'s `multiplierText`** shows x10 / x100: its font needs an "x" at sprite 11,
      or no sprite asset (`BoardSetup`'s Check reports it).
- [ ] **The mock vs the scene:** no "0 LINES" under the bet, no "99 ms", a chevron menu button (the
      scene has a hamburger).
- [ ] **The rules page's text** (`InfoPageObject`): the watermark tile says "PURPLE WATERMARK", the
      text says PINK (as do the server and the code); typos — "orvertically", "substiture",
      "affeceted", "behavios", "PERSISTINGWILD"; no space after full stops where lines join; the Free
      Games section repeats the wild-reels and wild-for lines from the top; no mention of the 100-game
      cap. Older games' leftovers on the info side: "27 WAYS TO WIN", the Guide panel
      (`GuidepageObject`) and `Graphics/InfoSlides`.
- [ ] **`BigWinAmount`: font, size and position** — it sits at y −100; AT's Spine panel is at about
      y −230.
- [ ] **Jackpots in landscape** (unverified since Wild Jokers) — `jackpotButtons` may still list the
      portrait buttons; the landscape ones are `LandScapeObj/PotentialPayouts/Left|Right/…Button`, and
      the four `…JackpotText` fields exist only as portrait.

**The board in the scene** was built on 2026-12-15 with **`Tools > SL-DCR > Board Setup`**
(`Scripts/Editor/BoardSetup.cs`, local — `Scripts/Editor` is gitignored), placed from the owner's
1920 × 1080 mock: the frame's inside 1039 × 757 at (235.5, 40.5) from the canvas centre, cells
159 × 121 apart at 110 × 110 (the prefab's symbol image the same). To rebuild: delete `DCR Board` and
`DCR Animation Layer`, then Build. Its **Check** lists what is missing without changing anything. AT's
reel board (`SlotShed/SlotMask`) stays off; its `SlotView` component stays until "Remove AT's code"
(the old free games and the symbol card still call it).

## Animations — the screen's look

What the owner described (2026-12-19), in `GameExplanation.md` §5, "How a screen should look". Today
the code pulses each pay phase at once, shows watermarks at the screen's end as tinted overlays, and
has no spread, lightning or shake. The data supports all of the new look.

- [ ] **The sequence:** the groups glow **one group at a time** (the glow played with
      `ImageAnimation`), then **all burst together**; the groups' total pops up **over the board's
      centre** (like the win announcement); then **the wilds burst one after another**, each wild
      together with its pattern — **Unstable (pink)** the 8 around it at once, **Shattering (blue)**
      its row and column **spreading outward, ~0.2 s per step**, **Shocking (green)** green
      **lightning** along its diagonals, then all at once. Every wild **shakes** (in code) while it
      waits.
- [ ] **A wild pair and its watermark** (the Pink pair, seen in the reference video): at the screen's
      start an **"EXPLODE" tile over both wilds** and a pink box behind the pink one; **as the pink
      wild bursts**, a pink box with a bomb on each cell of its area; at the screen's end the bombs
      fade with the numbers, the boxes stay through the fall; on the next screen their gems burst,
      then the boxes fade.
- [ ] **(owner) decide:** how long the total stays; the Pink watermark's bursts; the Persisting Wild's
      burst (it has the Unstable pattern — the pink look?) and two like wilds turning into it; the glow's frames — one per symbol or one
      for all; the "numbers" in the reference video (each burst gem's value on its cell, or totals?).
      Not seen yet: the **Green and Blue pairs**' tiles and marks (by the rules page's tiles, "WILD"
      and "10X"). Later: a total per wild burst (owner — ask again).
- [ ] **A cell under two watermarks is drawn striped in both colours** (the rules page); today the
      colours just overlap.
- [ ] **(art)** the glow, the burst (`glassEffectFrames`), the green lightning, the "EXPLODE" tile, the
      pink box (the bomb exists: `Wilds/bombArtboard 1400.png`), the Green and Blue pairs' looks.
- [ ] **The code** (`GridView` / `CellView`), once the above are answered.

## The free games

All of it in **`FreeGames.md`**: the owner's description (2026-12-19), the data for each moment, 11
decisions, AT's reusable pieces, the art and audio list. Deferred until the base game works.

**Where it stands (2026-12-21):**
- **Done — the data.** The init's free-games settings (`freeGamesEnabled`, `freeGamesMinBonus`, the
  award table, +5 per Bonus above 7) and each result's `freeGames` block (`triggered`, `awarded`,
  `total`, `played`, `remaining`, `totalWin`, `inFreeGames`), `isFreeGame` and `bonusDestroyed` per
  game and per screen are bound (`GameDataModels`). Counting the burst penguin cells matches the
  server's `bonusDestroyed` exactly (log 2). A free game's cascade goes through the same screen code
  as the base game's (untested).
- **Runs, but is AT's — `GameManager`, "Free Games" region** (`PlayFreeGamesTrigger` /
  `PlayFreeGame` / `PlayFreeGamesEnd`, never play-tested). Reusable as is: the balance hold, the
  autoplay park, the button lock, the win box's count-up, the end check against the server's total.
  Reusable restyled: "N FREE GAMES" and CONGRATULATIONS / COLLECT (`FeaturePopupView`), the
  transition and the REMAINING panel (`FreeGameView`). **Does not fit:** it waits for a START press
  (the owner wants the games to start on their own); it calls `SlotView` (AT's reels, switched off) —
  `LoopSymbolCells`, and `RestoreBoard` at the end puts back AT's triggering board, not the grid's;
  AT's frames and end-prize steps (empty data, so they skip — remove); a FEATURE COMPLETE hold and a
  per-game big-win check that the owner's description doesn't have.
- **Not built:** everything on screen — the items below and the art.

- [ ] **The Bonus tree** — right of the board: 3 blank spots, then 8, 10, 15, 20 and a top spot (+5),
      the labels from the init's award table; the penguins fly to it as they burst, it fills with
      blue, and drains when the free games begin. A small view like `MeterView`.
- [ ] **The free games themselves** — the start ("N / Free Games Awarded", the "N FREE SPINS
      REMAINING" board on the left), the games playing on their own, retriggers, "You Are Awesome!"
      / Total Win / TAKE with the balance held until then; reworking AT's flow (above) to it.
- [ ] **(art / audio)** the list in `FreeGames.md`.
- [ ] **If AT's full-screen transition is reused** (for the background change): `FreeGamesTransition`
      must draw under the bottom and top bars and over CONGRATULATIONS; today it is the last child of
      `SlotBG/FreeGames`, so `FeaturePopupView` draws over it.

## Rules to settle (owner / backend)

- [ ] **The meter's display** — the value at bet 1 or the amount at the current bet (`meterBet`)?
      Both are built (`MeterView.valueDisplay`; default: bet 1). The mock labels the tree 0.02 … 1.00
      (bet 1); the rules page says the values "have already been multiplied by the bet multiplier"
      (the current bet). And past slice 204 the meter stays full while symbols keep paying: show
      anything for it?
- [ ] **(backend / owner) The pay order: the rules page vs the server** — the page says top to bottom,
      multiplied symbols after the rest, wilds top to bottom; the server pays groups from the bottom
      row up, multiplied symbols in their turn, wilds bottom row first. The order decides each
      symbol's meter slice, so the wins differ. Fix the page or the server (`GameExplanation.md`, "The
      rules page"). The client follows the server either way.
- [ ] **The board after the cascade limit** — a game's 30th refill's screen destroys cells that are
      never refilled (log 2: 18). Leave the holes, or show the last screen as it was?
- [ ] **Platform jackpot** — the init sends the four tiers' values, already shown
      (`UIManager.UpdateJackpotDisplay`). Same buttons and overlay as AT?

## Backend

- [ ] **(owner) Put the backend's settings back** after the captures: the reel weights, and the
      free-games cap (set to 10 for log 2; the game's is 100).
- [ ] **(owner) Two small captures, any time** — one spin at a higher bet index (does `meterBet`
      follow the bet?), and a `game:init` sent mid-round (reload the page during free games: does it
      carry the round's state?). Save the log to a file, send the path.
- [ ] **`gameData.matrix` `{x, y}`** — x = columns, y = rows? Both are 6, so no capture can tell.
- [ ] (nice to have) A Persisting Wild hit by another wild's explosion; `paysOnMeter` false; a wild
      leaving without exploding — if they can happen at all.

## Known and deferred (owner, 2026-12-10)

Both sit in `SocketIOManager` (protected). Left as they are; not part of making the base game work.

- **A failed spin** — a `result` with `success: false` (and no `steps`) is dropped by the result
  filter and only logged, so the game waits on it: the columns keep spinning. Never captured.
- **The player leaving mid-game** — reloading or reconnecting during a round (free games included)
  is not handled; whether Diamond Crush's init carries the round's state is the open capture above.

## Last: remove AT's code

- [ ] **Remove AT-only code** once the free games are Diamond Crush's: `SlotView`'s reels,
      `FramesView`, the frames / orbs flow, the ways-win walk, the BlueOrb anticipation, the end orbs'
      Spine fields, AT's idle `GameConfig` fields (file deletions by the owner, last).
- [ ] **Names, as code is touched:** comments citing the deleted `ATFreeGamesBonus.md` (`GameDataModels`,
      `GameManager`, `SlotView`, `FramesView`, `FreeGameView`, `FeaturePopupView`, `UIManager`) —
      rewrite, keeping the lesson; `AudioManager`'s header "Audio Clips - Aladdin's Treasure";
      `GameManager`'s "Free Games Timings (ATFreeGamesBonus.md)"; `Tools > SL-AT > …` in comments.
- [ ] **Number fonts** — Diamond Crush's digit sheets each need their glyph table
      (`SpriteGlyphTable.md`; its measuring script is Windows-only — needs a macOS route).
- [ ] **(owner) Optional cleanup:** `BG/BlackFlim`, the `WheelSpin` audio object,
      `SlotObject/SpinWinAnimation`, Wild Jokers' leftovers (`Audio/WildJokers`,
      `Graphics/Animations/WildJokers`, `MYSTERY RESPIN.png`), the `GoldenDynasty` / `WildJokers` font
      sprites, `MainCanvas/TestText (TMP)`, the 90 empty `ImageAnimation` components on cell strips
      and reel icons; then AT's assets once Diamond Crush's replace them.

## Later

- [ ] **Split `GameManager` by feature with partial-class files** (owner: not now) —
      `Managers/GameManager.FreeGames.cs`, …, each `public partial class GameManager`. Still one
      component, no new wiring; the owner creates the empty files.

---

## Done

- [x] **2026-12-19 — The look described** by the owner: a screen's sequence, each wild's burst, a Pink
      pair from the reference video (`GameExplanation.md` §5), and the free games (`FreeGames.md`).
- [x] **2026-12-17 — The rules page read** (`GameExplanation.md`, "The rules page"): agrees with the
      server except the pay order and the cap.
- [x] **2026-12-15 — The board built in the scene** with `BoardSetup`, from the owner's mock; checked
      in the saved scene.
- [x] **2026-12-10 — The board reworked to the owner's layout** (`GridView`, `CellView`): fixed items
      wired by hand with a buffer per column, a separate animation layer, the size from the init, the
      spin streaming filler from SPIN, both fall styles. Checked over log 2 with buffers of 6–16.
- [x] **2026-12-10 — Wilds, watermarks, the Persisting Wild** on the board: watermarks on a layer of
      board positions, ×10 / ×100, an optional blast per wild kind, empty explosions, the Persisting
      turn. Checked over log 2's 248 screens.
- [x] **2026-12-10 — The meter** (`MeterView`): 12 sections lit from the server's slices as each pay
      phase bursts. Checked over log 2's 1 042 pay phases.
- [x] **2026-12-09 — The spin logic** (`GameManager`): wait for the result, the board, every screen;
      STOP slams; the win box gets `grandTotalWin`.
- [x] **2026-12-09 — The board ported from Sweet Bonanza** (`GridView` / `CellView`), then reworked
      (above).
- [x] **2026-12-09 — The backend bound** (`GameDataModels`): the `game:init` and the `result`; and three
      agreed `SocketIOManager` changes — the result filter (`"steps":`), the opening board (no wilds,
      no Bonus, no ready-made group), one-line result logs. All 23 results of log 2 checked.
- [x] **2026-12-04 / 07 — The backend captured and documented** (`GameExplanation.md` §3): the
      `game:init`, four mock spins and two logs (27 results, two full free-games rounds), every field
      seen, every screen checked by script.
- [x] **2026-12-04 — The docs rewritten for Diamond Crush** and versioned; the retired AT / Wild
      Jokers docs since deleted (owner).
