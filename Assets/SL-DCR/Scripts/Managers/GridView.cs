using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Spine.Unity;

// The board (owner's layout, 2026-12-10): a fixed set of plain Images placed in the scene and wired by
// hand — per column, its visible items (one per row) and a buffer — with every symbol animation on a
// separate animation layer of CellView slots, one per cell, as AT's reels had.
//
//   - The size comes from the init (Configure); the wiring must match it, or no board plays.
//   - Rows are numbered as the server numbers them, row 0 at the TOP. Each cell's place is where the
//     owner put its visible item; the buffer waits above the column at the same spacing.
//   - The spin (BeginSpin, as SPIN is pressed): every column streams filler symbols downwards, the
//     items that leave the bottom coming back in at the top. Once the result is in
//     (PlayInitialDropSequence), each column in turn takes the result as its next items come in at the
//     top, and lands it. A buffer of at least the row count per column; more makes the result travel
//     further before it lands.
//   - A screen (PlayTumbleStepSequence): each pay phase in turn plays on the animation slots — the
//     board items under them hidden; in the groups' phase the groups glow one at a time, in the
//     server's order — each swells, washes lighter and settles before the next (the reference video,
//     2026-12-22) — then all burst together; the wilds then wait,
//     shaking, and burst one after another, each with its pattern (pink: the 8 around it at once;
//     blue: its row and column spreading outward; green: lightning along its diagonals, then all
//     together). Each pay phase's total shows over the board's centre as its cells burst, and each
//     burst cell leaves its own win on its slot until the screen's end (the reference video
//     WinSequence.mp4, 2026-12-22) — then its cells burst and their items go back to the column's
//     buffer; the same-type pairs' wilds turn into the Persisting Wild; the watermarks swap; then the
//     survivors fall and the refill comes in from the buffer above (fallStyle: together, or the
//     survivors first).
//   - Watermarks sit on their own layer under the board, fixed to board positions: one tile per cell
//     in the scene, a box and its icon. A pair's area shows as its area wild bursts, the icons go at
//     the screen's end, the boxes stay for the next screen (region Watermarks). A colour pair's label
//     (Pink: EXPLODE, Blue: MULTIPLY) sits over its two wilds, on a layer over the board items, from
//     the screen's start to its end.
// The pay-phase order and effects, the fall data and the slam stop follow the Sweet Bonanza port this
// replaces (GameExplanation.md §5).
public class GridView : MonoBehaviour
{
    // A symbol's win frames. Unity can't serialize an array of arrays, so each is wrapped.
    [Serializable]
    public class SymbolFrames
    {
        public Sprite[] frames;
        [Tooltip("Gem frames only: for each frame, the scale at which the symbol's still sprite covers the gem in that frame (the glow's wash takes that shape). Measured from the PNGs by Board Setup > 'Set the gems' glow and break frames'.")]
        public float[] shapeScales;
    }

    // A wild kind's own explosion (Graphics/Animations/DiamondCrush/SlotIcons): the charge, the blast,
    // then the wild breaking up. Its canvas is bigger than a gem's so the blast has room around the wild
    // (owner, 2026-12-24): the frames are drawn frameScale times the cell's image, on the same centre.
    [Serializable]
    public class WildExplosionFrames
    {
        public Sprite[] frames;
        [Tooltip("The first frame of the blast. The frames before it are the charge, played in place of the wind-up's pop; the wild's pattern bursts on this frame.")]
        public int blastStart;
        [Tooltip("A wild that stays (a Persisting Wild that isn't removed): the last frame it plays, with the wild whole again after the blast; then the still wild grows back from Stay Return Scale. A wild that is removed plays on to the end (it breaks up).")]
        public int stayLast;
        [Tooltip("The wild's size in Stay Last against the still sprite's.")]
        public float stayReturnScale = 1f;
        [Tooltip("The frames' canvas against the still sprite's, the wild being the same pixel size in both (Persisting: 800 / 400 = 2). The symbol image is scaled by this while they play.")]
        public float frameScale = 1f;
        [Tooltip("Shocking: the frame the green lightning comes in on (the wild turning white); it holds until Blast Start. 0: no cue — the lightning comes after the charge and holds Shocking Lightning Hold.")]
        public int cueFrame;
        [Tooltip("The frames' speed, times the gems' (Gem Frame Fps: 30, quick 60). 2: twice as fast.")]
        public float speed = 1f;
    }

    // How one watermark colour looks on a cell: its box (none: a plain rectangle) in a colour, and the
    // icon tile drawn over the box while the pair's area is new (the box with the bomb / WILD / 10X on
    // it, on the box's canvas: fading it leaves the box).
    [Serializable]
    public class WatermarkLook
    {
        public Sprite sprite;
        public Color color = new Color(1f, 1f, 1f, 0.45f);
        [Tooltip("The tile with the colour's icon (Pink: the bomb, Green: WILD, Blue: 10X), the same canvas as the box. Shown over the box as the pair's wild bursts, gone with the numbers at the screen's end. None: no icon.")]
        public Sprite icon;
        [Tooltip("The label over both wilds of a pair making this colour (Pink: EXPLODE, Blue: MULTIPLY), from the screen's start to its end. None: no label.")]
        public Sprite pairLabel;
    }

    // One cell's watermark tile in the scene: the box, and the icon tile over it.
    [Serializable]
    public class WatermarkTile
    {
        public Image box;
        public Image icon;
    }

    // One column of watermark tiles, top row first.
    [Serializable]
    public class WatermarkTileColumn
    {
        public List<WatermarkTile> tiles = new List<WatermarkTile>();
    }

    // One column of the board.
    [Serializable]
    public class BoardColumn
    {
        [Tooltip("The visible items, TOP ROW FIRST — one per row. Where they are placed is where the rows are.")]
        public List<Image> cells = new List<Image>();
        [Tooltip("The column's buffer: at least as many items as rows, under the same parent as the cells. The code places them above the column.")]
        public List<Image> buffer = new List<Image>();
    }

    // One column of the animation layer.
    [Serializable]
    public class AnimationColumn
    {
        [Tooltip("This column's animation slots, TOP ROW FIRST — CellView instances on the animation layer.")]
        public List<CellView> slots = new List<CellView>();
    }

    // How the survivors and the refill move after a screen (owner to choose).
    public enum FallStyle
    {
        // Together, as one block per column.
        Together,
        // The survivors land first, then the refill comes in.
        SurvivorsFirst
    }

    [Header("Board (wired by hand)")]
    [Tooltip("One entry per column, left to right.")]
    [SerializeField] private List<BoardColumn> boardColumns = new List<BoardColumn>();

    [Header("Animation Layer (wired by hand)")]
    [Tooltip("One entry per column, left to right. The layer sits above the board, outside its mask.")]
    [SerializeField] private List<AnimationColumn> animationColumns = new List<AnimationColumn>();

    [Header("Spin")]
    [Tooltip("How fast the columns stream while spinning, in the board's units per second.")]
    [SerializeField] private float spinSpeed = 2600f;
    [SerializeField] private float spinSpeedQuick = 3600f;
    [Tooltip("How long a column takes to reach full speed.")]
    [SerializeField] private float spinAccelerationTime = 0.15f;
    [Tooltip("Each column starts this much after the one on its left.")]
    [SerializeField] private float columnStartStagger = 0.05f;
    [Tooltip("The shortest spin before the first column starts landing, however fast the result comes.")]
    [SerializeField] private float minimumSpinTime = 0.6f;
    [SerializeField] private float minimumSpinTimeQuick = 0.3f;

    [Header("Animation Timings")]
    [Tooltip("Each column starts landing this much after the one on its left.")]
    [SerializeField] private float columnStaggerDelay = 0.11f;
    [SerializeField] private float winPulseDuration = 0.90f;
    [SerializeField] private float explodeDuration = 0.35f;
    [SerializeField] private float tumbleFallDuration = 0.24f;
    [Tooltip("A wild of a same-type pair turning into the Persisting Wild.")]
    [SerializeField] private float persistingTransformDuration = 0.35f;
    [Tooltip("How long a watermark takes to appear or go.")]
    [SerializeField] private float watermarkFadeDuration = 0.20f;

    [Header("Gem Frames (the glow and the break; Graphics/Animations/DiamondCrush)")]
    [Tooltip("By symbol id: each gem's frames — the glow first (it swells, brightens in its own colour with a soft halo, shrinks back and rests), then the break from Gem Break Start. Filled by Tools > SL-DCR > Board Setup > 'Set the gems' glow and break frames'. A symbol without them glows by code (Group Glow below) and bursts with Glass Effect Frames.")]
    [SerializeField] private SymbolFrames[] symbolGlowBreakFrames;
    [Tooltip("The first frame of the break; the frames before it are the glow.")]
    [SerializeField] private int gemBreakStart = 35;
    [Tooltip("The frames' speed, frames a second (WinSequence.mp4: 30). Quick: in quick spin, where a group glows half as long.")]
    [SerializeField] private float gemFrameFps = 30f;
    [SerializeField] private float gemFrameFpsQuick = 60f;
    [Tooltip("The frames draw the gem at 90% of its board sprite, leaving room for the swell and the halo; the symbol image is scaled by this while they play. 1.22 puts the first frame at 1.10x the board gem, as in WinSequence.mp4.")]
    [SerializeField] private float gemFrameScale = 1.22f;

    [Header("Group Glow (the groups' phase, one group at a time; WinSequence.mp4, measured 2026-12-23)")]
    [Tooltip("Each group glows this long, then is cut back to rest and the next group starts at once; after the last, straight on to the total and the burst. The same however many groups (owner, 2026-12-23). Quick: in quick spin.")]
    [SerializeField] private float glowPerGroup = 1.0f;
    [SerializeField] private float glowPerGroupQuick = 0.5f;
    [Tooltip("Only for a symbol without gem frames (the wilds, the penguin): the size a glowing symbol snaps to on its first frame, the low end of its swing.")]
    [SerializeField] private float glowStartScale = 1.10f;
    [Tooltip("The high end of the swing.")]
    [SerializeField] private float glowPeakScale = 1.36f;
    [Tooltip("One way of the swing (low to high, or back), at an even speed. Quick: in quick spin.")]
    [SerializeField] private float glowSwing = 0.42f;
    [SerializeField] private float glowSwingQuick = 0.21f;
    [Tooltip("How strongly the symbol's glow colour covers it at the top of the swell — the gem frames' too (CellView.glowWhite's alpha; clear at rest). The video: about 0.5. The colours: Symbols > Symbol Glow Colors.")]
    [SerializeField] private float glowPeakAlpha = 0.5f;

    [Header("Wild Bursts (one after another)")]
    [Tooltip("How far a waiting wild rocks either way while it shakes, in degrees.")]
    [SerializeField] private float wildShakeAngle = 8f;
    [Tooltip("A wild's wind-up at its turn — it stops shaking and pops — before it and its pattern burst.")]
    [SerializeField] private float wildWindUp = 0.25f;
    [SerializeField] private float wildWindUpQuick = 0.10f;
    [Tooltip("Shattering (blue): each step out from the wild starts bursting this long after the one before.")]
    [SerializeField] private float shatteringSpreadStep = 0.20f;
    [SerializeField] private float shatteringSpreadStepQuick = 0.08f;
    [Tooltip("Shocking (green): how long the lightning holds before the wild and its diagonals burst, when its explosion frames have no Cue Frame (with one, it holds from the cue to their Blast Start).")]
    [SerializeField] private float shockingLightningHold = 0.30f;
    [SerializeField] private float shockingLightningHoldQuick = 0.12f;
    [Tooltip("The colour a cell turns as the green lightning covers it.")]
    [SerializeField] private Color shockingTint = new Color(0.55f, 1f, 0.55f, 1f);

    [Header("Shocking Lightning (Graphics/Animations/DiamondCrush/Lightning)")]
    [Tooltip("The layer the bolts are drawn on: after the animation layer, over the board window and its size, with a RectMask2D so a bolt stops at the board's edge. Made and wired by Board Setup > 'Set up the lightning'.")]
    [SerializeField] private RectTransform lightningLayer;
    [Tooltip("The bolts, one per diagonal direction — 0 down-right, 1 down-left, 2 up-right, 3 up-left — Images on the Lightning Layer, switched off until a Shocking Wild goes off. Made and wired by Board Setup > 'Set up the lightning'. None: no bolts (the cells still turn green).")]
    [SerializeField] private Image[] lightningBolts;
    [Tooltip("One bolt, its bright end (Head) at the top left, its tail at the bottom right, crackling in place; looped while the bolts show. The other directions are this one mirrored.")]
    [SerializeField] private Sprite[] lightningFrames;
    [SerializeField] private float lightningFps = 30f;
    [Tooltip("Where the bolt's bright end and its tail are in the frames, as a share of the canvas from its bottom left (measured over the 16 frames, 2026-12-24). The head sits on the wild; the bolt is stretched so head to tail runs along the board's diagonal.")]
    [SerializeField] private Vector2 lightningHead = new Vector2(0.161f, 0.922f);
    [SerializeField] private Vector2 lightningTail = new Vector2(0.909f, 0.127f);
    [Tooltip("How far a bolt's head-to-tail reaches, in diagonal steps. The layer's mask cuts it at the board's edge, so every bolt is the same thickness, short or long (the reference).")]
    [SerializeField] private float lightningReach = 6f;

    [Header("Phase Total (over the board's centre; WinSequence.mp4, measured 2026-12-23)")]
    [Tooltip("The text each pay phase's total shows in: over the board's centre, drawn above the animation layer, saved off (Board Setup > 'Make the phase total's text'). None: no total.")]
    [SerializeField] private TMP_Text phaseTotalText;
    [Tooltip("How long before the phase's cells burst its total appears (the groups', the Pink watermark's; a wild's appears with its burst).")]
    [SerializeField] private float phaseTotalLead = 0.07f;
    [Tooltip("The size it appears at, as a share of its own (the video: 0.72), before it grows to full size at an even speed.")]
    [SerializeField] private float phaseTotalStartScale = 0.72f;
    [Tooltip("How long it grows to full size (the video: 0.5 s). Quick: in quick spin.")]
    [SerializeField] private float phaseTotalGrowTime = 0.50f;
    [SerializeField] private float phaseTotalGrowTimeQuick = 0.25f;
    [Tooltip("How long it then stays at full size (the video: 0.3 s). The next phase starts as it begins to shrink.")]
    [SerializeField] private float phaseTotalHoldTime = 0.30f;
    [SerializeField] private float phaseTotalHoldTimeQuick = 0.15f;
    [Tooltip("How long it takes to shrink away (the video: 0.3 s).")]
    [SerializeField] private float phaseTotalShrinkTime = 0.30f;
    [SerializeField] private float phaseTotalShrinkTimeQuick = 0.15f;
    [Tooltip("The size it shrinks to before it goes, as a share of its own (the video: 0.6).")]
    [SerializeField] private float phaseTotalShrinkTo = 0.6f;
    [Tooltip("The video's look, applied to the text at start over its own settings: bold digits, yellow, a red outline, then a thick light-blue one. Off: the text as it is set up.")]
    [SerializeField] private bool stylePhaseTotal = true;
    [Tooltip("A bold TTF the total's font is built from at start, with room in it for the two outlines (Board Setup sets Roboto Bold; Liberation Sans Bold would be closer to the video's Arial-like digits). None: the text's own font, whose outlines can't reach as far.")]
    [SerializeField] private Font phaseTotalSourceFont;
    [Tooltip("170: digits about 124 px tall, as in the video at full size.")]
    [SerializeField] private float phaseTotalFontSize = 170f;
    [Tooltip("Extra space between the characters (TextMeshPro units): the video's are wide apart.")]
    [SerializeField] private float phaseTotalSpacing = 15f;
    [SerializeField] private Color phaseTotalColor = new Color32(255, 248, 45, 255);
    [SerializeField] private Color phaseTotalOutlineColor = new Color32(190, 30, 15, 255);
    [Tooltip("The red outline (the material's Outline Thickness). With Face Dilate the same, it sits outside the digits; 0.1 is about 9 px with the built font.")]
    [SerializeField] private float phaseTotalOutlineWidth = 0.1f;
    [Tooltip("Pushes the digits' edge out so the red outline doesn't eat into them. Keep it equal to the outline width.")]
    [SerializeField] private float phaseTotalFaceDilate = 0.1f;
    [Tooltip("The thick outer outline (the material's Underlay, centred).")]
    [SerializeField] private Color phaseTotalUnderlayColor = new Color32(90, 215, 255, 255);
    [Tooltip("How far the outer outline reaches (the material's Underlay Dilate); 0.69 is about 27 px past the digits with the built font, as in the video.")]
    [SerializeField] private float phaseTotalUnderlayDilate = 0.69f;
    [SerializeField] private float phaseTotalUnderlaySoftness = 0f;

    [Header("Cell Numbers")]
    [Tooltip("How long the burst cells' numbers take to fade at the screen's end, before the fall.")]
    [SerializeField] private float cellNumberFade = 0.30f;
    [SerializeField] private float cellNumberFadeQuick = 0.15f;
    [Tooltip("The number's look, applied to every slot's win text at the init (over the CellView prefab's own settings). WinSequence.mp4 (measured 2026-12-23): a plain sans like Arial, white faintly tinted cyan, a light-blue outline about 3 px wide, the digits about 29 px tall. Off: the prefab's sprite digits as they are.")]
    [SerializeField] private bool styleCellNumbers = true;
    [Tooltip("The font. None: the win text's own (Liberation Sans, TextMeshPro's Arial look-alike).")]
    [SerializeField] private TMP_FontAsset cellNumberFont;
    [Tooltip("45: digits about 32 px tall (41 matched the video's 29 px by measurement, but looked small in play — owner, 2026-12-23).")]
    [SerializeField] private float cellNumberSize = 45f;
    [Tooltip("Extra space between the characters (TextMeshPro units): the video's are a little wider apart than the font's.")]
    [SerializeField] private float cellNumberSpacing = 2f;
    [SerializeField] private Color cellNumberColor = new Color32(235, 255, 255, 255);
    [SerializeField] private Color cellNumberOutlineColor = new Color32(100, 205, 255, 255);
    [Tooltip("The outline's width (the material's Outline Thickness). With Face Dilate the same, it sits outside the digits without thinning them; 0.3 is about 2.5–3 px at size 41–45 (it grows with the size).")]
    [SerializeField] private float cellNumberOutlineWidth = 0.3f;
    [Tooltip("Pushes the digits' edge out so the outline doesn't eat into them (the material's Face Dilate). Keep it equal to the outline width.")]
    [SerializeField] private float cellNumberFaceDilate = 0.3f;

    [Header("Fall and Refill")]
    [Tooltip("Together: survivors and new symbols fall as one block. Survivors First: the survivors land, then the new symbols come in.")]
    [SerializeField] private FallStyle fallStyle = FallStyle.Together;

    [Header("Symbols (indexed by the init's symbol id: 0 BlueDrop ... 13 PersistingWild)")]
    [SerializeField] private Sprite[] symbolSprites;
    [Tooltip("By symbol id, like the sprites — for the gem frames' glow and the code glow alike: the colour each symbol brightens towards as it glows — a light version of its own colour (in the video the orange turns warm cream and the blue square bright cyan, not white). OrangeOctagon (2) and BlueSquare (6) are measured from the video; the others are first guesses to tune. Missing: white.")]
    [SerializeField] private Color[] symbolGlowColors =
    {
        new Color32(110, 190, 255, 255), // 0  BlueDrop
        new Color32(255, 170, 230, 255), // 1  PinkHexagon
        new Color32(255, 255, 180, 255), // 2  OrangeOctagon (measured)
        new Color32(225, 175, 255, 255), // 3  PurpleDiamond
        new Color32(160, 255, 240, 255), // 4  TealTriangle
        new Color32(255, 255, 190, 255), // 5  GoldStar
        new Color32(40, 255, 255, 255),  // 6  BlueSquare (measured)
        new Color32(255, 175, 160, 255), // 7  RedPentagon
        new Color32(130, 225, 255, 255), // 8  Premium10X
        new Color32(255, 255, 255, 255), // 9  Bonus (penguin)
        new Color32(255, 170, 230, 255), // 10 UnstableWild (pink)
        new Color32(130, 225, 255, 255), // 11 ShatteringWild (blue)
        new Color32(190, 255, 160, 255), // 12 ShockingWild (green)
        new Color32(255, 255, 255, 255), // 13 PersistingWild
    };
    [Tooltip("Optional: a symbol's win frames, played on its animation slot. None: it pulses as a still.")]
    [SerializeField] private SymbolFrames[] symbolWinFrames;
    [Tooltip("Optional: a symbol's Spine win animation, played on the slot's Spine child before its frames. None: the frames.")]
    [SerializeField] private SkeletonDataAsset[] symbolSpines;

    [Header("Effects")]
    [Tooltip("The burst a destroyed symbol plays when it has no gem frames (Gem Frames above).")]
    [SerializeField] private Sprite[] glassEffectFrames;
    [Tooltip("Optional: the blast an activated wild plays as it explodes, by wild kind — 0 Unstable, 1 Shattering, 2 Shocking, 3 Persisting. Played on the wild's slot, at the glass burst's size. Not played for a kind with Wild Explosion Frames.")]
    [SerializeField] private SymbolFrames[] wildBlastFrames;
    [Tooltip("Optional: an activated wild's own explosion, by wild kind — 0 Unstable, 1 Shattering, 2 Shocking, 3 Persisting. A kind with frames plays its charge instead of the wind-up's pop, its pattern bursts on the blast, and the wild breaks up with the rest (or, when it stays, comes back whole). Filled by Tools > SL-DCR > Board Setup > 'Set the wilds' explosion frames'. The frames play at the gems' speed (Gem Frames).")]
    [SerializeField] private WildExplosionFrames[] wildExplosionFrames;
    [Tooltip("One star animation at each square reached by the Shattering wave, including empty squares.")]
    [SerializeField] private Sprite[] shatteringWaveFrames;
    [Tooltip("Size multiplier for the star effect on each Shattering wave square.")]
    [SerializeField, Min(0.01f)] private float shatteringWaveScale = 1f;
    [Tooltip("A wild that stays: how long the still wild takes to grow back after its explosion's last frame.")]
    [SerializeField] private float wildStayReturnDuration = 0.12f;

    [Header("Watermarks")]
    [Tooltip("The layer the watermark tiles sit on, under the board items.")]
    [SerializeField] private RectTransform watermarkLayer;
    [Tooltip("The watermark tiles in the scene, one per cell (a box and its icon tile), by column, top row first.")]
    [SerializeField] private WatermarkTileColumn[] watermarkTiles;
    [Tooltip("A watermark's size against its cell's item. The tiles (Graphics/Watermarks) are drawn behind the gem and frame it: 1.34 makes them 130 on the 97 cells, a few px apart down the 121 rows (owner, 2026-12-24). Applied to the tiles as the init arrives.")]
    [SerializeField] private float watermarkScale = 1.34f;
    [Tooltip("The pair label's Image, on a layer over the board items; copied when a screen has more pairs than labels. Its sprite comes from the pair's colour (Pair Label below).")]
    [SerializeField] private Image pairLabelTemplate;
    [Tooltip("A pair label's size against its two cells' span (from the left cell's edge to the right one's). The sprites are square with the pill in the middle.")]
    [SerializeField] private float pairLabelScale = 1f;
    [Tooltip("How far below the wilds' centre the pair label sits, in cell heights (0: centred on them).")]
    [SerializeField] private float pairLabelDrop = 0.3f;
    [Tooltip("How long the pair label takes to fill in, left to right, at the screen's start.")]
    [SerializeField] private float pairLabelRevealDuration = 1.5f;
    [SerializeField] private WatermarkLook blueWatermark = new WatermarkLook { color = new Color(0.25f, 0.55f, 1f, 0.45f) };
    [SerializeField] private WatermarkLook pinkWatermark = new WatermarkLook { color = new Color(1f, 0.35f, 0.75f, 0.45f) };
    [SerializeField] private WatermarkLook greenWatermark = new WatermarkLook { color = new Color(0.35f, 1f, 0.45f, 0.45f) };

    private static readonly WaitForSeconds WaitSlamStopEnd = new WaitForSeconds(0.04f);
    private static readonly WaitForSeconds WaitSlamExplode = new WaitForSeconds(0.05f);
    private static readonly WaitForSeconds WaitSlamMicro = new WaitForSeconds(0.08f);
    private static readonly WaitForSeconds WaitInitialDropEnd = new WaitForSeconds(0.10f);
    private static readonly WaitForSeconds WaitTumbleEnd = new WaitForSeconds(0.22f);

    private bool isQuickSpinMode;
    private bool isSlamStopRequested;
    private Material cellNumberMaterial;
    // The spin's result is down: STOP does nothing more until the next spin (owner, 2026-12-23).
    private bool isLanded = true;

    // From the init (Configure). Nothing is drawn before it, nor if the wiring doesn't match it.
    private bool isConfigured;
    private int columns;
    private int rows;
    private int persistingSymbolId = -1;
    // The Bonus (the penguin): while onPenguinLeaves is set (GameManager has a tree to fly them to), it
    // doesn't break as it bursts — it leaves for the tree (CellView.PlayLeave), and GameManager is told
    // its cell's place on screen at that moment. Otherwise the glass burst.
    private int bonusSymbolId = -1;
    private Action<Vector3, float> onPenguinLeaves;
    private readonly List<int> fillerSymbols = new List<int>(16);

    // Where each cell is: the visible item's place as wired, in its column's parent; the row spacing.
    private Vector3[][] wiredHomes;
    private Vector3[,] homePositions;
    private Transform[] columnParents;
    private float[] rowPitch;

    // Every item of a column (cells + buffer); which item shows each cell, and its symbol; the
    // column's hidden items (its buffer, and the items of destroyed cells).
    private Image[][] columnItems;
    private Image[,] boardItems;
    private int[,] boardSymbols;
    private List<Image>[] pools;
    private Image[,] nextItems;
    private int[,] nextSymbols;

    // The animation layer, and which slots are showing.
    private CellView[,] slots;
    private bool[,] slotShown;

    // The spin.
    private enum ColumnState { Idle, Spinning, Landing }
    private ColumnState[] columnState;
    private float[] columnSpeed;
    // -1: still streaming filler; 0 .. rows: how many of the result's symbols have come in at the top.
    private int[] resultsTaken;
    private Image[,] landingItems;
    private int[,] landingMatrix;
    private float spinStartedAt;
    private Coroutine spinLoopRoutine;
    private readonly List<Image> wrapScratch = new List<Image>(16);
    private readonly List<Tween> boardTweens = new List<Tween>(96);

    private readonly List<GridPosition> phaseCellsScratch = new List<GridPosition>(36);
    private int[] spawnCountPerColumn;
    private bool loggedBoardMismatch;

    // The watermarks, [col, row]: the colours on the cell this screen (active) and the ones this
    // screen's pairs are making (new), one bit per WatermarkColour; whether the new mark shows its
    // icon; and what each tile shows (a colour, -1: nothing). Null: no tiles (watermarks not drawn).
    private const int WatermarkColourCount = 3;
    private Image[,] watermarkBoxes;
    private Image[,] watermarkIcons;
    private int[,] activeMarks;
    private int[,] newMarks;
    private bool[,] newMarkIcons;
    private int[,] boxShown;
    private int[,] iconShown;
    // The wild whose pattern gives each colour's area, by WatermarkColour (from the init's combos).
    private readonly WildKind[] watermarkAreaKinds = { WildKind.Shattering, WildKind.Unstable, WildKind.Shocking };
    private readonly List<WildPair> markingPairsScratch = new List<WildPair>(4);
    // The pair labels: the template and its copies, the first pairLabelsShown of them on this screen.
    private readonly List<Image> pairLabels = new List<Image>(4);
    private int pairLabelsShown;

    private WaitForSeconds waitWinPulse;
    private WaitForSeconds waitWildWindUp;
    private WaitForSeconds waitShatteringStep;
    // The bolts' frame loop while they show; the directions, in lightningBolts' order (rows count down).
    private Coroutine lightningRoutine;
    private static readonly Vector2Int[] DiagonalSteps =
    {
        new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1),
    };
    private WaitForSeconds waitPhaseTotalLead;
    private WaitForSeconds waitCellNumberFade;
    // The phase total on show (its hold and shrink), when it appeared (-1: none), its own scale.
    private Sequence phaseTotalTween;
    private float phaseTotalShownAt = -1f;
    private Vector3 phaseTotalRestScale = Vector3.one;
    private TMP_FontAsset phaseTotalFont;
    private Material phaseTotalMaterial;
    private const string PhaseTotalCharacters = "0123456789.,";
    private TweenCallback cachedHidePhaseTotal;
    // The slots showing a burst cell's win until the screen's end.
    private readonly List<CellView> numberSlots = new List<CellView>(36);
    // The cells of the wild bursting now, by their distance from it.
    private readonly List<GridPosition> wildCellsScratch = new List<GridPosition>(12);
    private RectTransform shatteringWaveLayer;
    private Image[,] shatteringStars;
    private Coroutine[,] shatteringStarRoutines;
    private bool HasShatteringWaveFrames => shatteringWaveFrames != null && shatteringWaveFrames.Length > 0 && shatteringWaveFrames[0] != null;
    private WaitForSeconds waitExplode;
    private WaitForSeconds waitTransform;
    private Action<CellView> cachedOnSlotBurst;
    private Comparison<Image> cachedLowestFirst;

    internal void SetQuickSpinMode(bool isQuick)
    {
        isQuickSpinMode = isQuick;
        if (isQuick)
        {
            columnStaggerDelay = 0.04f;
            winPulseDuration = 0.40f;
            explodeDuration = 0.15f;
            tumbleFallDuration = 0.16f;
            persistingTransformDuration = 0.18f;
        }
        else
        {
            columnStaggerDelay = 0.11f;
            winPulseDuration = 0.90f;
            explodeDuration = 0.35f;
            tumbleFallDuration = 0.24f;
            persistingTransformDuration = 0.35f;
        }
        RefreshTimingCaches();
    }

    private void RefreshTimingCaches()
    {
        waitWinPulse = new WaitForSeconds(winPulseDuration);
        waitExplode = new WaitForSeconds(explodeDuration);
        waitTransform = new WaitForSeconds(persistingTransformDuration);
        waitWildWindUp = new WaitForSeconds(isQuickSpinMode ? wildWindUpQuick : wildWindUp);
        waitShatteringStep = new WaitForSeconds(isQuickSpinMode ? shatteringSpreadStepQuick : shatteringSpreadStep);
        waitPhaseTotalLead = new WaitForSeconds(phaseTotalLead);
        waitCellNumberFade = new WaitForSeconds(isQuickSpinMode ? cellNumberFadeQuick : cellNumberFade);
    }


    // STOP is for the landing only (owner, 2026-12-23): every column still spinning takes the result
    // now, so they all land together, each the way a column ends a normal spin. Before the result is
    // in it is only noted — the columns take it as it comes. Once the board is down the wins play at
    // their normal pace: the flag clears as the landing ends, and a press after it is ignored (the
    // screens' isSlamStopRequested branches no longer run).
    internal void RequestSlamStop()
    {
        if (isSlamStopRequested || isLanded) return;
        isSlamStopRequested = true;

        if (!isConfigured) return;

        if (landingMatrix != null) TakeResultInEveryColumn();
        CompleteBoardTweens();

        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                if (slotShown[c, r] && slots[c, r] != null) slots[c, r].CompleteAnimation();
            }
        }
    }

    internal void ResetSlamStop()
    {
        isSlamStopRequested = false;
    }

    private void Awake()
    {
        RefreshTimingCaches();
        // A burst slot that leaves its cell's win keeps showing it until the screen's end.
        cachedOnSlotBurst = slot =>
        {
            if (!slot.IsShowingNumber) slot.ResetCell();
        };
        cachedHidePhaseTotal = HidePhaseTotal;
        if (phaseTotalText != null)
        {
            phaseTotalRestScale = phaseTotalText.transform.localScale;
            phaseTotalText.gameObject.SetActive(false);
            StylePhaseTotal();
        }
        cachedLowestFirst = (a, b) => a.transform.localPosition.y.CompareTo(b.transform.localPosition.y);

        // The cells' places as the owner put them, read before anything moves.
        wiredHomes = new Vector3[boardColumns.Count][];
        for (int c = 0; c < boardColumns.Count; c++)
        {
            List<Image> cells = boardColumns[c] != null ? boardColumns[c].cells : null;
            int count = cells != null ? cells.Count : 0;
            wiredHomes[c] = new Vector3[count];
            for (int r = 0; r < count; r++)
            {
                if (cells[r] != null) wiredHomes[c][r] = cells[r].transform.localPosition;
            }
        }
    }

    // The board's size and the Persisting Wild's id, from the init. Checks the wiring against the size;
    // if they don't match, it logs what is wrong and no board plays.
    internal void Configure(GameConfig config)
    {
        if (config == null) return;

        isConfigured = false;
        StopSpinLoop();
        ClearShatteringStars();

        columns = config.reelCount;
        rows = config.rowCount;
        persistingSymbolId = config.GetWild(WildKind.Persisting)?.symbolId ?? -1;
        bonusSymbolId = config.bonusSymbolId;

        // Whose area each watermark takes (the init's combos; by default the rules page's: Pink from
        // the Unstable, Green from the Shocking, Blue from the Shattering)
        if (config.wildPairCombos != null)
        {
            for (int i = 0; i < config.wildPairCombos.Count; i++)
            {
                WildPairCombo combo = config.wildPairCombos[i];
                int colour = (int)combo.watermark;
                if (colour >= 0 && colour < WatermarkColourCount) watermarkAreaKinds[colour] = combo.areaFrom;
            }
        }

        // The spin's filler: the symbols an opening board may hold — no wilds, no Bonus.
        fillerSymbols.Clear();
        if (config.symbols != null)
        {
            foreach (SymbolInfo symbol in config.symbols)
            {
                if (!symbol.isWild && symbol.type != SymbolType.Bonus) fillerSymbols.Add(symbol.id);
            }
        }

        if (!WiringMatches()) return;

        homePositions = new Vector3[columns, rows];
        columnParents = new Transform[columns];
        rowPitch = new float[columns];
        columnItems = new Image[columns][];
        boardItems = new Image[columns, rows];
        boardSymbols = new int[columns, rows];
        nextItems = new Image[columns, rows];
        nextSymbols = new int[columns, rows];
        pools = new List<Image>[columns];
        slots = new CellView[columns, rows];
        slotShown = new bool[columns, rows];
        if (shatteringStars != null &&
            (shatteringStars.GetLength(0) != columns || shatteringStars.GetLength(1) != rows))
        {
            Destroy(shatteringWaveLayer.gameObject);
            shatteringWaveLayer = null;
            shatteringStars = null;
            shatteringStarRoutines = null;
        }
        columnState = new ColumnState[columns];
        columnSpeed = new float[columns];
        resultsTaken = new int[columns];
        landingItems = new Image[columns, rows];
        spawnCountPerColumn = new int[columns];

        for (int c = 0; c < columns; c++)
        {
            BoardColumn column = boardColumns[c];
            columnParents[c] = column.cells[0].transform.parent;
            for (int r = 0; r < rows; r++) homePositions[c, r] = wiredHomes[c][r];
            rowPitch[c] = homePositions[c, 0].y - homePositions[c, 1].y;

            var items = new Image[rows + column.buffer.Count];
            for (int r = 0; r < rows; r++) items[r] = column.cells[r];
            for (int b = 0; b < column.buffer.Count; b++) items[rows + b] = column.buffer[b];
            columnItems[c] = items;
            pools[c] = new List<Image>(items.Length);

            for (int r = 0; r < rows; r++)
            {
                slots[c, r] = animationColumns[c].slots[r];
                slots[c, r].ResetCell();
            }
            resultsTaken[c] = -1;
        }

        StyleCellNumbers();
        isConfigured = true;
        PrepareWatermarkTiles();
        HideLightning();
    }

    // The wiring against the init's size: one error listing everything that is off.
    private bool WiringMatches()
    {
        var problems = new StringBuilder();

        if (rows < 2) problems.Append($"\n- the init has {rows} rows; the board needs at least 2.");
        if (boardColumns.Count != columns) problems.Append($"\n- boardColumns has {boardColumns.Count} columns; the init has {columns}.");
        if (animationColumns.Count != columns) problems.Append($"\n- animationColumns has {animationColumns.Count} columns; the init has {columns}.");
        if (fillerSymbols.Count == 0) problems.Append("\n- the init's symbol table has no plain symbol to spin with.");

        for (int c = 0; c < boardColumns.Count && c < columns; c++)
        {
            BoardColumn column = boardColumns[c];
            if (column == null || column.cells == null || column.buffer == null)
            {
                problems.Append($"\n- boardColumns[{c}] is empty.");
                continue;
            }
            if (column.cells.Count != rows) problems.Append($"\n- boardColumns[{c}].cells has {column.cells.Count} items; the init has {rows} rows.");
            if (column.buffer.Count < rows) problems.Append($"\n- boardColumns[{c}].buffer has {column.buffer.Count} items; it needs at least {rows}.");

            Transform parent = column.cells.Count > 0 && column.cells[0] != null ? column.cells[0].transform.parent : null;
            for (int i = 0; i < column.cells.Count + column.buffer.Count; i++)
            {
                Image item = i < column.cells.Count ? column.cells[i] : column.buffer[i - column.cells.Count];
                string name = i < column.cells.Count ? $"cells[{i}]" : $"buffer[{i - column.cells.Count}]";
                if (item == null) problems.Append($"\n- boardColumns[{c}].{name} is empty.");
                else if (item.transform.parent != parent) problems.Append($"\n- boardColumns[{c}].{name} has a different parent from cells[0]; a column's items must share one.");
            }

            if (wiredHomes != null && c < wiredHomes.Length && wiredHomes[c].Length >= 2 && wiredHomes[c][0].y <= wiredHomes[c][1].y)
            {
                problems.Append($"\n- boardColumns[{c}].cells[0] is not above cells[1]; the cells go top row first.");
            }
        }

        for (int c = 0; c < animationColumns.Count && c < columns; c++)
        {
            AnimationColumn column = animationColumns[c];
            int count = column != null && column.slots != null ? column.slots.Count : 0;
            if (count != rows) problems.Append($"\n- animationColumns[{c}].slots has {count} slots; the init has {rows} rows.");
            for (int r = 0; r < count; r++)
            {
                if (column.slots[r] == null) problems.Append($"\n- animationColumns[{c}].slots[{r}] is empty.");
            }
        }

        if (problems.Length == 0) return true;

        Debug.LogError($"[GridView] The board's wiring doesn't match the init ({columns} x {rows}) — no board will play:{problems}");
        return false;
    }

    // Shows a board at once, without animation: the opening board. [col, row], row 0 at the top.
    internal void InitializeInitialGrid(int[,] matrix)
    {
        if (!isConfigured || matrix == null) return;

        StopSpinLoop();
        KillBoardTweens();
        HideAllSlots();
        ClearWatermarks(instant: true);

        for (int c = 0; c < columns; c++)
        {
            Image[] items = columnItems[c];
            pools[c].Clear();
            for (int i = 0; i < items.Length; i++)
            {
                Image item = items[i];
                item.transform.localScale = Vector3.one;
                if (i < rows)
                {
                    item.transform.localPosition = homePositions[c, i];
                    SetItemSymbol(item, matrix[c, i]);
                    boardItems[c, i] = item;
                    boardSymbols[c, i] = matrix[c, i];
                }
                else
                {
                    ParkInBuffer(c, item, i - rows);
                }
            }
            columnState[c] = ColumnState.Idle;
            resultsTaken[c] = -1;
        }
    }

    internal Sprite GetSymbolSprite(int symbol)
    {
        return symbolSprites != null && symbol >= 0 && symbol < symbolSprites.Length ? symbolSprites[symbol] : null;
    }

    // The symbol's glow-and-break frames, or null if it has none (or too few to reach the break).
    private Sprite[] GetGemFrames(int symbol)
    {
        if (symbolGlowBreakFrames == null || symbol < 0 || symbol >= symbolGlowBreakFrames.Length || symbolGlowBreakFrames[symbol] == null) return null;
        Sprite[] frames = symbolGlowBreakFrames[symbol].frames;
        return frames != null && gemBreakStart > 0 && frames.Length > gemBreakStart ? frames : null;
    }

    private float GemFrameFps => isQuickSpinMode ? gemFrameFpsQuick : gemFrameFps;

    private Color GetSymbolGlowColor(int symbol)
    {
        return symbolGlowColors != null && symbol >= 0 && symbol < symbolGlowColors.Length ? symbolGlowColors[symbol] : Color.white;
    }

    internal Sprite[] GetSymbolAnimationFrames(int symbol)
    {
        return symbolWinFrames != null && symbol >= 0 && symbol < symbolWinFrames.Length && symbolWinFrames[symbol] != null
            ? symbolWinFrames[symbol].frames
            : null;
    }

    private SkeletonDataAsset GetSymbolSpine(int symbol)
    {
        return symbolSpines != null && symbol >= 0 && symbol < symbolSpines.Length ? symbolSpines[symbol] : null;
    }

    // A cell's place in its column's parent. Rows above the board (negative) and below it continue at
    // the column's spacing.
    private Vector3 PositionFor(int column, int row)
    {
        if (row >= 0 && row < rows) return homePositions[column, row];
        if (row < 0) return homePositions[column, 0] + Vector3.up * (-row * rowPitch[column]);
        return homePositions[column, rows - 1] + Vector3.down * ((row - rows + 1) * rowPitch[column]);
    }

    private Vector3 HomeWorld(int column, int row)
    {
        return columnParents[column].TransformPoint(homePositions[column, row]);
    }

    #region The spin

    // SPIN: every column starts streaming filler, left to right, while the result is on its way. The old
    // board goes out at the bottom with it.
    internal void BeginSpin()
    {
        if (!isConfigured) return;

        StopSpinLoop();
        CompleteBoardTweens();
        HideAllSlots();
        ClearWatermarks(instant: false);
        landingMatrix = null;
        isLanded = false;

        for (int c = 0; c < columns; c++)
        {
            ArrangeStrip(c);
            columnState[c] = ColumnState.Spinning;
            columnSpeed[c] = 0f;
            resultsTaken[c] = -1;
        }

        spinStartedAt = Time.time;
        spinLoopRoutine = StartCoroutine(SpinLoop());
    }

    // The column as one strip at its row spacing: the board where it is (an empty cell keeps a hidden
    // item, which turns into filler as it comes round), the buffer stacked above it carrying filler.
    private void ArrangeStrip(int column)
    {
        for (int r = 0; r < rows; r++)
        {
            Image item = boardItems[column, r];
            if (item == null)
            {
                item = TakeFromPool(column);
                if (item == null) continue;
                item.enabled = false;
            }
            item.transform.localPosition = homePositions[column, r];
            item.transform.localScale = Vector3.one;
            boardItems[column, r] = null;
            boardSymbols[column, r] = -1;
        }

        List<Image> pool = pools[column];
        for (int i = 0; i < pool.Count; i++)
        {
            Image item = pool[i];
            item.transform.localPosition = PositionFor(column, -1 - i);
            item.transform.localScale = Vector3.one;
            SetItemSymbol(item, RandomFiller());
        }
        pool.Clear();
    }

    private IEnumerator SpinLoop()
    {
        while (true)
        {
            bool anySpinning = false;
            float elapsed = Time.time - spinStartedAt;
            float dt = Time.deltaTime;
            float topSpeed = isQuickSpinMode ? spinSpeedQuick : spinSpeed;
            float acceleration = spinAccelerationTime > 0f ? topSpeed / spinAccelerationTime : float.MaxValue;

            for (int c = 0; c < columns; c++)
            {
                if (columnState[c] != ColumnState.Spinning) continue;
                anySpinning = true;
                if (elapsed < c * columnStartStagger) continue;

                columnSpeed[c] = Mathf.Min(topSpeed, columnSpeed[c] + acceleration * dt);
                MoveColumn(c, columnSpeed[c] * dt);
            }

            if (!anySpinning) break;
            yield return null;
        }
        spinLoopRoutine = null;
    }

    // Moves the column's strip down; items leaving the bottom come back in at the top (lowest first, so
    // the order holds) carrying filler — or, once the column takes the result, its symbols, bottom row
    // first. When all of them are in, the column lands.
    private void MoveColumn(int column, float distance)
    {
        Image[] items = columnItems[column];
        float wrapY = PositionFor(column, rows).y;
        float stripLength = items.Length * rowPitch[column];

        wrapScratch.Clear();
        for (int i = 0; i < items.Length; i++)
        {
            Transform t = items[i].transform;
            Vector3 p = t.localPosition;
            p.y -= distance;
            t.localPosition = p;
            if (p.y <= wrapY) wrapScratch.Add(items[i]);
        }
        if (wrapScratch.Count > 1) wrapScratch.Sort(cachedLowestFirst);

        bool allTaken = false;
        for (int i = 0; i < wrapScratch.Count; i++)
        {
            Image item = wrapScratch[i];
            Vector3 p = item.transform.localPosition;
            p.y += stripLength;
            item.transform.localPosition = p;

            int taken = resultsTaken[column];
            if (taken >= 0 && taken < rows)
            {
                int row = rows - 1 - taken;
                SetItemSymbol(item, landingMatrix[column, row]);
                landingItems[column, row] = item;
                resultsTaken[column] = taken + 1;
                if (resultsTaken[column] == rows) allTaken = true;
            }
            else
            {
                SetItemSymbol(item, RandomFiller());
            }
        }

        if (allTaken) StartLanding(column);
    }

    // The column eases into place from its spinning speed: the result's bottom item down to the bottom
    // row, everything else with it (the filler below goes out under the board).
    private void StartLanding(int column)
    {
        columnState[column] = ColumnState.Landing;

        float distance = landingItems[column, rows - 1].transform.localPosition.y - homePositions[column, rows - 1].y;
        float speed = Mathf.Max(columnSpeed[column], 1f);
        // Ease.OutQuad starts at twice its average speed: this keeps the column's speed as it lands.
        float duration = Mathf.Clamp(2f * distance / speed, 0.12f, 1.2f);

        Image[] items = columnItems[column];
        Tween last = null;
        for (int i = 0; i < items.Length; i++)
        {
            Transform t = items[i].transform;
            last = t.DOLocalMoveY(t.localPosition.y - distance, duration).SetEase(Ease.OutQuad);
        }
        if (last != null) last.OnComplete(() => FinishLanding(column));
    }

    // The column is down: its result items are the board, the rest go back to its buffer.
    private void FinishLanding(int column)
    {
        if (columnState[column] == ColumnState.Idle) return;
        columnState[column] = ColumnState.Idle;
        resultsTaken[column] = -1;

        Image[] items = columnItems[column];
        pools[column].Clear();
        int parked = 0;
        for (int i = 0; i < items.Length; i++)
        {
            Image item = items[i];
            int row = RowOfLandingItem(column, item);
            if (row >= 0)
            {
                item.transform.localPosition = homePositions[column, row];
                boardItems[column, row] = item;
                boardSymbols[column, row] = landingMatrix[column, row];
            }
            else
            {
                ParkInBuffer(column, item, parked++);
            }
        }

        AudioManager.Instance?.PlayReelStop();
        if (!AnyColumnBusy()) AudioManager.Instance?.StopSpinLoop();
    }

    private int RowOfLandingItem(int column, Image item)
    {
        for (int r = 0; r < rows; r++)
        {
            if (landingItems[column, r] == item) return r;
        }
        return -1;
    }

    // STOP: every column still spinning and not yet taking the result starts taking it, so they all
    // come down together; a column already taking it or landing carries on.
    private void TakeResultInEveryColumn()
    {
        for (int c = 0; c < columns; c++)
        {
            if (columnState[c] == ColumnState.Spinning && resultsTaken[c] < 0) resultsTaken[c] = 0;
        }
    }

    private void StopSpinLoop()
    {
        if (spinLoopRoutine != null)
        {
            StopCoroutine(spinLoopRoutine);
            spinLoopRoutine = null;
        }
    }

    // The result lands: column by column, left to right, after the minimum spin time. If the spin
    // wasn't started (BeginSpin), it starts here. [col, row], row 0 at the top.
    internal IEnumerator PlayInitialDropSequence(int[,] matrix)
    {
        if (!isConfigured || matrix == null) yield break;

        // A new game: nothing from the last one holds the fall
        fallHolds = 0;

        if (spinLoopRoutine == null) BeginSpin();
        landingMatrix = matrix;

        for (int c = 0; c < columns; c++)
        {
            float minimum = isQuickSpinMode ? minimumSpinTimeQuick : minimumSpinTime;
            while (!isSlamStopRequested && Time.time - spinStartedAt < minimum) yield return null;

            if (c > 0)
            {
                float waited = 0f;
                while (!isSlamStopRequested && waited < columnStaggerDelay)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
            }

            if (isSlamStopRequested) break;
            resultsTaken[c] = 0;
        }
        // A STOP before or during the stagger: the columns still waiting all take the result now.
        if (isSlamStopRequested) TakeResultInEveryColumn();

        while (AnyColumnBusy()) yield return null;

        yield return isSlamStopRequested ? WaitSlamStopEnd : WaitInitialDropEnd;

        // Down: the wins play at their normal pace, STOP or not.
        isSlamStopRequested = false;
        isLanded = true;
    }

    private bool AnyColumnBusy()
    {
        for (int c = 0; c < columns; c++)
        {
            if (columnState[c] != ColumnState.Idle) return true;
        }
        return false;
    }

    #endregion

    #region A screen

    // One screen: its watermarks show; each pay phase in turn plays on the animation slots (the groups
    // glow one group at a time; any other phase pulses; its win, x10 / x100, a wild's blast) and its
    // cells burst, all together; explosions that destroyed nothing; the
    // same-type pairs' wilds turn into Persisting Wilds; the watermarks swap; then the survivors fall
    // and the refill comes in. onPhaseDestroyed is told each pay phase as its cells burst (the meter).
    internal IEnumerator PlayTumbleStepSequence(TumbleStep step, Action<PayPhase> onPhaseDestroyed = null)
    {
        if (!isConfigured || step == null) yield break;

        // This screen's watermarks, made by the screen before (on since its end: the same cells), and
        // a box behind each pair's area wild (the reference's Pink pair: from the screen's start)
        ShowScreenWatermarks(step, instant: isSlamStopRequested);

        bool hasFall = step.FallingSymbols.Count > 0 || step.NewSpawns.Count > 0;
        if (step.PayPhases.Count == 0 && step.TransformedToPersisting.Count == 0 && step.Explosions.Count == 0 && !hasFall)
        {
            // Nothing happens on this screen: its watermarks have had their screen.
            EndScreenWatermarks(step.NewWatermarks, instant: isSlamStopRequested);
            yield break;
        }

        for (int p = 0; p < step.PayPhases.Count; p++)
        {
            PayPhase phase = step.PayPhases[p];

            if (phase.Kind == PayPhaseKind.Explosion && phase.Wild != null)
            {
                // A wild's turn: it and its pattern burst (its own steps 1-3)
                yield return BurstWild(step, phase, onPhaseDestroyed);
                continue;
            }

            if (phase.Kind == PayPhaseKind.Groups && step.Groups.Count > 0)
            {
                // 1. The groups glow one at a time, each settling before the next
                yield return GlowGroups(step, phase);
            }
            else
            {
                // 1. Pulse the phase's cells on their slots, with its win
                CollectPulseCells(step, phase);

                for (int i = 0; i < phaseCellsScratch.Count; i++) PulseSlot(phaseCellsScratch[i], 0);

                // The server's x10 / x100 on the cells that pay it
                for (int i = 0; i < phase.Cells.Count; i++) ShowCellMultiplier(phase.Cells[i]);

                yield return isSlamStopRequested ? WaitSlamMicro : waitWinPulse;
            }

            // 2. The cells that pulsed and stay go back to the board — except a wild still to burst on
            // this screen, which waits on its slot, shaking
            for (int i = 0; i < phaseCellsScratch.Count; i++)
            {
                GridPosition pos = phaseCellsScratch[i];
                if (PhaseDestroys(phase, pos)) continue;
                if (IsWildStillToBurst(step, p, pos)) ShakeSlot(pos);
                else HideSlot(pos, restoreItem: true);
            }

            // 3. The phase's total appears over the board, then its cells burst on their slots, each
            // leaving its win; their items go back to the buffer
            ShowPhaseTotal(phase.Win);
            if (phaseTotalShownAt >= 0f && !isSlamStopRequested) yield return waitPhaseTotalLead;

            if (phase.Cells.Count > 0) AudioManager.Instance?.PlayWinlineBurst();
            for (int i = 0; i < phase.Cells.Count; i++) BurstCell(phase.Cells[i].Position, phase.Cells[i].Win);
            onPhaseDestroyed?.Invoke(phase);

            // Every wild still to burst on this screen waits, shaking, from the groups' burst on
            if (phase.Kind == PayPhaseKind.Groups) ShakeWaitingWilds(step, p);

            yield return WaitForPhaseEnd();

            // The Pink boxes have done their work: they fade once their gems have burst (the reference)
            if (phase.Kind == PayPhaseKind.Watermark) ClearActiveWatermark(WatermarkColour.Pink, instant: isSlamStopRequested);
        }

        // 4. Explosions that destroyed nothing (no pay phase): the wild pulses and blasts all the same
        phaseCellsScratch.Clear();
        for (int e = 0; e < step.Explosions.Count; e++)
        {
            WildExplosion explosion = step.Explosions[e];
            if (explosion.PayPhaseIndex >= 0 || explosion.Wild == null) continue;
            if (!InBoard(explosion.Wild.Position) || boardItems[explosion.Wild.Position.Column, explosion.Wild.Position.Row] == null) continue;
            PulseSlot(explosion.Wild.Position, 0);
            PlayWildBlast(explosion.Wild);
            AudioManager.Instance?.PlayWildBlast(explosion.Wild.Kind);
            phaseCellsScratch.Add(explosion.Wild.Position);
            // A pair's area wild with nothing to destroy still leaves its watermark
            FindPairsMarkedBy(step, explosion.Wild.Position);
            MarkPairAreas(explosion.Wild.Position, int.MaxValue);
            if (explosion.Wild.Kind == WildKind.Shattering && HasShatteringWaveFrames)
                yield return PlayShatteringWave(explosion.Wild.Position);
        }
        if (phaseCellsScratch.Count > 0)
        {
            yield return isSlamStopRequested ? WaitSlamMicro : waitWinPulse;
            for (int i = 0; i < phaseCellsScratch.Count; i++) HideSlot(phaseCellsScratch[i], restoreItem: true);
        }

        // 5. Wilds of a same-type pair become Persisting Wilds where they stand
        for (int i = 0; i < step.TransformedToPersisting.Count; i++)
        {
            GridPosition pos = step.TransformedToPersisting[i];
            CellView slot = ShowSlot(pos);
            if (slot == null) continue;
            slot.PlayTransformAnimation(persistingSymbolId, GetSymbolSprite(persistingSymbolId), persistingTransformDuration);
            boardSymbols[pos.Column, pos.Row] = persistingSymbolId;
            Image item = boardItems[pos.Column, pos.Row];
            if (item != null) item.sprite = GetSymbolSprite(persistingSymbolId);
        }
        if (step.TransformedToPersisting.Count > 0)
        {
            if (!isSlamStopRequested) yield return waitTransform;
            for (int i = 0; i < step.TransformedToPersisting.Count; i++) HideSlot(step.TransformedToPersisting[i], restoreItem: true);
        }

        // 6. This screen's watermarks go; the boxes its pairs made stay, for the next screen —
        // whatever falls onto those cells gets them — their icons fading with the numbers.
        EndScreenWatermarks(step.NewWatermarks, instant: isSlamStopRequested);

        // The burst cells' numbers fade before anything falls through them
        yield return FadeCellNumbers();

        // The penguins flying to the tree land before the refill comes in (or, on the last screen,
        // before the game ends) — FreeGames.md decision 5
        yield return WaitForFallHolds();

        if (!hasFall) yield break;

        // 7. The survivors fall and the refill comes in from the buffer above
        yield return PlayFall(step);

        AudioManager.Instance?.PlayReelStop();
        yield return isSlamStopRequested ? WaitSlamStopEnd : WaitTumbleEnd;
    }

    // The groups' phase before its burst (WinSequence.mp4, measured 2026-12-23): each group in the
    // server's order glows for glowPerGroup — a gem plays its glow frames (symbolGlowBreakFrames: it
    // swells, brightens in its own colour with a halo, and settles); a symbol without them snaps to
    // glowStartScale and swings to glowPeakScale and back, brightening in its glow colour — then is cut
    // straight back to rest and the next group starts on the same frame; after the last, straight on to the total and the burst.
    // The same time per group however many groups (owner, 2026-12-23). A cell in two groups glows with
    // the first. Leaves the cells in phaseCellsScratch. After STOP: no glows, no waits.
    private IEnumerator GlowGroups(TumbleStep step, PayPhase phase)
    {
        phaseCellsScratch.Clear();

        float perGroup = isQuickSpinMode ? glowPerGroupQuick : glowPerGroup;
        float swing = isQuickSpinMode ? glowSwingQuick : glowSwing;

        for (int g = 0; g < step.Groups.Count; g++)
        {
            List<GridPosition> positions = step.Groups[g].Positions;
            int first = phaseCellsScratch.Count;
            for (int i = 0; i < positions.Count; i++)
            {
                GridPosition pos = positions[i];
                if (ContainsPosition(phaseCellsScratch, pos)) continue;
                phaseCellsScratch.Add(pos);

                CellView slot = ShowSlot(pos);
                if (slot != null && !isSlamStopRequested)
                {
                    int symbol = boardSymbols[pos.Column, pos.Row];
                    Sprite[] gemFrames = GetGemFrames(symbol);
                    if (gemFrames != null) slot.PlayGlowFrames(gemFrames, gemBreakStart, GemFrameFps, gemFrameScale, symbolGlowBreakFrames[symbol].shapeScales, GetSymbolGlowColor(symbol), glowPeakAlpha);
                    else slot.PlayGlow(GetSymbolGlowColor(symbol), glowStartScale, glowPeakScale, swing, glowPeakAlpha);
                }
                DestroyedCell destroyed = FindCell(phase, pos);
                if (destroyed != null) ShowCellMultiplier(destroyed);
            }

            if (phaseCellsScratch.Count == first) continue;
            if (!isSlamStopRequested) AudioManager.Instance?.PlayMatchGroup();
            yield return WaitUnlessSlammed(perGroup);

            // Time's up: this group goes straight back to rest, mid-swing
            for (int i = first; i < phaseCellsScratch.Count; i++)
            {
                CellView slot = ShowSlot(phaseCellsScratch[i]);
                if (slot != null) slot.EndGlow();
            }
        }

        AudioManager.Instance?.StopMatchGroup();
        if (isSlamStopRequested) yield return WaitSlamMicro;
    }

    // Waits this long, cut short by STOP.
    private IEnumerator WaitUnlessSlammed(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until && !isSlamStopRequested) yield return null;
    }

    // One wild's turn (owner, 2026-12-19): it stops shaking and winds up (its kind's explosion frames up
    // to the blast, or the pop and its blast frames, if any; and the x10 / x100 of the cells it pays),
    // then it and its pattern burst — by the server's pattern:
    //   adjacent8 (Unstable, Persisting): all at once;
    //   rowAndColumn (Shattering): spreading outward, one step out every shatteringSpreadStep;
    //   diagonals (Shocking): a bolt along every diagonal from the wild to the board's edge, all at
    //   once (the references), the cells it will break turning green; it holds, then all burst together.
    // The meter is told as the burst starts. A wild that stays (a Persisting Wild not removed) goes back
    // to the board after; with explosion frames it plays the blast and comes back whole first. A pair's
    // area wild puts its colour's tile, icon on, on each cell of the area as it bursts (spreading with
    // the Shattering's burst). After STOP: no waits, everything at once.
    private IEnumerator BurstWild(TumbleStep step, PayPhase phase, Action<PayPhase> onPhaseDestroyed)
    {
        WildCell wild = phase.Wild;
        GridPosition wildPos = wild.Position;
        bool wildStays = !PhaseDestroys(phase, wildPos);
        // The pairs this wild gives the area of: their tiles come on with its burst
        FindPairsMarkedBy(step, wildPos);

        // The wind-up: the kind's explosion frames up to the blast (its column drawn over the others,
        // so the blast covers the cells around it), or the pop and the optional blast
        WildExplosionFrames explosion = GetWildExplosion(wild.Kind);
        float explosionFps = explosion != null ? ExplosionFps(explosion) : GemFrameFps;
        string pattern = phase.Pattern ?? string.Empty;
        bool spreads = pattern == "rowAndColumn" || (pattern.Length == 0 && wild.Kind == WildKind.Shattering);
        bool lightning = pattern == "diagonals" || (pattern.Length == 0 && wild.Kind == WildKind.Shocking);
        CellView wildSlot = ShowSlot(wildPos);
        if (explosion != null)
        {
            if (wildSlot != null)
            {
                BringColumnToFront(wildPos.Column);
                wildSlot.PlayWildCharge(explosion.frames, explosion.blastStart, explosionFps, explosion.frameScale);
            }
        }
        else
        {
            if (wildSlot != null) wildSlot.PlayWindUp(isQuickSpinMode ? wildWindUpQuick : wildWindUp);
            PlayWildBlast(wild);
        }
        for (int i = 0; i < phase.Cells.Count; i++) ShowCellMultiplier(phase.Cells[i]);

        // With lightning, the frames' cue frame brings it in, partway through the charge (no cue: after it)
        int cue = lightning && explosion != null && explosion.cueFrame > 0 && explosion.cueFrame < explosion.blastStart ? explosion.cueFrame : 0;
        if (explosion != null) yield return WaitUnlessSlammed((cue > 0 ? cue : explosion.blastStart) / explosionFps);
        else if (!isSlamStopRequested) yield return waitWildWindUp;

        // The pattern's cells, nearest first (the wild itself, when spent, is at distance 0)
        wildCellsScratch.Clear();
        for (int i = 0; i < phase.Cells.Count; i++) wildCellsScratch.Add(phase.Cells[i].Position);
        wildCellsScratch.Sort((a, b) => DistanceFrom(wildPos, a).CompareTo(DistanceFrom(wildPos, b)));

        if (lightning)
        {
            // The bolts, all at once, and the cells they will break turn green; they hold, then go as
            // everything bursts
            for (int i = 0; i < wildCellsScratch.Count; i++)
            {
                GridPosition pos = wildCellsScratch[i];
                if (DistanceFrom(wildPos, pos) == 0) continue;
                CellView slot = ShowSlot(pos);
                if (slot != null) slot.PlayCharge(shockingTint);
            }
            ShowLightning(wildPos);
            AudioManager.Instance?.PlayWildBlast(wild.Kind);
            float hold = cue > 0
                ? (explosion.blastStart - cue) / explosionFps
                : (isQuickSpinMode ? shockingLightningHoldQuick : shockingLightningHold);
            yield return WaitUnlessSlammed(hold);
            HideLightning();
        }
        else
        {
            AudioManager.Instance?.PlayWildBlast(wild.Kind);
        }

        onPhaseDestroyed?.Invoke(phase);

        // A wild that stays isn't one of its pattern's cells: it plays its blast and comes back whole.
        // One that goes breaks up with its frames as it bursts (BurstCell).
        if (explosion != null && wildStays && wildSlot != null)
        {
            wildSlot.PlayWildBlastAndReturn(explosion.frames, explosion.blastStart, explosion.stayLast, explosionFps, explosion.frameScale, explosion.stayReturnScale, wildStayReturnDuration);
        }

        // The wild's total appears with its burst
        ShowPhaseTotal(phase.Win);
        if (wildCellsScratch.Count > 0) AudioManager.Instance?.PlayWinlineBurst();

        if (spreads)
        {
            yield return PlayShatteringWave(wildPos, phase, explosion);
            MarkPairAreas(wildPos, int.MaxValue);
        }
        else
        {
            MarkPairAreas(wildPos, int.MaxValue);
            for (int i = 0; i < wildCellsScratch.Count; i++)
            {
                GridPosition pos = wildCellsScratch[i];
                BurstCell(pos, CellWin(phase, pos), pos.Matches(wildPos) ? explosion : null);
            }
        }

        yield return WaitForPhaseEnd();

        if (wildStays) HideSlot(wildPos, restoreItem: true);
    }

    // The star crosses every square of the row and column. Only the server's destroyed cells break.
    private IEnumerator PlayShatteringWave(GridPosition origin, PayPhase phase = null, WildExplosionFrames explosion = null)
    {
        bool showStars = HasShatteringWaveFrames;
        int destroyedCount = phase == null ? 0 : wildCellsScratch.Count;
        int lastDistance = destroyedCount == 0 ? 0 : DistanceFrom(origin, wildCellsScratch[destroyedCount - 1]);
        if (showStars)
        {
            int horizontalReach = Mathf.Max(origin.Column, columns - origin.Column - 1);
            int verticalReach = Mathf.Max(origin.Row, rows - origin.Row - 1);
            lastDistance = Mathf.Max(horizontalReach, verticalReach);
        }

        int nextDestroyed = 0;
        bool waveStarted = false;
        for (int distance = 0; distance <= lastDistance; distance++)
        {
            bool destroysHere = nextDestroyed < destroyedCount &&
                DistanceFrom(origin, wildCellsScratch[nextDestroyed]) == distance;
            if (!showStars && !destroysHere) continue;
            if (waveStarted && !isSlamStopRequested) yield return waitShatteringStep;
            waveStarted = true;

            if (showStars && distance > 0)
            {
                PlayShatteringStar(origin.Column - distance, origin.Row);
                PlayShatteringStar(origin.Column + distance, origin.Row);
                PlayShatteringStar(origin.Column, origin.Row - distance);
                PlayShatteringStar(origin.Column, origin.Row + distance);
            }

            while (nextDestroyed < destroyedCount && DistanceFrom(origin, wildCellsScratch[nextDestroyed]) == distance)
            {
                GridPosition pos = wildCellsScratch[nextDestroyed++];
                MarkPairAreas(origin, distance);
                BurstCell(pos, CellWin(phase, pos), distance == 0 ? explosion : null);
            }
        }
    }

    private void PlayShatteringStar(int column, int row)
    {
        if (!InBoard(column, row)) return;

        // Keep star images independent of CellView, which can reset as a symbol finishes breaking.
        if (shatteringWaveLayer == null)
        {
            Transform animationLayer = slots[0, 0].transform.parent.parent;
            shatteringWaveLayer = (RectTransform)new GameObject("Shattering Wave Effects", typeof(RectTransform)).transform;
            shatteringWaveLayer.SetParent(animationLayer.parent, false);
            shatteringWaveLayer.SetSiblingIndex(animationLayer.GetSiblingIndex() + 1);
            shatteringStars = new Image[columns, rows];
            shatteringStarRoutines = new Coroutine[columns, rows];
        }

        Image star = shatteringStars[column, row];
        if (star == null)
        {
            var overlay = new GameObject($"Shattering Star {column}, {row}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            star = overlay.GetComponent<Image>();
            star.rectTransform.SetParent(shatteringWaveLayer, false);
            star.preserveAspect = true;
            star.raycastTarget = false;
            shatteringStars[column, row] = star;
        }

        star.rectTransform.position = HomeWorld(column, row);
        star.rectTransform.sizeDelta = ((RectTransform)slots[column, row].transform).rect.size * shatteringWaveScale;
        star.sprite = shatteringWaveFrames[0];
        star.enabled = true;
        if (shatteringStarRoutines[column, row] != null) StopCoroutine(shatteringStarRoutines[column, row]);
        shatteringStarRoutines[column, row] = StartCoroutine(AnimateShatteringStar(star, column, row));
    }

    private IEnumerator AnimateShatteringStar(Image star, int column, int row)
    {
        yield return CellView.PlayFramesOnce(star, shatteringWaveFrames, GemFrameFps, float.PositiveInfinity);
        star.enabled = false;
        shatteringStarRoutines[column, row] = null;
    }

    private void ClearShatteringStars()
    {
        if (shatteringStars == null) return;
        for (int column = 0; column < shatteringStars.GetLength(0); column++)
        {
            for (int row = 0; row < shatteringStars.GetLength(1); row++)
            {
                Coroutine animation = shatteringStarRoutines[column, row];
                if (animation != null) StopCoroutine(animation);
                shatteringStarRoutines[column, row] = null;
                Image star = shatteringStars[column, row];
                if (star != null) star.enabled = false;
            }
        }
    }

    // A destroyed cell: its slot plays the burst and keeps showing the cell's win (the server's, if
    // any) until the screen's end; its item goes back to the column's buffer. explosion: the cell is a
    // wild that goes, and breaks up with its kind's explosion frames from the blast on.
    private void BurstCell(GridPosition pos, double win, WildExplosionFrames explosion = null)
    {
        CellView slot = ShowSlot(pos);
        if (slot != null)
        {
            // A gem with frames breaks with its own (WinSequence.mp4); anything else, the glass burst
            int symbol = boardSymbols[pos.Column, pos.Row];
            Sprite[] gemFrames = GetGemFrames(symbol);
            // The penguin leaves for the tree instead (GameManager flies it from here)
            if (explosion != null)
            {
                slot.PlayBreakAnimation(explosion.frames, explosion.blastStart, ExplosionFps(explosion), explosion.frameScale, cachedOnSlotBurst, win);
            }
            else if (onPenguinLeaves != null && symbol == bonusSymbolId && bonusSymbolId >= 0)
            {
                slot.PlayLeave(cachedOnSlotBurst, win);
                if (TryGetCellOnScreen(pos, out Vector3 centre, out float height)) onPenguinLeaves(centre, height);
            }
            else if (gemFrames != null) slot.PlayBreakAnimation(gemFrames, gemBreakStart, GemFrameFps, gemFrameScale, cachedOnSlotBurst, win);
            else slot.PlayExplodeAnimation(glassEffectFrames, cachedOnSlotBurst, GetSymbolAnimationFrames(symbol), win);
            if (win > 0) numberSlots.Add(slot);
        }
        RemoveFromBoard(pos);
    }

    private static double CellWin(PayPhase phase, GridPosition pos)
    {
        DestroyedCell cell = FindCell(phase, pos);
        return cell != null ? cell.Win : 0;
    }

    // Steps from the wild: along a row or column, or along a diagonal (both the same count).
    private static int DistanceFrom(GridPosition from, GridPosition to)
    {
        return Mathf.Max(Mathf.Abs(to.Column - from.Column), Mathf.Abs(to.Row - from.Row));
    }

    // A wild whose explosion comes after pay phase phaseIndex on this screen (or destroys nothing, and
    // so plays after every pay phase).
    private static bool IsWildStillToBurst(TumbleStep step, int phaseIndex, GridPosition pos)
    {
        for (int e = 0; e < step.Explosions.Count; e++)
        {
            WildExplosion explosion = step.Explosions[e];
            if (explosion.Wild == null || !explosion.Wild.Position.Matches(pos)) continue;
            if (explosion.PayPhaseIndex < 0 || explosion.PayPhaseIndex > phaseIndex) return true;
        }
        return false;
    }

    // Every wild still to burst after pay phase phaseIndex, shaking on its slot.
    private void ShakeWaitingWilds(TumbleStep step, int phaseIndex)
    {
        for (int e = 0; e < step.Explosions.Count; e++)
        {
            WildCell wild = step.Explosions[e].Wild;
            if (wild == null || !InBoard(wild.Position)) continue;
            if (boardItems[wild.Position.Column, wild.Position.Row] == null) continue;
            if (IsWildStillToBurst(step, phaseIndex, wild.Position)) ShakeSlot(wild.Position);
        }
    }

    private void ShakeSlot(GridPosition pos)
    {
        CellView slot = ShowSlot(pos);
        if (slot != null && !slot.IsShaking) slot.PlayShake(wildShakeAngle);
    }

    // The phase's total over the board's centre (the server's figure for the phase), as in
    // WinSequence.mp4: it appears at phaseTotalStartScale, grows to full size at an even speed over
    // phaseTotalGrowTime, holds phaseTotalHoldTime, shrinks to phaseTotalShrinkTo over
    // phaseTotalShrinkTime and goes. A new total replaces one still showing. Not after STOP, nor with
    // no text wired or no win.
    private void ShowPhaseTotal(double win)
    {
        phaseTotalShownAt = -1f;
        if (phaseTotalText == null || win <= 0 || isSlamStopRequested) return;

        HidePhaseTotal();
        phaseTotalText.text = phaseTotalText.spriteAsset == null
            ? win.ToString(SpriteTextFormatter.MoneyFormat)
            : SpriteTextFormatter.ToSpriteMoney(win);

        Transform target = phaseTotalText.transform;
        target.localScale = phaseTotalRestScale * phaseTotalStartScale;
        phaseTotalText.gameObject.SetActive(true);

        phaseTotalTween = DOTween.Sequence()
            .Append(target.DOScale(phaseTotalRestScale, isQuickSpinMode ? phaseTotalGrowTimeQuick : phaseTotalGrowTime).SetEase(Ease.Linear))
            .AppendInterval(isQuickSpinMode ? phaseTotalHoldTimeQuick : phaseTotalHoldTime)
            .Append(target.DOScale(phaseTotalRestScale * phaseTotalShrinkTo, isQuickSpinMode ? phaseTotalShrinkTimeQuick : phaseTotalShrinkTime).SetEase(Ease.Linear))
            .AppendCallback(cachedHidePhaseTotal)
            .SetLink(phaseTotalText.gameObject);
        phaseTotalShownAt = Time.time;
    }

    // From the total appearing to its shrink starting: the next phase starts then.
    private float PhaseTotalUntilShrink => isQuickSpinMode
        ? phaseTotalGrowTimeQuick + phaseTotalHoldTimeQuick
        : phaseTotalGrowTime + phaseTotalHoldTime;

    // The total in the video's look (stylePhaseTotal): its font built from phaseTotalSourceFont with
    // 24 px of padding, so the red outline and the outer one (the underlay) reach as far as the video's
    // (the TMP fonts in the project have 9); one material with both. No file is made: TextMeshPro's
    // "LiberationSans SDF - Drop Shadow" in Resources keeps the outline + underlay shader variant in the
    // build.
    private void StylePhaseTotal()
    {
        if (!stylePhaseTotal || phaseTotalText == null) return;

        TMP_FontAsset font = phaseTotalText.font;
        if (phaseTotalSourceFont != null)
        {
            phaseTotalFont = TMP_FontAsset.CreateFontAsset(phaseTotalSourceFont, 90, 24, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 512, 512);
            if (phaseTotalFont != null)
            {
                phaseTotalFont.name = phaseTotalSourceFont.name + " (phase total)";
                phaseTotalFont.TryAddCharacters(PhaseTotalCharacters);
                font = phaseTotalFont;
            }
            else
            {
                Debug.LogWarning($"[GridView] Couldn't build the phase total's font from '{phaseTotalSourceFont.name}' (its import needs Include Font Data); using the text's own.");
            }
        }
        if (font == null || font.material == null) return;

        phaseTotalMaterial = new Material(font.material) { name = font.name + " (phase total)" };
        phaseTotalMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
        phaseTotalMaterial.SetColor(ShaderUtilities.ID_OutlineColor, phaseTotalOutlineColor);
        phaseTotalMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, phaseTotalOutlineWidth);
        phaseTotalMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, phaseTotalFaceDilate);
        phaseTotalMaterial.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        phaseTotalMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, phaseTotalUnderlayColor);
        phaseTotalMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
        phaseTotalMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
        phaseTotalMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, phaseTotalUnderlayDilate);
        phaseTotalMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, phaseTotalUnderlaySoftness);
        ShaderUtilities.GetPadding(phaseTotalMaterial, false, false);

        if (phaseTotalText.font != font) phaseTotalText.font = font;
        phaseTotalText.spriteAsset = null;
        phaseTotalText.fontSharedMaterial = phaseTotalMaterial;
        phaseTotalText.enableAutoSizing = false;
        phaseTotalText.fontSize = phaseTotalFontSize;
        phaseTotalText.characterSpacing = phaseTotalSpacing;
        phaseTotalText.fontStyle = FontStyles.Normal;
        phaseTotalText.color = phaseTotalColor;
        phaseTotalText.textWrappingMode = TextWrappingModes.NoWrap;
        phaseTotalText.raycastTarget = false;
    }

    private void HidePhaseTotal()
    {
        if (phaseTotalTween != null)
        {
            phaseTotalTween.Kill();
            phaseTotalTween = null;
        }
        if (phaseTotalText == null) return;
        phaseTotalText.gameObject.SetActive(false);
        phaseTotalText.transform.localScale = phaseTotalRestScale;
    }

    // After a phase's burst: at least explodeDuration, and until its total starts to shrink. After
    // STOP: the short slam wait.
    // The fall held (GameManager, while penguins fly to the tree): the screen waits, before its
    // survivors fall, until every hold is released. A safety limit keeps a lost release from stalling
    // the game.
    // GameManager: told each penguin as its cell bursts (in a wave, as the wave reaches it — the
    // reference), with the cell's centre and height on screen; null: penguins break like any symbol.
    internal void SetPenguinLeaves(Action<Vector3, float> onLeaves)
    {
        onPenguinLeaves = onLeaves;
    }

    internal void HoldFall()
    {
        fallHolds++;
    }

    internal void ReleaseFall()
    {
        if (fallHolds > 0) fallHolds--;
    }

    private const float FallHoldLimit = 20f;
    private int fallHolds;

    private IEnumerator WaitForFallHolds()
    {
        if (fallHolds <= 0) yield break;
        float until = Time.time + FallHoldLimit;
        while (fallHolds > 0 && Time.time < until) yield return null;
        if (fallHolds > 0)
        {
            Debug.LogWarning($"[GridView] The fall was held {FallHoldLimit} s and not released ({fallHolds} holds) — going on.");
            fallHolds = 0;
        }
    }

    // A cell's centre and height on screen (world space), for something leaving it (the penguins).
    private bool TryGetCellOnScreen(GridPosition pos, out Vector3 worldCentre, out float worldHeight)
    {
        worldCentre = Vector3.zero;
        worldHeight = 0f;
        if (!isConfigured || !InBoard(pos)) return false;

        worldCentre = HomeWorld(pos.Column, pos.Row);
        Image sizeCell = boardColumns[pos.Column].cells[0];
        if (sizeCell != null)
        {
            sizeCell.rectTransform.GetWorldCorners(cellCornersScratch);
            worldHeight = Mathf.Abs(cellCornersScratch[1].y - cellCornersScratch[0].y);
        }
        return true;
    }

    private readonly Vector3[] cellCornersScratch = new Vector3[4];

    private IEnumerator WaitForPhaseEnd()
    {
        if (isSlamStopRequested)
        {
            yield return WaitSlamExplode;
            yield break;
        }

        float until = Time.time + explodeDuration;
        if (phaseTotalShownAt >= 0f) until = Mathf.Max(until, phaseTotalShownAt + PhaseTotalUntilShrink);
        while (Time.time < until && !isSlamStopRequested) yield return null;
    }

    // The screen's end: every burst cell's number fades, then its slot goes.
    private IEnumerator FadeCellNumbers()
    {
        if (numberSlots.Count == 0) yield break;

        float duration = isSlamStopRequested ? 0f : (isQuickSpinMode ? cellNumberFadeQuick : cellNumberFade);
        for (int i = 0; i < numberSlots.Count; i++)
        {
            if (numberSlots[i] != null) numberSlots[i].FadeOutNumber(duration);
        }
        numberSlots.Clear();
        if (duration > 0f) yield return waitCellNumberFade;
    }

    private void ClearCellNumbers()
    {
        for (int i = 0; i < numberSlots.Count; i++)
        {
            if (numberSlots[i] != null) numberSlots[i].ResetCell();
        }
        numberSlots.Clear();
    }

    // The server's x10 / x100 on a cell that pays it.
    private void ShowCellMultiplier(DestroyedCell destroyed)
    {
        if (destroyed == null || destroyed.Multiplier <= 1) return;
        CellView slot = ShowSlot(destroyed.Position);
        if (slot != null) slot.ShowMultiplier(destroyed.Multiplier);
    }

    private static DestroyedCell FindCell(PayPhase phase, GridPosition pos)
    {
        for (int i = 0; i < phase.Cells.Count; i++)
        {
            if (phase.Cells[i].Position.Matches(pos)) return phase.Cells[i];
        }
        return null;
    }

    private static bool ContainsPosition(List<GridPosition> list, GridPosition pos)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Matches(pos)) return true;
        }
        return false;
    }

    private IEnumerator PlayFall(TumbleStep step)
    {
        Array.Copy(boardItems, nextItems, boardItems.Length);
        Array.Copy(boardSymbols, nextSymbols, boardSymbols.Length);
        Array.Clear(spawnCountPerColumn, 0, spawnCountPerColumn.Length);
        for (int s = 0; s < step.NewSpawns.Count; s++)
        {
            int column = step.NewSpawns[s].Column;
            if (column >= 0 && column < columns) spawnCountPerColumn[column]++;
        }

        float duration = tumbleFallDuration;

        // The survivors: off their old cells first, then onto their new ones (a cell can be both).
        for (int f = 0; f < step.FallingSymbols.Count; f++)
        {
            SymbolFallInfo fall = step.FallingSymbols[f];
            if (!InBoard(fall.Column, fall.FromRow) || !InBoard(fall.Column, fall.ToRow)) continue;
            if (nextItems[fall.Column, fall.FromRow] == boardItems[fall.Column, fall.FromRow])
            {
                nextItems[fall.Column, fall.FromRow] = null;
                nextSymbols[fall.Column, fall.FromRow] = -1;
            }
        }
        for (int f = 0; f < step.FallingSymbols.Count; f++)
        {
            SymbolFallInfo fall = step.FallingSymbols[f];
            if (!InBoard(fall.Column, fall.FromRow) || !InBoard(fall.Column, fall.ToRow)) continue;
            Image item = boardItems[fall.Column, fall.FromRow];
            if (item == null) continue;
            nextItems[fall.Column, fall.ToRow] = item;
            nextSymbols[fall.Column, fall.ToRow] = fall.Symbol;
            TrackTween(FallTo(item, homePositions[fall.Column, fall.ToRow].y, duration));
        }

        // Survivors first: they land before the refill moves.
        if (fallStyle == FallStyle.SurvivorsFirst) yield return WaitForBoardTweens();

        // The refill: buffer items stacked straight above the column, as many rows up as it lost.
        for (int s = 0; s < step.NewSpawns.Count; s++)
        {
            NewSpawnInfo spawn = step.NewSpawns[s];
            if (!InBoard(spawn.Column, spawn.TargetRow)) continue;
            Image item = TakeFromPool(spawn.Column);
            if (item == null) continue;

            item.transform.localPosition = PositionFor(spawn.Column, spawn.TargetRow - spawnCountPerColumn[spawn.Column]);
            item.transform.localScale = Vector3.one;
            SetItemSymbol(item, spawn.Symbol);
            nextItems[spawn.Column, spawn.TargetRow] = item;
            nextSymbols[spawn.Column, spawn.TargetRow] = spawn.Symbol;
            TrackTween(FallTo(item, homePositions[spawn.Column, spawn.TargetRow].y, duration));
        }

        Array.Copy(nextItems, boardItems, nextItems.Length);
        Array.Copy(nextSymbols, boardSymbols, nextSymbols.Length);

        yield return WaitForBoardTweens();

        CheckBoardAgainst(step.MatrixAfter, step.Index);
    }

    // A fall with SBZ's gravity (accelerating) and a small squash as it lands.
    private Tween FallTo(Image item, float targetY, float duration)
    {
        Transform t = item.transform;
        t.DOKill();
        Sequence fall = DOTween.Sequence();
        fall.Append(t.DOLocalMoveY(targetY, duration).SetEase(Ease.InQuad));
        fall.Append(t.DOScale(new Vector3(1.08f, 0.92f, 1f), 0.06f).SetEase(Ease.OutQuad));
        fall.Append(t.DOScale(Vector3.one, 0.06f).SetEase(Ease.OutQuad));
        fall.SetTarget(t);
        return fall;
    }

    // The board after a fall against the server's (a check, not a correction: it logs once).
    private void CheckBoardAgainst(int[,] expected, int stepIndex)
    {
        if (expected == null || loggedBoardMismatch) return;
        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                if (boardSymbols[c, r] != expected[c, r] || boardItems[c, r] == null)
                {
                    loggedBoardMismatch = true;
                    Debug.LogError($"[GridView] After screen {stepIndex} the board shows {boardSymbols[c, r]} at col {c}, row {r}; the server has {expected[c, r]}.");
                    return;
                }
            }
        }
    }

    // A cell's slot over its item, showing its symbol; the item underneath hidden.
    private CellView ShowSlot(GridPosition pos)
    {
        if (!InBoard(pos)) return null;
        int c = pos.Column, r = pos.Row;
        CellView slot = slots[c, r];
        if (slot == null) return null;

        if (!slotShown[c, r])
        {
            slot.transform.position = HomeWorld(c, r);
            int symbol = boardSymbols[c, r];
            slot.Setup(symbol, GetSymbolSprite(symbol));
            slotShown[c, r] = true;
            if (boardItems[c, r] != null) boardItems[c, r].enabled = false;
        }
        return slot;
    }

    // Pulse on the slot: Spine if the symbol has one, else its frames, else the still.
    private void PulseSlot(GridPosition pos, double amountToShow)
    {
        CellView slot = ShowSlot(pos);
        if (slot == null) return;

        int symbol = boardSymbols[pos.Column, pos.Row];
        SkeletonDataAsset spine = GetSymbolSpine(symbol);
        bool hasSpine = spine != null && slot.CanPlaySpine;
        slot.PlayWinAnimation(hasSpine ? null : GetSymbolAnimationFrames(symbol), winPulseDuration, amountToShow, null);
        if (hasSpine && !slot.PlaySpine(spine))
        {
            // The asset has no clip: the frames instead.
            slot.PlayWinAnimation(GetSymbolAnimationFrames(symbol), winPulseDuration, amountToShow, null);
        }
    }

    // The slot goes; the item underneath shows again (unless the cell is gone).
    private void HideSlot(GridPosition pos, bool restoreItem)
    {
        if (!InBoard(pos)) return;
        int c = pos.Column, r = pos.Row;
        if (slotShown[c, r] && slots[c, r] != null) slots[c, r].ResetCell();
        slotShown[c, r] = false;

        Image item = boardItems[c, r];
        if (restoreItem && item != null) item.enabled = item.sprite != null;
    }

    private void HideAllSlots()
    {
        HideLightning();
        ClearShatteringStars();
        ClearCellNumbers();
        HidePhaseTotal();
        if (slots == null) return;
        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                if (slotShown[c, r]) HideSlot(new GridPosition(c, r), restoreItem: true);
            }
        }
    }

    // A destroyed cell: its item hides and goes back to the column's buffer. Its slot plays the burst
    // and hides itself.
    private void RemoveFromBoard(GridPosition pos)
    {
        if (!InBoard(pos)) return;
        int c = pos.Column, r = pos.Row;
        Image item = boardItems[c, r];
        if (item != null)
        {
            item.enabled = false;
            pools[c].Add(item);
        }
        boardItems[c, r] = null;
        boardSymbols[c, r] = -1;
        slotShown[c, r] = false;
    }

    private static bool PhaseDestroys(PayPhase phase, GridPosition pos)
    {
        for (int i = 0; i < phase.Cells.Count; i++)
        {
            if (phase.Cells[i].Position.Matches(pos)) return true;
        }
        return false;
    }

    // The wild kind's explosion frames, or null if it has none (or too few to reach its blast).
    private WildExplosionFrames GetWildExplosion(WildKind kind)
    {
        int k = (int)kind;
        if (wildExplosionFrames == null || k < 0 || k >= wildExplosionFrames.Length) return null;
        WildExplosionFrames explosion = wildExplosionFrames[k];
        if (explosion == null || explosion.frames == null || explosion.blastStart <= 0 || explosion.frames.Length <= explosion.blastStart) return null;
        return explosion;
    }

    // A wild kind's explosion frames' speed: the gems' (normal or quick), times the kind's.
    private float ExplosionFps(WildExplosionFrames explosion)
    {
        return Mathf.Max(1f, GemFrameFps * Mathf.Max(0.01f, explosion.speed));
    }

    // The green lightning: a bolt from the wild's centre along each diagonal that has a cell, its head
    // on the wild, stretched so head to tail runs along the board's diagonal for lightningReach steps
    // (the art's bolt is a little steeper than the board's diagonal), mirrored for each direction; the
    // layer's mask cuts it at the board's edge. The frames loop until HideLightning.
    private void ShowLightning(GridPosition wildPos)
    {
        if (lightningLayer == null || lightningBolts == null || lightningFrames == null || lightningFrames.Length == 0 || lightningFrames[0] == null) return;
        if (columns < 2 || rows < 2) return;

        Rect art = lightningFrames[0].rect;
        float artDx = Mathf.Abs(lightningTail.x - lightningHead.x) * art.width;
        float artDy = Mathf.Abs(lightningTail.y - lightningHead.y) * art.height;
        if (artDx <= 0f || artDy <= 0f) return;

        // One diagonal step on the board, in the layer's units
        Vector3 a = lightningLayer.InverseTransformPoint(HomeWorld(0, 0));
        Vector3 b = lightningLayer.InverseTransformPoint(HomeWorld(1, 1));
        float reach = Mathf.Max(0.1f, lightningReach);
        var size = new Vector2(art.width * reach * Mathf.Abs(b.x - a.x) / artDx, art.height * reach * Mathf.Abs(b.y - a.y) / artDy);
        Vector3 centre = HomeWorld(wildPos.Column, wildPos.Row);

        for (int i = 0; i < DiagonalSteps.Length && i < lightningBolts.Length; i++)
        {
            Vector2Int step = DiagonalSteps[i];
            bool reaches = InBoard(wildPos.Column + step.x, wildPos.Row + step.y);
            Image bolt = lightningBolts[i];
            if (bolt == null) continue;
            bolt.enabled = reaches;
            if (!reaches) continue;

            // The art runs right and down (rows count down): mirrored for left, and for up
            RectTransform rt = bolt.rectTransform;
            rt.pivot = lightningHead;
            rt.sizeDelta = size;
            rt.localScale = new Vector3(step.x, step.y, 1f);
            rt.position = centre;
            bolt.sprite = lightningFrames[0];
        }

        if (lightningRoutine != null) StopCoroutine(lightningRoutine);
        lightningRoutine = StartCoroutine(LoopLightning());
    }

    private IEnumerator LoopLightning()
    {
        float fps = Mathf.Max(1f, lightningFps);
        float elapsed = 0f;
        int shown = 0;
        while (true)
        {
            yield return null;
            elapsed += Time.deltaTime;
            int index = (int)(elapsed * fps) % lightningFrames.Length;
            if (index == shown) continue;
            shown = index;
            for (int i = 0; i < lightningBolts.Length; i++)
            {
                if (lightningBolts[i] != null && lightningBolts[i].enabled) lightningBolts[i].sprite = lightningFrames[index];
            }
        }
    }

    private void HideLightning()
    {
        if (lightningRoutine != null)
        {
            StopCoroutine(lightningRoutine);
            lightningRoutine = null;
        }
        if (lightningBolts == null) return;
        for (int i = 0; i < lightningBolts.Length; i++)
        {
            if (lightningBolts[i] != null) lightningBolts[i].enabled = false;
        }
    }

    // The animation layer has one parent per column, so a slot is drawn over the columns before its
    // own only. A wild's blast reaches past its cell: its column goes last, over every other.
    private void BringColumnToFront(int column)
    {
        if (slots == null || column < 0 || column >= columns) return;
        for (int r = 0; r < rows; r++)
        {
            if (slots[column, r] == null) continue;
            Transform parent = slots[column, r].transform.parent;
            if (parent != null) parent.SetAsLastSibling();
            return;
        }
    }

    // An activated wild's blast, by its kind (wildBlastFrames; none wired: no blast).
    private void PlayWildBlast(WildCell wild)
    {
        int kind = (int)wild.Kind;
        if (wildBlastFrames == null || kind < 0 || kind >= wildBlastFrames.Length || wildBlastFrames[kind] == null) return;
        CellView slot = ShowSlot(wild.Position);
        if (slot != null) slot.PlayBlastEffect(wildBlastFrames[kind].frames, winPulseDuration);
    }

    // The cells a pay phase pulses: for the groups, every cell of every group (wilds and Green cells
    // included — an activated wild pulses with its group and is destroyed later, in its explosion);
    // otherwise the phase's own cells, plus an explosion's wild when it stays (a Persisting Wild).
    private void CollectPulseCells(TumbleStep step, PayPhase phase)
    {
        phaseCellsScratch.Clear();

        if (phase.Kind == PayPhaseKind.Groups && step.Groups.Count > 0)
        {
            for (int g = 0; g < step.Groups.Count; g++)
            {
                var positions = step.Groups[g].Positions;
                for (int i = 0; i < positions.Count; i++) AddUnique(positions[i]);
            }
            return;
        }

        if (phase.Wild != null) AddUnique(phase.Wild.Position);
        for (int i = 0; i < phase.Cells.Count; i++) AddUnique(phase.Cells[i].Position);
    }

    private void AddUnique(GridPosition position)
    {
        for (int i = 0; i < phaseCellsScratch.Count; i++)
        {
            if (phaseCellsScratch[i].Matches(position)) return;
        }
        phaseCellsScratch.Add(position);
    }

    #endregion

    #region Items, buffer and tweens

    private void SetItemSymbol(Image item, int symbol)
    {
        Sprite sprite = GetSymbolSprite(symbol);
        item.sprite = sprite;
        item.enabled = sprite != null;
    }

    private int RandomFiller()
    {
        return fillerSymbols.Count > 0 ? fillerSymbols[UnityEngine.Random.Range(0, fillerSymbols.Count)] : -1;
    }

    // A hidden item in the column's buffer, stacked above the board.
    private void ParkInBuffer(int column, Image item, int index)
    {
        item.transform.DOKill();
        item.enabled = false;
        item.transform.localScale = Vector3.one;
        item.transform.localPosition = PositionFor(column, -1 - index);
        pools[column].Add(item);
    }

    private Image TakeFromPool(int column)
    {
        List<Image> pool = pools[column];
        if (pool.Count == 0)
        {
            Debug.LogError($"[GridView] Column {column} has no buffer item left to refill with.");
            return null;
        }
        Image item = pool[pool.Count - 1];
        pool.RemoveAt(pool.Count - 1);
        return item;
    }

    private void TrackTween(Tween tween)
    {
        if (tween != null) boardTweens.Add(tween);
    }

    private IEnumerator WaitForBoardTweens()
    {
        while (true)
        {
            if (isSlamStopRequested) CompleteBoardTweens();

            bool anyActive = false;
            for (int i = 0; i < boardTweens.Count; i++)
            {
                if (boardTweens[i] != null && boardTweens[i].IsActive() && !boardTweens[i].IsComplete())
                {
                    anyActive = true;
                    break;
                }
            }
            if (!anyActive) break;
            yield return null;
        }
        boardTweens.Clear();
    }

    private void CompleteBoardTweens()
    {
        for (int i = 0; i < boardTweens.Count; i++)
        {
            if (boardTweens[i] != null && boardTweens[i].IsActive()) boardTweens[i].Complete();
        }
        boardTweens.Clear();
    }

    private void KillBoardTweens()
    {
        for (int i = 0; i < boardTweens.Count; i++)
        {
            if (boardTweens[i] != null && boardTweens[i].IsActive()) boardTweens[i].Kill();
        }
        boardTweens.Clear();
    }

    private bool InBoard(GridPosition pos)
    {
        return InBoard(pos.Column, pos.Row);
    }

    private bool InBoard(int column, int row)
    {
        return column >= 0 && column < columns && row >= 0 && row < rows;
    }

    #endregion

    #region Watermarks

    // What the watermarks look like (owner, 2026-12-19, from the reference's Pink pair; Green and Blue
    // the same way — a guess until a reference shows them):
    //   - at the screen's start, the cells this screen's watermarks are on show their colour's box
    //     (made by the screen before), and each pair's area wild gets its colour's box behind it;
    //   - as the area wild bursts, every cell of its area gets the colour's box with its icon (Pink: the
    //     bomb, Green: WILD, Blue: 10X), spreading with the Shattering's burst;
    //   - at the screen's end the icons fade with the numbers; the boxes stay through the fall, for
    //     the next screen;
    //   - on that screen the Pink boxes fade once their gems have burst; Blue and Green stay to its end.
//   - a pair's label (its colour's pairLabel: Pink EXPLODE, Blue MULTIPLY, Green none yet) shows over
//     both its wilds (a little below them) from the screen's start, filling in left to right, and
//     fades with the numbers (owner, 2026-12-24).
    // One box per cell (owner, 2026-12-24): a cell under two colours shows one, a new mark over the
    // cell's old one, and of two at once Green over Pink over Blue. The tiles are in the scene, one per
    // cell (watermarkTiles); their size and place follow the board as the init arrives.
    private void PrepareWatermarkTiles()
    {
        watermarkBoxes = null;
        watermarkIcons = null;
        PreparePairLabels();
        if (watermarkTiles == null || watermarkTiles.Length == 0)
        {
            if (watermarkLayer != null) Debug.LogError("[GridView] No watermark tiles are wired (GridView › Watermark Tiles): the watermarks won't show.");
            return;
        }

        var problems = new StringBuilder();
        if (watermarkTiles.Length != columns) problems.Append($"\n- {watermarkTiles.Length} columns of tiles; the init has {columns}.");
        for (int c = 0; c < columns && c < watermarkTiles.Length; c++)
        {
            List<WatermarkTile> tiles = watermarkTiles[c] != null ? watermarkTiles[c].tiles : null;
            int count = tiles != null ? tiles.Count : 0;
            if (count != rows) { problems.Append($"\n- column {c} has {count} tiles; the init has {rows} rows."); continue; }
            for (int r = 0; r < rows; r++)
            {
                if (tiles[r] == null || tiles[r].box == null) problems.Append($"\n- column {c}, row {r}: no box.");
            }
        }
        if (problems.Length > 0)
        {
            Debug.LogError("[GridView] The watermark tiles don't match the board; the watermarks won't show:" + problems);
            return;
        }

        watermarkBoxes = new Image[columns, rows];
        watermarkIcons = new Image[columns, rows];
        activeMarks = new int[columns, rows];
        newMarks = new int[columns, rows];
        newMarkIcons = new bool[columns, rows];
        boxShown = new int[columns, rows];
        iconShown = new int[columns, rows];

        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                WatermarkTile tile = watermarkTiles[c].tiles[r];
                Vector2 size = boardColumns[c].cells[r].rectTransform.rect.size * Mathf.Max(0.01f, watermarkScale);
                RectTransform rt = tile.box.rectTransform;
                rt.sizeDelta = size;
                rt.position = HomeWorld(c, r);

                watermarkBoxes[c, r] = tile.box;
                watermarkIcons[c, r] = tile.icon;
                HideTileImage(tile.box);
                HideTileImage(tile.icon);
                boxShown[c, r] = -1;
                iconShown[c, r] = -1;
            }
        }
    }

    private static void HideTileImage(Image image)
    {
        if (image == null) return;
        image.DOKill();
        image.raycastTarget = false;
        image.enabled = false;
    }

    // No watermarks: a new spin, or the opening board.
    private void ClearWatermarks(bool instant)
    {
        if (watermarkBoxes == null) return;
        Array.Clear(activeMarks, 0, activeMarks.Length);
        Array.Clear(newMarks, 0, newMarks.Length);
        Array.Clear(newMarkIcons, 0, newMarkIcons.Length);
        RefreshWatermarks(instant ? 0f : watermarkFadeDuration, instant ? 0f : watermarkFadeDuration);
        HidePairLabels(instant ? 0f : watermarkFadeDuration);
    }

    // The screen's start: its watermarks, and a box behind each pair's area wild.
    private void ShowScreenWatermarks(TumbleStep step, bool instant)
    {
        if (watermarkBoxes == null) return;
        SetMarks(activeMarks, step.ActiveWatermarks);
        Array.Clear(newMarks, 0, newMarks.Length);
        Array.Clear(newMarkIcons, 0, newMarkIcons.Length);

        for (int i = 0; i < step.WildPairs.Count; i++)
        {
            WildPair pair = step.WildPairs[i];
            WildCell areaWild = AreaWildOf(pair);
            if (areaWild == null || !InBoard(areaWild.Position)) continue;
            newMarks[areaWild.Position.Column, areaWild.Position.Row] |= 1 << (int)pair.Watermark.Value;
        }

        float fade = instant ? 0f : watermarkFadeDuration;
        RefreshWatermarks(fade, fade);
        ShowPairLabels(step, instant);
    }

    // The screen's end: the boxes for the next screen (the server's merged areas) stay or come on, the
    // rest go; the icons and the pair labels fade with the numbers.
    private void EndScreenWatermarks(List<WatermarkCell> next, bool instant)
    {
        if (watermarkBoxes == null) return;
        SetMarks(activeMarks, next);
        Array.Clear(newMarks, 0, newMarks.Length);
        Array.Clear(newMarkIcons, 0, newMarkIcons.Length);
        float iconFade = instant ? 0f : (isQuickSpinMode ? cellNumberFadeQuick : cellNumberFade);
        RefreshWatermarks(instant ? 0f : watermarkFadeDuration, iconFade);
        HidePairLabels(iconFade);
    }

    // The template is the first label; its copies join as a screen needs them.
    private void PreparePairLabels()
    {
        pairLabelsShown = 0;
        if (pairLabelTemplate == null)
        {
            if (watermarkLayer != null) Debug.LogError("[GridView] No pair label is wired (GridView › Pair Label Template): the pairs' EXPLODE / MULTIPLY labels won't show.");
            return;
        }
        if (pairLabels.Count == 0) pairLabels.Add(pairLabelTemplate);
        for (int i = 0; i < pairLabels.Count; i++) HideTileImage(pairLabels[i]);
    }

    // A label over both wilds of each of this screen's colour pairs whose colour has one (the
    // reference's Pink pair: EXPLODE, from the screen's start).
    private void ShowPairLabels(TumbleStep step, bool instant)
    {
        HidePairLabels(0f);
        if (pairLabelTemplate == null) return;
        RectTransform layer = (RectTransform)pairLabelTemplate.rectTransform.parent;

        for (int i = 0; i < step.WildPairs.Count; i++)
        {
            WildPair pair = step.WildPairs[i];
            if (pair.MakesPersisting || !pair.Watermark.HasValue || pair.Left == null || pair.Right == null) continue;
            if (!InBoard(pair.Left.Position) || !InBoard(pair.Right.Position)) continue;
            Sprite sprite = LookFor((int)pair.Watermark.Value).pairLabel;
            if (sprite == null) continue;

            if (pairLabelsShown == pairLabels.Count) pairLabels.Add(Instantiate(pairLabelTemplate, layer));
            Image label = pairLabels[pairLabelsShown++];

            GridPosition left = pair.Left.Position;
            GridPosition right = pair.Right.Position;
            Vector3 leftWorld = HomeWorld(left.Column, left.Row);
            Vector3 rightWorld = HomeWorld(right.Column, right.Row);
            // The span from the left cell's outer edge to the right one's, in the label layer's units.
            RectTransform cell = boardColumns[left.Column].cells[left.Row].rectTransform;
            float cellWidth = cell.rect.width * cell.lossyScale.x / Mathf.Max(0.0001f, layer.lossyScale.x);
            float span = Mathf.Abs(layer.InverseTransformPoint(rightWorld).x - layer.InverseTransformPoint(leftWorld).x) + cellWidth;

            float cellHeight = cell.rect.height * cell.lossyScale.y / Mathf.Max(0.0001f, layer.lossyScale.y);

            RectTransform rt = label.rectTransform;
            rt.sizeDelta = Vector2.one * span * Mathf.Max(0.01f, pairLabelScale);
            rt.position = (leftWorld + rightWorld) * 0.5f;
            rt.anchoredPosition += Vector2.down * (cellHeight * pairLabelDrop);
            label.sprite = sprite;
            label.raycastTarget = false;
            label.enabled = true;
            label.DOKill();
            label.color = Color.white;
            // Revealed left to right (owner, 2026-12-24); a slam stop shows it whole.
            label.type = Image.Type.Filled;
            label.fillMethod = Image.FillMethod.Horizontal;
            label.fillOrigin = (int)Image.OriginHorizontal.Left;
            label.fillAmount = instant ? 1f : 0f;
            if (!instant) label.DOFillAmount(1f, pairLabelRevealDuration).SetEase(Ease.Linear);
        }
    }

    private void HidePairLabels(float fade)
    {
        for (int i = 0; i < pairLabelsShown; i++)
        {
            Image label = pairLabels[i];
            label.DOKill();
            if (fade <= 0f || !label.enabled)
            {
                label.enabled = false;
                continue;
            }
            label.DOFade(0f, fade).OnComplete(() => label.enabled = false);
        }
        pairLabelsShown = 0;
    }

    // One colour of this screen's watermarks goes (the Pink, once its gems have burst).
    private void ClearActiveWatermark(WatermarkColour colour, bool instant)
    {
        if (watermarkBoxes == null) return;
        int bit = 1 << (int)colour;
        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++) activeMarks[c, r] &= ~bit;
        }
        float fade = instant ? 0f : watermarkFadeDuration;
        RefreshWatermarks(fade, fade);
    }

    // The pairs on this screen whose area comes from the wild at wildPos, into markingPairsScratch.
    private void FindPairsMarkedBy(TumbleStep step, GridPosition wildPos)
    {
        markingPairsScratch.Clear();
        if (watermarkBoxes == null || step == null) return;
        for (int i = 0; i < step.WildPairs.Count; i++)
        {
            WildPair pair = step.WildPairs[i];
            WildCell areaWild = AreaWildOf(pair);
            if (areaWild != null && areaWild.Position.Matches(wildPos)) markingPairsScratch.Add(pair);
        }
    }

    // markingPairsScratch's areas, out to this distance from the wild: the colour's box with its icon.
    private void MarkPairAreas(GridPosition wildPos, int upToDistance)
    {
        if (watermarkBoxes == null || markingPairsScratch.Count == 0) return;
        for (int i = 0; i < markingPairsScratch.Count; i++)
        {
            WildPair pair = markingPairsScratch[i];
            int bit = 1 << (int)pair.Watermark.Value;
            for (int a = 0; a < pair.Area.Count; a++)
            {
                GridPosition pos = pair.Area[a];
                if (!InBoard(pos) || DistanceFrom(wildPos, pos) > upToDistance) continue;
                newMarks[pos.Column, pos.Row] |= bit;
                newMarkIcons[pos.Column, pos.Row] = true;
            }
        }
        float fade = isSlamStopRequested ? 0f : watermarkFadeDuration;
        RefreshWatermarks(fade, fade);
    }

    // The wild whose pattern gives a pair's area (null: a Persisting pair, or neither wild is of it).
    private WildCell AreaWildOf(WildPair pair)
    {
        if (pair == null || pair.MakesPersisting || !pair.Watermark.HasValue) return null;
        int colour = (int)pair.Watermark.Value;
        if (colour < 0 || colour >= WatermarkColourCount) return null;
        WildKind kind = watermarkAreaKinds[colour];
        if (pair.Left != null && pair.Left.Kind == kind) return pair.Left;
        if (pair.Right != null && pair.Right.Kind == kind) return pair.Right;
        return null;
    }

    private void SetMarks(int[,] marks, List<WatermarkCell> cells)
    {
        Array.Clear(marks, 0, marks.Length);
        if (cells == null) return;
        for (int i = 0; i < cells.Count; i++)
        {
            WatermarkCell cell = cells[i];
            if (cell == null || !InBoard(cell.Position)) continue;
            for (int k = 0; k < cell.Colours.Count; k++)
            {
                int colour = (int)cell.Colours[k];
                if (colour >= 0 && colour < WatermarkColourCount) marks[cell.Position.Column, cell.Position.Row] |= 1 << colour;
            }
        }
    }

    // Every tile to what the marks say: a new mark over the old one; its icon while it has one.
    private void RefreshWatermarks(float boxFade, float iconFade)
    {
        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                int box = TopColour(newMarks[c, r]);
                if (box < 0) box = TopColour(activeMarks[c, r]);
                int icon = newMarkIcons[c, r] ? TopColour(newMarks[c, r]) : -1;
                if (icon >= 0 && LookFor(icon).icon == null) icon = -1;

                if (box != boxShown[c, r])
                {
                    SetTileImage(watermarkBoxes[c, r], boxShown[c, r], box, false, boxFade);
                    boxShown[c, r] = box;
                }
                if (icon != iconShown[c, r])
                {
                    SetTileImage(watermarkIcons[c, r], iconShown[c, r], icon, true, iconFade);
                    iconShown[c, r] = icon;
                }
            }
        }
    }

    // Of two colours at once, Green over Pink over Blue. -1: none.
    private static int TopColour(int marks)
    {
        for (int k = WatermarkColourCount - 1; k >= 0; k--)
        {
            if ((marks & (1 << k)) != 0) return k;
        }
        return -1;
    }

    // A tile's box or icon from one colour to another (-1: off): fades in from nothing, out to nothing,
    // and swaps straight from one colour to another.
    private void SetTileImage(Image image, int from, int to, bool icon, float fade)
    {
        if (image == null) return;
        image.DOKill();

        if (to < 0)
        {
            if (fade <= 0f || !image.enabled)
            {
                image.enabled = false;
                return;
            }
            image.DOFade(0f, fade).OnComplete(() => image.enabled = false);
            return;
        }

        WatermarkLook look = LookFor(to);
        image.sprite = icon ? look.icon : look.sprite;
        image.enabled = true;
        if (from >= 0 || fade <= 0f)
        {
            image.color = look.color;
            return;
        }
        image.color = WithAlpha(look.color, 0f);
        image.DOFade(look.color.a, fade);
    }

    private WatermarkLook LookFor(int colour)
    {
        switch ((WatermarkColour)colour)
        {
            case WatermarkColour.Blue: return blueWatermark;
            case WatermarkColour.Pink: return pinkWatermark;
            default: return greenWatermark;
        }
    }

    private static Color WithAlpha(Color colour, float alpha)
    {
        colour.a = alpha;
        return colour;
    }

    #endregion

    private void OnDisable()
    {
        ClearShatteringStars();
        // Coroutines stop with the object: the spin loop has to start again.
        spinLoopRoutine = null;
    }

    // Every slot's win number in the video's look (styleCellNumbers): one outline material, made here
    // from the font's own and shared by all the slots (no material file; TextMeshPro's
    // "LiberationSans SDF - Outline" in Resources keeps the outline's shader variant in the build).
    private void StyleCellNumbers()
    {
        if (!styleCellNumbers || slots == null) return;

        TMP_FontAsset font = cellNumberFont;
        if (font == null && slots[0, 0] != null) font = slots[0, 0].WinNumberFont;
        if (font == null || font.material == null) return;

        if (cellNumberMaterial != null) Destroy(cellNumberMaterial);
        cellNumberMaterial = new Material(font.material) { name = font.name + " (cell numbers)" };
        cellNumberMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
        cellNumberMaterial.SetColor(ShaderUtilities.ID_OutlineColor, cellNumberOutlineColor);
        cellNumberMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, cellNumberOutlineWidth);
        cellNumberMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, cellNumberFaceDilate);
        ShaderUtilities.GetPadding(cellNumberMaterial, false, false);

        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                if (slots[c, r] != null) slots[c, r].StyleWinNumber(font, cellNumberMaterial, cellNumberSize, cellNumberSpacing, cellNumberColor);
            }
        }
    }

    private void OnDestroy()
    {
        if (shatteringWaveLayer != null) Destroy(shatteringWaveLayer.gameObject);
        if (cellNumberMaterial != null) Destroy(cellNumberMaterial);
        if (phaseTotalMaterial != null) Destroy(phaseTotalMaterial);
        if (phaseTotalFont != null) Destroy(phaseTotalFont);
        KillBoardTweens();
        if (columnItems != null)
        {
            for (int c = 0; c < columnItems.Length; c++)
            {
                if (columnItems[c] == null) continue;
                for (int i = 0; i < columnItems[c].Length; i++)
                {
                    if (columnItems[c][i] != null) columnItems[c][i].transform.DOKill();
                }
            }
        }
    }
}
