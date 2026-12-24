# Diamond Crush — working list

The live list of what is open. If this and `GameExplanation.md` disagree, trust this file. Finished
work is in **Done** at the bottom, one line each; the detail is in `GameExplanation.md`.

Legend: `[ ]` open · `[x]` done · **(owner)** = the owner's to do or decide · **(backend)** = waiting
on the backend team · **(art)** = waiting on the art team.

**This project is Aladdin's Treasure's client (SL-AT) being converted to Diamond Crush (SL-DCR)**, a
6 × 6 cascading match game. **The base game and the free games are built and in the scene**; AT's code
is removed except `SlotView` (kept for reuse, owner). The wilds' explosions go in one kind at a time as
their art comes (the Persisting and Shocking Wilds' are in). Docs: `GameExplanation.md` (how it
works), `FreeGames.md` (the free games), this file (what is open).

---

## Next up

- [ ] **(owner) Check the tree's silhouettes in play** — a flat cyan penguin on each spot with no
      label (the bottom three, all the same size) until a penguin lands there, back as the tree
      empties. Colour and size: the "Penguin Silhouette" objects (and their "Colour" child) on those
      spots' landing points.
- [ ] **(owner) Check the Shocking Wild and its lightning in play** — in the scene: its explosion
      (84 frames; lightning from 41, break from 74, 2× speed, drawn 1.25×) and "Lightning Layer" over
      the board window, right after the animation layer, with its four bolts, switched off. Play
      until a Shocking Wild goes off, against the free-games reference from 25 s: the charge with arcs,
      the bolts all at once from its centre to the board's edge (cut there), the cells under them green,
      the hold, then the wild and its cells breaking together. To tune: the wild's `speed` (Wild
      Explosion Frames [2]), `lightningReach`, `lightningFps`, `shockingTint`.
- [ ] **(owner, import) The Shocking Wild's and the lightning's frames' size** — the lightning's 16
      at 1424×1100 draw about 1,000 px wide: Max Size **1024** is enough. The Shocking Wild's 84 at
      500×500 draw at about 120 px: Max Size **256**.
- [ ] **(owner) Check the wild pairs' watermarks in play** (built 2026-12-24, Done; the 36 tiles and
      the art are in the scene) — a pair's area
      wild gets its colour's box at the screen's start; as it bursts, its area gets the box with the
      icon (Blue spreading with the Shattering's burst); at the screen's end the icons fade with the
      numbers and the boxes stay through the fall; on the next screen the Pink boxes fade after their
      gems burst, Blue and Green at the screen's end. Also the size (`watermarkScale`, 1.34 — 130 on
      the 97 cells; applied as the init arrives) and the gem sitting in the tile's window. **Green and
      Blue are built like the Pink, which is the only one seen** — say if they should differ.
- [ ] **(owner) Check the Persisting Wild's explosion in play** — `GridView.wildExplosionFrames` [3]
      holds `SlotIcons/Wilds/Persisting wild` (74 frames; blast from 53; whole again at 61, at 0.62 of
      its size; drawn at 2× the cell's image, measured). Play until a Persisting Wild goes off: the charge
      (frames 0–52, about 1.8 s at 30 fps, in place of the pop), its 8 cells bursting on the blast,
      the blast drawn over the neighbouring cells; **when it stays** it comes back whole (frames
      53–61, then the still wild grows back); **when it's removed** (bottom row, or in no group) it
      breaks up (53–73). Speed: `gemFrameFps` / `gemFrameFpsQuick` (shared with the gems). The Unstable
      and Shattering Wilds' explosions go in the same list (indices 0–1) when their frames come.
- [ ] **(owner, import) The Persisting Wild's frames' size** — 74 frames at 800×800 (about 190 MB
      uncompressed, more than half the nine gems' together). They show at about 240 px (2× the cell's
      image), so Max Size **256** on `SlotIcons/Wilds/Persisting wild` loses nothing visible (512 to be
      safe); in the same Sprite Atlas question as the gems' frames.
- [ ] **(owner, optional)** Unused, delete when you like: `AwardedPopup` and `CongratulationsPopup`
      under `FeaturePopupView`, and `BonusWinPopup`.
- [ ] **(owner) The left board's place** — the free games' screens are in the scene (the board's wash
      `FreeGamesWash`, the texts `FreeGamesAwarded` with its `Label Image` and `FreeGamesTotal`, the
      left board's placeholder art with its `Digit Cover`). The left board may touch the left tree
      (about 10 px at the art's 1.4 scale): move `RemainingSpinDisplay` if it does. Its earlier typed
      label is hidden — delete it when you like.
- [ ] **(owner) Play a free-games round** — the trigger (the tree empties, "N / Free Games Awarded"
      with the wash, the left board fading in), the games on their own (the count dropping, the win box
      running from 0), a retrigger if one comes, the end ("You Are Awesome!", TAKE, the balance only
      then, GOOD LUCK!). The texts' sizes, colours and timings are on `FeaturePopupView` and
      `GameManager` (Free Games Timings).
- [ ] **(owner) The first playtest** — play, check there is no `[InitDataConverter]` error on
      connecting, and send the console log.
- [ ] **(owner) Check the meter in play** — only the sections below the yellow label lit, each whole,
      in the gradient (`MeterSectionFill.png`); the current label's
      yellow font and breathing, the white font on the others (label size 20 now).
- [ ] **(owner) Test the Bonus tree** — it is in the scene (`BonusTreeView` on `RightScoreTree (1)`,
      its 8 spots wired). In Play mode, once connected, right-click the `BonusTreeView` component:
      **"Test: fly 3 penguins"**, **"Test: fly 9 penguins (crown)"**, **"Test: empty the tree"**. Check
      the labels (8, 10, 15, 20, +5 from the init), the spin, the flight, the landing, the crown and the
      drain; the sizes and timings are on the component. Burst penguins fly to it in play.

## The base game

**Decisions (owner):**
- [ ] **Turbo and Quick Spin** — one quick pace for both (as now), or should Quick Spin also slam every
      game?
- [ ] **`fallStyle`** — Together or Survivors First (both built, `GridView`).
- [ ] **Tune** the buffer size (6 per column now) and the spin's speed and times.
- [ ] **The symbol info card** (tap a symbol) — keep it (it needs a tap handler for the new board) or
      drop it. If kept, its scatter text ("3 or more Bonus symbols…") needs 4 destroyed.

**Code:**
- [ ] **The line-count label** (243 / "0 LINES") goes — Diamond Crush pays through the meter. (AT's
      paytable code went 2026-12-24, Done.)

**Scene (owner):**
- [ ] **(owner, import) The gem frames' size** — 9 gems × 42 frames at 400×400 is about 240 MB
      uncompressed, heavy for WebGL; they show at about 118 px. Suggested: Max Size 256 on the frames
      in `Graphics/Animations/DiamondCrush/SlotIcons` (all but `Wilds`, their own items in Next up)
      and a Sprite Atlas.
- [ ] **`glassEffectFrames`** on the `GridView` — now only the burst of a symbol without gem frames
      (none of the paying gems). Empty: such a symbol pops and shrinks.
- [ ] **`CellView.prefab`'s `multiplierText`** shows x10 / x100: its font needs an "x" at sprite 11,
      or no sprite asset.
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

**The board in the scene** was built on 2026-12-15, placed from the owner's 1920 × 1080 mock: the
frame's inside 1039 × 757 at (235.5, 40.5) from the canvas centre, cells 159 × 121 apart at 110 × 110
(the prefab's symbol image the same). AT's reel board (`SlotShed/SlotMask`) stays off; `SlotView.cs`
is kept for reuse but is on no object.

## Animations — the screen's look

What the owner described (2026-12-19), in `GameExplanation.md` §5, "How a screen should look". Built:
the groups glowing one at a time and bursting together, the wilds shaking and bursting one after
another with their patterns, the phase totals, the burst numbers, the watermarks' tiles, and the
Persisting and Shocking Wilds' explosions (with the lightning), and the wild pairs' watermarks
(2026-12-24; Green and Blue unconfirmed), and the pairs' labels (EXPLODE / MULTIPLY, 2026-12-24).

- [ ] **The sequence** — the groups glowing one at a time and bursting together, and **the wilds
      shaking, then bursting one after another** with their patterns, are **built** (2026-12-22,
      below; check them in the playtest), and so are **each phase's total over the board's
      centre** and **each burst gem's number** (2026-12-22, from `WinSequence.mp4`).
- [ ] **Check the phase total in play and in a WebGL build** — the look (GridView › Phase Total:
      size 170, spacing 15, outline 0.1 / dilate 0.1, underlay 0.69) and the timing (0.72× → full
      over 0.5 s, 0.3 s hold, shrink to 0.6× over 0.3 s). Its font is built at runtime from the TTF;
      check it shows in WebGL. Liberation Sans Bold (free) would be closer to the video's digits than
      Roboto Bold if you add the TTF.
- [x] **A wild pair and its watermark** — built 2026-12-24 (Done, below), in the scene; the check is in
      Next up.
- [ ] **The pairs' animations and locks** (owner, 2026-12-24: "the pairs need their animations/locks on
      them") — **the label is built** (2026-12-24): over both wilds of a pair from the screen's start
      to its end, Pink EXPLODE, Blue MULTIPLY (`GridView` › the looks' Pair Label, `GridBoard/PairLabels`).
      Still open: **(art)** the Green pair's label (none shows), whatever marks the pair as locked, and
      checking the label's size in play (`GridView.pairLabelScale`).
- [ ] **The Shattering Wild's explosion: a star** (owner, 2026-12-24) — the wild that destroys its row
      and column shows a star; **(art)** its animation is still to come. It goes in
      `wildExplosionFrames` [1] like the Persisting and Shocking Wilds'.
- [ ] **(owner) decide:** the Pink watermark's bursts; the Persisting Wild's
      burst (it has the Unstable pattern — the pink look?) and two like wilds turning into it; on the
      screen after a pair, whether a Blue cell's number shows ×10 and a Green cell glows with its
      group (neither does now). The **Green and Blue pairs** are built like the Pink (not seen). (Answered by `WinSequence.mp4`, 2026-12-22: the total holds ~0.9 s;
      each wild shows its own total; the numbers are each gem's own win — `GameExplanation.md` §5.)
- [ ] **A cell under two watermarks is drawn striped in both colours** (the rules page); today one
      box shows: a new mark over the cell's old one, of two at once Green over Pink over Blue. **Owner, 2026-12-24: leave it
      for now.**
- [x] **(prefab) The glow's mask** — done 2026-12-23 (a disabled `Mask` on `SymbolImage` and a white
      child "GlowWhite", switched off, both wired); since replaced by `GlowShape` (below).
- [x] **(prefab) The burst's number under the gem, and centred** (`Assets/SL-SBZ/Prefabs/CellView.prefab`,
      2026-12-23): in `WinSequence.mp4` the number shows through the gem's cracks and the shards fly
      over it. (1) `WinAmountText` is CellView's first child, under `SymbolImage` and `BurstEffect`;
      (2) its alignment is **Geometry** both ways: its sprite font's glyphs (`Sweet Bonanza_congratulation
      you have won panel white numbers`, used only here) have their bearings at half the glyph (BX −w/2,
      BY h/2), so Center / Middle drew the number about half a digit left and low.
- [ ] **(owner) Tune the glow's wash** — its second version is in (`GlowShape` on `SymbolImage`, the
      gems' `shapeScales` measured). Tune `GridView.symbolGlowColors` / `glowPeakAlpha` against the video
      (orange and blue square are measured; the rest are guesses).
- [ ] **Check the gem frames in play** against `WinSequence.mp4`: the size (`GridView.gemFrameScale`
      1.22), the speed (`gemFrameFps` 30), where the break starts (`gemBreakStart` 35), and that the
      number shows through the cracks. The 10X's break fills its whole frame — check it.
- [ ] **The code glow's colours** — now only for symbols without gem frames (the wilds in a group):
      `GridView.symbolGlowColors`. The halo is in the gems' frames; the code glow has none.
- [ ] **(art)** the burst (`glassEffectFrames`) and the Green pair's label (EXPLODE and MULTIPLY are in). The boxes are in
      `Graphics/Watermarks` and the 10X, bomb and WILD tiles in `SlotItems/DCR/Wilds` — final, or
      placeholders?

## The free games

All of it in **`FreeGames.md`**: the owner's description (2026-12-19), the data for each moment, the
decisions, the art and audio list.

**Where it stands (2026-12-24): built and in the scene, to be played** (Next up). The flow, the
texts, the wash and the left board as the free-games reference (Done, 2026-12-24); placeholders until
the art. No music or sound (owner: later); no background change until its art. The data (the init's
free-games settings, each result's `freeGames` block, `isFreeGame`, `bonusDestroyed`) is bound
(`GameDataModels`); counting the burst penguins matches the server's `bonusDestroyed` (log 2).

- [x] **The Bonus tree** — right of the board: 3 blank spots (with the silhouettes), then 8, 10, 15, 20
      and a top spot (+5). Built in three steps (2026-12-24, Done, below): `BonusTreeView` (the labels
      from the init, the flight, the landing, the crown, the drain; it empties as each game starts),
      the burst penguins flying from the board with the fall waiting for them, and the free games'
      flow. In the scene; to be played (Next up).
- [ ] **(art) "Free Games Awarded"** — an image now, not text (owner, 2026-12-24):
      `FreeGamesAwarded/Label Image` (1100 × 130 at −50, keeps its aspect) is in the scene with no
      sprite; it stays hidden while empty. **(owner)** When the art comes: put it on `Label Image` (the
      count above it stays text). The old `Label` text is hidden — delete it when you like.
- [ ] **(art)** the left board: asked for (owner, 2026-12-24) as the box and the words apart; until
      then the art in `Graphics/Feature/DCRFreeGames` (the box with the words and a "0" baked in) is the
      placeholder, its "0" covered by `Image/Digit Cover`. **When it comes:** the box on
      `RemainingSpinDisplay`'s Image, the words as their own image, delete `Image/Digit Cover`. Also the two texts (their look is code-made placeholders, Done
      2026-12-24), the TAKE look, the free games' background (then the background change, decision 11).
- [ ] **A retrigger** has no reference: it plays like the trigger (the tree empties, the text, the
      count taking the new games) — check it when one comes.
- [ ] **(art) The free games' texts** — the art team is making them (owner, 2026-12-24); today's are
      code-made placeholders.
- [ ] **Audio** — to be added (owner: later, after the art); the list in `FreeGames.md` for the free
      games. AT's clips are still wired.
- [ ] **(art / audio)** the rest of the list in `FreeGames.md`.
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

- [x] **Remove AT-only code** — done 2026-12-24 (Done, below), as far as the owner wants. **Kept on
      purpose:** `SlotView.cs` and `SymbolButtonHandler.cs` (owner: may be reused in a reel game; not
      in this scene any more — re-add the component to use it), with the data only SlotView reads
      (`GameConfig`'s `paylines`, `wildSymbolId`, `wildMainGameReels`, `wildFreeGameReels`,
      `freeSpinsSymbolId`, `freeSpinsMinTrigger`, `freeGamesExcludedSymbolIds`; `SpinResult`'s
      `resultMatrix`, `lineWinAmount`, `winLines`, `WinLine`; `ToColumnLists`); `FreeGameView` (the
      background change may reuse its transition); `SymbolInfoCard` (keep-or-drop is open, "The base
      game"); `SpineAnimController` (CellView and UIManager use it); AT's sound clips (sound later).
- [ ] **Names, as code is touched:** AT names and AT's old menu paths left in comments of files
      still to change. (The `ATFreeGamesBonus.md` citations in the files that stay, and
      AudioManager's "Aladdin's Treasure" header, were rewritten 2026-12-24.)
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

- [x] **2026-12-24 — The tree's penguin silhouettes** (owner, from the free-games reference): flat
      cyan on the spots with no label, hidden as a penguin lands, back as the tree empties; in the
      scene (a Mask of the penguin sprite over a plain Image), all three the same size.
- [x] **2026-12-24 — The Shocking Wild's explosion and the lightning** (owner: "a speed setting per
      wild, bolts all at once"; the free-games reference from 25 s). `WildExplosionFrames.cueFrame` and
      `speed`; `BurstWild` plays the charge, brings the bolts in at the cue with the cells green, holds
      to the blast, then everything bursts (the meter told then); `GridView.ShowLightning` /
      `HideLightning` (`lightningLayer`, `lightningFrames`, `lightningFps`, `lightningHead` /
      `lightningTail`, `lightningReach`); the per-cell lightning removed. The bolts are in the scene
      (`Lightning Layer`, four bolts, off); the explosion frames from `SlotIcons/Wilds`, drawn at the
      canvases' ratio.
- [x] **2026-12-24 — The meter's fill as the reference** (owner: "the gradient PNG, only finished sections
      lit"). Measured from the free-games reference (the sections below the yellow label turn solid,
      cyan at the edges to near white in the middle; the current section stays unlit):
      `MeterView.Draw` lights only the sections below the current one, each whole (all 12 past the last
      slice); `MeterSectionFill.png` (128 × 8) in `Graphics/GameUI/ScoreTree`, a Sprite, on all 12
      `Section Fills` in white — in the scene.
- [x] **2026-12-24 — The wild pairs' watermarks** (owner: "go ahead with your defaults, tiles in the
      scene"; the Pink pair from the reference, Green and Blue the same way). `GridView`'s region
      "Watermarks": one tile per cell in the scene (`watermarkTiles`: a box and its icon tile), the
      looks' new `icon`; the area wild's box at the screen's start (`ShowScreenWatermarks`), the area's
      tiles with icons as it bursts (`MarkPairAreas`, spreading with the Shattering's burst; also for a
      wild that destroyed nothing), the Pink boxes fading after the Pink step (`ClearActiveWatermark`),
      the icons fading with the numbers and the boxes staying for the next screen
      (`EndScreenWatermarks`). Whose area each colour takes: the init's combos. The runtime-made
      watermark images are gone. In the scene: 36 tiles under `Watermarks` (`Watermark c,r` + `Icon`,
      130 × 130, off), wired by column, top row first; the looks' boxes, icons and white colour.
- [x] **2026-12-24 — The watermarks' art** (owner: "the Watermarks folder has the watermarks").
      `GridView.watermarkScale` (1.34: the tiles frame the gem, 130 on the 97 cells); the tiles from
      `Graphics/Watermarks` on GridView's looks (Blue, Pink = purple, Green = cyan; white, opaque) —
      in the scene.
- [x] **2026-12-24 — The Persisting Wild's explosion** (owner: the bigger canvas "needs the extra size
      on top and all around it to show the explosion"; "cut back to the wild when it stays").
      `GridView.wildExplosionFrames` by wild kind (frames, blast start, stay frame, return scale,
      frame scale) and `wildStayReturnDuration`; `BurstWild` plays the charge in place of the pop, its
      column drawn over the others, the pattern on the blast; a wild that stays plays the blast and
      comes back whole (`CellView.PlayWildCharge` / `PlayWildBlastAndReturn`), one that goes breaks up
      (`PlayBreakAnimation` from the blast). The gems' frames
      moved into `SlotIcons` in Unity (the wired frames kept).
- [x] **2026-12-24 — AT's code, first part** (owner: "be very careful not to break anything to do
      with DCR"). Removed, each checked to have no Diamond Crush caller: `GameManager`'s `slotView` and
      `framesView` references and their calls (the frames' setup, the orb Spines, the free-games
      filler, the info card's bet refresh); the START button (`FeatureStart`, `OnFeatureStartPressed`,
      `pendingFeatureStart`, `startSprites` — nothing set it since the free games start on their own);
      AT's paytable code (`paytableTexts`, `RefreshPaytableTexts`: it only logged a warning per text,
      as Diamond Crush sends no multipliers); `FreeGamesData.totalAwarded` (read by nothing); the
      `ATFreeGamesBonus.md` citations. Checked in the scene: nothing but SlotView points into AT's
      layers; SlotView's start-up hid AT's five win-slot columns (active in the scene), so those layers
      were switched off before SlotView went. `SlotIcon.prefab` (with SymbolButtonHandler) is used only
      by AT's reels and win slots. SlotView's component came out of `SlotManager`, SymbolButtonHandler
      off `SlotIcon.prefab` (SlotView adds it back at runtime if it is ever used), AT's two layers were
      switched off, and the owner deleted `FramesView.cs`; **`SlotView.cs` is kept** for reuse (owner),
      so only FramesView's data went: `FreeGamesData`'s frames, `FrameChange`, `EndPrize`.
- [x] **2026-12-24 — The free games' look, as the reference** (`FeaturePopupView`; the screens in the
      scene). Owner: the texts didn't look like the reference;
      the left board's art is given (a placeholder until it comes apart). **The texts:** measured from
      the video, each is a face, a dark outline, **a gap, then a thin cyan ring** (not a solid glow up to
      the outline). The ring is a second copy of each text behind it that draws only an outline (one
      TextMeshPro material can't leave a gap); each text's sizes are on its `TextLook` in canvas units
      (`faceGrow`, `outlineSize`, `ringGap`, `ringSize`). The font is **Liberation Sans** (TextMeshPro's,
      already in the project) with its face pushed out: closer to the reference's tall, heavy letters
      than Roboto or Arial Bold. Built at 90 with 40 of padding (2048 × 1024) so the ring fits. Sizes from
      the video's letter heights: 196 / 94; 100, 121, 114, 131; the total's digits spaced 24; "Total Win"
      and "Awesome!" flat-coloured as in the video. The fields were renamed (`gamesCount`, `gamesLabel`,
      `boardCount`, `endYouAre`, `endAwesome`, `endAmount`, `endTotalWin`) so these apply over the saved
      values. **The left board:** the DCRFreeGames art on its Image at 1.4; its baked "0" covered by a
      window onto the ice beside it, mirrored (no seam); the count (yellow, thin black outline) over it,
      room for two digits. **Checked in play** against the video (owner's screenshot, scaled to the
      video's gem size): the count's height, strokes, outline, gap and ring within a pixel or two; then
      the ring's edges sharpened (`ringEdgeSoftness` 0.5, was 2) and the gap given a faint blue shade
      (`gapShade`, the ring copy's fill; the video's gap is darker than the board).
- [x] **2026-12-24 — The free games, as the reference** (`GameManager` "Free Games" region rewritten;
      `FeaturePopupView` rewritten as Diamond Crush's screens). Measured frame by frame (0–6.4 s and 58.6–65.7 s of the free-games video):
      **trigger** — the tree empties; 0.33 s on, "N / Free Games Awarded" (yellow "8", pink label,
      outlined, cyan glow) grows from tiny to full in ~0.22 s while the board's wash comes on (a copy
      of the frame image at 65%: the gems sink into the board's background, the frame looks the same);
      the left board fades in (0.3 s); the text holds 3.5 s and shrinks away (0.2 s) as the wash goes;
      the first game starts 0.5 s later on its own. **Games** — the count drops as each starts; the win
      box runs from 0 through the round, phase by phase, landing on the server's `totalWin` at each
      game's end; 0.6 s between games; no big win. **Retrigger** — the same text; the board's count
      takes the new games. **End** — 0.35 s after the last game, the button turns to TAKE and "You Are
      / Awesome! / total / Total Win" grows in with the wash (0.4 s); the tree empties; on TAKE the
      balance takes the round's pay, the win box shows GOOD LUCK!, the button SPIN, and the text, the
      wash and the left board fade out (0.4 s); the last free game's board stays. AT's START,
      transition, frames, orbs, FEATURE COMPLETE, per-game big win and board restore are no longer
      called (that code went with AT's code).
- [x] **2026-12-24 — The penguins' flight as in the reference** (owner: "much slower"; measured frame
      by frame at 25.8–26.9 s, 52.2 s and 56.6 s of the free-games video): each penguin starts as its
      own cell bursts (in a wave, as the wave reaches it), spinning about a turn per 0.33 s until just
      after it lands; it leaves as the one before lands; the flight is a straight line at an even
      speed, 0.3 s, shrinking from the cell's size to the spot's; no bounce. GridView now reports each
      penguin as it bursts (`SetPenguinLeaves`); the tree takes one at a time (`AddPenguin`). The
      size and timing fields were renamed (`landedImageFit`, `turnDuration`, `flightDuration`) so the
      new values apply over what the scene holds. This replaces the flight described in the two
      entries below.
- [x] **2026-12-24 — The penguins fly to the tree, step 2** (`GameManager`, `GridView`, `CellView`):
      as a pay phase bursts, GameManager sends its destroyed Bonus cells, in pay order, to the tree from
      their places on screen (`GridView.TryGetCellOnScreen`) and holds the board's fall
      (`GridView.HoldFall`); the tree's "landed" releases it. The screen waits after its numbers fade,
      before the survivors fall (on the last screen, before the game ends); a 20 s safety limit lets it
      go on with a warning. A burst penguin doesn't break: its symbol goes at once and its win number
      stays (`CellView.PlayLeave`), the flying penguin taking its place — only while a tree is wired
      (`GridView.SetPenguinsLeave`). In a wild's phase the penguins leave as the wild goes off. At the
      game's end the count sent is checked against the result's `bonusDestroyed` (a warning if not).
- [x] **2026-12-24 — The Bonus tree's view, step 1** (`BonusTreeView`, new; `GameManager`): the spots' labels from the init's award table (spot n = the
      games for n penguins, the crown "+" the extra per penguin); penguins spin on their cell (whole
      turns about the vertical axis), fly one after another (0.4 s apart, 0.1 s to the crown) along a
      curve dipping under the board, arrive 1.3× and settle; their spot's blue rises and its label
      hides; from the 8th on they light the crown and fade away. `Clear` (every game's start): the
      penguins vanish, the labels return, the blue drains from the top over 1.2 s. Quick spin halves
      every timing; STOP never reaches it (landing only). Nothing sends penguins yet (step 2). The
      round's total stays the server's `totalFreeGamesWin`, without the triggering win (owner,
      re-confirmed against the reference).
- [x] **2026-12-24 — The meter empties after the last cascade** (owner): once the board settles it
      goes back to 0 and every label to the normal font, instead of staying lit until the next spin.
- [x] **2026-12-23 — The meter's fonts and the free games' placeholders** (by the other developer,
      commits f8918a2 and d4b4311; scene and assets only, no code): three sprite fonts in
      `Graphics/FontSprites/DCR` — `3` (white) is `MeterView`'s **Label Sprites**, `1` (yellow) its
      **Reached Label Sprites**, `2` (yellow) not used yet; all three have sprites 0–9 the digits and
      10 the decimal point, as the code expects (11 a comma, 12–13 "A" / "a"). The meter's label size
      29 → 20, its fills a lighter blue. The Bonus tree's layout and the placeholder free-games UI
      (above). Also in these commits: the scene's `SocketIOManager.testToken` was changed to another
      token (put yours back if play doesn't connect), and the `com.unity.pipeline` package (an AI agent
      tool for driving the Editor) was added to `Packages/manifest.json` with `.agents/skills/` —
      owner to decide whether it stays.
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
      start from a bold TTF with room for the outlines. The text is in the scene (`PhaseTotal`).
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
      for symbols without frames.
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
- [x] **2026-12-15 — The board built in the scene** from the owner's mock; checked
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
