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
- [ ] **(owner) The first playtest** — play, check there is no `[InitDataConverter]` error on
      connecting, and send the console log.
- [ ] **(art) The meter's final look** — its fills are placeholders (a plain built-in sprite, tinted
      blue) and its labels use TextMeshPro's default font (`LiberationSans SDF`). **(owner)** When the
      art comes: put the section art in each `Section Fills/Section NN` image (keep it Filled, vertical,
      from the bottom), and make the two sprite fonts (white and yellow; sprites 0–9 the digits, 10 the
      decimal point, as `SpriteGlyphTable.md`) and drop them in `MeterView`'s **Label Sprites** and
      **Reached Label Sprites**.

## The base game

**Decisions (owner):**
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
- [ ] **(owner, scene) The gems' glow and break frames** — Tools › SL-DCR › Board Setup › **"Set the
      gems' glow and break frames"**, then save the scene. Without them the gems glow by code and
      shrink away with no break.
- [ ] **(owner, import) The gem frames' size** — 9 gems × 42 frames at 400×400 is about 240 MB
      uncompressed, heavy for WebGL; they show at about 118 px. Suggested: Max Size 256 on the frames
      in `Graphics/Animations/DiamondCrush` (all but Penguin and Persisting wild) and a Sprite Atlas.
- [ ] **`glassEffectFrames`** on the `GridView` — now only the burst of a symbol without gem frames
      (none of the paying gems). Empty: such a symbol pops and shrinks.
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

- [ ] **The sequence** — the groups glowing one at a time and bursting together, and **the wilds
      shaking, then bursting one after another** with their patterns, are **built** (2026-12-22,
      below; check them in the playtest), and so are **each phase's total over the board's
      centre** and **each burst gem's number** (2026-12-22, from `WinSequence.mp4`).
- [ ] **(owner, scene) The phase total's text** — Tools › SL-DCR › Board Setup › **"Make the phase
      total's text"**, then save the scene: it makes "PhaseTotal" after `GridAnimationLayer`, at the
      board's centre, saved off, wired to `GridView.phaseTotalText`, with Roboto Bold as
      `phaseTotalSourceFont`. Until then no total shows.
- [ ] **Check the phase total in play and in a WebGL build** — the look (GridView › Phase Total:
      size 170, spacing 15, outline 0.1 / dilate 0.1, underlay 0.69) and the timing (0.72× → full
      over 0.5 s, 0.3 s hold, shrink to 0.6× over 0.3 s). Its font is built at runtime from the TTF;
      check it shows in WebGL. Liberation Sans Bold (free) would be closer to the video's digits than
      Roboto Bold if you add the TTF.
- [ ] **A wild pair and its watermark** (the Pink pair, seen in the reference video): at the screen's
      start an **"EXPLODE" tile over both wilds** and a pink box behind the pink one; **as the pink
      wild bursts**, a pink box with a bomb on each cell of its area; at the screen's end the bombs
      fade with the numbers, the boxes stay through the fall; on the next screen their gems burst,
      then the boxes fade.
- [ ] **(owner) decide:** the Pink watermark's bursts; the Persisting Wild's
      burst (it has the Unstable pattern — the pink look?) and two like wilds turning into it. Not seen yet: the **Green and Blue pairs**' tiles and marks (by the rules page's
      tiles, "WILD" and "10X"). (Answered by `WinSequence.mp4`, 2026-12-22: the total holds ~0.9 s;
      each wild shows its own total; the numbers are each gem's own win — `GameExplanation.md` §5.)
- [ ] **A cell under two watermarks is drawn striped in both colours** (the rules page); today the
      colours just overlap.
- [x] **(owner, prefab) The glow's mask** — done 2026-12-23 with Tools › SL-DCR › Board Setup ›
      **"Add the glow to the CellView prefab (Mask + GlowWhite)"** (a disabled `Mask` on `SymbolImage`,
      a white child "GlowWhite", switched off, both wired). The glow works in play.
- [ ] **(owner, prefab) The burst's number under the gem, and centred** (`Assets/SL-SBZ/Prefabs/CellView.prefab`,
      2026-12-23). In `WinSequence.mp4` the number shows through the gem's cracks and the shards fly
      over it; ours is the prefab's last child, so it draws on top. Tools › SL-DCR › Board Setup ›
      **"Put the burst's number under the gem (CellView prefab)"** does both (a first try by hand
      didn't reach the saved prefab): (1) `WinAmountText` becomes CellView's first child, under
      `SymbolImage` and `BurstEffect`; (2) its alignment becomes **Geometry** both ways: its sprite font's glyphs (`Sweet Bonanza_congratulation you have won panel white
      numbers`, used only here) have their bearings at half the glyph (BX −w/2, BY h/2), so Center /
      Middle draws the number about half a digit left and low. Geometry centres what is drawn.
- [ ] **(owner) The glow's wash, second version** — Tools › SL-DCR › Board Setup: press **"Add the
      glow to the CellView prefab (GlowShape + GlowWhite)"** (replaces the Mask on `SymbolImage` with
      `GlowShape`), then **"Set the gems' glow and break frames"** again (it now also measures
      `shapeScales`), then save the scene. Then tune `GridView.symbolGlowColors` / `glowPeakAlpha`
      against the video (orange and blue square are measured; the rest are guesses).
- [ ] **Check the gem frames in play** against `WinSequence.mp4`: the size (`GridView.gemFrameScale`
      1.22), the speed (`gemFrameFps` 30), where the break starts (`gemBreakStart` 35), and that the
      number shows through the cracks. The 10X's break fills its whole frame — check it.
- [ ] **The code glow's colours** — now only for symbols without gem frames (the wilds in a group):
      `GridView.symbolGlowColors`. The halo is in the gems' frames; the code glow has none.
- [ ] **(owner, scene — when the lightning art comes)** its frames in
      **`GridView.shockingLightningFrames`** (played over each cell it covers, on the cell's burst
      image at the burst's 3× size — check it fits). Until then the cells only turn green.
- [ ] **(art)** the burst (`glassEffectFrames`), the green lightning, the "EXPLODE" tile, the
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

- [ ] **Past slice 204** the meter stays full while symbols keep paying the top value: show anything
      for it? (The labels follow the current bet — `valueDisplay` `AtCurrentBet`, set 2026-12-22.)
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

- [x] **2026-12-22 — The win sequence from `WinSequence.mp4`** (`GridView`, `CellView`,
      `GameManager`): each pay phase's total over the board's centre (appears 0.07 s before the
      burst, holds 0.9 s, shrinks away; the next phase starts as it shrinks); each burst gem leaves
      its own win until the screen ends, then the numbers fade before the fall; **the win box is a
      running total** in the base game (the server's phase wins added as they burst, then its
      `grandTotalWin` once the board settles — equal on all 23 games of log 2; owner's decision).
      The free games keep AT's win box for now.

- [x] **2026-12-22 — The wilds burst one after another** (`GridView.BurstWild`): every wild still to
      burst waits on its slot **shaking** from the groups' burst on; at its turn it winds up (0.25 s)
      and bursts with its pattern — Unstable / Persisting all at once, Shattering spreading outward
      0.2 s per step, Shocking with the lightning running out (0.05 s per step, cells turn green),
      0.3 s hold, then all together. Quick pace shorter. All in the Inspector under "Wild Bursts".
      A wild's phase no longer shows its win on a cell.

- [x] **2026-12-22 — The groups glow one at a time, then burst together** (`GridView.GlowGroups`,
      `CellView.PlayGlow`), as in `WinSequence.mp4`: each group swells (1.18×) and washes lighter
      (a white child masked to the gem's shape), settles, then the next group; a pause, then the
      total and the burst. No frame art. Timings, size, brightness and a cap for many groups in the
      Inspector under "Group Glow".
- [x] **2026-12-23 — The group glow matched to the reference** (measured frame by frame in
      `WinSequence.mp4`): each group snaps to 1.10× and swings 1.10× ↔ 1.36×, 0.42 s each way, for
      1.0 s (quick 0.5 s), then is cut back and the next group starts at once; no pause before the
      total. It brightens in each gem's own colour (`GridView.symbolGlowColors`, by id) instead of
      white. 1.0 s per group however many groups (owner). Settings under "Group Glow".
- [x] **2026-12-23 — The gems' glow lightens like the reference** (owner: "the mask with the still
      sprite"): the frames brighten the gem only +6% (the video +33%), so the wash is laid over them —
      `GlowWhite`, tinted the gem's glow colour, masked by `GlowShape` showing the still sprite (no
      halo) scaled to the gem in each frame; alpha 0 at rest to 0.5 at the peak.
- [x] **2026-12-23 — The phase total matched to the reference** (`GridView.ShowPhaseTotal` /
      `StylePhaseTotal`): measured in `WinSequence.mp4` — appears at 0.72×, grows to full size at an
      even speed over 0.5 s, holds 0.3 s, shrinks to 0.6× over 0.3 s; bold yellow digits with a red
      outline and a thick light-blue one, ~124 px tall, centred on the board. The font is built at
      start from a bold TTF with room for the outlines. Board Setup makes and wires the text.
- [x] **2026-12-23 — The burst numbers in the reference's look** (`GridView` › Cell Numbers,
      `StyleCellNumbers`): Liberation Sans (the win text's own font, TMP's Arial look-alike) in place
      of the sprite digits, size 45 (41 matched the measured ~29 px digits but looked small in play —
      owner), spacing +2, white tinted cyan
      (235, 255, 255) with a light-blue outline (100, 205, 255; width and face dilate 0.3, ~2.5 px).
      One outline material made in code and shared by the 36 slots. The sprite digits' squashed
      decimal point goes with them. `styleCellNumbers` off: the prefab's sprite digits. To tune in play.
- [x] **2026-12-23 — The gems glow and break with their own frames** (owner): the frames in
      `Graphics/Animations/DiamondCrush` (42 per gem: the glow, then the break from frame 35) play on
      the cell at 30 fps (quick 60), scaled 1.22×; the glow is cut at `glowPerGroup` as before, the
      break plays as the cells burst, the number underneath. The code glow and the glass burst stay
      for symbols without frames. Board Setup fills the list.
- [x] **2026-12-23 — STOP lands the columns instead of snapping them**: every column still spinning
      takes the result at once and they all land together with the normal ease (no minimum spin
      time, no stagger). A press before the result is in lands them as it comes. STOP is for the
      landing only (owner): the wins and the meter then play at their normal pace, and a press once
      the board is down does nothing.

- [x] **2026-12-23 — The meter as in the reference** (`MeterView`, owner): each burst fills the meter up
      to its new point at once (no more slice by slice); the current section's label switches to the
      reached (yellow) sprite font and breathes (1.33×, 1.03 s a breath) until the meter moves on, the
      old one going back to the normal font. Replaces the 2026-12-22 one-off label pulse. Not yet seen
      in play.

- [x] **2026-12-22 — The meter in the scene** (by the developer who had the project meanwhile):
      `MeterView` on `SlotBG/LeftScoreTree`, 12 sections bottom first (`Section Fills/Section 01–12`,
      Filled vertical from the bottom; `Section Values/Section 01–12`), `GameManager.meterView` wired,
      labels at the current bet (0.01 at the bottom at bet 0.5). **The symbol sprites fixed** too:
      id 1 the new pink hexagon, id 11 `Wilds/star shine change`.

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
