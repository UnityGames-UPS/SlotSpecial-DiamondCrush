# Diamond Crush — working list

The live list of what is open, grouped by area. If this and `GameExplanation.md` disagree, trust
this file. Finished work is summarised in **Done** at the bottom, one line per item.

Legend: `[ ]` open · `[x]` done · **(owner)** = the owner's to do or decide · **(backend)** = waiting
on the backend team.

**This project is Aladdin's Treasure's client (SL-AT) being converted to Diamond Crush (SL-DCR)**,
a 6 × 6 cascading match game (`GameExplanation.md`, "The game"). The conversion began 2026-12-09
(below): **the base game's code is converted and its board is in the scene**; the free games are
still AT's, deferred until the base game works (owner). Docs: `GameExplanation.md`, `FreeGames.md`.

---

## Next up

- [ ] **(owner) Put the backend's settings back** after the captures: the reel weights, and the
      free-games cap (set to 10 for log 2; the game's is 100).
- [ ] **(owner) Two small captures, any time** — one spin at a higher bet index (does `meterBet`
      follow the bet?), and a `game:init` sent mid-round (reload the page during free games: does it
      carry the round's state?). Same as before: save the log to a file, send the path.
- [ ] **(owner) Decide: a free-games trigger while testing the base game.** A trigger still runs
      AT's free-games flow (`GameManager.PlayFreeGamesTrigger`), which expects AT's reels and frames
      and will misbehave. Hold the trigger back in the client for now, lower the Bonus weight on the
      backend, or just avoid it?
- [ ] **The first playtest** (owner) — once the meter is in (or without it): play, send the console
      log.

## Backend

- [ ] **`gameData.matrix` `{x, y}`** — x = columns, y = rows? Both are 6, so no capture can tell (if
      the board is ever not square, it matters).
- [ ] (nice to have) A Persisting Wild hit by another wild's explosion; `paysOnMeter` false or a wild
      leaving without exploding, if they can happen at all.

## Rules to settle (owner / backend)

- [ ] **Platform jackpot** — the init sends the four tiers' values (mini / minor / major / grand, as
      strings), already shown by `UIManager.UpdateJackpotDisplay`. Same buttons and overlay as AT?
- [ ] **The meter's display** — `displayValueAtReferenceBet` (the value at bet 1) or the amount at the
      current bet (`meterBet`)? Both are built: `MeterView.valueDisplay` in the Inspector (default:
      the value at bet 1). The mock (2026-12-15) labels the tree 0.02 (bottom) … 1.00 (top) — the
      value at bet 1; the rules page (2026-12-17) says the meter's values "have already been
      multiplied by the bet multiplier" — the amount at the current bet. They disagree. And past slice 204 — the meter stays full, but symbols keep paying: show
      anything for it?
- [ ] **(backend / owner) The pay order: the rules page vs the server** — the page says symbols
      destroyed together go top to bottom, then left to right, with Premium10X and multiplied symbols
      after the rest (Premium10X on watermarks last), and activated wilds top to bottom; the server
      pays groups from the bottom row up, multiplied symbols in their turn, wilds bottom row first.
      The order decides each symbol's meter slice, so the wins differ. Fix the page or the server
      (`GameExplanation.md`, "The rules page"). The client follows the server either way.
- [ ] **The board after the cascade limit** — when a game hits 30 refills, its last screen destroys
      cells that are never refilled (log 2: 18). Leave the holes, or show the last screen as it was?

## Known and deferred (owner, 2026-12-10)

Both sit in `SocketIOManager` (protected). Known, left as they are for now; not part of making the
base game work.

- **A failed spin** — a `result` with `success: false` (and no `steps`) is dropped by the result
  filter and only logged, so the game waits on it: the columns keep spinning and the round never
  ends. Never captured.
- **The player leaving mid-game** — reloading or reconnecting during a round (free games included)
  is not handled: the init carried no round state in AT, and whether Diamond Crush's does is the
  open capture in "Next up".

## Conversion (code) — the plan

Following `GameExplanation.md` §13. Started 2026-12-09.

**Decided (owner, 2026-12-09):**
- **Bind the data first and accept that the game won't play** in between: once the init is bound
  the config says 6 × 6, and the scene's AT reels (5 × 3) break until the new board exists.
- **The board is ported from Sweet Bonanza** (`SlotBase-SweetBonanza`: `GridView` / `CellView`),
  not rebuilt from `SlotView` — what carries over and what changes in `GameExplanation.md` §13.
- **`SocketIOManager` (protected) — three changes agreed:** the result filter, the opening board,
  the log size (items below). Taken as approved by the owner's answer of 2026-12-09; confirm by name
  if in doubt.

**Scene / editor changes — (owner), all in one pass later** (rules 1 and 3; collected here as the
code needs them; the board part rewritten 2026-12-10 for the fixed layout — `GameExplanation.md` §5).
**`Tools > SL-DCR > Board Setup`** (`Scripts/Editor/BoardSetup.cs`, 2026-12-15; the owner's choice to
let a script do the wiring when run) builds and wires 1–5 and re-saves the prefab (6), sets the
symbol sprites by id, and checks the scene without changing it. The board's place and spacing come
from the owner's mock (1920 × 1080, 2026-12-15; not in the project): the frame's inside 1039 × 757 at
(235.5, 40.5) from the canvas centre, cells 159 × 121 apart at 110 × 110 — the prefab's symbol image
is set to the same (owner's OK). Still by hand: `glassEffectFrames` and other art, the meter (8).
**Built 2026-12-15** and checked in the saved scene: 1–6 done (board on the frame's inside, wiring,
sprites, `GameManager.gridView`, prefab at 110 × 110). Left (2026-12-21): `glassEffectFrames`, the
symbol sprites' fix below ("Symbol sprites on the `GridView`"), the meter (8, 9).
1. **The board:** under `SlotShed`, a board window with a **`RectMask2D`**, and inside it **6
   columns of plain `Image`s** — per column **6 visible items** placed where the rows are, top row
   first, and **a buffer of at least 6** (more: a longer spin; the code places them). A column's
   items under one parent (e.g. a column object).
2. **The animation layer:** above the board, outside its mask — **36 instances of
   `SL-SBZ/Prefabs/CellView.prefab`**, one per cell (the code moves each over its cell). Optional:
   a `Spine` child per slot (`CellView.spineAnimation`), if a symbol ever gets a Spine.
3. **The watermark layer:** an empty RectTransform **before** the board in the hierarchy, so the
   marks draw under the symbols.
4. **A `GridView`** (any object, e.g. the board window) — wire:
   - `boardColumns`: per column, `cells` (the 6 visible items, top first) and `buffer`;
   - `animationColumns`: per column, `slots` (the 6 CellViews, top first);
   - `watermarkLayer`;
   - **`symbolSprites` — 14, by symbol id** (0 BlueDrop … 13 PersistingWild); `glassEffectFrames`;
   - optional: `symbolWinFrames`, `symbolSpines`, `wildBlastFrames` (by wild kind: 0 Unstable,
     1 Shattering, 2 Shocking, 3 Persisting), the three `WatermarkLook` sprites;
   - `fallStyle` (Together / Survivors First), the spin's speeds and times to taste.
5. **`GameManager.gridView`** → that `GridView`. Until then a game plays no board.
6. **Open and save `CellView.prefab`** — drops the unused `bombBurstSprite` (done 2026-12-15 by
   BoardSetup; SBZ's old class name stays in the file's editor label, harmless). Its `multiplierText`
   shows x10 / x100: its font needs an "x" at sprite 11, or no sprite asset (BoardSetup's Check
   reports it).
7. **Hide AT's reel board** (`SlotShed/SlotMask`, already off). Keep the `SlotView` component:
   AT's free-games presentation and the symbol card still call it (items 10, 11).
8. **A meter** (item 8; `GameExplanation.md` §5 "MeterView"): a `MeterView` with its **12
   `sections`, bottom first** — each a Filled image (vertical, origin bottom) and a value label —
   and `valueDisplay`. Perhaps on `SlotBG/LeftScoreTree`.
9. **`GameManager.meterView`** → that `MeterView`. Until then the game plays without a meter.

The console says what is off: if the board's wiring doesn't match the init, `GridView` logs every
problem in one error at load.

**Order:**
1. [x] **(protected, agreed) The result filter** — done 2026-12-09: `OnResultReceived` now lets
       through messages with `"steps":` (was `"id":"ResultData"`, which Diamond Crush's results
       lack, so none reached the game). Not covered: a failed spin (`success` false) with no `steps` —
       never captured — is still dropped, and the reels would spin on.
2. [x] **Bind the `game:init`** — done 2026-12-09 (`GameDataModels`; `GameExplanation.md` §3, "How
       it is bound"): 6 × 6, symbols by `type` (feature ids cross-checked), the meter, wilds, wild
       pairs, watermarks, `maxCascades`, `minGroupSize`, the award table; bet multiplier 1. AT's
       paytable, `creditDivisor`, `features.scatter` / `wild` and frames are gone; AT's
       `GameConfig` fields its code still reads are kept, set idle (item 11 removes them).
       **(owner) check in Unity:** no `[InitDataConverter]` error on connecting.
3. [x] **Bind the `result`** — done 2026-12-09 (`GameDataModels`; `GameExplanation.md` §3, "How it
       is bound"). Owner's choices: SBZ's names, kept in `SpinResult` (the shell keeps reading it),
       rows numbered as the server does (row 0 at the top). Falls read off the data and checked
       against the server's next board; all 23 results of log 2 checked by script, no difference.
4. [x] **(protected, agreed) The opening board** — done 2026-12-09: `GenerateRandomMatrix(config)`,
       6 × 6 from the init, no wilds, no Bonus, no connected group of `minGroupSize` (4); Premium10X
       allowed (`GameExplanation.md` §3, "Connection and auth"). Until the board is ported AT's 5 × 3
       reels refuse it.
5. [x] **(protected, agreed) Shorter result logs** — done 2026-12-09: one line per result
       (`DescribeResult`: game, bet, screens, meter, Bonus, win, balance, free games); a failed
       parse logs the first 300 characters.
6. [x] **The board** — ported 2026-12-09 into **`Managers/GridView.cs`** / **`Managers/CellView.cs`**
       (`GameExplanation.md` §5): size from the init, sprites by symbol id, rows from the top, each
       pay phase in turn, SBZ's fall and refill; SBZ's issues kept; bombs and the Lollipop scatter
       left out. Not driven yet (item 7).
       - [x] **(owner, done 2026-12-15 with BoardSetup) wire it** (rules 1 and 3; the field list in §5): a `GridView` in the scene
             with its container, `RectMask2D`, the cell prefab, the 14 symbol sprites by id, the
             burst frames. The cell prefab's wiring is already back; saving it drops
             `bombBurstSprite`.
       - [ ] **(owner) explain SBZ's landing issue** ("everything disappears, then drops").
       - Watermarks belong to board positions, so they go on a fixed layer of the grid, not in the
         cell (item 9).
7. [x] **The spin logic** — done 2026-12-09 (`GameManager`; `GameExplanation.md` §4): no reels; wait
       for the result, the old board drops out and the first screen in, then every screen; STOP
       slams the board; Turbo and Quick Spin both use the board's quick pace; the win box gets
       `grandTotalWin` at the end; the big win as before. AT's spin durations and line cycle gone.
       Checked by replaying the board's cell bookkeeping over log 2.
       - [x] **(owner, done 2026-12-15 with BoardSetup) wire** `GameManager.gridView` to the scene's `GridView` (with item 6's wiring).
       - [ ] **(owner) decide:** a running win during the screens? Sweet Bonanza sums the steps'
             wins client-side; the rule here is "never sum", and the server sends no running figure.
       - [ ] **(owner) decide:** Turbo and Quick Spin — one quick pace for both (as now), or should
             Quick Spin also slam every game?
8. [x] **The meter view** — done 2026-12-10 (`MeterView`; `GameExplanation.md` §5): 12 sections lit
       from the server's slices as each pay phase bursts (`GridView` calls back), set to the
       result's meter at the end, empty every game, STOP lights the rest at once. Checked over
       log 2's 1 042 pay phases.
       - [ ] **(owner) build and wire** the meter (scene list, 8 and 9) — not in the scene yet.
       - [ ] **(owner) decide** the labels and the full meter ("Rules to settle").
9. [x] **Wild explosions, watermarks, the Persisting Wild** — done 2026-12-10 (`GridView`,
       `CellView`; `GameExplanation.md` §5): watermarks on a layer of board positions under the
       cells, on from the screen that makes them through the next; the server's x10 / x100 on the
       cells that pay it; an optional blast per wild kind; explosions that destroy nothing shown
       too; the Persisting Wild's turn in place with a punch. Checked over log 2's 248 screens.
       - [x] **(owner, done 2026-12-15 with BoardSetup) wire** the watermark layer. The art: 9d.
       - [ ] **(owner) describe / supply the look** — the watermark art, the wild blasts (the
             pattern — a whole row and column, both diagonals — is wider than a cell; the blast
             plays on the wild's own cell, at the glass burst's size), the Persisting Wild's turn.
             The rules page says a cell under two watermarks **is drawn striped in both colours**
             (today the two colours just overlap) — a code change once the art exists.
       - [x] **(owner, 2026-12-19, from the reference video)** a pair is marked at the screen's start
             (an "EXPLODE" tile over both wilds, a pink box behind the pink one); **the watermark
             shows as the pink wild bursts** (a pink box with a bomb on each cell), the bombs fade at
             the screen's end, the boxes stay through the fall, and on the next screen their gems
             burst and the boxes fade (`GameExplanation.md` §5, "How a screen should look"). The
             Green and Blue pairs: not seen yet.
9b. [x] **The board reworked to the owner's layout** — done 2026-12-10 (`GridView`, `CellView`,
       `GameManager`; `GameExplanation.md` §5): fixed items wired by hand (6 visible + a buffer per
       column), the animations on a separate layer of CellView slots, the board size from the init
       (checked against the wiring), the spin streaming filler from SPIN and landing the result,
       both fall styles behind `fallStyle`. Checked by replaying log 2 with buffers of 6–16.
       - [ ] **(owner) decide:** `fallStyle` — Together or Survivors First.
       - [ ] **(owner) tune:** the buffer size and the spin's speed and times.
9c. [ ] **(later — owner, 2026-12-15) The Bonus counter** — the mock's right-hand tree: three blank
       steps, then 8, 10, 15, 20, +5 (the award table), climbing as Bonus are destroyed in a spin. A
       small view like `MeterView`; the destroyed cells are in each screen's pay phases. Not in the
       scene yet (art). Part of the free games' look: the penguins fly to it (`FreeGames.md`).
9d. [ ] **The screen's look — the owner's description (2026-12-19)** (`GameExplanation.md` §5, "How a
       screen should look"): the groups glow **one group at a time**, then **all burst together**, the
       groups' total pops up, then **the wilds burst** — Unstable all at once, Shattering **spreading
       outward**, Shocking with **green lightning** along its diagonals, then all at once — and every
       wild **shakes** while it waits. The data supports all of it (one groups pay step whose win is
       the total; the groups in order; one pay step per wild). Today the code pulses each pay phase at
       once, with no spread, lightning or shake.
       - [x] **(owner, 2026-12-19) decided:** the total over the board's centre (like the win
             announcement); wilds one after another; a wild and its pattern together; the blue
             spread ~0.2 s per step; the glow via `ImageAnimation`.
       - [ ] **(owner) decide:** how long the total stays; the Pink watermark step's look; the
             Persisting Wild's look; the glow's frames per symbol or one for all; the "numbers" in the
             reference video (each burst gem's value on its cell, or totals?). Later: a total
             per wild burst (owner: not seen yet — ask again).
       - [ ] **(art)** the glow, the burst (`glassEffectFrames`), the green lightning, the "EXPLODE"
             tile and the pink box (the bomb exists: `Wilds/bombArtboard 1400.png`).
       - [ ] the code (`GridView` / `CellView`), once the above are answered.
10. [ ] **Diamond Crush's free games**, reusing AT's plumbing where it fits (§6). The owner's
        description, the data, 11 decisions and the art / audio list are in `FreeGames.md` (2026-12-19).
11. [ ] **Remove AT-only code:** `SlotView`'s reels, `FramesView`, the frames / orbs flow, the
        ways-win walk, the BlueOrb anticipation, the end orbs' Spine fields (file deletions by the
        owner, last).

**Also, any time:**
- [ ] Info page: `UIManager.paytableTexts` still names AT's 7 old paytable texts (not on the new
      rules page) and logs a warning for each at start-up and on every bet change — empty the list
      (owner, scene) or stop the code filling it; the line-count label (243 / "0 LINES") — Diamond
      Crush pays through the meter. The rules page itself is the owner's (2026-12-17).
- [ ] **Number fonts** — Diamond Crush's digit sheets each need their glyph table set up
      (`SpriteGlyphTable.md`). Its measuring script is Windows PowerShell (System.Drawing); this
      machine is macOS, so it needs a macOS route (e.g. a Python / Pillow equivalent) when the time comes.
- [ ] **(owner) Symbol sprites on the `GridView`** (2026-12-17, after the art folder was reorganised
      into `DCR/` and `DCR/Wilds/`): **id 11 ShatteringWild is a missing reference** — its file,
      `shellter shield.png`, is gone; the rules page uses `Wilds/star shine change Artboard 1400.png`
      (the same picture). **Id 1 PinkHexagon** shows `pink gem` (octagonal); the rules page uses the
      new `pink hexagon   Artboard 1400.png`. Bonus is set (`Wilds/penguin icon Artboard 1400 (1).png`).
      `BoardSetup`'s pre-fill paths are out of date the same way (offered to update, 2026-12-17).
- [ ] **(owner) The rules page's text** (`InfoPageObject`): the watermark tile says "PURPLE WATERMARK",
      the text says PINK (as do the server and the code); typos — "orvertically", "substiture",
      "affeceted", "behavios", "PERSISTINGWILD"; no space after full stops where lines join; the Free
      Games section repeats the wild-reels and wild-for lines from the top; no mention of the 100-game
      cap.
- [ ] **(owner) The mock vs the scene:** no "0 LINES" under the bet (see the info page item), no
      "99 ms", a chevron menu button (the scene has a hamburger).
- [ ] `SymbolInfoCard`'s scatter text ("3 or more Bonus symbols…") — Diamond Crush needs 4 destroyed.

## Names (SL-AT → SL-DCR, as code is touched)

- [ ] Code comments citing `ATFreeGamesBonus.md` §… (`GameDataModels`, `GameManager`, `SlotView`,
      `FramesView`, `FreeGameView`, `FeaturePopupView`, `UIManager`) — rewrite as each part is
      converted, keeping the lesson (`GameExplanation.md` §9).
- [ ] `AudioManager`'s header "Audio Clips - Aladdin's Treasure"; `GameManager`'s header "Free Games
      Timings (ATFreeGamesBonus.md)"; `Tools > SL-AT > …` in `SlotView` / `FramesView` comments and
      a tooltip (the editor scripts are gone).

## Carried over from Aladdin's Treasure (still relevant to reused parts)

- [ ] **(owner, later) `BigWinAmount`: font, size and position** — if the big-win popup is reused: it
      sits at y −100; AT's Spine panel is at about y −230.
- [ ] **(later) `FreeGamesTransition`'s draw order** — if the transition is reused: the bottom and top
      bars must draw over it; CONGRATULATIONS must not. Today it is the last child of
      `SlotBG/FreeGames`, so `FeaturePopupView` draws over it.
- [ ] **Jackpots in landscape** (unverified since Wild Jokers) — `jackpotButtons` may still list the
      portrait buttons; the landscape ones are `LandScapeObj/PotentialPayouts/Left|Right/…Button`,
      and the four `…JackpotText` fields exist only as portrait.
- [ ] **(owner) Optional cleanup:** `BG/BlackFlim`, the `WheelSpin` audio object,
      `SlotObject/SpinWinAnimation` (+ `SpinWinText`, never switched on), WJ's leftovers
      (`Audio/WildJokers`, `Graphics/Animations/WildJokers`, `MYSTERY RESPIN.png`), the
      `GoldenDynasty` / `WildJokers` font sprites, `MainCanvas/TestText (TMP)`. Then AT's assets once
      Diamond Crush's replace them.

---

## Done

- [x] **2026-12-19 — The look described** by the owner: a screen's sequence and each wild's burst, a
      Pink watermark pair from the reference video (`GameExplanation.md` §5, "How a screen should
      look"; item 9d), and the free games (`FreeGames.md`: 11 decisions, the art list).
- [x] **2026-12-17 — The rules page read** (`InfoPageObject`, `GameExplanation.md`, "The rules page"):
      agrees with the server except the pay order and the cap; its text fixes listed above.
- [x] **2026-12-15 — The board built in the scene** with `BoardSetup`, placed from the owner's mock,
      and checked in the saved scene.
- [x] **The retired docs deleted** (`ATFreeGamesBonus.md`, `BonusFreeSpins.md`; owner).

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
