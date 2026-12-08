# Diamond Crush (SL-DCR) — how this project works

Context document for anyone, human or agent, picking this project up cold. It describes the game,
the backend contract, the architecture, the round lifecycle, the conventions, and the traps that are
expensive to rediscover.

**Read `ToDo.md` first.** This document describes how the project works; `ToDo.md` says what is open,
blocked or decided. If the two disagree, trust `ToDo.md`.

---

## Diamond Crush — the conversion in progress (2026-12-04)

This project is **Aladdin's Treasure's client (SL-AT) being converted to Diamond Crush** (game id
`SL-DCR`). The folder is already `Assets/SL-DCR`, but **the code is still Aladdin's Treasure's,
unchanged**: it plays a 5 × 3, 243-ways reel slot with a BlueOrb free-games bonus. Nothing of Diamond
Crush is in the code yet.

Diamond Crush is a **different kind of game**: a 6 × 6 **cascading** match game, not a reel slot.
Matching groups are destroyed, the symbols above fall, new symbols fall in, and that repeats until a
screen destroys nothing. Its only feature is **free games**.

**Where things stand:**
- **The docs** are being rewritten for Diamond Crush first (this file and `ToDo.md`).
- **The game's rules** below come from the `game:init` (captured 2026-12-04) and, where the init is
  silent, the backend's config `Config/SL-DCR_config.json` (reference, never loaded). The owner's
  description of the game is still to come.
- **The backend:** the `game:init`, **four mock base spins** (2026-12-04) and **two logs**
  (2026-12-07, played with raised wild / Premium10X / Bonus weights: 27 results — triggers, two full
  free-games rounds and the games after them, every watermark colour, Persisting Wilds, ×10 and ×100,
  the free-games cap and the cascade limit) are captured and described (§3), **none bound** —
  today's converters would read them wrongly. **Every field of the `result` has now been seen.**
  (Log 2 ran with the backend's free-games cap set to 10, temporarily.)
- **The code:** sections 1–12 describe it as it is — Aladdin's Treasure's. Parts marked **(AT)** are
  that game's and are expected to be replaced; the rest is meant to carry over (§13).

**Where the code came from.** Aladdin's Treasure was itself a conversion of *Wild Jokers*, which goes
back through *Gold of Luck* and *Golden Dynasty* to *Sizzling 7s*. Names from those games survive in
the code (`WinLine`, `activeLine`, `isInFreeSpins`, …) — §11 lists them. Their history is kept here
only where it explains the code.

---

## The game — Diamond Crush (from the init, the spins and the config)

Read from the `game:init` and the mock spins (§3) and, for what neither shows, from
`Config/SL-DCR_config.json`. Not yet checked against the owner's description. **Init** = the init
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
the written rules. This matters to the client because the meter's slice decides each symbol's value,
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

### Open (until the owner's description and the mock spins)

The end of a free-games round (not captured yet); how a cascade step looks; how the meter is shown;
whether the board is drawn as falling columns or a grid; the free games' presentation; the jackpot.
These go in `ToDo.md` as they come up.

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
│   └── GameDataModels.cs    every wire model, every client model, InitDataConverter       (~1060)
├── Managers/
│   ├── GameManager.cs       THE CONTROLLER: round state, the spin lifecycle              (~1150)
│   ├── SlotView.cs          the board: reels, symbols, layers, win presentation          (~2020)
│   ├── SpineAnimController.cs   plays one SkeletonGraphic: Play / Stop / duration (vendor-supplied — leave as is)
│   ├── UIManager.cs         buttons, panels, popups, autoplay, the win box, jackpots     (~1850)
│   ├── AudioManager.cs      every cue, one method per cue                                 (~420)
│   └── PopupManager.cs      connection / error / exit popups                (~720, PROTECTED)
├── Editor/                  local editor tooling, gitignored — empty today
├── Feature/                 (AT) the free games' views
│   ├── FeaturePopupView.cs  "N FREE GAMES", CONGRATULATIONS / COLLECT
│   ├── FreeGameView.cs      transition, background sprite swap, top panel, TOTAL PRIZE
│   └── FramesView.cs        the frames and end orbs over the board
├── Helper/
│   ├── ImageAnimation.cs    sprite-sequence player, single- and two-phase   (~400, PROTECTED)
│   ├── SpriteTextFormatter.cs   money / digit / X-value formatting for sprite fonts
│   ├── SymbolInfoCard.cs, SymbolButtonHandler.cs   tap-a-symbol paytable card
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
| **View** | `SlotView`, `UIManager`, `FreeGameView`, `FeaturePopupView`, `FramesView`, `PopupManager` |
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
from the server** — the client never works out a match or a fall.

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
beyond `GenerateRandomMatrix` (the opening board) and the spin request.

### Inbound events

| Event | Payload | Handled by |
|---|---|---|
| `game:init` | `InitData` — bets, symbol table, features, balance, jackpot values | `OnInitReceived` → `InitDataConverter` → `GameManager.OnInitDataReceived` |
| `result` | `ServerSpinResponse` — one spin | `OnResultReceived` → converter → `GameManager.OnSpinResultReceived` |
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

### `game:init` — Diamond Crush (captured 2026-12-04, not bound)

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
  the base game `meterBet` is the total bet). Whether the meter shows `displayValueAtReferenceBet` or
  the scaled amount is a presentation question.
- **`jackpotData` is already read**: `OnInitReceived` passes it to `UIManager.UpdateJackpotDisplay`, the
  same as a `jackpot:sync`.
- **Not sent** (AT sent them): `lines`, `creditDivisor`, `features.scatter` / `wild`, any `group`,
  `minMatch` or paytable.

**What today's (AT) converter makes of it** — it would load, but every game figure would be wrong:
- `reelCount` 5 and `rowCount` 3 (it derives columns from `lines`, which is missing; rows are fixed at
  3) — so the opening board (`GenerateRandomMatrix`) and the reels stay 5 × 3.
- No `creditDivisor` → it logs and assumes **total bet = bet × 50** — the bet display would show 25.00
  at the lowest bet.
- `totalLines` 1 → `waysCount` 1, shown on the line-count label.
- No `group` → every symbol is logged as an unrecognised group; no Wild and no scatter are found
  (`wildSymbolId` / `scatterSymbolId` stay -1). No paytable → every symbol's `multipliers` is empty.
- No `features.scatter` / `wild`, and none of AT's `freeGames` fields → errors logged, the free-games
  counts read 0.
- `features.meter`, `wilds`, `wildPairs`, `watermarks`, `maxCascades`, `minGroupSize` and the new
  `freeGames` fields are ignored (no models for them).

### `result` — Diamond Crush (eight mock spins captured 2026-12-04 / 07, not bound)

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
  `winAmount` = `grandTotalWin`. Show the server's figures; **never sum** (the rule stands).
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

**What today's (AT) converter makes of it:** `ConvertMatrixToColumns` reads only the top-left 3 rows ×
5 columns of the **first** screen (the config says 5 × 3, §3 init); there is no `waysWins`, so no
wins are animated; `grandTotalWin` (0.54 on spin 1) still reaches the win box and the balance is
right. The steps, groups, explosions and meter are ignored.

**Not seen yet:** `paysOnMeter` false and a wild leaving without exploding (perhaps never happen),
a Persisting Wild hit by another wild's explosion, a bet other than 0.5 (`meterBet` should follow
it), and a `game:init` sent mid-round (does it carry the round's state?).

### (AT) What the code binds today

`GameDataModels.cs` still binds Aladdin's Treasure's messages. In short, so the converter can be
read:

- **`game:init`** → `InitDataConverter.ConvertToGameConfig` → `GameConfig`:
  - `gameData.bets` (the bet levels); `gameData.creditDivisor` (50) → **`activeLine`, the bet
    multiplier** — `GetTotalPay()` is bet × this; `gameData.totalLines` (243) → `waysCount`, shown
    by the line-count label; `gameData.lines` (empty) → `paylines`; `reelCount` falls back to 5.
  - `uiData.paylines.symbols[]` — the **symbol table** (`id`, `name`, `group`, `payouts` keyed by
    match count, or the older `payout` array). It becomes each symbol's `multipliers`, descending
    from 5-of-a-kind. **Special symbols are found by `group`** (`"wild"`, `"scatter"`), never by name.
  - `features.scatter` / `wild` / `freeGames` → the scatter id and trigger count, the Wild's reels per
    mode, the free games' counts and the frames' values.
  - `player.balance`.
- **`result`** → `ConvertServerResponseToSpinResult` → `SpinResult`:
  - `matrix` arrives **row-major** (3 rows × 5 cols) and is **transposed to column-major**
    (`resultMatrix[reel][row]`), because the view draws per reel.
  - `payload.grandTotalWin` → `winAmount`, **the** figure to show; `payload.winAmount` →
    `lineWinAmount`.
  - `payload.waysWins[]` → `winLines`, one `WinLine` per winning symbol (`lineId` -1, every matched
    cell as a flat index, `matchCount`, `waysCount`, `winAmount` = `winInCash`).
  - `payload.freeGames` → `freeGames` (`FreeGamesData`): trigger, remaining, frames, frame changes,
    Orange hits, end prizes. Absent on an ordinary base spin.
  - `player.balance`.

**Kept as rules, whatever the game:** the server's total is authoritative — **never sum anything**;
identify specials by a stable field, not a name; a missing feature id logs and reads -1.

---

## 4. The round lifecycle

This is the spine of the game. Everything else hangs off it. Today it is AT's reel round; the
cascade will need its own step between the board landing and the win (see the note after the
diagram).

```
UIManager button press
  └─ GameManager.RequestSpin()          guards: state == Idle, connected, balance
     └─ StartSpin()                     state = Spinning; deduct bet; UIManager.OnSpinStarted()
        ├─ SlotView.StartSpin()         reels start; DisableAllOverlays(); clears lastWinLines
        ├─ SocketIOManager.SendSpinRequest(betIndex)
        └─ SpinRoutine()                coroutine
             ├─ wait GetSpinDuration()          speed-dependent; a Stop press cuts it short
             ├─ wait until lastResult != null   the response can arrive at any time
             ├─ state = Stopping
             ├─ SlotView.QuickStop(matrix, cb)  Quick Spin, or the player pressed Stop
             └─ SlotView.StopSpin(matrix, cb)   normal: staggered stops + scatter anticipation
                  └─ per reel: write symbols, land, reel-stop cue, scatter landing cue
  └─ OnReelsStoppedComplete()           stop the spin loop sound; take the server's balance
     └─ PresentSpinOutcome()
          ├─ (AT) in the free games: PlayFreeGame() — then the next game or PlayFreeGamesEnd()
          ├─ (AT) a free-games trigger: PlayFreeGamesTrigger() — takes the game over until COLLECT
          ├─ win:    UIManager.OnSpinStopping/OnSpinCompleted, then
          │          SlotView.ShowWinLineAnimation(winLines, winAmount, OnWinAnimationComplete)
          └─ no win: ShowWinLineAnimation(null, 0, ...) — the view is still told, it owns the dim
  └─ OnWinAnimationComplete() → ProcessSpecialFeaturesAfterWin()
       ├─ wait out any big-win popup
       └─ ResumeAfterSpecialFeature() → DelayBeforeNextRound() → ProcessSpinResult()
  └─ ProcessSpinResult()                where a round is advanced
       └─ autoplay              → next round, or StopAutoPlay()
```

**Where things hook in:**
- **Anything that alters the board** before the win is presented goes between the reels landing and
  `PresentSpinOutcome`, calling it from its own completion. **The cascade belongs here**: land the
  first screen (the result's top-level `matrix` = `steps[0].matrix`), then play each step the server
  sent (groups, pay steps lighting the meter, explosions, fall, `refill`), each reporting completion,
  and only then present the outcome. The board left on screen is the last step's `matrix`.
- **A feature that takes the game over** (AT's trigger) does it once with `BeginFeatureSession`:
  ShowingWin, autoplay parked, buttons locked, Spin greyed, and the spin closed out — `lastResult`
  nulled, so START's `StartSpin` can't hand it to `ProcessSpinResult`. It hands the game back at its
  end.
- **(AT) Each free game** is played from `PresentSpinOutcome` by `PlayFreeGame`, which itself
  requests the next game — the free games never go through `OnWinAnimationComplete` /
  `ProcessSpinResult`. The round ends on the server's flag, never on a count.

**`GameState`** (`Initializing` until the init arrives, then `Idle`, `Spinning`, `Stopping`,
`ShowingWin`): every entry point — spin, bet change, autoplay start, hold-for-autoplay — refuses
anything but `Idle`. `ShowingWin` is a feature holding the game between the board landing and its own
end.

---

## 5. SlotView — the board

The biggest file, and the one most specific to "this is a reel slot". **Most of it is AT's 5 × 3 reel
board and will be reworked for a 6 × 6 cascading grid.** Its *shape* is worth keeping: one view owning
one surface, layered, driven through callbacks.

**Layers, bottom to top**, each a separate object tree over the same cell positions:

| Layer | What it is |
|---|---|
| Reels (`SlotMask/Slot (0..4)`) | five scrolling strips; `displayImages` are the three visible icons per reel |
| `WinDimOverlay` | dark sheet, raised whenever something above it needs to pop |
| `AnimationLayer` | one slot per cell (`AnimSlot (reel)/SlotIcon (row)`); every symbol animation plays here, never on the reels. Each `SlotIcon` has a **`Spine` child** (SkeletonGraphic + `SpineAnimController`, saved off) |
| `Frames` | (AT) the free games' frames and end orbs (`FramesView`), above the win animations |

**Why animations live on their own layer:** reel icons scroll and are recycled, so drawing an
animation on a moving strip means per-instance components and clipping problems. The layer slots are
static, one per visible cell, and the code hides the reel icon underneath while a slot is drawn. **Any
per-cell visual — a watermark, an explosion, a Persisting Wild's glow — belongs on a static layer like
this, not on the moving symbols.**

**Symbols (AT).** `SymbolCount` is 13; ids map to named sprite, frame-clip and Spine fields
(`sprite…`, `animSprites…`, `spine…`) in **`BuildSymbolSpriteArray`, the one place that maps fields to
ids**. An id out of range or a missing sprite logs and shows sprite 0; an empty `animSprites…` list
just doesn't animate. `spinePurpleOrb` / `spineYellowOrb` are not reel symbols — they are AT's end
orbs, handed to `FramesView`.

**Winning symbols: Spine first, then frames, then the still image.** For each winning cell,
`AnimateWinPositions` tries `TryShowSpineSlot`: if the cell has a `Spine` object and the symbol has a
Spine asset with a clip, it loads the asset (`SpineAnimController.SetSkeletonData`), turns the Spine
object on and the cell's own Image **component** off (the Spine is its child, so it still draws).
Otherwise it plays the symbol's `animSprites…` clip if the list has frames; otherwise the still
sprite stays. **Both animation paths stay supported on purpose** (owner, 2026-11-19): a game may use
frame clips instead of Spine. Don't remove either.
- **Pacing:** a round lasts as long as the **slowest** thing in it — every frame clip's
  `onLoopComplete` **and** the longest Spine clip, timed by `GetAnimationDuration()` (the controller
  has no end callback). The controller plays at a hard-coded `TimeScale` 0.5, so AT's 1 s clips run
  2 s.
- **A looping hold** (`rounds` 0, e.g. `LoopSymbolCells`) plays the Spine looped.
- **Teardown:** `KillWinTweens` → `Stop()` on each Spine; `HideWinSlots` switches the Spine object
  off and re-enables the cell Image.
- **Sizing:** a SkeletonGraphic draws at the skeleton's own scale, not the rect's, so every `Spine`
  child is set to Layout Scale **Fit In Parent** with a **400 × 400 reference size** (`SpineCellSize`
  in `SlotView`). The atlas is premultiplied-alpha in a Linear project — used as is.

`SymbolAnimationSpeeds` and `SymbolSizeOverrides` (frame clips and cell sizes) default to speed 20 and
`DefaultSymbolSize` **255 × 255**. One size per symbol id serves both the reel icon and any copy drawn
on the animation layer — anything over the cell pitch overlaps its neighbours and can catch taps
meant for them.

**Per-cell data is captured at stop time** (`StopSpinSequence`): anything per-cell a landing write
needs must be captured before any reel lands, because the controller may have cleared `lastResult` by
the time the last reel draws.

**Spinning (AT)** is a continuous DOTween loop per reel with a buffer of filler rows above the visible
window. Stopping kills the loop, snaps to a fixed pre-land position, writes the landed symbols, then
plays one overshoot-and-settle tween. Reels report landing from their stop tweens; `StopSpinSequence`
waits for all of them.

**The filler is per reel** (`fillerSymbolIdsByReel`, built once from the config by
`EnsureFillerSymbolIds`): every id in every reel's pool, except the Wild only on its landing reels.
The free games have their own pools, switched by `SetFreeGamesFiller` behind the transitions.

**Reel geometry (AT).** Every strip has 25 icons **245 apart**, the visible rows at 315 / 70 / −175
inside each `Slot (n)`. Reel x is **−530 / −265 / 0 / 265 / 530**.
- `symbolHeight` (245) **must equal the pitch.** The spin loop travels `bufferRowsAbove × symbolHeight`
  and then restarts; anything but a whole number of pitches shows as a jump on every loop.
- **Move icons, not the `Slot` parents.** The parents sit at y −67.4, which `InitializeReels`
  hard-codes as `middlePosition`, so a moved parent is snapped back on the first spin.
- **The animation layer does not take the same numbers.** Its parents sit 123.383 higher, so its rows
  are the reel rows minus 123.383. Re-laying out the reels means redoing the layer (and `Frames`,
  which copies it) to match.

**Anticipation (AT, the BlueOrb rule).** `ComputeAnticipatedReels` counts scatters cell by cell; once
2 have landed, every reel after the one holding the second is held until a reel lands the third. One
`anticipationEffects[reel − 1]` is up at a time; held reels spin on for `anticipationExtraTime` (2 s;
`anticipationExtraTimeTurbo` 1 s — serialized, the scene's values run). A quick stop skips it.

**The win presentation (AT).** Each `WinLine` is one winning symbol. Phase 1
(`PlayTwoPhaseWinLines` → `AnimateWinPositions`) copies every winning cell onto the animation layer,
hides the reel icon beneath, raises the dim and plays them twice in step. On a manual spin the
**walk** (`PlayWinLineCycle`) then shows each win in turn — only its cells, its amount on a
`WinLineAmount (0..2)` label on reel 3, which **pops in** (scene scale → 1.7× → 1.3×) — two passes,
and ends with every winning symbol looping until the next spin. Autoplay and free games stop after
phase 1. There is **no board total**: `SpinWinAnimation` / `SpinWinText` are never switched on
(`HidePhase1TotalWinText` keeps them off); the amount shows only in the win box.
- **The scatter guard** in `AnimateWinPositions` skips every symbol in the init's scatter group
  unless the caller passes `includeScatters`. A skipped scatter stays dimmed.
- A win where **no** symbol has a clip holds once for `winSymbolLoopDuration` (1.5 s).

**Who owns the dim** is a recurring source of bugs. `dimHeld` (a per-spin claim) and `featureDimHeld`
(a feature's claim) and their guards in `HideWinDim` / `ReleaseHeldDim` are **kept but currently
inert** — nothing sets either. They are the pattern anything drawing over the board mid-spin has to
follow: without a hold, the win presentation's opening teardown drops the dim a frame before raising
it again, which reads as a flicker. A cascade that dims between steps will need them.

---

## 6. The features

**Diamond Crush's only feature is free games** (rules above). Nothing is built. Its `freeGames`
block (§3) is smaller than AT's and differently named (`total`, `played`, `remaining`,
`totalFreeGamesWin`; no frames, no `isCompleted` — the round ends when `inFreeGames` turns false),
so `FreeGamesData` will need remapping.
Like AT, the server credits each free game's win at once (the log), so the balance hold below
still applies.

**(AT) What the code has today: Aladdin's Treasure's Free Games Bonus**, built and wired, never
play-tested end to end. Its spec doc (`ATFreeGamesBonus.md`) is being retired; what the code does, so
it can be reused or removed:

| Part | Where | What |
|---|---|---|
| Data | `GameDataModels` | `payload.freeGames` → `SpinResult.freeGames` (`FreeGamesData`: triggered, in-round, completed, games awarded / remaining, frames, frame changes, Orange hits, running total, end prizes) |
| Flow | `GameManager` | `PlayFreeGamesTrigger` (orbs loop, "N FREE GAMES", transition, START), `PlayFreeGame` (frames → big win → wins → retrigger → next game), `PlayFreeGamesEnd` (FEATURE COMPLETE, orb reveal, CONGRATULATIONS / COLLECT, transition out, the triggering board back). Timings serialized: `featureCompleteHold`, `frameOnlyHold`, `nothingHold`, `winCountUpDuration` |
| Board | `SlotView` | reels starting together (`StartSpin(together)`), the free-games filler, looping orbs (`LoopSymbolCells`), hiding cells (`SetCellsHidden`, `KeepCellsHidden`), `RestoreBoard` |
| Frames | `FramesView` | AT-only: 15 cells of frames, effect, end orbs and prizes |
| Screen | `FreeGameView` | the full-screen transition (with a "swap now" moment while covered), the background's sprite swap, the top panel (REMAINING / LAST SPIN / FEATURE COMPLETE), TOTAL PRIZE |
| Popups | `FeaturePopupView` | "N FREE GAMES" (back-out pop in, hold, back-in pop out) and CONGRATULATIONS with a count-up and COLLECT greyed until it ends |
| Win box | `UIManager` | `CountWinDisplay` (count up onto a running total), `SetWinDisplay` (instant) |

**Likely reusable for Diamond Crush's free games:** `BeginFeatureSession`, the autoplay park / resume
(`SuspendAutoPlayForFeature` / `ResumeAutoPlay`), the START button mode (`FeatureStart`),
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
`BigWinTake`, `FeatureStart`, `FeatureTake`, and a single click handler routes on the current
mode, so what the player sees and what the press does cannot disagree. "Explicit" modes (the feature
and popup ones) outlive the ordinary spin events and are released only by whoever set them —
`ReleaseSpinButton` returns to Spin without clearing the win box, where `SetSpinButtonMode(Spin)`
resets it. (`FeatureTake` / `OnFeatureTakePressed` exist but nothing uses them: AT's COLLECT is the
popup's own button.)

Also here: bet controls, the autoplay panel (opened by holding Spin), the speed cycle
(Normal → Turbo → Quick Spin), the settings/rules/guide/sound panels, the universal win popup, the
win box, the balance, and `SetFeatureButtonLock`, which locks everything a feature round forbids —
START / TAKE, fullscreen and the speed toggle stay live.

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

**The bet display shows the TOTAL bet** — `GetTotalPay()`, bet × `activeLine`. **The line-count
label shows `waysCount`** (`UpdateLineCountDisplay`) — AT's 243; Diamond Crush has no such number.

**`GetDisplayWin`** is the one place the win box reads its figure, and the hook for a feature that
owns its own payout: in the free games it returns the round's running total. The balance has the
matching hook, `GameManager.DisplayBalance`.

**The info page's paytable is written from the init** (`UIManager.paytableTexts`, wired): each
`Pays/IconHolder (n)/Text (TMP)` paired with a symbol id becomes one line per paying count, on the
init and every bet change (`UpdateBetDisplay` → `RefreshPaytableTexts`). Diamond Crush pays through
the meter, not a paytable, so this will change.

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
`ATFreeGamesBonus.md` sections; that doc is being retired, so rewrite those as the code is converted.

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

**`.gitignore` paths follow the folders.** The docs are versioned (2026-12-04);
`Assets/SL-DCR/Scripts/Editor/` (local editor tooling) is ignored. The rules once pointed at an old
layout and silently stopped matching when the project moved — if folders move again, update
`.gitignore` with them.

---

## 11. Inherited oddities

Names from older games that the code still uses. Rename them as the code around them is converted.

- **`activeLine`** holds the bet multiplier, not a line count (AT: `creditDivisor`, 50).
  `waysCount` is AT's 243.
- **`WinLine`, `winLines`, `ShowWinLineAnimation`, the "line walk"** — payline names for AT's ways
  wins, one per winning symbol. `WinLine.lineId` is always -1; `GameConfig.paylines` is empty;
  `paylineImage` / `paylineSprites` are never shown.
- **`freeSpins…` names** (`isInFreeSpins`, `freeSpinsRoundWin`, `GameConfig.freeSpinsSymbolId`,
  `freeSpinsCount`, …) hold the free games' values; the names are Wild Jokers'.
- **`uiData.paylines`** holds the symbol table, not paylines.
- **"Reels"** throughout `SlotView` — Diamond Crush has columns that refill, not spinning reels.
- **The jackpot button `MiiniButton`** has an extra "i". Harmless — the tier is set in the list.
- **`SymbolInfoCard`'s scatter text** — "3 or more Bonus symbols trigger Free Games" — is Golden
  Dynasty's. Diamond Crush needs 4 destroyed Bonus.
- **`scatterSymbolId`** resolves to AT's BlueOrb.
- **"27 WAYS TO WIN"** on the info page and **the Rules / Guide panels and `Graphics/InfoSlides`** are
  older games' art and text.
- **`AudioManager`'s header** reads "Audio Clips - Aladdin's Treasure".
- **Leftovers in the project:** the `WheelSpin` audio object (its field is gone); `BG/BlackFlim`
  (unused); WJ's `AnticipationEffects/Green` frames, `MYSTERY RESPIN.png` and `Audio/WildJokers`;
  the `GoldenDynasty` / `WildJokers` font sprites and animation folders.

---

## 12. Known problems — do not copy these into a new game

- **A failed `result` (`success: false`)** is only logged, not surfaced, so the reels spin forever.
- **The per-feature symbol ids come only from the init** (`features.<feature>.symbolId`). Don't
  hard-code them; a missing one logs an error and reads -1.
- **AT's free games were never play-tested end to end**, nor was reconnecting mid-bonus handled.
- **Unused portrait UI** — `PortraitObj`, every paired call site and the portrait fields. Kept on
  purpose (owner).
- **90 empty `ImageAnimation` components** on cell strips and reel icons that nothing uses.

---

## 13. Converting to Diamond Crush

**Keep as-is.** Game-agnostic and debugged the hard way:

| Keep | Why |
|---|---|
| `SocketIOManager` + `JSFunctCalls` | connection, auth, ping/reconnect, popups, the emit format |
| `GameDataModels`' converter shape | one seam where wire shapes change; views never see a backend revision |
| `GameManager`'s spin lifecycle and state machine | §4 is the part you do not want to rewrite — the cascade slots into it |
| `UIManager`'s button-mode machine, autoplay, speed, popups, jackpots, big win | one button, one router |
| `AudioManager`, `PopupManager`, `SpriteTextFormatter`, `ImageAnimation`, `SpineAnimController` | plumbing |
| The free-games plumbing (§6) | session takeover, autoplay park, START, balance hold, transition, popups |

**Expect to rework:**
- `GameDataModels`' wire models — Diamond Crush's init and, above all, its multi-screen `result`.
- `SlotView` — a 6 × 6 grid; symbols destroyed, falling and refilling instead of reels spinning and
  stopping; the presentation of groups, wild explosions, watermarks and Persisting Wilds.
- New presentation the base never had: **the meter** (slices lighting, section values, pay per
  symbol, possibly carried into the free games).
- The symbol set (14 ids), the info page and paytable, the line-count label, the anticipation rule.
- Remove what Diamond Crush doesn't have: AT's frames and orbs (`FramesView`), the ways-win walk,
  the BlueOrb rules.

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
| `SpriteGlyphTable.md` | how to turn a sheet of number images into a TMP Sprite Asset whose digits are evenly spaced, on one baseline and centred — the measuring script, the formulas, the Face Info, and AT's `AT-GoldText` as the worked example. Needed again for Diamond Crush's number fonts |
| `Config/SL-DCR_config.json` | the backend's own **Diamond Crush** config — symbols, reel weights, meter, wilds, watermarks, cascade, pay order, free games. Reference only, never loaded; its shape differs from the wire `game:init` (§3), and it may not match what the server runs |

`ATFreeGamesBonus.md` and `BonusFreeSpins.md` are Aladdin's Treasure / Wild Jokers docs, kept only
until the owner deletes them; what still matters from them is in this file (§6). `ToDo.md` is the one
kept most current. If this document and `ToDo.md` disagree, trust `ToDo.md`.
