using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using Spine.Unity;

// The board (owner's layout, 2026-12-10): a fixed set of plain Images placed in the scene and wired by
// hand — per column, its visible items (one per row) and a buffer — with every symbol animation on a
// separate animation layer of CellView slots, one per cell, as Aladdin's Treasure does. Nothing is
// created at runtime but the watermark layer's images.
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
//     board items under them hidden — then its cells burst and their items go back to the column's
//     buffer; the same-type pairs' wilds turn into the Persisting Wild; the watermarks swap; then the
//     survivors fall and the refill comes in from the buffer above (fallStyle: together, or the
//     survivors first).
//   - Watermarks sit on their own layer under the board, fixed to board positions.
// The pay-phase order and effects, the fall data and the slam stop follow the Sweet Bonanza port this
// replaces (GameExplanation.md §5).
public class GridView : MonoBehaviour
{
    // A symbol's win frames. Unity can't serialize an array of arrays, so each is wrapped.
    [Serializable]
    public class SymbolFrames
    {
        public Sprite[] frames;
    }

    // How one watermark colour looks on a cell: a sprite (none: a plain rectangle) in a colour.
    [Serializable]
    public class WatermarkLook
    {
        public Sprite sprite;
        public Color color = new Color(1f, 1f, 1f, 0.45f);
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

    [Header("Fall and Refill")]
    [Tooltip("Together: survivors and new symbols fall as one block. Survivors First: the survivors land, then the new symbols come in.")]
    [SerializeField] private FallStyle fallStyle = FallStyle.Together;

    [Header("Symbols (indexed by the init's symbol id: 0 BlueDrop ... 13 PersistingWild)")]
    [SerializeField] private Sprite[] symbolSprites;
    [Tooltip("Optional: a symbol's win frames, played on its animation slot. None: it pulses as a still.")]
    [SerializeField] private SymbolFrames[] symbolWinFrames;
    [Tooltip("Optional: a symbol's Spine win animation, played on the slot's Spine child before its frames. None: the frames.")]
    [SerializeField] private SkeletonDataAsset[] symbolSpines;

    [Header("Effects")]
    [Tooltip("The burst each destroyed symbol plays.")]
    [SerializeField] private Sprite[] glassEffectFrames;
    [Tooltip("Optional: the blast an activated wild plays as it explodes, by wild kind — 0 Unstable, 1 Shattering, 2 Shocking, 3 Persisting. Played on the wild's slot, at the glass burst's size.")]
    [SerializeField] private SymbolFrames[] wildBlastFrames;

    [Header("Watermarks")]
    [Tooltip("The layer the watermarks are drawn on, under the board items. Its images are made at runtime, one per cell and colour.")]
    [SerializeField] private RectTransform watermarkLayer;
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

    // From the init (Configure). Nothing is drawn before it, nor if the wiring doesn't match it.
    private bool isConfigured;
    private int columns;
    private int rows;
    private int persistingSymbolId = -1;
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

    // The watermark layer's images and what each shows, [col, row, (int)WatermarkColour].
    private const int WatermarkColourCount = 3;
    private Image[,,] watermarkImages;
    private bool[,,] watermarkShown;
    private bool[,,] watermarkTarget;
    private readonly List<GameObject> watermarkObjects = new List<GameObject>(108);

    private WaitForSeconds waitWinPulse;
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
    }

    // STOP: the landing finishes at once, every animation jumps to its end and the waits shorten.
    // Before the result is in it is only noted — the columns land at once when it comes.
    internal void RequestSlamStop()
    {
        if (isSlamStopRequested) return;
        isSlamStopRequested = true;

        if (!isConfigured) return;

        if (landingMatrix != null) LandRemainingColumnsNow();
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
        cachedOnSlotBurst = slot => slot.ResetCell();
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

        columns = config.reelCount;
        rows = config.rowCount;
        persistingSymbolId = config.GetWild(WildKind.Persisting)?.symbolId ?? -1;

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

        isConfigured = true;
        BuildWatermarkLayer();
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
        ApplyWatermarks(null, instant: true);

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
        ApplyWatermarks(null, instant: false);
        landingMatrix = null;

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

        if (!isSlamStopRequested)
        {
            AudioManager.Instance?.PlayReelStop();
            if (column == columns - 1) AudioManager.Instance?.StopSpinLoop();
        }
    }

    private int RowOfLandingItem(int column, Image item)
    {
        for (int r = 0; r < rows; r++)
        {
            if (landingItems[column, r] == item) return r;
        }
        return -1;
    }

    // STOP while landing: every column still spinning or landing is put down at once.
    private void LandRemainingColumnsNow()
    {
        for (int c = 0; c < columns; c++)
        {
            if (columnState[c] == ColumnState.Idle) continue;

            Image[] items = columnItems[c];
            for (int i = 0; i < items.Length; i++) items[i].transform.DOKill();

            if (columnState[c] == ColumnState.Spinning)
            {
                // Any items will do: none of it is seen moving.
                for (int r = 0; r < rows; r++)
                {
                    landingItems[c, r] = items[r];
                    SetItemSymbol(items[r], landingMatrix[c, r]);
                }
                columnState[c] = ColumnState.Landing;
            }
            FinishLanding(c);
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

        while (AnyColumnBusy())
        {
            if (isSlamStopRequested) LandRemainingColumnsNow();
            else yield return null;
        }

        bool wasSlam = isSlamStopRequested;
        if (wasSlam) AudioManager.Instance?.PlayReelStop();
        yield return wasSlam ? WaitSlamStopEnd : WaitInitialDropEnd;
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

    // One screen: its watermarks show; each pay phase in turn plays on the animation slots (pulse, its
    // win, x10 / x100, a wild's blast) and its cells burst; explosions that destroyed nothing; the
    // same-type pairs' wilds turn into Persisting Wilds; the watermarks swap; then the survivors fall
    // and the refill comes in. onPhaseDestroyed is told each pay phase as its cells burst (the meter).
    internal IEnumerator PlayTumbleStepSequence(TumbleStep step, Action<PayPhase> onPhaseDestroyed = null)
    {
        if (!isConfigured || step == null) yield break;

        // This screen's watermarks, made by the screen before (on since its end: the same cells).
        ApplyWatermarks(step.ActiveWatermarks, instant: isSlamStopRequested);

        bool hasFall = step.FallingSymbols.Count > 0 || step.NewSpawns.Count > 0;
        if (step.PayPhases.Count == 0 && step.TransformedToPersisting.Count == 0 && step.Explosions.Count == 0 && !hasFall)
        {
            // Nothing happens on this screen: its watermarks have had their screen.
            ApplyWatermarks(step.NewWatermarks, instant: isSlamStopRequested);
            yield break;
        }

        for (int p = 0; p < step.PayPhases.Count; p++)
        {
            PayPhase phase = step.PayPhases[p];

            // 1. Pulse the phase's cells on their slots, with its win
            AudioManager.Instance?.PlayWinPresentationStart();
            CollectPulseCells(step, phase);

            bool hasLabel = phase.Cells.Count > 0;
            GridPosition labelPos = hasLabel ? phase.Cells[phase.Cells.Count / 2].Position : default;

            for (int i = 0; i < phaseCellsScratch.Count; i++)
            {
                GridPosition pos = phaseCellsScratch[i];
                double amountToShow = hasLabel && pos.Matches(labelPos) ? phase.Win : 0;
                PulseSlot(pos, amountToShow);
            }

            // The server's x10 / x100 on the cells that pay it
            for (int i = 0; i < phase.Cells.Count; i++)
            {
                DestroyedCell destroyed = phase.Cells[i];
                if (destroyed.Multiplier <= 1) continue;
                CellView slot = ShowSlot(destroyed.Position);
                if (slot != null) slot.ShowMultiplier(destroyed.Multiplier);
            }

            // An explosion: the wild's blast
            if (phase.Kind == PayPhaseKind.Explosion && phase.Wild != null) PlayWildBlast(phase.Wild);

            yield return isSlamStopRequested ? WaitSlamMicro : waitWinPulse;

            // 2. The cells that pulsed and stay (an activated wild, a Persisting Wild) go back to the board
            for (int i = 0; i < phaseCellsScratch.Count; i++)
            {
                if (!PhaseDestroys(phase, phaseCellsScratch[i])) HideSlot(phaseCellsScratch[i], restoreItem: true);
            }

            // 3. The phase's cells burst on their slots; their items go back to the buffer
            for (int i = 0; i < phase.Cells.Count; i++)
            {
                GridPosition pos = phase.Cells[i].Position;
                CellView slot = ShowSlot(pos);
                if (slot != null)
                {
                    slot.PlayExplodeAnimation(glassEffectFrames, cachedOnSlotBurst, GetSymbolAnimationFrames(boardSymbols[pos.Column, pos.Row]));
                }
                RemoveFromBoard(pos);
            }
            onPhaseDestroyed?.Invoke(phase);
            yield return isSlamStopRequested ? WaitSlamExplode : waitExplode;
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
            phaseCellsScratch.Add(explosion.Wild.Position);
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

        // 6. This screen's watermarks go; the ones its pairs made come on, for the next screen —
        // whatever falls onto those cells gets them.
        ApplyWatermarks(step.NewWatermarks, instant: isSlamStopRequested);

        if (!hasFall) yield break;

        // 7. The survivors fall and the refill comes in from the buffer above
        yield return PlayFall(step);

        AudioManager.Instance?.PlayReelStop();
        yield return isSlamStopRequested ? WaitSlamStopEnd : WaitTumbleEnd;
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

    // One image per cell and colour on the watermark layer, all off, each the size of the cell's item.
    private void BuildWatermarkLayer()
    {
        for (int i = 0; i < watermarkObjects.Count; i++)
        {
            if (watermarkObjects[i] != null) Destroy(watermarkObjects[i]);
        }
        watermarkObjects.Clear();

        watermarkImages = new Image[columns, rows, WatermarkColourCount];
        watermarkShown = new bool[columns, rows, WatermarkColourCount];
        watermarkTarget = new bool[columns, rows, WatermarkColourCount];
        if (watermarkLayer == null) return;

        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                Vector2 size = boardColumns[c].cells[r].rectTransform.rect.size;
                for (int k = 0; k < WatermarkColourCount; k++)
                {
                    WatermarkLook look = LookFor(k);
                    var go = new GameObject($"Watermark {c},{r} {(WatermarkColour)k}", typeof(RectTransform), typeof(Image));
                    var rt = (RectTransform)go.transform;
                    rt.SetParent(watermarkLayer, false);
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = size;
                    rt.position = HomeWorld(c, r);

                    var image = go.GetComponent<Image>();
                    image.sprite = look.sprite;
                    image.color = WithAlpha(look.color, 0f);
                    image.raycastTarget = false;
                    image.enabled = false;

                    watermarkImages[c, r, k] = image;
                    watermarkObjects.Add(go);
                }
            }
        }
    }

    // Shows exactly these watermarks (null: none). A cell that keeps its colour doesn't flicker; two
    // colours on one cell both show, one over the other.
    private void ApplyWatermarks(List<WatermarkCell> marks, bool instant)
    {
        if (watermarkImages == null) return;

        Array.Clear(watermarkTarget, 0, watermarkTarget.Length);
        if (marks != null)
        {
            for (int i = 0; i < marks.Count; i++)
            {
                WatermarkCell mark = marks[i];
                if (mark == null || !InBoard(mark.Position)) continue;
                for (int k = 0; k < mark.Colours.Count; k++)
                {
                    int colour = (int)mark.Colours[k];
                    if (colour >= 0 && colour < WatermarkColourCount) watermarkTarget[mark.Position.Column, mark.Position.Row, colour] = true;
                }
            }
        }

        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                for (int k = 0; k < WatermarkColourCount; k++)
                {
                    bool want = watermarkTarget[c, r, k];
                    if (want == watermarkShown[c, r, k]) continue;
                    watermarkShown[c, r, k] = want;

                    Image image = watermarkImages[c, r, k];
                    if (image == null) continue;
                    Color colour = LookFor(k).color;
                    image.DOKill();

                    if (want)
                    {
                        // Follows the board, should the layout have moved since it was built.
                        image.rectTransform.position = HomeWorld(c, r);
                        image.enabled = true;
                        if (instant || watermarkFadeDuration <= 0f)
                        {
                            image.color = colour;
                        }
                        else
                        {
                            image.color = WithAlpha(colour, 0f);
                            image.DOFade(colour.a, watermarkFadeDuration);
                        }
                    }
                    else if (instant || watermarkFadeDuration <= 0f)
                    {
                        image.color = WithAlpha(colour, 0f);
                        image.enabled = false;
                    }
                    else
                    {
                        image.DOFade(0f, watermarkFadeDuration).OnComplete(() => image.enabled = false);
                    }
                }
            }
        }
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
        // Coroutines stop with the object: the spin loop has to start again.
        spinLoopRoutine = null;
    }

    private void OnDestroy()
    {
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
