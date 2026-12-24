# Diamond Crush (SL-DCR) — how this project works

Context document for anyone, human or agent, picking this project up cold. It describes the game,
the backend contract, the architecture, the round lifecycle, the conventions, and the traps that are
expensive to rediscover.

**Read `ToDo.md` first.** This document describes how the project works; `ToDo.md` says what is open,
blocked or decided. If the two disagree, trust `ToDo.md`.

---

## Diamond Crush — the conversion in progress (updated 2026-12-24)

This project is **Aladdin's Treasure's client (SL-AT) being converted to Diamond Crush** (game id
`SL-DCR`). The code conversion began 2026-12-09. **The base game's
code is Diamond Crush's**: the backend is bound (the result filter, the `game:init`, the `result`,
the opening board, the result log), and the board (`GridView` / `CellView`), the spin logic, the
screen's look (§5) and the meter (`MeterView`) are built (§4, §5). **The board is in the scene**
(since 2026-12-15). **The free games are built** (2026-12-24: the Bonus tree, the penguins' flight,
the flow and the screens — §6, `FreeGames.md`). **AT's code is removed** (2026-12-24) except
`SlotView` and its tap handler, kept for reuse in a reel game (owner), and the few AT pieces still
used (the file tree in §1 marks them "(AT)").

Diamond Crush is a **different kind of game**: a 6 × 6 **cascading** match game, not a reel slot.
Matching groups are destroyed, the symbols above fall, new symbols fall in, and that repeats until a
screen destroys nothing. Its only feature is **free games**.

**Where things stand:**
- **The docs:** this file, `ToDo.md` (read first) and `FreeGames.md`.
- **The game's rules** below come from the `game:init` (captured 2026-12-04) and, where the init is
  silent, the backend's config `Config/SL-DCR_config.json` (reference, never loaded); checked against
  the player's rules page in the scene (2026-12-17). **The owner's description of the look** is in
  §5 ("How a screen should look", 2026-12-19) and `FreeGames.md`; the board's place comes from the
  owner's 1920 × 1080 mock (2026-12-15).
- **The backend:** the `game:init`, **four mock base spins** (2026-12-04) and **two logs**
  (2026-12-07, played with raised wild / Premium10X / Bonus weights: 27 results — triggers, two full
  free-games rounds and the games after them, every watermark colour, Persisting Wilds, ×10 and ×100,
  the free-games cap and the cascade limit) are captured and described (§3). **Both are bound**
  (2026-12-09, §3). **Every field of the `result` has now been seen.**
  (Log 2 ran with the backend's free-games cap set to 10, temporarily.)
- **The code:** sections 1–12 describe it as it is. Parts marked **(AT)** are Aladdin's Treasure's
  and are expected to be replaced or removed; the rest carries over (§13).

**Where the code came from.** Aladdin's Treasure was itself a conversion of *Wild Jokers*, which goes
back through *Gold of Luck* and *Golden Dynasty* to *Sizzling 7s*. Names from those games survive in
the code (`WinLine`, `activeLine`, `isInFreeSpins`, …) — §11 lists them. Their history is kept here
only where it explains the code.

---

## The game — Diamond Crush (from the init, the spins and the config)

Read from the `game:init` and the mock spins (§3) and, for what neither shows, from
`Config/SL-DCR_config.json`. Checked against the player's rules page in the scene (2026-12-17, "The
rules page" below — it differs on the pay order and the cap). The owner's description of the look
is in §5 and `FreeGames.md`. **Init** = the init
says so; **spin** = seen in a captured spin; **config only** = only the config file says so, and the
client gets it from nowhere at run time. "The log" = the first 2026-12-07 capture, "log 2" the
second (§3).

| Rule | Source |
|---|---|
| Board 6 × 6, bets, symbol ids / names / types | init |
| **Total bet = the bet** (no multiplier); free games cost nothing | spins (balance) |
| Meter: all 12 sections' slices and values; overflow holds the top value; counts on across a spin's screens; **resets every spin and every free game** | init; spins (all 12 sections, slice 596 in the log) |
| Group size 4 (wilds count toward it), max cascades 30 | init; spins |
| Wild ids, landing reels, the four explosion patterns | init; spins |
| A wild in a group is activated, not destroyed with it; it pays as it is spent, then its pattern; an explosion skips cells already destroyed and activated wilds; a wild in no group does nothing until an explosion destroys it like any symbol | spins |
| Wilds chain groups; one wild joins several groups; wilds stand in for the Bonus and Premium10X too | spins |
| Used-up wilds and destroyed Bonus pay on the meter; a Bonus destroyed by an explosion counts toward the trigger; a Bonus that only lands doesn't | spins |
| Wild pairs (side by side, left to right, a wild in one pair only) → watermarks or a Persisting Wild; the three watermarks' effects; a watermark lasts one screen | init; the log |
| The Persisting Wild: made in place, falls, explodes each screen, leaves from the bottom row or when in no group | init; the logs |
| Pay order: groups, then the Pink watermark, then each wild's explosion, bottom row first | spins |
| Premium10X ×10, ×100 on Blue; any symbol ×10 on Blue | init; the log |
| Free-games awards (4 → 8 … +5 above 7), retriggers, the cap of 100 | init; the logs (log 2 with the cap set to 10) |
| The cascade limit (30 refills) | init; log 2 |
| Platform jackpot values | init (`jackpotData`); `jackpot:sync` now and then |
| Reel weights, RTP | config only |

### Board and bet

- **6 × 6** (`gameData.matrix: {x: 6, y: 6}`). No paylines: `gameData` sends no `lines` at all, and
  `totalLines` is **1**.
- **Bets:** 19 levels, 0.5 … 50 (`gameData.bets`). **The total bet is the bet itself** (spin 1: bet
  index 0 sent, `totalBetAmount` 0.5, and the balance went 6457.93 → 6457.97 = − 0.50 + 0.54; spins
  2–4 continue the chain the same way). The bet display and every "× total bet" use the selected bet
  as is.
- **Platform jackpot:** the init carries the four tiers' values (`jackpotData`).

### Symbols

| Id | Name | Type | Notes |
|---|---|---|---|
| 0 | BlueDrop | base | gem |
| 1 | PinkHexagon | base | gem |
| 2 | OrangeOctagon | base | gem |
| 3 | PurpleDiamond | base | gem |
| 4 | TealTriangle | base | gem |
| 5 | GoldStar | base | gem |
| 6 | BlueSquare | base | gem |
| 7 | RedPentagon | base | gem |
| 8 | Premium10X | premium | pays **10× the meter value** (100× on a Blue watermark). A wild standing in for it doesn't pay 10× |
| 9 | Bonus (penguin) | bonus | 4+ destroyed in one game trigger the free games. Wilds don't count for it |
| 10 | UnstableWild (pink) | unstableWild | lands on reels 2–5; when activated destroys the **8 surrounding** cells |
| 11 | ShatteringWild (blue) | shatteringWild | lands on reels 2–5; destroys its **whole row and column** |
| 12 | ShockingWild (green) | shockingWild | lands on reels 2–5; destroys **both full diagonals** through it |
| 13 | PersistingWild | persistingWild | **never lands**; made when two like wilds pair (below) |

"Reels 2–5" is `features.wilds.landingReels` [1, 2, 3, 4] (0-based) — the two edge columns of the
six never land a wild. The init's symbol table sends `id`, `name`, `type`, `payMultiplier` (10 for
Premium10X, 1 for the rest) and a prose `description` — **no `group` and no paytable**: a symbol's
role is its `type`, and nothing pays by match count (the meter pays). Config only: every symbol has a
base reel weight and a free-games weight; the free games' reels carry more Premium10X and wilds and
fewer Bonus.

### Matching groups and the cascade

- A **Matching Group** is **4 or more of the same symbol connected horizontally and/or vertically**.
- Every symbol in a group is **destroyed** — except Unstable, Shattering and Shocking wilds, which are
  **activated** instead (and then explode their pattern). Spin 1: three PurpleDiamonds and a Shocking
  Wild made a group of 4; the three were destroyed with the group, the wild in its own step after —
  itself first ("spent"), then its diagonals, skipping a cell the group had already destroyed.
- **Wilds count toward the 4** (spin 2: three GoldStars and a wild; spin 3: two PurpleDiamonds and
  three wilds made a group of 5).
- Wilds are **wild for every symbol except the other wilds**, the Bonus and Premium10X included (the
  log: Bonus groups of 4 holding 3 wilds; Premium10X groups). The Persisting Wild and **Green
  watermark cells** are wild the same way. Wilds **chain** groups, and one wild **may join several
  groups** (spin 3: two wilds sat in all three of the screen's groups, and the two TealTriangles
  connected only through wilds).
- **An activated wild is immune** to other wilds' explosions (spin 3: a Shattering Wild's column and a
  Shocking Wild's diagonal each crossed another activated wild and left it).
- **A wild in no group does nothing**: it stays and falls with the cascade like any symbol (spin 2: a
  Shattering Wild fell two screens untouched; spin 4: a lone Shocking Wild, a losing spin). **If
  another wild's explosion reaches it, it is destroyed and paid like any symbol — it doesn't explode**
  (4 times in the log).
- **The cascade:** destroyed symbols are removed, the rest fall, new symbols fall in from above. This
  repeats until a screen destroys nothing — **not "until no group"**: a screen with no group can
  still destroy (log 2: two Persisting Wilds in no group exploding on their own). Safety limit
  `maxCascades` 30: the 30th refill's screen is still paid but not refilled (log 2: a free game hit
  it — 31 screens, `maxCascadesReached` true, the last screen destroying 18 cells that are never
  refilled; it made no pairs). How the board should look then, with holes where the last cells went,
  is open.

### The Pay Per Symbol meter

**Every destroyed symbol pays**, through a meter:

- The meter has **12 sections** of **6, 8, 10 … 28 slices** (204 in all). Section values are **0.02,
  0.04, 0.08, 0.12, 0.16, 0.20, 0.24, 0.30, 0.40, 0.60, 0.80, 1.00 × total bet**.
- Starting from the bottom, **each destroyed symbol lights one slice and pays the value of that
  slice's section**. **Past the top (slice 204), every further symbol pays the top section's value**
  (`overflow: holdTopSection`; the log's big free game ran to slice 596, all past 204 at the top
  value). All 12 sections' slices and values are confirmed by the log.
- **The meter keeps counting across all the screens of one spin** (spin 1: slices 1–9, 10–14, 15–22
  over three screens) and **resets every spin** (spins 2–4, back to back: each starts again at slice
  1, the losing spin ends at 0) — **free games included**: each free game starts again at slice 1.
- **A slice's cash = the section's `valueMultiplier` × the result's `meterBet`** (spin 1: 0.01 /
  0.02 / 0.04 at `meterBet` 0.5 — sections 1, 2, 3). In the base game `meterBet` = the total bet; in
  the free games `meterBet` is **the triggering game's bet** (the log: 0.5, while `totalBetAmount` is
  0). That is what "the meter values of the triggering game" means — the lit slices don't carry over.
- **Used-up wilds and destroyed Bonus symbols light a slice and pay too** (spin 1: the spent Shocking
  Wild and an exploded Bonus each paid 0.04).
- **A cell's win = slice value × its `multiplier`**: 10 on a Blue watermark cell, 10 for Premium10X,
  100 for Premium10X on Blue; otherwise 1 (every cell in the log fits this).

### Wild pairs, watermarks and the Persisting Wild

All of this is confirmed by the log (18 pairs: 7 blue, 3 pink, 2 green, 6 making Persisting Wilds).

- **Two of Unstable / Shattering / Shocking, side by side in a row and both activated**, make a
  **pair**. Pairs form **left to right and a wild is in one pair only**: three activated wilds in a
  row (Shattering, Unstable, Shocking) paired the first two and left the third alone. The two need not
  be in the same group, and both still explode their own patterns. Wilds one above the other never
  pair (spin 3).
- **Two different wilds leave a watermark** over an area taken from one of them (the wild's own cell
  included):

  | Pair | Area from | Watermark | Effect |
  |---|---|---|---|
  | Unstable + Shattering | Unstable (8 around + itself: 9 cells, fewer at an edge) | **Pink** | after the groups are destroyed, the other symbols on pink cells are destroyed too, as their own pay step; activated and Persisting Wilds are spared (they go in their own steps) |
  | Unstable + Shocking | Shocking (its diagonals + itself) | **Green** | the cell is **wild** for every group, like a wild, and can join several groups; whatever symbol sits on it is destroyed with the group. A non-Bonus symbol on it doesn't count for the Bonus, and doesn't get the 10× when it stands in for Premium10X (a Bonus on it, destroyed in another symbol's group, does count) |
  | Shattering + Shocking | Shattering (row + column + itself: 11 cells) | **Blue** | anything destroyed on a blue cell pays **×10** (Premium10X: **×100**) — groups, explosions, spent wilds and Persisting Wilds alike |

- **A watermark lasts exactly one screen — the next one.** It is made on a screen (`newWatermarks`)
  and applies to the screen after the fall (`activeWatermarks`), then is gone. **It belongs to board
  positions, not to symbols**: whatever falls into a marked cell gets the effect. Two areas of the
  same colour that overlap just make the cell that colour once (two blue pairs on one screen: 20
  cells, no ×100). **Two colours on one cell both apply** (log 2, 16 cells: pink + blue — destroyed
  by the Pink step and paid ×10; pink + green). The order of the colours in the list varies.
- **Two of the same wild** each explode their own pattern **without being paid or removed**, and
  turn into **Persisting Wilds** in place (`transformedToPersisting`); they then fall with the
  cascade. The Persisting Wild (13) is wild for everything but the other three wilds. On **every
  later screen where it is in a group** it is activated (kind `persisting`) and **explodes the 8
  cells around it**; it **stays** — unless it is **on the bottom row**: then it explodes one last
  time, **is paid and is removed** (cause `persistingRemoved`, first in its step). **In no group** it
  also explodes one last time, is paid and is removed, wherever it is — it is not listed in
  `activatedWilds`, but has its explosion step in the usual bottom-up order (log 2: 6 times, once
  above the bottom row). Over both logs (82 Persisting Wilds) **none was ever left on an end board**,
  so none carries into the next game. **Not seen:** one hit by another wild's explosion.

### Pay order

Matched to the real game's spins (backend, 2026-11-24). Within a screen:

1. all Matching Group symbols — group by group, in symbol order, flood-filled from the first cell
   found scanning **from the bottom row up** (a group's own symbol, never a wild);
2. then the Pink-watermark destructions (one pay step, `kind` `"watermark"`);
3. then each activated wild — Persisting Wilds included — as its own step, bottom row first, left to
   right: the used-up wild first (or the leaving Persisting Wild), then its pattern. A wild turning
   into a Persisting Wild, and a Persisting Wild that stays, pay only their pattern;
4. then wilds that leave without exploding (not seen).

Multiplied symbols (Premium10X, Blue watermark) are paid **in their turn**, not deferred — contrary to
the written rules (the rules page, below, also says top to bottom). This matters to the client because the meter's slice decides each symbol's value,
so the order the server pays in is the order the meter must light. **The client never works the order
out**: each screen's `paySteps` list the destroyed cells in pay order, each with its `meterSlice`
(§3). The spins match steps 1 and 3: groups in symbol order (spin 1: OrangeOctagon 2 before
RedPentagon 7; spin 3: PurpleDiamond, TealTriangle, GoldStar), each starting from its lowest, leftmost
**non-wild** cell; then the wilds' steps, bottom row first (spin 3: rows 3, 2, 1). The log matches
2 and 3 on every screen (31 screens).

### Free games

- **4 or more Bonus destroyed in one game** trigger the free games: **4 → 8, 5 → 10, 6 → 15, 7 → 20**,
  and **+5 for every Bonus above 7**.
- Wilds, and non-Bonus symbols on Green watermark cells, don't count. **A Bonus destroyed by an
  explosion does count** (spin 1: `bonusDestroyed` 1 for a Bonus on a Shocking Wild's diagonal; spin
  3: 2 from an Unstable Wild). **A Bonus that only lands doesn't** (spin 4: four on the board, none
  destroyed, `bonusDestroyed` 0). The count is per game, across all its screens
  (`payload.bonusDestroyed`).
- The free games use **another reel set** (config) and **pay at the triggering game's bet**
  (`meterBet`), costing nothing (`totalBetAmount` 0). Each free game is a whole game: its own
  cascades, and its meter starts again at slice 1. Each free game's win reaches the balance at once.
- **4+ Bonus in a free game award more games** the same way (the log: both free games retriggered, +8
  and +84).
- **One trigger's games are capped at 100 in total**, retriggers included (`maxTotalFreeGames`, not
  in the init or the written rules). The log: 82 Bonus in one free game would award 395 by the
  table; it awarded **84**, exactly what brought the total to 100.
- **Log 2 ran with the cap set to 10** (the owner changed the backend for the capture). It shows the
  cap at work from the start: each trigger (30, 30 and 10 Bonus — the table says 135, 135, 35)
  awarded **10**, and with the cap reached no free game could add any: up to 98 Bonus destroyed,
  `awarded` 0 **and `triggered` false**. So `triggered` means "games were awarded", not "4+ Bonus
  were destroyed". The client computes none of this: it shows `awarded` / `remaining`.
- **The round ends** on the free game whose block says `inFreeGames` false, `remaining` 0. The next
  request is a base game again (the bet is taken). `totalFreeGamesWin` on the last game is the
  round's total; a new trigger starts it again from 0.

### Maths (config note)

Simulated RTP 94.3–94.6 %: base ~74 %, free games ~20.5 %; a hit ~55 % of games; free games about 1
in 83, ~11.3 games per trigger. The real reel weights are unknown.

### The rules page (the scene's `InfoPageObject`, read 2026-12-17)

The player's rules page, built by the owner in the scene: `InfoPageObject → InfoPage → Viewport →
Content`, a scroll view. It is **fixed text** — one TMP object per printed line (`Body (1)` …
`Body (159)`), so a sentence runs over several objects and the full stops lose their spaces where
lines join. No code writes into it (AT's paytable code, `UIManager.paytableTexts`, was removed
2026-12-24). Its sections, top to bottom:

- **Title** "PAYTABLE", then **matching groups**: 4+ of a symbol connected horizontally and/or
  vertically; every symbol in a group is destroyed except the Unstable, Shattering and Shocking wilds;
  those three land only on reels 2–5; the four wilds are wild for every symbol except each other.
- **Base Symbols**: the 8 gems, then a tile each for the four wilds, Premium10X, the three watermarks
  and the Bonus. The watermark tiles show what each does: **Pink — a bomb** (destroy), **Green —
  "WILD"**, **Blue — "10X"**.
- **How to play — the meter**: each destroyed symbol lights one slice, from the bottom, and pays the
  lit section's cash value; Premium10X pays 10×; "all values on the meter have already been multiplied
  by the bet multiplier". **The pay order as written**: symbols destroyed together are evaluated top
  to bottom, then left to right; Premium10X and other multiplied symbols after the rest; Premium10X on
  watermarked spaces last. A symbol standing in for Premium10X doesn't pay 10×.
- **How to play — the cascade**: symbols fall in from above; groups are paid and destroyed; the board
  cascades to fill the spaces, and new groups pay; this repeats until no symbol can be destroyed with
  every space filled; then the meter resets and the game ends. At most **30 cascades** a game.
- **Activating wilds**: the three landing wilds in a group are activated; once the group's other
  symbols are destroyed, the activated wilds are evaluated top to bottom, left to right, and destroy
  their pattern — **Unstable: the spaces connected to it** (the 8 around), **Shattering: its row and
  column**, **Shocking: its diagonals**. Activated wilds are not destroyed by each other's patterns.
- **Wild pairs**: two of the three landing wilds, horizontally adjacent and activated in a group,
  pair, left to right:
  - Unstable + Shattering → the Unstable's area turns **Pink**: on the next evaluation, the remaining
    symbols on it (activated wilds spared) are destroyed after the groups.
  - Unstable + Shocking → the Shocking's area turns **Green**: on the next evaluation, the symbols on
    it are wild for everything except the four wilds; one standing in for Premium10X doesn't pay 10×.
  - Shattering + Shocking → the Shattering's area turns **Blue**: on the next evaluation, symbols
    destroyed on it pay 10× the meter's value, Premium10X 100×.
  - Two like wilds → both become **Persisting Wilds**: activated whenever in a group, the Unstable
    pattern, independent of each other; they stay until they reach the bottom row or are in no
    winning group; wild for everything except the three landing wilds.
  - **Watermarks** are removed after the one evaluation that follows them. A space under two
    watermarks does both — and **is drawn as a striped space in the two colours**.
- **Free Games Bonus**: 4+ Bonus destroyed in a game trigger it; stand-ins don't count, nor do the
  wilds or non-Bonus symbols on Green; **4 → 8, 5 → 10, 6 → 15, 7 → 20, +5 for each one more**. The
  free games use another reel set with the same combinations, keep the triggering game's meter
  values, and 4+ Bonus in a free game add games the same way, to those remaining.
- An **InfoBackBtn** closes it.

**Against the server.** Everything above matches the spins (this section's earlier parts) except:

| The page says | The server does | |
|---|---|---|
| Symbols destroyed together are evaluated **top to bottom**, then left to right | groups in symbol order, each flood-filled **from the bottom row up** ("Pay order") | the client lights the meter in the server's order either way; which is right is the backend's / owner's call |
| Activated wilds are evaluated **top to bottom**, left to right | **bottom row first**, left to right | as above |
| Premium10X and multiplied symbols are evaluated **after** the others; Premium10X on watermarks last | paid **in their turn** | as above — the meter's slice decides a symbol's value, so the order changes the win |
| Meter values are already "multiplied by the bet multiplier" | the cash is the section value × `meterBet` | reads as the cash at the current bet — `MeterView.valueDisplay` (`ToDo.md`, "Rules to settle") |
| — (no cap) | one trigger's games are capped at **100** | the page doesn't say so |

### Open

What is still undecided about the game — the meter's labels, the pay order (the rules page vs the
server), the board after the cascade limit, the jackpot — is in `ToDo.md`, "Rules to settle". How a
screen looks is in §5; the free games' look in `FreeGames.md`.

---

## 1. Stack and layout

| | |
|---|---|
| Unity | 6000.3.24f1 |
| Pipeline | URP, **Renderer2D** |
| Target | WebGL, **landscape only** |
| Scene | one — `Assets/SL-DCR/Scenes/GameScene.unity` |
| Tweening | DOTween (no TextMeshPro module — see §10) |
| Animation | `ImageAnimation` (sprite frames) and **Spine** (`spine-unity`; assets in `Graphics/Animations/SpineAnimations`) |
| Transport | Socket.IO via Best.SocketIO, namespace `playground` |
| JSON | Newtonsoft inbound; `JsonUtility` for the spin request, Newtonsoft for the jackpot request |

The canvas is **Screen Space – Camera**, reference resolution **1920 x 1080** (landscape), on a
**perspective** camera with `planeDistance: 100`.

```
Assets/SL-DCR/Scripts/
├── BackEnd/
│   ├── SocketIOManager.cs   transport edge: connect, auth, events, emit     (~790, PROTECTED)
│   └── JSFunctCalls.cs      browser bridge: postMessage, fullscreen, visibility
├── Config/
│   └── SL-DCR_config.json   the backend's own Diamond Crush config — reference only, never loaded
├── Core/
│   └── GameDataModels.cs    every wire model, every client model, InitDataConverter       (~1860)
├── Managers/
│   ├── GameManager.cs       THE CONTROLLER: round state, the spin lifecycle              (~1150)
│   ├── GridView.cs          Diamond Crush's board: fixed items, the spin, each screen (§5) (~1310)
│   ├── CellView.cs          one animation slot on the board's animation layer (§5)      (~640)
│   ├── MeterView.cs         the Pay Per Symbol meter: 12 sections, lit from the server's slices (§5) (~220)
│   ├── SlotView.cs          (AT) the old reel board — kept for reuse in a reel game; not in the scene (~2020)
│   ├── SpineAnimController.cs   plays one SkeletonGraphic: Play / Stop / duration (vendor-supplied — leave as is)
│   ├── UIManager.cs         buttons, panels, popups, autoplay, the win box, jackpots     (~1850)
│   ├── AudioManager.cs      every cue, one method per cue                                 (~420)
│   └── PopupManager.cs      connection / error / exit popups                (~720, PROTECTED)
├── Feature/                 the free games' views
│   ├── FeaturePopupView.cs  Diamond Crush's free-games screens (§6)
│   └── FreeGameView.cs      (AT) transition, background swap, top panel — kept for the background change
├── Helper/
│   ├── ImageAnimation.cs    sprite-sequence player, single- and two-phase   (~400, PROTECTED)
│   ├── SpriteTextFormatter.cs   money / digit / X-value formatting for sprite fonts
│   ├── SymbolInfoCard.cs    tap-a-symbol card (no tap handler on the new board yet — ToDo)
│   ├── SymbolButtonHandler.cs   (AT) SlotView's tap handler — kept with SlotView
│   ├── SpinButtonHoldHandler.cs   hold Spin to open autoplay
│   └── OrientationChange.cs canvas match polling
└── Docs/                    these documents (versioned since 2026-12-04)
```

**Build check without opening Unity.** `dotnet build` does **not** work on the owner's machine — there
is no .NET SDK installed. Instead, compile with the Roslyn compiler bundled inside Unity, feeding it
a response file built by parsing `Assembly-CSharp.csproj` (in the project root) for its sources,
references and `DefineConstants`. Flags: `-target:library -nostdlib -langversion:9.0 -unsafe`.

| | macOS (this machine, 2026-12-04) | Windows |
|---|---|---|
| Compiler | `/Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/Resources/Scripting/DotNetSdkRoslyn/csc.dll` | `C:\Program Files\Unity\Hub\Editor\6000.3.24f1\Editor\Data\DotNetSdkRoslyn\csc.dll` |
| Runtime | `…/Contents/Resources/Scripting/NetCoreRuntime/dotnet` | `…\Editor\Data\NetCoreRuntime\dotnet.exe` |

Run it as `dotnet csc.dll @build.rsp`. Gotchas: use **absolute** source and `HintPath` paths;
**decode XML entities** in the `.csproj` paths (`&amp;` → `&` — the TextMesh Pro "Examples &
Extras" sources fail with CS2001 otherwise); add each `ProjectReference` as
`Library/ScriptAssemblies/<name>.dll` (Best.SocketIO and friends — without them, CS0246 on `Best`);
and Unity only regenerates the `.csproj` after it recompiles, so a script created since then must be
added to the list by hand. Write the response file and the output DLL to a scratch folder, never into
the project. Do this after every code change.

---

## 2. Architecture — MVC, and it is not optional

| Layer | Files |
|---|---|
| **Model** | `Core/GameDataModels.cs` — wire DTOs, client `GameConfig`/`SpinResult`, and `InitDataConverter` |
| **View** | `GridView` / `CellView`, `MeterView`, `SlotView` (AT), `UIManager`, `FreeGameView`, `FeaturePopupView`, `PopupManager` |
| **Controller** | `GameManager` |
| **Transport edge** | `BackEnd/SocketIOManager.cs` |

Three rules hold the whole thing together:

1. **Views never call back into game logic.** They take callbacks and report when a sequence
   finishes. `SlotView` has no idea a free-games round exists; `FreeGameView` never requests a spin.
2. **`GameManager` owns round state and drives the views.** `isInFreeSpins`, `freeSpinsRoundWin` and
   the rest of the round's state live there and only there.
3. **`SocketIOManager` deserializes and hands off.** It holds no game rules.

**The game is server-authoritative.** The client is a renderer. Never compute a win, a balance or a
symbol outcome locally — every figure on screen comes from the server, already resolved. The one
exception is the optimistic bet deduction at spin start, which the response's balance overwrites.
For Diamond Crush this extends to the cascade: **every screen, group, explosion and meter step comes
from the server** — the client never decides a match or a fall. (The converter does read the
falls off the server's data — which symbol moves from where to where — because the server sends
the board, the destroyed cells and the refill but no list of moves; it can only reach the board the
server sent, and is checked against it, §3.)

**The callback convention**, used wherever a sequence takes time:

```csharp
view.PlaySomething(data, onStageComplete, onComplete);   // view reports, caller decides what next
```

**The caller never waits on a duration it computed itself.** Reel stops, quick stops and count-ups all
report completion. A hand-tuned delay against an animation is the single most repeated source of
bugs in this codebase's history.

---

## 3. The backend contract

### Connection and auth

1. `SocketIOManager.Start` calls `RequestAuthToken()`. In WebGL it asks the page for a token via
   `JSManager.SendCustomMessage("authToken")`; in the editor it falls back to `testToken` and
   `testSocketURL` serialized on the component.
2. The page answers by calling `ReceiveAuthToken(json)` on the GameObject by name. Re-auth with
   identical values is ignored; different values tear the socket down and rebuild it.
3. `InitializeSocket()` builds a `SocketManager` with `options.Auth = { token }` and takes the
   namespace socket (`/playground`).

This whole layer is **platform transport**, not game code — past conversions needed nothing here
beyond `GenerateRandomMatrix` (the opening board) and the spin request. **Diamond Crush's opening
board** (2026-12-09): `reelCount` × `rowCount` from the init, column-major (`[col][row]`); drawn from
every symbol but the wilds and the Bonus (Premium10X allowed); each cell takes only a symbol that
keeps its connected group under `minGroupSize`, so the idle board shows no match (checked on 20 000
boards by a copy of the algorithm: largest group 3, a fitting symbol always found).

### Inbound events

| Event | Payload | Handled by |
|---|---|---|
| `game:init` | `InitData` — bets, symbol table, features, balance, jackpot values | `OnInitReceived` → `InitDataConverter` → `GameManager.OnInitDataReceived` |
| `result` | `ServerSpinResponse` — one spin | `OnResultReceived` → converter → `GameManager.OnSpinResultReceived`. Only messages with `"steps":` get through (Diamond Crush's results have no `id`; AT's filter wanted `"id":"ResultData"`, changed 2026-12-09) |
| `balance:sync` | `{ balance }` | writes `playerData.balance`, refreshes the display |
| `jackpot:sync` | `{ values }` | `UIManager.UpdateJackpotDisplay` — platform jackpot values |
| `AnotherDevice` | — | popup; the session was taken over elsewhere |
| `pong` | ping echo | latency display; missed pongs raise the reconnection popup |

### Outbound

| Emit | Payload |
|---|---|
| `request` | `{"type":"SPIN","payload":{"betIndex":N}}` — `JsonUtility.ToJson(SpinRequest)` |
| `request` | `{"type":"JACKPOT_OPEN","payload":{"tier":"grand"}}` — a jackpot button; fire-and-forget |
| `ping` | every few seconds; `MAX_MISSED_PONGS` consecutive misses raises the reconnection popup |

**There is no free-game flag in the spin request.** The server owns round state; the client sends a
bet index and reads what comes back. (The backend's mock client also sends `"spins": 100`; this
client deliberately does not.)

**Jackpot open** asks the platform to show its own jackpot overlay for a tier. A 1-second debounce is
shared across all tiers, since only one overlay can be open.

### `game:init` — Diamond Crush (captured 2026-12-04, bound 2026-12-09)

Sent as a JSON string, `id: "initData"`. Every key, as sent:

```
gameData.bets                 List<double>   19 levels: 0.5, 1 … 5 (step 0.5), 10 … 50 (step 5)
gameData.totalLines           int            1
gameData.matrix               { x 6, y 6 }   columns × rows
features.meter                { valueBase "totalBet", referenceBet 1,
                                sections [ { slices, valueMultiplier, displayValueAtReferenceBet } × 12 ] }
                                — slices 6, 8 … 28; valueMultiplier 0.02 … 1 (= the display value at bet 1)
features.maxCascades          int            30
features.minGroupSize         int            4
features.wilds                { landingReels [1,2,3,4],
                                types { unstable   { symbolId 10, pattern "adjacent8" },
                                        shattering { symbolId 11, pattern "rowAndColumn" },
                                        shocking   { symbolId 12, pattern "diagonals" },
                                        persisting { symbolId 13, pattern "adjacent8",
                                                     removeOnBottomRow, removeWhenNotInGroup,
                                                     explodeWhenNotInGroup — all true } } }
features.wildPairs            { enabled, combos [ { pair [typeA, typeB], watermark, areaFrom } × 3 ] }
features.watermarks           { blue  { effect "payMultiplier", multiplier 10, premiumMultiplier 100, description },
                                pink  { effect "destroy", sparesActivatedWilds true, description },
                                green { effect "wild", description } }
features.freeGames            { enabled, bonusSymbolId 9, minBonus 4,
                                awards { "4": 8, "5": 10, "6": 15, "7": 20 },
                                extraGamesPerBonusAbove { above 7, games 5 } }
uiData.paylines.symbols[]     { id, name, type, payMultiplier, description } × 14
player.balance                double         6457.93 on the capture
jackpotData.values            { miniJackpot, minorJackpot, majorJackpot, grandJackpot } — STRINGS,
                                "62.17" / "124.35" / "186.52" / "248.70" on the capture
```

**Notes for binding it:**
- **Symbol roles come from `type`**: `base`, `premium`, `bonus`, `unstableWild`, `shatteringWild`,
  `shockingWild`, `persistingWild`. The feature blocks name the same ids (`features.wilds.types.*.symbolId`,
  `features.freeGames.bonusSymbolId`) — cross-check the two, as the AT converter did for its Wild.
- **`awards` is keyed by Bonus count as a string**; above the highest key (7) each extra Bonus adds
  `extraGamesPerBonusAbove.games`. The client never needs to work out an award — the result will say
  — but the info page may show the table.
- **`matrix` is `{x, y}` — read x as columns, y as rows** (both 6, so the capture can't tell; confirm
  from a spin's board).
- **The meter's money is `valueMultiplier` × the result's `meterBet`** (`valueBase "totalBet"`; in
  the base game `meterBet` is the total bet). The meter's labels show the scaled amount
  (`MeterView.valueDisplay` `AtCurrentBet`, §5).
- **`jackpotData` is already read**: `OnInitReceived` passes it to `UIManager.UpdateJackpotDisplay`, the
  same as a `jackpot:sync`.
- **Not sent** (AT sent them): `lines`, `creditDivisor`, `features.scatter` / `wild`, any `group`,
  `minMatch` or paytable.

**How it is bound** (`InitDataConverter.ConvertToGameConfig` → `GameConfig`, 2026-12-09). Checked
by running the converter on an init rebuilt from the config and the key list above (no raw init was
kept): every value came out as above, and no error was logged.
- `matrix.x` / `y` → `reelCount` (the columns; AT's name, kept while AT's views read it) / `rowCount`;
  a missing one logs and assumes 6. `activeLine` (the bet multiplier) is **1**; `totalLines` →
  `waysCount` (1, the line-count label).
- The symbol table → `symbols` (`id`, `name`, `type` as the `SymbolType` enum, `payMultiplier`,
  `description`; `isWild` for the four wilds, `isScatter` for the Bonus; `multipliers` empty). Roles
  come from `type`: `bonusSymbolId`, `premiumSymbolId`, and one `WildConfig` per wild (`WildKind`,
  id, `pattern` and the Persisting Wild's three flags from `features.wilds.types`, whose ids are only
  cross-checked). An unknown type, or a second symbol of one role, is logged.
- `features.meter` → `meterSections` (slices, `valueMultiplier`, `displayValueAtReferenceBet`) and
  `meterReferenceBet`; a `valueBase` other than `"totalBet"` is logged. `landingReels` →
  `wildLandingColumns`; `maxCascades`, `minGroupSize` as sent.
- `wildPairs` → `wildPairsEnabled`, `wildPairCombos` (`wildA`, `wildB`, `WatermarkColour`,
  `areaFrom`); `watermarks` → one `WatermarkConfig` per colour. `ParseWildKind` /
  `ParseWatermarkColour` read the names, for the result too.
- `freeGames` → `freeGamesEnabled`, `freeGamesMinBonus`, `freeGamesAwards` (Bonus count → games),
  `freeGamesExtraAbove` / `freeGamesExtraPerBonus`; its `bonusSymbolId` is only cross-checked.
- **(AT) fields kept for `SlotView`** (kept for reuse, owner; on no object), set so it would stay idle:
  `wildSymbolId` -1, `freeSpinsSymbolId` -1 (no BlueOrb anticipation or loops), the wild-reel lists
  and `freeGamesExcludedSymbolIds` empty, `paylines` empty. (AT's `scatterSymbolId` is gone: only
  the opening board read it.)

### `result` — Diamond Crush (eight mock spins captured 2026-12-04 / 07, bound 2026-12-09)

All at bet index 0 (bet 0.5), from the backend's mock client, which also sends `"spins": 100` in the
request (this client won't). Spins 1–4 (2026-12-04, normal weights) — spins 2–4 back to back:

| Spin | Screens | What happens | Slices | Win | Balance |
|---|---|---|---|---|---|
| 1 | 4 | two groups (OrangeOctagon 4, RedPentagon 5) → one group (BlueDrop 5) → a PurpleDiamond group of 4 holding a **Shocking Wild** from the second refill; its diagonals destroy 4 more, a Bonus among them → nothing | 22 | 0.54 | 6457.97 |
| 2 | 3 | a GoldStar group of 4 holding a **Shocking Wild** (diagonals destroy 4) → a BlueDrop group of 4 → nothing | 12 | 0.18 | 6457.65 |
| 3 | 3 | **three groups sharing three wilds** (PurpleDiamond, TealTriangle, GoldStar, 5 each; two **Shattering** and one Shocking) — 7 destroyed, then the three explosions (6 + 6 + 4) → a BlueDrop group of 5 holding an **Unstable Wild** from the refill; its 8 surroundings destroy 5 more, 2 Bonus among them → nothing | 36 | 1.34 | 6458.49 |
| 4 | 1 | **a loss**: nothing matches; a lone Shocking Wild and four Bonus on the board do nothing | 0 | 0 | 6457.99 |

**The log** (2026-12-07, four results back to back, played with the wilds, Premium10X and Bonus
weighted up so the features show — the figures are not typical):

| # | Game | Screens | What happens | Slices | Win | Balance |
|---|---|---|---|---|---|---|
| L1 | base | 1 | a loss | 0 | 0 | 21150.32 |
| L2 | base | 3 | 5 explosions, three Premium10X at ×10; **4 Bonus destroyed → free games triggered, 8 awarded** | 36 | 2.78 | 21152.60 |
| L3 | free game 1 | 3 | a **Blue** pair; ×10 cells; 4 Bonus → **retrigger +8** (16 in all) | 49 | 5.62 | 21158.22 |
| L4 | free game 2 | 24 | 23 refills: 17 pairs (blue, pink, green, 12 Persisting Wilds), Pink pay steps, one **×100** Premium10X on Blue; meter to **slice 596**; **82 Bonus → +84, capped at 100 games** | 596 | 490.25 | 21648.47 |

That round was not played to its end (98 games left).

**Log 2** (2026-12-07, 23 results back to back, same weights, **the free-games cap set to 10** on the
backend; a `jackpot:sync` arrived once, mid-round):
a base game with 30 Bonus destroyed triggers **10** games → ten free games (one of them **hits the
30-refill limit**: 31 screens, 741 slices, 470.68; none retriggers, though some destroy up to
98 Bonus) → the last says `inFreeGames` false, `remaining` 0, round total 936.26 → a base game (bet
taken) that triggers again with 30 Bonus, **10** games → ten free games (one a loss: one screen,
nothing destroyed), round total 1175.56 → a base game that triggers again with 10 Bonus, **10**
games. Balance 21732.02 → 23947.81, every step accounted for.

Every figure was checked with a script — spins 1–4's 11 screens for cells, groups, explosions, meter,
fall, totals and balance; the logs' 31 + 248 screens in full: each screen's cells, the groups (against
an independent flood fill, with Green cells as wilds), each explosion (against its pattern), each
cell's watermarks and multiplier, wins and slices (against the meter's sections), the fall and
refill (with Persisting Wilds), the watermarks' lifetime, the Bonus counts and awards, the totals,
the free-games counters and the balance chain. No mismatch.

**One spin is a list of screens (`steps`), not one board.**

```
success                      bool
matrix                       List<List<string>>  ROW-major [row][col], 6 × 6, row 0 at the TOP — the FIRST
                             screen (= steps[0].matrix), NOT the final board (AT's matrix was the final one)
payload.totalBetAmount       double   0.5 — the bet (no multiplier); 0 in a free game
payload.meterBet             double   0.5 — what the meter's values are multiplied by; in a free game,
                                      the triggering game's bet
payload.isFreeGame           bool     false; true in a free game
payload.winAmount            double   0.54 — this game's win (= the sum of the steps' winAmount)
payload.grandTotalWin        double   0.54 — THE figure to display (equal to winAmount in every capture,
                                      free games included — not the round's total)
payload.netReturnRatio       double   1.08 — grandTotalWin ÷ total bet (÷ meterBet in a free game)
payload.cascades             int      3 — refills (= steps − 1)
payload.maxCascadesReached   bool     false
payload.meter                { slicesLit 22, sectionIndex 2 } — the meter at the end of the spin (section 0-based)
payload.bonusDestroyed       int      1 — Bonus destroyed over the whole spin
payload.freeGames            only on the trigger and in free games (absent on other base spins):
  triggered                  bool     true when THIS game awarded games (the trigger, or a retrigger)
  awarded                    int      games THIS game awarded (after the cap); 0 presumably otherwise
  inFreeGames                bool     true from the trigger on
  remaining                  int      games still to play
  total                      int      games awarded so far, the trigger's and retriggers' (≤ 100)
  played                     int      free games played (0 on the trigger)
  totalFreeGamesWin          double   the free games' wins so far (the trigger's own win not included)
payload.steps[]              one per screen, in order (below)
player.balance               double   already includes this spin (bet taken, win paid — each free
                                      game's win is paid at once)
```

The `freeGames` block, through a round: the trigger has `triggered` true, `played` 0; an ordinary
free game `triggered` false, `awarded` 0; **the last free game `inFreeGames` false, `remaining` 0**
(there is no `isCompleted`); the base game after the round has no block, unless it triggers again —
then a fresh one with `totalFreeGamesWin` 0. `grandTotalWin` stays the game's own win throughout,
the last free game included; the round's total is `totalFreeGamesWin`.

Each **step** (one screen):

```
index                        0, 1, 2 …
matrix                       the screen as it is BEFORE anything is destroyed (row-major, row 0 top)
activeWatermarks[]           { row, col, watermarks ["blue" | "pink" | "green"] } — the cells marked on THIS
                             screen (= the previous screen's newWatermarks); one colour per cell seen
groups[]                     { symbolId, symbolName, positions[{row,col}] } — wilds and Green cells in a
                             group are listed in its positions; they may be in several groups
activatedWilds[]             { row, col, symbolId, kind "unstable" | "shattering" | "shocking" | "persisting" }
                             — every wild in a group, bottom row first; the explosions come in this order
wildPairs[]                  { left {row,col,symbolId,kind}, right {…}, effect "watermark" | "persisting",
                               watermark "blue" | "pink" | "green" and area[{row,col}] (watermark only) }
explosions[]                 { row, col, symbolId, kind, pattern "adjacent8" | "rowAndColumn" | "diagonals",
                               destroyed[{row,col}] } — destroyed = the pattern minus cells already
                             destroyed this screen (by the groups, the Pink watermark or an earlier
                             explosion) minus the activated wilds; in the server's own order, not row
                             order; may be [] (a Persisting Wild with nothing left around it)
paySteps[]                   { index, kind "groups" | "watermark" | "explosion", destroyed[cell], win,
                               meterSlicesAfter, wild { row, col, symbolId, kind, pattern } (explosion only) }
destroyed[]                  every paySteps[].destroyed, flattened, in pay order
transformedToPersisting[]    { row, col } — wilds of a same-type pair that turn into Persisting Wilds:
                             they explode, are NOT in destroyed, and are 13 in matrixAfterCascade
newWatermarks[]              { row, col, watermarks [colour] } — this screen's pairs' areas, merged;
                             they apply to the NEXT screen
bonusDestroyed               int  this screen's
winAmount                    double  this screen's (= the sum of its cells' win)
meterSlicesAfter             int  the meter after this screen
matrixAfterCascade           the board after the fall and refill = the next step's matrix; null on the last step
refill                       List<List<string>>, ONE LIST PER COLUMN (6), the new symbols top to bottom
                             ([] for a column that lost nothing; 6 for one that lost all); null on the
                             last step
```

Each **destroyed cell**:

```
row, col, symbolId, symbolName
cause          "group" | "watermark" (Pink) | "wildSpent" (the activated wild itself) | "explosion" |
               "persistingRemoved" (a Persisting Wild leaving from the bottom row)
watermarks     ["blue"] … — the cell's activeWatermarks entry, [] if none
payStep        the paySteps index it belongs to
multiplier     1; 10 on Blue or for Premium10X; 100 for Premium10X on Blue
paysOnMeter    true (always, so far)
meterSlice     the slice it lit, 1-based, counting on across the whole spin
sectionIndex   that slice's section, 0-based
sectionValue   the section's cash per slice = valueMultiplier × meterBet
win            sectionValue × multiplier
```

**What the client can rely on** (checked on every capture):
- **Gravity is down, row 0 is the top.** For each column: the destroyed cells are removed, the
  survivors fall to the bottom keeping their order, and `refill[col]` fills the top, in its own
  order. `refill[col]` holds exactly as many symbols as that column lost. A wild in
  `transformedToPersisting` is a survivor that becomes 13. The result is `matrixAfterCascade`, which
  is also the next step's `matrix`. So **the fall can be animated from the data alone** — no matching,
  no guessing which symbol went where. Watermarks don't fall: they stay on their cells.
- **Cells carry their pay order.** Within a screen, `destroyed` (and each pay step's) is in pay order,
  and each cell's `meterSlice` / `win` are final. The meter lights one slice per cell, in that order.
- **Groups' positions are in flood-fill order** from the group's lowest, leftmost non-wild cell;
  groups are in symbol-id order. A wild in a group is in `positions` but not in the group's pay step —
  it is paid in its explosion step (cause `wildSpent`), first. **Each cell is destroyed and paid
  once**, however many groups or patterns it is in.
- **Money adds up:** the cells' wins → the pay step's `win` → the step's `winAmount` → the payload's
  `winAmount` = `grandTotalWin`. Show the server's figures; **never sum** — with one agreed exception:
  the base game's running win box adds the pay steps' `win`s as they burst, then shows
  `grandTotalWin` once the board settles (owner, 2026-12-22; the two agree on all 23 games of log 2).
  `netReturnRatio` = `grandTotalWin` ÷ the bet.
- **`steps` = `cascades` + 1.** **The last step is the end board** — what stays on screen after the
  spin — and the only step with `matrixAfterCascade` / `refill` null.
- **The meter starts at 0 every spin and every free game**: the first cell destroyed lights slice 1.
  Past slice 204 the cells keep counting (`meterSlice` 205 …) at the top section's value.
- **A losing spin is one step** (spin 4): the board, every list empty, `winAmount` 0,
  `matrixAfterCascade` / `refill` null; `cascades` 0, `meter` { 0, 0 }, `grandTotalWin` 0. So the
  top-level `matrix` is also the end board.
- **Wilds land only in columns 1–4** (0-based), on the first screen and in refills alike, free games
  included (every wild seen). A Persisting Wild never lands or refills.
- **A `jackpot:sync`** (`{ gameId, values }`, string values) comes **now and then, not after every
  result** (after spin 1; once in log 2, between two free games). Already handled
  (`UIManager.UpdateJackpotDisplay`).
- **Free games need no flag in the request**: the log's client sent the same `SPIN` / `betIndex` 0
  for the free games, and after the trigger the server answered each one with a free game.

**How it is bound** (`InitDataConverter.ConvertServerResponseToSpinResult` → `SpinResult`,
2026-12-09). Built like Sweet Bonanza's `RoundResult` / `TumbleStep`, with SBZ's names where the
meaning is the same (owner), and kept in AT's `SpinResult` so the shell that reads it (balance, win
box, free-games plumbing) keeps working (owner):
- **Boards are `int[col, row]`, row 0 at the TOP** — numbered as the server numbers them (owner,
  2026-12-09; SBZ numbers from the bottom). `GridPosition` (`Column`, `Row`) the same. A missing or
  unreadable cell is logged and reads -1.
- **`SpinResult`:** `winAmount` (= `grandTotalWin`), `playerData.balance`, `totalBet`, `meterBet`,
  `isFreeGame`, `netReturnRatio`, `cascades`, `maxCascadesReached`, `meterSlicesLit` /
  `meterSectionIndex`, `bonusDestroyed`; `InitialMatrix` (the first screen) and `TumbleSteps`.
- **`TumbleStep`** (one screen): `MatrixBefore`; `ActiveWatermarks` / `NewWatermarks`
  (`WatermarkCell`: position + colours); `Groups` (`MatchGroup`); `ActivatedWilds` (`WildCell`:
  position, id, `WildKind`); `WildPairs` (left, right, `MakesPersisting`, or the watermark colour and
  area); `Explosions` (every one, its pattern and the cells it destroyed, and `PayPhaseIndex` — -1
  for one that destroyed nothing); `PayPhases` (kind `Groups` / `Watermark` / `Explosion`, the
  `DestroyedCell`s in pay order, win, meter after, and the wild + pattern for an explosion);
  `ExplodedPositions` (every destroyed cell, pay order); `TransformedToPersisting`;
  `BonusDestroyed`, `StepWinAmount`, `MeterSlicesAfter`; `MatrixAfter` (null on the last step) and
  **`FallingSymbols` / `NewSpawns`**.
- **`DestroyedCell`:** position, id, `DestroyCause`, watermark colours, multiplier, `PaysOnMeter`,
  meter slice, section, section value and win — all the server's.
- **The falls** are read off the data: per column, the destroyed cells go, the survivors drop to the
  bottom in order (a wild in `TransformedToPersisting` arrives as the Persisting Wild), `refill[col]`
  fills the top. The rebuilt board is compared with `matrixAfterCascade`, which stays the board
  shown; a difference, or a refill of the wrong length, is logged.
- **`freeGames`** → `FreeGamesData`: `triggered`, `awarded`, `inFreeGames`, `remaining`, `total`,
  `played`, `totalWin` (= `totalFreeGamesWin`); for AT's code, `isCompleted` = the block is there
  and `inFreeGames` is false, `totalAwarded` = `total`, and no frames.
- **(AT) kept for `SlotView`** (kept for reuse, owner): `resultMatrix` = the END board as `[col][row]` lists (what AT's
  reels land on), `lineWinAmount` = `payload.winAmount`, `winLines` empty.
- **Not bound:** each step's flattened `destroyed` (it repeats the pay steps' cells).
- **Checked** by running the converter on all 23 results of log 2 and comparing its output with
  the raw JSON by script: 248 screens, 4 900 cells, 829 explosions, 97 pairs, every free-games block
  and balance — no difference, and no error logged. Replaying the 1 532 falls and 4 882 new symbols
  rebuilds every `matrixAfterCascade`. **The 27 explosions without a pay step** all destroy nothing:
  22 are same-type pairs turning into Persisting Wilds, 5 Persisting Wilds with nothing around them.
- **The log:** one line per result (`SocketIOManager.DescribeResult`), e.g. `Result received
  (14150 chars): free game, bet 0, 2 screens, meter 25, Bonus 2, win 0.86, balance 21732.88 | free
  games: 9 of 10 left, round win 0.86`. A result that fails to parse logs its first 300 characters.

**Not seen yet:** `paysOnMeter` false and a wild leaving without exploding (perhaps never happen),
a Persisting Wild hit by another wild's explosion, a bet other than 0.5 (`meterBet` should follow
it), and a `game:init` sent mid-round (does it carry the round's state?).

### What the code binds today

`GameDataModels.cs` binds Diamond Crush's `game:init` and `result` (above); `player.balance` →
`PlayerData`. Nothing of Aladdin's Treasure's messages is left but the `SpinResult` / `GameConfig` /
`FreeGamesData` fields AT's code still reads, marked (AT).

**Kept as rules, whatever the game:** the server's total is authoritative — **never sum anything**;
identify specials by a stable field, not a name; a missing feature id logs and reads -1.

---

## 4. The round lifecycle

This is the spine of the game. Everything else hangs off it. **Since 2026-12-09 it is Diamond
Crush's**: no reels spin — as in Sweet Bonanza, nothing moves until the result is in,
then the old board drops out, the first screen drops in, and every screen plays in turn. The shell
around it (buttons, autoplay, the big win, the feature session) is AT's; the free games on it are
Diamond Crush's (2026-12-24).

```
UIManager button press
  └─ GameManager.RequestSpin()          guards: state == Idle, connected, balance
     └─ StartSpin()                     state = Spinning; deduct bet; UIManager.OnSpinStarted()
        ├─ GridView.ResetSlamStop(), MeterView.ResetSlamStop()
        ├─ SocketIOManager.SendSpinRequest(betIndex)
        └─ SpinRoutine()                coroutine
             ├─ wait until lastResult != null   the response can arrive at any time
             ├─ state = Stopping
             ├─ a Stop pressed while waiting → GridView / MeterView.RequestSlamStop()
             ├─ MeterView.ResetMeter(); ShowSectionValues(meterBet)   the meter empty again
             ├─ GridView.PlayInitialDropSequence(InitialMatrix)   old board out, first screen in
             ├─ per TumbleStep: GridView.PlayTumbleStepSequence(step, OnPayPhaseDestroyed)
             │    └─ each pay phase (pulse, its win, burst → MeterView.LightTo(meterSlicesAfter))
             │       → Persisting Wilds → fall and refill
             └─ MeterView.ResetMeter()   the last cascade is over: the meter empties
  └─ OnBoardSettled()                   stop the spin loop sound; take the server's balance
     └─ PresentSpinOutcome()
          ├─ in the free games: PlayFreeGame() — then the next game or PlayFreeGamesEnd()
          ├─ a free-games trigger: PlayFreeGamesTrigger() — takes the game over until TAKE
          ├─ win:    the win box gets grandTotalWin (OnBoardSettled, then UIManager.OnSpinStopping /
          │          OnSpinCompleted) — it has been stepping up phase by phase on the way;
          │          a big win (win / bet ≥ the threshold) opens the popup
          └─ no win: UIManager.OnSpinStopping
  └─ OnWinAnimationComplete() → ProcessSpecialFeaturesAfterWin()
       ├─ wait out any big-win popup
       └─ ResumeAfterSpecialFeature() → DelayBeforeNextRound() → ProcessSpinResult()
  └─ ProcessSpinResult()                where a round is advanced
       └─ autoplay              → next round, or StopAutoPlay()
```

**Speeds and STOP:** the board has Sweet Bonanza's two paces — normal, and quick for both Turbo and
Quick Spin (`IsQuickBoard`; set on the init and on every speed change). STOP, while waiting
(`Spinning`) or while the board plays (`Stopping`), lands the board: the columns all land together,
each the way a normal spin ends (no minimum time, no stagger); a press before the result is applied
as the board starts. STOP is for the landing only (owner, 2026-12-23): the wins and the meter then
play at their normal pace, and a press once the board is down does nothing. With autoplay
on, STOP stops autoplay instead (as before). AT's spin durations (`normalSpinDuration`,
`turboSpinDuration`, `quickSpinCycleDuration`), the minimum spin time and the 0.5 s Stop hold are
gone — there are no reels to keep turning.

**The win box is a running total in the base game** (owner, 2026-12-22, as in the reference video
`WinSequence.mp4`): as each pay phase bursts, `GameManager.OnPayPhaseDestroyed` adds the phase's
`Win` (the server's) and shows it — "GOOD LUCK!" → 0.16 → 0.30 → 0.68. Once the board settles
(`OnBoardSettled`) it shows the server's `grandTotalWin`, logging a warning if the two differ (they
match on every game of log 2). No count-up. **In the free games** it is the round's running total: 0 at the first
game, stepping up phase by phase, landing on the server's `totalWin` at each game's end.

**Where things hook in:**
- **Anything that alters the board** before the outcome is presented goes in `SpinRoutine` after the
  screens, before `OnBoardSettled`. The wilds' / watermarks' effects (ToDo, "Animations — the screen's look") play inside the
  screens, in `GridView`; the meter follows each pay phase through `GridView`'s callback (§5).
- **A feature that takes the game over** (the free games' trigger) does it once with
  `BeginFeatureSession`: ShowingWin, autoplay parked, buttons locked, Spin greyed, and the spin closed
  out — `lastResult` nulled, so a later `StartSpin` can't hand it to `ProcessSpinResult`. It hands the game back at its
  end.
- **Each free game** plays its board like any game (the meter, the penguins, the win box stepping
  up), then is presented from `PresentSpinOutcome` by `PlayFreeGame` (the server's total, a
  retrigger, then the next game on its own, `StartNextFreeGame`) — the free games never go through
  `OnWinAnimationComplete` / `ProcessSpinResult`. The round ends on the server's flag, never on a
  count; `PlayFreeGamesEnd` shows the total and waits for TAKE. The screens: §6.
- **Checked** (without Unity) by replaying what `GridView` does to its cells over all 23 games of
  log 2: 248 screens, 1 042 pay phases — every cell a phase pulses or destroys is on the board, every
  fall starts from a cell, no refill lands on one, and the board after each screen is the server's.

**`GameState`** (`Initializing` until the init arrives, then `Idle`, `Spinning`, `Stopping`,
`ShowingWin`): every entry point — spin, bet change, autoplay start, hold-for-autoplay — refuses
anything but `Idle`. `ShowingWin` is a feature holding the game between the board landing and its own
end.

---

## 5. The board

### `GridView` / `CellView` — Diamond Crush's board (owner's fixed layout, 2026-12-10)

`Managers/GridView.cs` and `Managers/CellView.cs`, driven by `GameManager` (§4). First ported from
Sweet Bonanza (2026-12-09); reworked the next day to the owner's layout — **a fixed set of items
placed in the scene and wired by hand, with a separate animation layer**, as Aladdin's Treasure is
built. Nothing is created at runtime. **The scene's board was built and
wired on 2026-12-15**, placed from the owner's mock (`ToDo.md`, "The base game").

**The pieces:**
- **The board:** per column (`boardColumns`), its **visible items** — plain `Image`s, one per row,
  top row first — and its **buffer** (at least as many as the rows; more makes the spin's result
  travel further). **Where the owner places the visible items is where the rows are**; the code
  reads those places at load and stacks the buffer above the column at the same spacing. A
  column's items share one parent, under a `RectMask2D` over the board window.
- **The animation layer:** one `CellView` slot per cell (`animationColumns`, top row first), above
  the board and outside its mask. **Every symbol animation plays on a slot** — the pulse, the win
  amount, ×10 / ×100, a wild's blast, the burst, the Persisting Wild's turn — with the board item
  underneath hidden. A slot is placed over its cell when it shows. Win animation: **Spine first**
  (`symbolSpines`, an optional `Spine` child on the slot), **then frames** (`symbolWinFrames`),
  **then the still sprite** — both paths kept (owner), though Diamond Crush plans no Spine.
- **The watermark layer** under the board: **one tile per cell in the scene** (`watermarkTiles`, by
  column, top row first): a box (`Watermark c,r`) and its child `Icon`, both off until used. Each
  colour's look (`blueWatermark` / `pinkWatermark` / `greenWatermark`: a box sprite, a colour and an
  icon tile) is the box in `Graphics/Watermarks` (Blue the blue one, **Pink the purple one** — the
  rules page's "PURPLE WATERMARK" — Green the cyan one) and the icon tile in `SlotItems/DCR/Wilds`
  (Blue `10xArtboard`, Pink `bombArtboard`, Green `wild Artboard`: the box with its icon, on the same
  canvas, so fading the icon tile leaves the box), plain white and opaque. The tiles are sized
  **`watermarkScale` (1.34)** times the cell's item as the init arrives — 130 on the 97 cells — behind
  the gem, framing it. **One box per cell** (owner, 2026-12-24): a new mark shows over the cell's old
  one; of two colours at once, Green over Pink over Blue. How they come and go: "How a screen should
  look", the wild pairs.
- **The size comes from the init.** `Configure` checks the wiring against it — 6 columns, each with
  6 visible items, a buffer of at least 6 and 6 slots, the items under one parent, the cells top
  first — and if anything is off it logs every problem in one error and **no board plays**.

**The spin (`BeginSpin`, as SPIN is pressed — before the result):** every column streams down
(left to right, `columnStartStagger`, up to `spinSpeed` over `spinAccelerationTime`); an item that
leaves the bottom comes back in at the top carrying **filler** (any symbol but the wilds and the
Bonus, as the opening board). **`PlayInitialDropSequence` lands the result** once it is in: after
`minimumSpinTime`, column by column (`columnStaggerDelay`), the column's next items to come in at the
top take the result's symbols, bottom row first; when all six are in, the column eases into place
from its spinning speed (`Ease.OutQuad`), the filler below going out under the board. The landed
items are the board; the rest go back to the buffer. **Symbols only change out of sight.** STOP
before the result: the columns land at once when it comes; while landing: at once.

**A screen (`PlayTumbleStepSequence(step, onPhaseDestroyed)`) — as the code plays it today; the owner's
target look differs (next section):**
1. the screen's **active watermarks** show (they came on at the end of the screen before), and each
   pair's **area wild** gets its colour's box (the wild pairs, next section);
2. **each pay phase in turn**, on the slots: the groups (every group cell, wilds included), the Pink
   watermark, each explosion (its wild and cells) pulse, the phase's win over its middle cell, the
   server's ×10 / ×100 on the cells that pay it (`DestroyedCell.Multiplier`), an explosion's wild's
   **blast** (`wildBlastFrames`, optional; or its kind's explosion frames, `wildExplosionFrames`,
   below); the cells that stay go back to the board; the phase's
   cells **burst** and their items go back to the column's buffer; `onPhaseDestroyed` is told (the
   meter, §"MeterView"); a pair's area wild, as it bursts, puts its colour's tile with the icon on
   each cell of the area (spreading with the Shattering's burst); after the Pink step's burst the
   Pink boxes fade;
3. **explosions that destroyed nothing** (no pay phase): the wild pulses and blasts (an area wild
   among them puts its tiles down all the same);
4. the same-type pairs' wilds **turn into the Persisting Wild** in place (`persistingTransformDuration`);
5. the watermarks swap: this screen's go, **the boxes its pairs made stay** (`NewWatermarks`, the
   server's merged areas) through the fall — whatever lands on those cells gets them — and **their
   icons fade with the numbers**;
6. **the fall and refill**: the survivors fall to their new rows (`FallingSymbols`) and the refill
   comes in from buffer items stacked straight above the column (`NewSpawns`), with a gravity ease
   and a small squash. **`fallStyle`** (owner to choose): **Together** — one block per column, the
   usual cascade — or **Survivors First** — the survivors land, then the refill comes in. The last
   screen has no fall (and its watermarks go). After a fall the board is checked against the
   server's `matrixAfterCascade`; a difference is logged once.

**Speeds and STOP:** two paces (`SetQuickSpinMode`, Turbo and Quick Spin alike): the spin's speed and
minimum time have their own quick values; the other timings are overwritten with constants (Sweet
Bonanza's way, kept). STOP slams: every column still spinning takes the result at once and they all
land together with the normal ease (`TakeResultInEveryColumn`; owner, 2026-12-23 — before, they
snapped into place). That is all it does: the flag clears as the landing ends (`isLanded`), so the
wins play at their normal pace; the screens' `isSlamStopRequested` branches no longer run. The
meter is no longer slammed either (it fills at once at each burst anyway).

**Sound:** `PlayReelStop` as each column lands and after each fall, `StopSpinLoop` once no column
is still moving (STOP included), `PlayWinPresentationStart` per pay phase. No symbol-pop sound yet.

**Checked** (without Unity) over log 2's 23 games, with buffers of 6, 7, 10 and 16 and random frame
times: no symbol ever changes in sight, every landing ends on the server's board with no filler
showing, no column runs out of buffer or loses an item, and all 2 976 screens' falls end as the
server's board. Earlier checks (pay phases, watermarks, ×10 / ×100, empty explosions, Persisting
turns) still hold: the screen's order is unchanged.

**Wiring (owner, rules 1 and 3)** — the scene items in `ToDo.md` ("The base game", "Scene (owner)").

### How a screen should look — the owner's description (2026-12-19; the sequence built 2026-12-22, the wild pairs 2026-12-24)

**The sequence, on every screen that destroys something:**
1. **The groups glow, one group at a time.** In the reference video a group's gems swell and
   brighten in their own colour, swinging between ~1.10× and ~1.36× for 1.0 s, then are cut back and
   the next group starts at once (measured 2026-12-23). These are the gems' own frames
   (`Graphics/Animations/DiamondCrush`, 42 each: the glow, then the break) — played since 2026-12-23
   (owner); a symbol without frames glows by code.
2. **Then every group's symbols burst together** — each gem plays its break frames, its number
   appearing underneath.
3. **The total for those bursts pops up over the board's centre**, where the win announcement shows.
4. **Then the wilds burst, one after another**, each with its own behaviour (below). **A wild and its
   pattern burst at the same time** (owner: "I think").
5. **While a wild waits for its turn, it keeps animating — shaking.** The shake is done in code (a
   tween on its slot), not art (owner: "might have to be done in Unity").

**Each wild's burst:**

| Wild | Destroys | How it looks |
|---|---|---|
| **Unstable (pink)** | the 8 around it — up, down, left, right and the diagonals, one cell out | **all at the same time** |
| **Shattering (blue)** | its whole row and column | **the burst spreads outward from the wild**: the nearest cells first, the farthest last — each step out starts **about 0.2 s** after the one before |
| **Shocking (green)** | its diagonals in all 4 directions, to the board's edge (2 directions from an edge, 1 from a corner) | **green lightning** along every diagonal (all at once in both references — owner, 2026-12-24: all at once) and covers each gem it will break; **then they all burst together** |

**A wild pair — the Pink watermark, as seen in the reference video (owner, 2026-12-19):**
1. **At the start of the screen**, a pink (Unstable) and a blue (Shattering) wild side by side get an
   **"EXPLODE" tile over both of them**, and **the pink wild gets a pink box behind it**.
2. Then the usual sequence: the groups glow one by one and burst together; then the wilds, one after
   another (the video: the green wild, then the pink, then the blue).
3. **When the pink wild bursts, every cell around it gets a pink box with a bomb image** (the rules
   page's Pink tile, `Wilds/bombArtboard 1400.png`). Then the blue wild bursts its row and column.
4. **At the end of the screen the numbers fade away, the bombs with them — the pink boxes stay**, and
   the cascade falls through them.
5. **On the next screen, the gems in the pink boxes burst too; then their numbers and the boxes fade
   away.**

So the watermark shows **as the pink wild bursts**, and the pair is marked from the screen's start.
**Built 2026-12-24** (the region "Watermarks" in `GridView`), with **Green and Blue the same way —
the owner's go-ahead on the defaults, unconfirmed by any reference**: the Shocking Wild's box at the
start and the WILD tiles on its diagonals as it bursts; the Shattering Wild's box and the 10X tiles
spreading with its burst; at the screen's end the icons go and the boxes stay; on the next screen
Green and Blue stay to its end (they burst nothing themselves). **The pair's label** — built
2026-12-24 (owner): a tile over both wilds of the pair, a little below their centre
(`pairLabelDrop`), filling in left to right over 1.5 s from the screen's start, fading with the
numbers at its end; Pink shows **EXPLODE**, Blue **MULTIPLY** (`SlotItems/DCR/Wilds`), Green none yet
(no art) — `GridView` › the looks' Pair Label, on the `GridBoard/PairLabels` layer over the board
items. Not built: **a cell under two colours drawn striped** (one box shows, owner). In the data: the pair is in the screen's
`WildPairs` (left / right wild, `watermark` "pink", its `area` — the Unstable's cell and the 8 around
it); the boxes are the next screen's `ActiveWatermarks`; their gems are that screen's Pink pay step,
which the server pays **after the groups and before any wild** (every screen in log 2). The other
two watermarks are not seen yet; by the rules page's tiles they would read "WILD" (Green) and "10X"
(Blue) — unconfirmed.

**The win sequence — the reference video `~/Desktop/ReferenceVideos/WinSequence.mp4`** (owner's, one
spin with two winning screens, 12.5 s at 1920 × 1080; read frame by frame 2026-12-22):
- **Every pay phase gets its own total** — the groups' (0.16; 0.14 on the second screen) **and each
  wild's** (the green wild's 0.38). Big yellow digits with a dark outline, **at the board's centre**,
  no panel behind them.
- **In:** it appears at full size, no scale-up, about 2 frames (~0.07 s) before the phase's gems start
  bursting. For the wild, with its burst.
- **Hold ~0.9 s**, then it **shrinks to ~60 % over ~0.15 s and is gone** (~1.1 s in all). The next
  phase starts as it shrinks: the green lightning appeared while 0.14 was shrinking.
- **"The numbers" are each burst gem's own win**, white, on its cell — they appear as the gem
  bursts (0.01 / 0.02 at bet 0.5; 0.04 on cells the wild destroyed). **They stay until the screen's
  last phase is done** (the groups' numbers were still up during the wild's lightning and burst),
  then fade (~0.3 s) and the fall follows. In the data: `DestroyedCell.Win`.
- **The win box is a running total:** "GOOD LUCK!" → WIN 0.16 as the first total shows → 0.30 →
  0.68, stepping up by each phase's total as it shows (no count-up seen). See ToDo, "A running win".
- **The green lightning** is a line along each diagonal from the wild to the board's edge, **all
  four at once** (not growing cell by cell), held ~0.33 s, then the wild and its cells burst. So it
  wants a beam image per diagonal rather than frames per cell — built that way 2026-12-24 (below).
  The free-games reference (`DiamondCrushFreeGamesReference (1).mp4`, 25.0–26.0 s, read at 15 fps
  2026-12-24) shows the same: the green wild charges with arcs ~0.4 s after the groups burst; the
  bolts come in all at once from its centre to the board's edge (a short diagonal gets a short bolt,
  the same thickness, cut at the edge) as the wild turns white; the cells under them look green; they
  hold ~0.5 s; then the wild shatters and its cells break together, with the phase's total.
- **Timing of the two screens:** board lands → groups glow (1.0 s each) → total + burst → (wild) →
  numbers fade → fall → next screen.

**How it maps onto the data** (checked on log 2's 248 screens):
- **A screen pays in a fixed order:** one pay step for **all** its groups (`PayPhaseKind.Groups`), then
  at most one for the Pink watermark, then **one per wild** (`Explosion`), in the server's order. So
  the groups' burst is one pay step, and **its `Win` is the total to pop up** — the server's figure,
  nothing summed.
- **"One group at a time"** comes from `TumbleStep.Groups`, in the server's order, each with its
  cells; a wild in a group is in its cells (it glows with the group, then waits and shakes).
- **A wild's pay step** holds the wild itself (cause `wildSpent`, first) and the cells its pattern
  destroys (`WildExplosion.Destroyed`). The Shattering spread can be timed by each cell's distance
  from the wild; the Shocking lightning runs from the wild to the board's edge along each diagonal.
- **The meter** lights as cells burst (the pay step's `MeterSlicesAfter`): for the groups all at once,
  for a spreading burst as it spreads.

**What the code does today, against this:**
- **The gems' frames (2026-12-23, owner: "use the frames for the glow too"; `GridView.symbolGlowBreakFrames`,
  `CellView.PlayGlowFrames` / `PlayBreakAnimation`).** Each gem folder under
  `Graphics/Animations/DiamondCrush/SlotIcons` holds 42 frames, 400×400: 0–15 the gem swells (1.23×) and
  brightens with a soft halo in its own colour, 15–25 it shrinks back, 25–34 it rests, **35–41 it
  shatters** and the shards fade (41 is empty). They are the reference's glow and break: the 1.10× →
  1.36× swing measured in the video is the frames' own swell (1.36 / 1.10 = 1.23), and its break lasts
  7 frames at 30 fps. By id (ids 0–8;
  the wilds have no break frames, the penguin is Spine, the Persisting Wild's 74 frames are its
  explosion, below). **The glow:** a group's gems play frames 0 to `gemBreakStart` − 1 once at **`gemFrameFps`**
  (30; quick 60, so the same frames in the half-length quick glow) and are cut back to the still at
  `glowPerGroup`, as below. **The burst:** each gem plays frames `gemBreakStart` (35) to the end, its
  number popping in underneath a frame in, then its image goes; the glass burst
  (`glassEffectFrames`) is only for a symbol without frames. **The size:** the frames draw the gem at
  90% of its board sprite (room for the swell and the halo), so the symbol image is scaled by
  **`gemFrameScale`** (1.22) while they play — the first frame at 1.10× the board gem, as in the video.
  **The wash (2026-12-23, owner: "the mask with the still sprite"):** the frames lighten the gem far
  less than the video (brightness +6% against +33%, saturation 0.86 → 0.83 against 0.73 → 0.53), so
  the code glow's wash is laid over them: under the cell's `SymbolImage`, **`GlowShape`** (an Image
  with a Mask, Show Mask Graphic off, saved off; `CellView.glowShape` / `glowMask`) shows the gem's
  **still sprite** — no halo; masking with the frames themselves would tint the whole faint halo, out
  to the frame's edge — scaled each frame to cover the frame's gem (`SymbolFrames.shapeScales`,
  measured from the PNGs' solid parts; ~0.90 at rest to ~1.01 at the orange's peak),
  and **`GlowWhite`** under it is tinted the gem's `symbolGlowColors` entry, its alpha following the
  swell: 0 at rest, `glowPeakAlpha` (0.5) at the largest frame. The first version's Mask on
  `SymbolImage` is gone; the code glow below (scale + tint, for symbols without frames) uses
  `GlowShape` too, at scale 1.
- **The burst numbers' look (2026-12-23, `GridView.StyleCellNumbers`, `CellView.StyleWinNumber`).**
  Measured in `WinSequence.mp4`: a plain sans like Arial, white faintly tinted cyan, a light-blue
  outline ~3 px, digits ~29 px tall, "0.01" ~80 px wide. At the init every slot's win text gets
  GridView's Cell Numbers settings over the prefab's: the font (`cellNumberFont`; none = the text's
  own Liberation Sans, metric-compatible with Arial) instead of the sprite digits (the sprite asset is
  cleared, so `FormatWinAmount` writes plain text), `cellNumberSize` 45 (41 matched the measurement but looked small in play), `cellNumberSpacing` 2, the
  face colour, and one outline material made in code from the font's (OUTLINE_ON; outline width and
  face dilate both 0.3, so the outline sits outside the digits). No material file: TMP's
  "LiberationSans SDF - Outline" in Resources keeps the Mobile shader's OUTLINE_ON variant in builds —
  if that file goes, the outline goes in WebGL. `styleCellNumbers` off keeps the prefab's sprite digits.
- **Steps 1–2 — built (2026-12-22; matched to `WinSequence.mp4` 2026-12-23, `GridView.GlowGroups`,
  `CellView.PlayGlow` / `EndGlow`; for a gem with frames, the frames above).** In the groups' pay phase each group, in `TumbleStep.Groups`
  order, **glows for `glowPerGroup`** (1.0 s; quick 0.5 s): its cells **snap to `glowStartScale`**
  (1.10×) and **swing to `glowPeakScale`** (1.36×) and back, **`glowSwing`** (0.42 s; quick 0.21 s)
  each way at an even speed, over and over; when the time is up they are **cut straight back to rest
  mid-swing** and the **next group starts on the same frame** — no gap. After the last group, straight
  on to the total and **every cell of the phase bursts together**. The same 1.0 s per group however
  many groups (owner, 2026-12-23: a screen with 11 groups glows for 11 s). A cell in two groups glows
  with the first. A wild in a group glows with it, then waits shaking. After STOP: no glows, no waits.
  **The brightening — in the gem's own colour, not white:** a **`Mask`** on the cell prefab's
  `SymbolImage` (`CellView.symbolMask`, Show Mask Graphic on, saved **disabled**) and a child Image
  (`CellView.glowWhite`, stretched to fill, saved off). While a
  cell glows the mask is on and the child is tinted the symbol's **`GridView.symbolGlowColors`** entry
  (by id, like the sprites: a light version of the gem's colour) with its alpha following the swing —
  clear at 1.10×, **`glowPeakAlpha`** (0.5) at 1.36×; at the cut both go off again (a Mask costs draw
  calls). Measured in the video: the blue square's red stays near 0 while its green and blue rise
  (bright cyan, still saturated), the orange turns warm cream; so the colours for OrangeOctagon
  (255, 255, 180) and BlueSquare (40, 255, 255) are from the video and the rest are first guesses.
  Unwired: the swing only. A Mask cuts hard at the sprite's edge, so a gem with a soft outer glow or
  shadow would tint that fringe too — check in play. The reference's soft halo is in the gems' frames;
  the code glow has none.
- **Steps 4–5 — built (2026-12-22, `GridView.BurstWild`, `CellView.PlayShake` / `PlayWindUp` /
  `PlayCharge`).** From the groups' burst on, **every wild still to burst on the screen waits on its
  slot, shaking** (a rattle of `wildShakeAngle`, 8°, either way, a pause, again). Each wild's pay
  phase, in the server's order: it **winds up** (stops shaking and pops, `wildWindUp` 0.25 s; quick
  0.1 s; its `wildBlastFrames` if any; the x10 / x100 of the cells it pays), the meter is told, then
  it and its pattern burst by the server's `pattern`:
  `adjacent8` (Unstable, Persisting) **all at once**; `rowAndColumn` (Shattering) **outward from the
  wild**, one step out every `shatteringSpreadStep` (0.2 s; quick 0.08 s); `diagonals` (Shocking)
  **the lightning, all at once** (2026-12-24, below): its cells turn `shockingTint` (green), the bolts
  hold (from the explosion frames' cue to their blast; without frames `shockingLightningHold`, 0.3 s;
  quick 0.12 s), then **all burst together**. The meter is told as the pattern bursts (after the
  lightning). Then
  `explodeDuration` before the next wild. A wild that stays (a Persisting Wild not spent) goes back
  to the board. After STOP: no waits.
  **A wild kind with explosion frames (2026-12-24; `GridView.wildExplosionFrames` by kind; the
  Shocking and Persisting Wilds' so far)** plays them in
  place of the pop and `wildBlastFrames`: its slot's column goes last on the animation layer (one
  parent per column, so the blast draws over the neighbouring cells), frames 0 to `blastStart` − 1
  are the **charge** (`CellView.PlayWildCharge`, at `gemFrameFps` times the kind's `speed`), its pattern bursts on the
  **blast** (`blastStart`). **A wild that stays** (not in its own phase's cells: a Persisting Wild not
  on the bottom row and in a group) plays the blast to `stayLast`, where the art shows it whole again,
  then the still wild grows back from `stayReturnScale` over `wildStayReturnDuration`
  (`PlayWildBlastAndReturn`) and goes back to the board as before. **A wild that goes** breaks up with
  the rest of the frames (`PlayBreakAnimation` from `blastStart`, its number underneath). The frames'
  canvas is bigger than the still's with the wild the same pixel size, so the symbol image is scaled
  by `frameScale` (the frames' canvas over the still's — not measured from the solid parts, whose
  see-through rims throw it off). **The Persisting Wild's:** `SlotIcons/Wilds/Persisting wild`,
  74 frames at 800×800 (the still is 400×400, so `frameScale` 2): 0–52 a pink ring charging round the
  wild, 53–59 the white-pink blast (nearly the whole canvas), 60–61 the wild alone again (0.62 of its
  size), 62–72 the shards, 73 empty; `blastStart` 53, `stayLast` 61. **The Shocking Wild's**
  (`SlotIcons/Wilds/Shocking Wild`): 84 frames at 500×500 (`frameScale` 1.25; frame 73 is the still
  at 1:1, frame 0 a little smaller): 0–40 the wild charging with arcs, 41–72 white, 73 the plain wild,
  74–82 the shards, 83 empty; `cueFrame` 41 (the lightning comes in), `blastStart` 74, `speed` 2 (the
  reference's ~0.5 s of lightning: 33 frames at 60 fps). After STOP the charge is skipped.
  **The bolts (`GridView.ShowLightning`):** `lightningFrames` (`Graphics/Animations/DiamondCrush/Lightning`,
  16 frames at 1424×1100: one bolt from its bright end at the top left to its tail at the bottom
  right, crackling in place, looped at `lightningFps` 30) on the four bolts, `lightningBolts` (Images
  in the scene, switched off: down-right, down-left, up-right, up-left) on `lightningLayer`
  ("Lightning Layer": a RectMask2D over the board window, right after the animation layer) — all in
  the scene (owner: not made at runtime).
  One per diagonal that has a cell
  (2 from an edge, 1 from a corner), its head (`lightningHead`, measured over the 16 frames) on the
  wild's centre, mirrored for left and for up, stretched so head to tail (`lightningTail`) runs
  `lightningReach` (6) diagonal steps along the board's diagonal (the art's bolt is 39°, the board's
  37°); the mask cuts it at the board's edge, so short and long bolts are the same thickness. They go
  as the pattern bursts (and with the slots, `HideAllSlots`). The per-cell lightning
  (`shockingLightningStep`, `shockingLightningFrames`) is gone. A wild whose explosion destroys nothing still shakes, then
  pulses after the pay phases as before. **A wild's pay phase no longer shows its win on a cell**
  (owner: a per-wild total is "ask again later").
- **Step 3 and the numbers — built (2026-12-22, from `WinSequence.mp4`; `GridView.ShowPhaseTotal`,
  `CellView.PlayExplodeAnimation(…, numberToLeave)`).** **Every pay phase** — the groups, the Pink
  watermark, each wild — shows its `Win` in **`GridView.phaseTotalText`** (a TextMeshPro text over
  the board's centre, "PhaseTotal" after the Lightning Layer under SlotShed; unwired: no total). As measured in the video
  (2026-12-23): it appears `phaseTotalLead` (0.07 s) before the groups' / watermark's burst (with a
  wild's burst) at **`phaseTotalStartScale`** (0.72×), **grows to full size at an even speed** over
  `phaseTotalGrowTime` (0.5 s; quick 0.25 s), holds `phaseTotalHoldTime` (0.3 s; quick 0.15 s),
  shrinks to `phaseTotalShrinkTo` (60 %) over `phaseTotalShrinkTime` (0.3 s; quick 0.15 s) and goes
  — 1.1 s in all. (These replaced `phaseTotalHold` / `phaseTotalShrink`, 0.9 s at full size then a
  0.15 s shrink; the new names let the measured values apply over the scene's saved ones.) **The
  next phase starts as it begins to shrink** (the screen waits for grow + hold, at least
  `explodeDuration`). Not after STOP. **The look** (`stylePhaseTotal`, `StylePhaseTotal` at start):
  bold yellow digits (255, 248, 45), size 170 (~124 px tall at full size, as in the video), spacing
  +15, a red outline (190, 30, 15; ~9 px) and a thick light-blue one past it (90, 215, 255; ~27 px
  past the digits) — the material's outline and a centred underlay. The project's TMP fonts have 9 px
  of padding, too little for outlines that wide, so the font is built at start from a TTF
  (**`phaseTotalSourceFont`**, Roboto Bold; Liberation Sans Bold would be closer to
  the video's Arial-like digits if added) with 24 px of padding: `TMP_FontAsset.CreateFontAsset`, a
  dynamic font holding "0123456789.,". No font or material file is made. TextMeshPro's
  "LiberationSans SDF - Drop Shadow" in Resources keeps the Mobile shader's OUTLINE_ON + UNDERLAY_ON
  variant in builds — if that file goes, the outlines go in WebGL. A dynamic font builds its glyphs
  with the font engine at runtime: check the total in a WebGL build. **Each burst cell leaves its own `Win`** on its slot
  (the slot's `winAmountText`; it pops in as the symbol goes) **until the screen's last phase is
  done**, then all fade over `cellNumberFade` (0.3 s; quick 0.15 s) before the fall. The win that
  used to rise from one of the phase's cells is gone. The Pink watermark's phase still pulses all
  its cells at once before its burst. `ToDo.md`, "Animations — the screen's look".

**Decided (owner, 2026-12-19):** the total over the board's centre, like the win announcement; the
wilds one after another; a wild and its pattern together; the blue spread ~0.2 s per step; the glow
played with `ImageAnimation` (a protected script — used, not changed).
**Answered by the reference video (2026-12-22, above):** how long the total stays (~0.9 s, then
shrinks); each wild's burst shows its own total; the "numbers" are each gem's own win.
**Open (owner):** how the Pink watermark's destructions look (its own pay step,
between the groups and the wilds — the server's order on every screen, and the rules page: "after
Matching Groups have been destroyed" — now seen, above; what the "numbers" are: each burst gem's
value on its cell, or totals); the Green and Blue pairs' tiles and marks (not seen: built like the
Pink's, above); whether a Blue cell's number should show ×10, or a Green cell glow with its group,
on the next screen; the Persisting Wild's burst (it has the Unstable pattern —
the pink look?). **Art:** the gems' glow and break are their frames (above), the
glass burst (`glassEffectFrames`) only a fallback.

### `MeterView` — the Pay Per Symbol meter (2026-12-10)

`Managers/MeterView.cs`, driven by `GameManager` (§4). The rules it shows are in "The Pay Per Symbol
meter" (top of this file). **Wired in the scene on 2026-12-22** (below); its look is placeholder.

- **12 sections, bottom first**, each a `SectionSlot`: a **Filled** image (lit whole once the meter
  has passed the section, otherwise off) and an optional value label. The section sizes come from the init
  (`Configure`); a wired count that differs from the init's is logged.
- **The slices are the server's**: as each pay phase's cells burst, `GridView` calls back
  (`PlayTumbleStepSequence(step, onPhaseDestroyed)`) and the meter fills up to that phase's
  `meterSlicesAfter` **at once**, then waits there for the next burst — as in the reference (owner,
  2026-12-23; it used to light slice by slice). **Only the sections it has passed are lit** (the
  reference, owner 2026-12-24): those below the current one, each whole; the current section stays
  unlit under its yellow label, however far into it the meter is. Past the last slice all 12 are lit.
  **The lit look** (measured from the reference's lit sections, 2026-12-24): solid, cyan at the edges
  (70, 240, 252) to near white in the middle (250, 255, 250) — `MeterSectionFill.png` in
  `Graphics/GameUI/ScoreTree`, a 128 × 8 horizontal gradient (a Sprite, clamped, no mipmaps), on every
  fill in white. The references
  only reach 0.06, so nothing shows the higher sections lit.
  It never counts slices itself (the result's `meter.slicesLit` isn't shown: the meter is empty by then).
- **Empty after every game** (owner, 2026-12-24): once the last cascade is over — the board settled,
  before the outcome (big win, free games) — `ResetMeter` empties it and every label goes back to the
  normal font at rest; the next game starts from empty too (`ResetMeter` as its board drops in). Free
  games included. Past the last slice (204) every section stays full until then.
- **STOP** doesn't touch the meter (owner, 2026-12-23: STOP is for the landing only); with the fill
  jumping there is nothing to hurry, so the meter has no STOP or quick-pace handling.
- **The current section** (owner, 2026-12-23, from the reference): the section the meter is in — the
  highest with a slice lit, so the next symbol pays its value — is the current one. Only its label
  is "reached": it shows the **reached sprite font** (`reachedLabelSprites`, yellow) and **breathes**
  — grows to `breathScale` (1.33) and back over `breathPeriod` (1.03 s), smoothly, over and over, in
  `Update`, on one clock (a newly reached label joins the breath where it is, as the reference's
  seems to). When the meter moves into the next section the old label goes back to the **normal
  sprite font** (`labelSprites`, white) at its own scale. Emptying the meter puts every label back.
  Past the last slice the top section stays current. (Until 2026-12-23 a label pulsed once, 1.3×
  over 0.3 s, as its section was reached.)
- **The label fonts**: `labelSprites` is given to every label when configured; both sprite fonts
  must share the sprite digits' layout (sprites 0–9 the digits, 10 the decimal point —
  `SpriteGlyphTable.md`), so a label's text stays the same and only its font changes. Empty
  `labelSprites`: each label keeps its own (plain text without one) and no font is swapped; empty
  `reachedLabelSprites`: the current label keeps the normal font and only breathes.
- **The labels** (`valueDisplay`; the scene uses **`AtCurrentBet`**, 2026-12-22): `AtCurrentBet`
  shows `valueMultiplier` × the bet — the bet chosen while idle, the result's `meterBet` during a
  game (in the free games, the triggering game's bet); `AtReferenceBet` would show the server's
  `displayValueAtReferenceBet` (the value at bet 1). Money format "0.00", or the sprite digits when
  the label has a sprite asset. At the lowest bet (0.5) the bottom section shows 0.01.
- **Checked** (without Unity) over log 2's 23 games and 1 042 pay phases: the meter only ever
  climbs, each screen's and each game's end match the server's figures, and the top lit section is
  the result's `sectionIndex` every time (up to slice 741).

**In the scene (2026-12-22):** `MeterView` on `MainCanvas/BG/SlotBG/LeftScoreTree`; its 12 `sections`
bottom first — `Section Fills/Section 01–12` (Filled; `MeterSectionFill.png`, white — 2026-12-24) and `Section Values/Section 01–12` (TextMeshPro's default font for now);
`GameManager.meterView` points to it.

### `BonusTreeView` — the Bonus tree (2026-12-24)

The tree right of the board (`FreeGames.md`, "How it looks"): 8 spots, **bottom first, the last the
crown**, each a `Fill` (Filled, vertical, origin bottom: 0 empty, 1 lit), a `Penguin Landing Point`
and an optional label. A view: it is told which penguins fly and when to empty.

- **`Configure(config)`** (init): spot *n* shows the award table's games for *n* penguins (blank
  when the table has none), the crown "+" `freeGamesExtraPerBonus` — sprite digits when the label has
  a sprite font, a bold "+" in its text font. What the scene has typed in is overwritten. Empties the tree.
- **`AddPenguin(worldStart, startWorldHeight, onLanded)`** — one penguin, as its cell bursts. As the
  free-games reference (measured frame by frame, 2026-12-24): it spins about its vertical axis from
  that moment (`turnDuration` a turn, ~0.33 s), on its cell while it waits and through its flight,
  ending face-on just after it lands. It leaves **as the penguin before it lands** (at once if none is
  flying) and flies in a **straight line at an even speed**, `flightDuration` (~0.3 s) whatever the
  length, shrinking from the cell's size to the spot's (`landedImageFit` of the spot's fill height);
  no bounce. Its spot's blue rises and its label hides (the penguin replaces what is printed); it
  stays on the landing point. From the 8th on each flies to the crown (`crownDepartureGap` apart,
  without waiting for landings), lights it, grows and fades away. `onLanded` runs as it lands.
- **`Clear(onDrained)`** — GameManager calls it as **every game starts**: the penguins vanish (any
  still flying too — their callbacks run, so nothing waits on them), the labels return, the blue
  drains from the top spot down over `drainTime`. **`ResetTree()`**: the same at once.
- **Silhouettes (2026-12-24, the free-games reference):** the bottom three spots (no label: they
  award nothing) show the **penguin's silhouette in flat cyan** (0, 206, 253) until a penguin lands
  there; they come back as the tree empties (`SpotSlot.silhouette`, switched on and off). **In the
  scene** (owner: not made at runtime): "Penguin Silhouette", first on each such spot's landing
  point — the penguin sprite as a `Mask` (Show Mask Graphic off) over "Colour", a plain Image in the
  colour — **all three the same size**, 0.94 of the tallest of their spots' fills (the reference's
  are equal, ~0.82 of a spot, a little smaller than a landed penguin; Spot 01's box is ~17% shorter
  in the scene). Colour and size are edited on those objects.
- **Pace:** quick spin multiplies every timing by `quickFactor`; STOP doesn't reach it.
- Flying penguins draw on `flightLayer` (empty: the tree itself, which comes after the board in
  `SlotBG`, so they fly over the board, outside its mask). They are pooled runtime Images.
- **Play-mode tests:** right-click the component — fly 3, fly 9 (the crown), empty.

**Who sends the penguins (2026-12-24):** GridView, as each Bonus cell bursts (`BurstCell` — in a
wild's wave, as the wave reaches it, as in the reference), tells `GameManager.OnPenguinLeaves` the
cell's centre and height on screen (`GridView.SetPenguinLeaves`, set at init only while a tree is
wired). GameManager calls `GridView.HoldFall()` and `BonusTreeView.AddPenguin`, with
`GridView.ReleaseFall` as `onLanded`. GridView waits for every hold after a screen's numbers fade,
before its fall (on the last screen, before the game ends; a 20 s safety limit). While a tree is
wired a burst penguin doesn't break: `CellView.PlayLeave` removes its symbol at once and leaves its
win number. At the game's end the penguins sent are checked against the result's `bonusDestroyed`.
**In the scene:** it is on `RightScoreTree (1)`, with its spots, the penguin sprite and
`GameManager.bonusTreeView` wired.

### `SlotView` — (AT) the reel board, kept for reuse

Aladdin's Treasure's 5 × 3 reel board (~2020 lines). **Diamond Crush doesn't play on it** — its board
is `GridView` — and its scene object (`SlotShed/SlotMask`) is off. **Since 2026-12-24 nothing calls
it and its component is out of the scene** (`SlotManager`); its layers under `SlotObject`
(`AnimationLayer`, `AnticipationAnimations`), which it used to hide at start, are switched off. The
script stays for reuse in a reel game (owner), with the `GameDataModels` fields only it reads. Its layers were the reels, `WinDimOverlay`,
`AnimationLayer` (one slot per cell — the pattern `GridView`'s animation layer follows) and
`Frames` (AT's `FramesView`, deleted).

What it taught, still useful:
- **Animations on a static layer, never on moving symbols** — recycled strip icons would need
  per-instance components and clipping. Any per-cell visual (a watermark, an explosion, a glow) goes
  on a fixed layer over the cells. `GridView` is built this way.
- **Spine in a cell:** a SkeletonGraphic draws at the skeleton's own scale, not the rect's — set Layout
  Scale **Fit In Parent** with a reference size (AT: 400 × 400). `SpineAnimController` plays at a
  hard-coded `TimeScale` 0.5 (a 1 s clip runs 2 s) and has no end callback: time it with
  `GetAnimationDuration()`. Both paths — Spine and frame clips — stay supported (owner).
- **Who owns the dim:** without a hold, a teardown drops the dim a frame before raising it again — a
  flicker. `dimHeld` / `featureDimHeld` are the pattern (inert today; Diamond Crush uses no dim —
  owner).
- **Capture per-cell data before anything lands** — the controller may have cleared `lastResult` by
  the time the last cell draws.

---

## 6. The features

**Diamond Crush's only feature is free games** (rules above). **Built 2026-12-24 as the free-games
reference** (`FreeGames.md`, "As built"): `GameManager`'s "Free Games" region —
`PlayFreeGamesTrigger` (the feature session and the balance hold; the tree empties; "N / Free Games
Awarded" with the wash; the left board fades in; the first game on its own), `PlayFreeGame` (the win
box on the server's `totalWin`; a retrigger; the next game), `PlayFreeGamesEnd` (TAKE and "You Are
Awesome!"; on TAKE the balance released, GOOD LUCK!, the screens fade out) — and `FeaturePopupView`,
now Diamond Crush's screens (the board's wash, the two texts in the reference's look, the left board;
every part optional). **The texts' look** (placeholders, measured from the video): a face, a dark
outline, a gap (faintly shaded, `gapShade`) and a thin cyan ring — the ring a copy of each text
behind it drawing an outline, its fill the gap's shade;
the font built at start from Liberation Sans (90, padding 40) with the face pushed out; each text's
sizes on its `TextLook`, in canvas units. The left board is the DCRFreeGames art (a placeholder: the
box with its words and a "0" baked in; a `Digit Cover` hides the "0" and the count sits over it).
"Free Games Awarded" is an image under the count (`gamesLabelImage`; no art yet, hidden while empty). The win box runs the round's total phase by phase (`OnPayPhaseDestroyed`); the
left board's count drops in `StartSpin`. Timings: `GameManager`'s Free Games Timings and
`FeaturePopupView`'s fields. **How it looks
(the owner's description, 2026-12-19), the data for each moment and the open questions are in
`FreeGames.md`**. Its `freeGames`
block (§3) is smaller than AT's and differently named (`total`, `played`, `remaining`,
`totalFreeGamesWin`; no frames, no `isCompleted` — the round ends when `inFreeGames` turns false);
`FreeGamesData` is remapped to it (2026-12-09, §3).
Like AT, the server credits each free game's win at once (the log), so the balance hold below
still applies.

**(AT) What the code had: Aladdin's Treasure's Free Games Bonus** — replaced and removed 2026-12-24,
except `FreeGameView` (kept for the background change) and `SlotView` (kept for reuse). Its spec doc
(`ATFreeGamesBonus.md`) has been deleted. What AT's code did, for reference (the `GameManager` names
below now hold Diamond Crush's flow):

| Part | Where | What |
|---|---|---|
| Data | `GameDataModels` | `payload.freeGames` → `SpinResult.freeGames` (`FreeGamesData`: triggered, in-round, completed, games awarded / remaining, frames, frame changes, Orange hits, running total, end prizes) |
| Flow | `GameManager` | `PlayFreeGamesTrigger` (orbs loop, "N FREE GAMES", transition, START), `PlayFreeGame` (frames → big win → wins → retrigger → next game), `PlayFreeGamesEnd` (FEATURE COMPLETE, orb reveal, CONGRATULATIONS / COLLECT, transition out, the triggering board back). Timings serialized: `featureCompleteHold`, `frameOnlyHold`, `nothingHold`, `winCountUpDuration` |
| Board | `SlotView` | reels starting together (`StartSpin(together)`), the free-games filler, looping orbs (`LoopSymbolCells`), hiding cells (`SetCellsHidden`, `KeepCellsHidden`), `RestoreBoard` |
| Frames | `FramesView` (deleted 2026-12-24, with its data) | AT-only: 15 cells of frames, effect, end orbs and prizes |
| Screen | `FreeGameView` | the full-screen transition (with a "swap now" moment while covered), the background's sprite swap, the top panel (REMAINING / LAST SPIN / FEATURE COMPLETE), TOTAL PRIZE |
| Popups | `FeaturePopupView` | "N FREE GAMES" (back-out pop in, hold, back-in pop out) and CONGRATULATIONS with a count-up and COLLECT greyed until it ends |
| Win box | `UIManager` | `CountWinDisplay` (count up onto a running total), `SetWinDisplay` (instant) |

**Likely reusable for Diamond Crush's free games:** `BeginFeatureSession`, the autoplay park / resume
(`SuspendAutoPlayForFeature` / `ResumeAutoPlay`),
`UIManager.SetFeatureButtonLock`, the balance hold (`GameManager.DisplayBalance` / `balanceHeld` —
the server credits each free game at once, the player sees it at the end), the transition, the
popups, the top panel and the win box's count-up. `FramesView` and the orb / frame code have no
Diamond Crush counterpart.

**Degradation is a rule, not a nicety:** every feature view checks its references and falls straight
through to its callback when something is unwired. A round must never stall waiting on a callback
that cannot fire.

---

## 7. UIManager

One shared button drives the whole game. `SpinButtonMode` is `Spin`, `Stop`, `AutoplayStop`,
`BigWinTake`, `FeatureTake` (START, `FeatureStart`, went 2026-12-24: the free games start on their
own), and a single click handler routes on the current
mode, so what the player sees and what the press does cannot disagree. "Explicit" modes (the feature
and popup ones) outlive the ordinary spin events and are released only by whoever set them —
`ReleaseSpinButton` returns to Spin without clearing the win box, where `SetSpinButtonMode(Spin)`
resets it. (`FeatureTake` / `OnFeatureTakePressed`: the free games' TAKE after "You Are Awesome!".)

Also here: bet controls, the autoplay panel (opened by holding Spin), the speed cycle
(Normal → Turbo → Quick Spin), the settings/rules/guide/sound panels, the universal win popup, the
win box, the balance, and `SetFeatureButtonLock`, which locks everything a feature round forbids —
TAKE, fullscreen and the speed toggle stay live.

**The big win.** One tier: a win of `bigWinMultiplierThreshold` × total bet or more (10; serialized,
and the scene is at 10). The popup plays a Spine (`UIManager.bigWinSpine`, AT's `big_win`, a
full-screen SkeletonGraphic behind `bigWinAmount`): `appear` once — the amount pops in at
`bigWinAmountShowAt` and counts up over `bigWinCountUpDuration` — then `loop` × `bigWinLoops`, then
`out`: about **6.3 s** untouched. TAKE at any point, `appear` included, snaps the amount and goes
straight to `out`. The SkeletonGraphic's Raycast Target is off — it is full screen over the bottom
bar and would block TAKE. It plays at the **artist's speed**: the controller starts every animation
at 0.5, so `UIManager` sets the track back to 1 after each `Play()`. With `bigWinSpine` empty the
popup keeps its old scale-in look and `uwpAutoCloseDelay`. (AT: never on the trigger spin; at most one
per free game.)

**The bet display shows the TOTAL bet** — `GetTotalPay()`, bet × `activeLine` (1 in Diamond Crush).
**The line-count label shows `waysCount`** (`UpdateLineCountDisplay`) — the init's `totalLines`, 1;
Diamond Crush has no such number.

**`GetDisplayWin`** is the one place the win box reads its figure, and the hook for a feature that
owns its own payout: in the free games it returns the round's running total. The balance has the
matching hook, `GameManager.DisplayBalance`.

**The info page's paytable code is gone** (2026-12-24): AT's `UIManager.paytableTexts` filled AT's
old paytable texts from the init's multipliers, which Diamond Crush never sends, so it only logged a
warning per text. Diamond Crush pays through the meter.

**Platform jackpots.** Four buttons (`jackpotButtons`, a list pairing each `Button` with a
`JackpotTier`) send `JACKPOT_OPEN`; the four `…JackpotText` fields display the values from the init's
`jackpotData` (Diamond Crush sends it) and from every `jackpot:sync`. The tier is stated in the list rather than read from the object's name, so renaming a
button cannot change what is sent.

**Every UI element exists twice, landscape and portrait.** The game is landscape-only: the landscape
fields are wired to the `LandScapeObj` prefab instance under `MainCanvas/BG`, and the portrait fields
still point into `PortraitObj`, which is switched off. Every use is paired and null-guarded, so
either half can be empty. The portrait half is unused but kept on purpose (owner) — don't remove it.
**Trap:** a landscape field left empty means that button simply does nothing — its sprite still swaps
on press, because that is the Button component's own transition, not code.

---

## 8. Audio

`AudioManager` is a singleton with one serialized `AudioClip` per cue and one method per cue, so call
sites never touch clips or sources. File names in the audio folder are often misleading; the field
names say what each cue does.

**Sources:** music (one track at a time, with a 0.5 s dip whenever the track switches), UI/sfx, a
reserve for when UI is busy, the **spin loop**, and **`anticipationSource`**. **Duration sounds** — the
spin loop, the anticipation — are started and stopped explicitly on their own source; a one-shot
cannot be cut, and these must stop the moment the reels land. A sound that outlasts what it goes with
is played with `PlayCuttable` / `StopCuttable` on the UI source; while it plays, other UI sounds go to
the reserve. Cues that can fire for several things in the same frame play once per frame
(`PlayOncePerFrame`) — a cascade destroying many cells at once will need the same.

**(AT) The game's clips** are in `Audio/AT` (Wild Jokers' leftovers in `Audio/WildJokers`); the shared
UI clips (bet, max bet, spin button, buttons, autoplay, turbo) are in `Audio/` itself and carry over.
Two fields keep leftover names: `clipCongratulations` is the "N FREE GAMES" popup's, `clipTotalWin` is
CONGRATULATIONS'.

| Field | When |
|---|---|
| `clipGameMainBg` | base-game music, looped |
| `clipSpinStart` | looped while the reels turn |
| `clipReelStop` | each reel landing |
| `clipOrbLand` | a reel landing with a scatter on it |
| `clipFrameEffect` | (AT) a frame appearing or changing colour, once per batch |
| `clipAnticipation` | each held reel, restarted per reel; cut when the last lands |
| `clipWinPresentationStart` | the winning symbols coming up |
| `clipCongratulations` | the "N FREE GAMES" popup |
| `clipTransition` | the free-games transition, in and out |
| `clipBonusReady` | (AT) an orb playing its animation before its amount shows |
| `clipOrbPrize` | (AT) an orb's amount appearing |
| `clipTotalWin` | CONGRATULATIONS, from opening; cut at COLLECT |
| `clipFreeSpinsMusic` | empty — the main music plays on through the free games |

---

## 9. Conventions

**Flat index = `row * reelCount + col`**, row 0 at the top. The shared address for
`WinLine.positions` and every per-cell map. (The backend's own cells are `{row, col}` pairs.) Sorting
flat indices ascending gives reading order for free. On a 6 × 6 board `reelCount` is 6.

**Column-major layers.** The animation layer is `List<AnimSlotColumn>`, one entry per column, each
holding its rows. Wire column by column, matching the hierarchy. Each `AnimSlot` is `image`,
`animation` (ImageAnimation) and `spine` (`SpineAnimController`, the cell's `Spine` child).

**Tuning values are un-serialized `private const`** (or `static readonly` for tables — the symbol
size and speed maps). Deliberate and load-bearing: a serialized value is saved in the scene and
**silently overrides** whatever the code says, so retuning in code appears to do nothing. Values that
genuinely need eyeballing in play — the anticipation hold times, the big-win threshold, the feature
timings — are documented serialized exceptions; the scene's value is the one that runs.

**Money formatting** goes through `Helper/SpriteTextFormatter.cs`: `ToSpriteMoney` for amounts,
`ToSpriteDigits` for counts, `ToSpriteMultiplier` for an X value ("x" = sprite 11), and `MoneyFormat`
("0.00") shared by the money. A sprite-font text renders `<sprite=N>` tags and needs its TMP sprite
asset assigned, or it shows the literal tags. (AT's numbers use the `AT-GoldText` sprite asset, in
`Graphics/FontSprites/AT`.) **How to set up a sprite number font** — the glyph metrics, Face Info and
the measuring script — is `SpriteGlyphTable.md`.

**`-1` means "no such symbol"**, never `0` — 0 is a real symbol id (in Diamond Crush the BlueDrop).
Every fallback to 0 — a matrix parse failure, the default board, the sprite fallback — therefore
shows symbol 0.

**Comments explain WHY.** The codebase is heavily commented with the reasoning behind non-obvious
choices, especially the ones that were got wrong once. Keep it up. When removing a feature,
**rewrite** a comment that cites it rather than deleting the lesson with it. Many comments still cite
`ATFreeGamesBonus.md` sections; that doc has been deleted, so rewrite those as the code is converted.

**Names follow the game.** Paths, menus and identifiers use `SL-DCR` / Diamond Crush as they are
touched; `SL-AT` names are renamed when the code around them changes, not in a sweep.

---

## 10. Traps that cost real time

**`ImageAnimation` is the richest source of these.**
- `AnimationSpeed` is read only inside `StartAnimation()`. Components are reused, so an unwritten
  speed is a stale speed from whichever symbol used the slot last. Always write it first.
- A loop lasts `frames² ÷ (24 × AnimationSpeed)` seconds — quadratic, and NOT a frame rate. To match
  two clips' lengths, solve for speed; `speed = frames² ÷ 64` gives roughly 2.9 s.
- **It has no per-frame callback** (only `onLoopComplete` and, in `TWO_PHASE`, `onPhase1Complete`).
  Never sync to a specific frame with a timer: frames wait for rendered frames, so a computed delay
  drifts. Watch the frame actually shown instead — `textureArray.IndexOf(rendererDelegate.sprite)`
  reached-or-passed, with a timeout.
- **A `TWO_PHASE` start draws frame 0 twice** before moving, so a clip sits still for about two frames
  after `StartAnimation()`. Start it that much early when it must move on a beat.
- `StopAnimation()` rewinds to frame 0 **only while the clip is playing**. For a one-shot whose last
  frame is the end state, set `doLoopAnimation = false` and let it stop itself — the last frame stays.
- **Borrowing a component is fine if you put it back** — swap in a frame list, restore the original
  list, mode and speed afterwards.
- **Open-then-loop clips use `TWO_PHASE`** rather than two components or a timed handover. Assign
  opening and loop as ONE list, opening first, and set `phase2StartIndex` to the loop's first frame;
  `phase1LoopCount` 1 and `phase2LoopCount` -1 is the usual pair. `onPhase1Complete` fires the moment
  the opening ends — hook follow-on work there. `doLoopAnimation` is ignored in `TWO_PHASE`.
- Never call `StartAnimation()` from inside `onLoopComplete`: the clip runs at double speed.
- **"Start On Enable"** in the Inspector starts the clip before any code runs, so a one-shot meant to
  fire later animates immediately and nothing in the calling code explains why.

**Spine.** `SpineAnimController` is vendor-supplied and is **not modified** (owner); callers work
around it:
- **`Play()` is ignored while it thinks a clip is playing** — and it still thinks so after a one-shot
  has ended. Call `Stop()` before every `Play()`.
- **It reports no clip end.** Time a one-shot with `GetAnimationDuration()`.
- **Its speed is hard-coded:** `TimeScale` 0.5, and `GetAnimationDuration()` already divides by it —
  a 1 s clip plays and reports 2 s.
- **`Stop()` jumps to the last frame and freezes there**; it does not hide anything. Switch the object
  off yourself.
- **`SetSkeletonData` falls back to the asset's first animation** when the name doesn't exist.
- **Scene:** each SkeletonGraphic uses the `SkeletonGraphicDefault-Straight` material (straight
  alpha, for the Linear colour space), Raycast Target off, and **Multiple CanvasRenderers on** when
  an atlas spans several texture pages — one CanvasRenderer draws one texture.
- **`SlotIcon` is a shared prefab** (reel icons and win cells). The `Spine` children are scene-only
  additions on the AnimationLayer's instances — never apply them to the prefab, or every reel icon
  gets one.
- **A SkeletonGraphic does not fit its RectTransform** by default; stretching the object doesn't
  resize the skeleton. Size by scale (or Spine's layout-scale option).

**Sprite number fonts look wrong by default** — uneven gaps, a wobbly baseline, numbers sitting low
in their box. Every new digit sheet needs its glyph metrics and Face Info set by hand:
`SpriteGlyphTable.md`.

**Sorting order beats Z.** For world renderers (`SpriteRenderer`, `TrailRenderer`) composited against
a Screen Space – Camera canvas, Z is consulted only *within* the same sorting order. To put UI in
front of a world object, give it a nested Canvas with **Override Sorting**. For plain UI Images, draw
order is simply sibling order in the hierarchy.

**The canvas unit trap.** Inside the canvas 1 unit = 1 reference pixel, but a `SpriteRenderer` sizes
as `texturePixels / pixelsPerUnit`. At Unity's default PPU of 100 a sprite comes out ~58x too small.

**Rotation and scale are around the RectTransform's pivot.** Anything that spins or pops needs its
pivot at (0.5, 0.5), or it swings or grows off-centre.

**There is no `DOTweenModuleTextMeshPro`.** `tmpText.DOFade(...)` will not compile; fade through a
`CanvasGroup`.

**`SlotView.ApplySymbol` rewrites `sizeDelta` but not `pivot`.** Anything that changes a slot's pivot
must put it back itself.

**Renaming a serialized field drops its scene assignment.** `[FormerlySerializedAs]` is not used here,
so every rename is re-wired by hand. Removing a field is harmless: the scene keeps the orphaned value
until next saved, and Unity ignores it.

**Serialized lists hide references.** A button wired through a `List<…>` field does not show up as a
named reference when scanning the scene, and has no persistent `onClick` calls — look for
`AddListener` in code.

**`.gitignore` paths follow the folders.** The docs are versioned (2026-12-04). The rules once
pointed at an old layout and silently stopped matching when the project moved — if folders move again, update
`.gitignore` with them.

---

## 11. Inherited oddities

Names from older games that the code still uses. Rename them as the code around them is converted.

- **`activeLine`** holds the bet multiplier, not a line count (1 in Diamond Crush; AT: `creditDivisor`,
  50). `waysCount` holds `totalLines` (1; AT's 243). **`reelCount`** holds the board's columns.
- **`WinLine`, `winLines`, `ShowWinLineAnimation`, the "line walk"** — payline names for AT's ways
  wins, one per winning symbol. `WinLine.lineId` is always -1; `GameConfig.paylines` is empty;
  `paylineImage` / `paylineSprites` are never shown.
- **`freeSpins…` names** (`isInFreeSpins`, `freeSpinsRoundWin`, …) hold the free games' values; the
  names are Wild Jokers'. (`GameConfig.freeSpinsSymbolId` is AT's and stays -1.)
- **`uiData.paylines`** holds the symbol table, not paylines.
- **"Reels"** throughout `SlotView` — Diamond Crush has columns that refill, not spinning reels.
- **The jackpot button `MiiniButton`** has an extra "i". Harmless — the tier is set in the list.
- **Older games' text and art still in the scene** (the symbol card's scatter text, "27 WAYS TO WIN",
  the Guide panel, `Graphics/InfoSlides`) and unused
  assets are listed in `ToDo.md` ("The base game", "Last: remove AT's code").

---

## 12. Known problems — do not copy these into a new game

- **A failed `result` (`success: false`)** is only logged, not surfaced, so the reels spin forever.
  Known and deferred (owner, 2026-12-10; `ToDo.md`, "Known and deferred").
- **The per-feature symbol ids come only from the init** (`features.<feature>.symbolId`). Don't
  hard-code them; a missing one logs an error and reads -1.
- **AT's free games were never play-tested end to end**, nor was reconnecting mid-bonus handled.
  The player leaving mid-game is known and deferred (owner, 2026-12-10; same section).
- **Unused portrait UI** — `PortraitObj`, every paired call site and the portrait fields. Kept on
  purpose (owner).
- **90 empty `ImageAnimation` components** on cell strips and reel icons that nothing uses — in the
  owner's optional cleanup (`ToDo.md`, "Last: remove AT's code").

---

## 13. Converting to Diamond Crush

**Keep as-is.** Game-agnostic and debugged the hard way:

| Keep | Why |
|---|---|
| `SocketIOManager` + `JSFunctCalls` | connection, auth, ping/reconnect, popups, the emit format — except three agreed changes (ToDo: the result filter, the opening board, the log size) |
| `GameDataModels`' converter shape | one seam where wire shapes change; views never see a backend revision |
| `GameManager`'s spin lifecycle and state machine | §4 is the part you do not want to rewrite — the cascade slots into it |
| `UIManager`'s button-mode machine, autoplay, speed, popups, jackpots, big win | one button, one router |
| `AudioManager`, `PopupManager`, `SpriteTextFormatter`, `ImageAnimation`, `SpineAnimController` | plumbing |
| The free-games plumbing (§6) | session takeover, autoplay park, balance hold (now under Diamond Crush's screens) |

**What was reworked** (2026-12-09 / 10): the wire models (§3); the board — `SlotView`'s reels gave way
to `GridView` / `CellView` (§5); the spin logic (§4); the meter, which the base never had (§5). **Since
then:** the screen's look (§5, "How a screen should look"), the free games (2026-12-24,
`FreeGames.md`) and the removal of AT's code (2026-12-24; `SlotView` kept). The wild pairs'
watermarks followed (2026-12-24, Green and Blue unconfirmed). **Still to do:** the info page's
leftovers and what `ToDo.md` lists.

**Where the board came from.** It was ported from the owner's cascading game *Sweet Bonanza*
(`SlotBase-SweetBonanza`, a separate project: its `GridView` / `CellView`, pooled cells on a grid with
a tumble step — pulse, explode, fall, refill) on 2026-12-09, and **reworked the next day to the
owner's layout**: fixed items wired in the scene, a separate animation layer, the size from the init,
a spin that starts on the click. What carried over is the fall-and-refill idea and some of
`CellView`'s animations; **Sweet Bonanza's issues found on reading** (compile-time sizes, a guessed
free-spins count, a client-side balance, a late result lost, a spin that waits for the server) were
in parts since replaced or never ported. `CellView` still holds a few Sweet Bonanza animations
nothing outside it calls (`PlayFallAnimation`, `PlayDropInAnimation`, `PlayClearDropAnimation`,
`RefreshClipIfDirty`; `SetClipRect` only from its own `OnDestroy`) — to clear out with the screen's new
look. Sweet Bonanza also has a working
free-spins flow; Diamond Crush keeps AT's shell instead.

**Lessons from earlier conversions:**
- **Bind the backend first, from real captures.** Get the init and a spread of spin responses —
  plain win, a long cascade, each wild, each watermark, a Persisting Wild, a free-games trigger, a
  full round, a retrigger — before touching a view.
- **Read every multiplier off the balance.** AT's `totalLines` and `creditDivisor` both looked like
  "the thing you multiply by"; only balance deltas showed which one was real.
- **Identify specials by a stable field** (`group` / `type`), never by name.
- **Switch features off with a flag before removing them**, so the base game can be tested alone.
- **Remove dead features in one pass**, with the file deletions last — the project will not compile
  in between, and that is expected.
- **Settle the feature's face against the maths before the art is final.** Earlier games' wheel and
  pick bonuses each had art that didn't match what the backend sent.

---

## 14. Working rules for agents on this repo

These come from the project owner and are not negotiable:

1. **Never create or delete files**, including assets. Say what should exist and hand the step over.
2. **Git is read-only.** No `add`, `commit`, `rm`, `checkout`, `restore`, `reset`, `stash`, `mv`.
   Reading (`status`, `log`, `diff`, `show`) is fine.
3. **Never wire Unity Inspector references**, and never use `[FormerlySerializedAs]`. Scene work is
   handed over with the exact field, object and value. *Exceptions are one-off and owner-approved:*
   AT's editor scripts (a free-games scene builder, a Spine slot builder, a reference adder) were
   each approved for one job; none is in the project now, and none is a precedent.
4. **Three protected scripts** — `BackEnd/SocketIOManager.cs`, `Helper/ImageAnimation.cs`,
   `Managers/PopupManager.cs`. Ask explicitly by name before changing any of them. They were once
   cleaned up as "dead code" and had to be restored: unused entry points in connection, popup and
   animation plumbing are deliberate spare capacity, and a reference count cannot tell that apart
   from cruft. (The jackpot-sync path in `SocketIOManager` is exactly that kind of spare capacity.)
5. **Maintain the MVC split.**
6. **Flag, don't decide.** Report problems found next to the task, but stay inside what was asked.
   Product questions go to the owner.
7. **Verify the build after every change** — via the bundled Roslyn compiler (§1), since `dotnet
   build` is not available on the owner's machine.
8. **No public functions.** Every method is `private` or `internal` — strictly. A method another
   class needs is `internal`, never `public`.

---

## 15. The other documents

| File | What it holds |
|---|---|
| `ToDo.md` | the live working list — what is done, open, blocked on the backend or art, and awaiting an owner decision. **Read this first** |
| `FreeGames.md` | the free games: the owner's description of the look (the penguins flying to the Bonus tree, the start, the remaining board, "You Are Awesome!" and TAKE), the data for each moment, AT's reusable pieces, the open questions |
| `SpriteGlyphTable.md` | how to turn a sheet of number images into a TMP Sprite Asset whose digits are evenly spaced, on one baseline and centred — the measuring script, the formulas, the Face Info, and AT's `AT-GoldText` as the worked example. Needed again for Diamond Crush's number fonts |
| `Config/SL-DCR_config.json` | the backend's own **Diamond Crush** config — symbols, reel weights, meter, wilds, watermarks, cascade, pay order, free games. Reference only, never loaded; its shape differs from the wire `game:init` (§3), and it may not match what the server runs |

`ATFreeGamesBonus.md` and `BonusFreeSpins.md` (Aladdin's Treasure / Wild Jokers docs) have been
deleted; what still mattered from them is in this file (§6). `ToDo.md` is the one
kept most current. If this document and `ToDo.md` disagree, trust `ToDo.md`.
