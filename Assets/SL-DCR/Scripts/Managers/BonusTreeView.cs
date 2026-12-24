using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The Bonus tree on the right of the board (FreeGames.md "How it looks"): 7 spots and the crown on top,
// bottom first. Each burst penguin lands on the next free spot: the spot fills with blue and the
// penguin replaces what is printed there. From the 8th on, each one flies to the crown and disappears
// (owner, 2026-12-19). The spots' labels are the init's award table (games for 1 .. 7 penguins, "+N" on
// the crown), never what the scene has typed in.
//
// The flight, as in the free-games reference (measured frame by frame, 2026-12-24): a penguin starts
// spinning about its vertical axis the moment its cell bursts (about a turn every 0.33 s) and keeps
// spinning, on its cell while it waits and through its flight, finishing face-on just after it lands.
// The penguins fly one at a time, each leaving as the one before lands; the flight is a straight line
// at an even speed, about 0.3 s whatever its length, the penguin shrinking from the cell's size to the
// spot's. No bounce on landing.
//
// A view only: it is told which penguins fly and when to empty. GameManager configures it on init,
// sends it each penguin as GridView bursts it (holding the board's fall until it has landed), and
// empties it as each game starts (Clear: the penguins vanish, the blue drains from the top down — the
// reference's ~1.2 s).
//
// The flying penguins draw on flightLayer (empty: this object, after the board in the scene, so they
// fly over it); a landed one moves to its spot's landing point and stays until the tree empties.
//
// The bottom three spots (no label: they award nothing) show the penguin's silhouette in flat cyan
// until a penguin lands there, as in the free-games reference (owner, 2026-12-24). The silhouettes
// are in the scene (Board Setup > "Set up the Bonus tree" makes and wires them); this only switches
// them off as a penguin lands and on as the tree empties.
public class BonusTreeView : MonoBehaviour
{
    // One spot's pieces. Public only so the Inspector can show it.
    [Serializable]
    public class SpotSlot
    {
        [Tooltip("The spot's blue: an Image of type Filled (vertical, origin bottom). 0 empty, 1 lit.")]
        public Image fill;
        [Tooltip("Where a landed penguin sits (its centre).")]
        public RectTransform landingPoint;
        [Tooltip("The spot's label (the games it awards). Optional: the first spots have none.")]
        public TMP_Text valueText;
        [Tooltip("Optional: the penguin's silhouette on a spot that awards nothing (the bottom three), shown until a penguin lands there. Board Setup makes it on the landing point.")]
        public GameObject silhouette;
    }

    [Header("Hierarchy Bindings")]
    [Tooltip("The spots, BOTTOM FIRST; the LAST is the crown (8th penguin and every one after). BoardSetup wires them from Bonus Spots.")]
    [SerializeField] private SpotSlot[] spots;
    [Tooltip("Where the flying penguins draw: after the board, so they fly over it. Empty: this object.")]
    [SerializeField] private RectTransform flightLayer;
    [Tooltip("The flying and landed penguin (the Bonus symbol's sprite).")]
    [SerializeField] private Sprite penguinSprite;

    [Header("Penguin Size")]
    [Tooltip("A landed penguin's image height, as a share of its spot's fill height. The reference's penguin fills the spot's height; the sprite's penguin is 86% of the image, hence about 1.15.")]
    [SerializeField] private float landedImageFit = 1.15f;

    [Header("Timings (normal pace; quick spin multiplies them by Quick Factor)")]
    [Tooltip("One whole turn about the vertical axis (reference: about 0.33 s). The penguin spins from its burst until just after it lands.")]
    [SerializeField] private float turnDuration = 0.33f;
    [Tooltip("The flight from the cell to the tree, whatever its length (reference: about 0.3 s).")]
    [SerializeField] private float flightDuration = 0.3f;
    [Tooltip("Between penguins flying to the crown, which don't wait for each other to land, so a burst of many doesn't hold the board for long.")]
    [SerializeField] private float crownDepartureGap = 0.1f;
    [Tooltip("A spot's blue rising as its penguin lands.")]
    [SerializeField] private float lightTime = 0.15f;
    [Tooltip("A penguin at the crown growing and fading away.")]
    [SerializeField] private float crownPopTime = 0.25f;
    [Tooltip("The whole tree's blue draining as it empties, top spot first (reference: about 1.2 s).")]
    [SerializeField] private float drainTime = 1.2f;
    [Tooltip("Quick spin's share of every timing above.")]
    [SerializeField] private float quickFactor = 0.5f;

    private readonly List<Image> penguinPool = new List<Image>(8);
    private readonly List<Image> penguinsOut = new List<Image>(8);
    private readonly List<Sequence> flights = new List<Sequence>(8);
    // The penguins' landing callbacks not yet run (in flight or waiting to leave).
    private readonly List<Action> waitingForLanding = new List<Action>(8);
    private bool[] spotLit = Array.Empty<bool>();
    private Sequence drain;
    private Action onDrained;
    // Penguins sent since the tree last emptied: the next one takes spot min(this, crown).
    private int penguinsSent;
    // When the last penguin sent leaves its cell, and when the last one lands (Time.time).
    private float lastDeparture = float.NegativeInfinity;
    private float lastLanding = float.NegativeInfinity;
    private bool isQuickSpinMode;
    private bool isConfigured;

    private int CrownIndex => spots != null ? spots.Length - 1 : -1;
    private float Pace => isQuickSpinMode ? quickFactor : 1f;
    private RectTransform Layer => flightLayer != null ? flightLayer : (RectTransform)transform;

    // The spots' labels from the init's award table: spot i shows the games for i + 1 penguins (blank
    // when the table has none), the crown "+" the games each penguin past the table adds. Empties the tree.
    internal void Configure(GameConfig config)
    {
        int count = spots != null ? spots.Length : 0;
        if (count < 2) Debug.LogError($"[BonusTreeView] {count} spots are wired; the tree needs its spots and the crown (Board Setup > Set up the Bonus tree).");
        spotLit = new bool[count];

        for (int i = 0; i < count; i++)
        {
            TMP_Text label = spots[i]?.valueText;
            if (label == null) continue;

            string number = string.Empty;
            if (i == CrownIndex)
            {
                if (config != null && config.freeGamesExtraPerBonus > 0) number = "+" + config.freeGamesExtraPerBonus;
            }
            else if (config?.freeGamesAwards != null && config.freeGamesAwards.TryGetValue(i + 1, out int games) && games > 0)
            {
                number = games.ToString();
            }
            label.text = FormatLabel(label, number);
        }

        isConfigured = true;
        ResetTree();
    }

    // Quick spin (Turbo and Quick Spin alike, as the board): every timing at quickFactor.
    internal void SetQuickSpinMode(bool isQuick)
    {
        isQuickSpinMode = isQuick;
    }

    // A penguin has burst: it spins from now and flies to the next free spot once the penguin before it
    // has landed (at once if none is flying); onLanded runs as it lands. worldStart: its cell's centre,
    // in world space; startWorldHeight: the cell's height.
    internal void AddPenguin(Vector3 worldStart, float startWorldHeight, Action onLanded)
    {
        if (!isConfigured || CrownIndex < 0)
        {
            onLanded?.Invoke();
            return;
        }

        int spot = Mathf.Min(penguinsSent, CrownIndex);
        penguinsSent++;

        float now = Time.time;
        float flight = flightDuration * Pace;
        // A spot's penguin leaves as the one before lands; those for the crown follow each other closer.
        float departure = spot == CrownIndex
            ? Mathf.Max(now, lastDeparture + crownDepartureGap * Pace)
            : Mathf.Max(now, lastLanding);
        lastDeparture = departure;
        lastLanding = Mathf.Max(lastLanding, departure + flight);

        if (onLanded != null) waitingForLanding.Add(onLanded);
        Fly(worldStart, startWorldHeight, spot, departure - now, flight, onLanded);
    }

    // The tree empties: every penguin vanishes at once (any still waiting or flying too: their
    // callbacks run, so nothing waits on them), the labels come back, and the blue drains from the top
    // spot down over drainTime. onDrainedCallback runs once it is empty.
    internal void Clear(Action onDrainedCallback = null)
    {
        StopPenguins();
        FinishDrain();

        var lit = new List<Image>(spotLit.Length);
        for (int i = spotLit.Length - 1; i >= 0; i--)
        {
            Image fill = spots[i]?.fill;
            if (fill != null && (spotLit[i] || fill.fillAmount > 0f)) lit.Add(fill);
            spotLit[i] = false;
        }

        if (lit.Count == 0)
        {
            onDrainedCallback?.Invoke();
            return;
        }

        onDrained = onDrainedCallback;
        float perSpot = drainTime * Pace / lit.Count;
        drain = DOTween.Sequence();
        foreach (Image fill in lit)
        {
            fill.DOKill();
            drain.Append(fill.DOFillAmount(0f, perSpot).SetEase(Ease.Linear));
        }
        drain.OnComplete(() =>
        {
            drain = null;
            Action done = onDrained;
            onDrained = null;
            done?.Invoke();
        });
    }

    // Empty at once: no penguins, no blue, every label shown (init, reconnect).
    internal void ResetTree()
    {
        StopPenguins();
        FinishDrain();
        for (int i = 0; i < spotLit.Length; i++)
        {
            spotLit[i] = false;
            Image fill = spots[i]?.fill;
            if (fill == null) continue;
            fill.DOKill();
            fill.fillAmount = 0f;
        }
    }

    // One penguin: it spins from now at one turn per turnDuration; after waitFor seconds it flies in a
    // straight line, at an even speed, to its spot, shrinking to the spot's size; it lands (lights the
    // spot, hides the label) and spins on to the next face-on angle. At the crown it lights it, then
    // grows and fades away.
    private void Fly(Vector3 worldStart, float startWorldHeight, int spot, float waitFor, float flight, Action onLanded)
    {
        SpotSlot target = spots[spot];
        RectTransform layer = Layer;
        Image penguin = TakePenguin(layer);
        RectTransform rt = penguin.rectTransform;

        float aspect = SpriteAspect();
        float startHeight = ToLocal(layer, startWorldHeight);
        rt.position = worldStart;
        rt.localRotation = Quaternion.identity;
        rt.sizeDelta = new Vector2(startHeight * aspect, startHeight);

        Vector3 from = rt.localPosition;
        Vector3 to = layer.InverseTransformPoint(LandingWorld(target));
        to.z = from.z;
        float landedHeight = ToLocal(layer, SpotWorldHeight(target) * landedImageFit);
        var landedSize = new Vector2(landedHeight * aspect, landedHeight);

        // The spin: even, from the burst to just after the landing, ending face-on (a whole number of
        // half turns: the sprite is near enough symmetrical). At the crown it stops as the penguin
        // arrives (it fades away there).
        float landsAt = waitFor + flight;
        float degreesPerSecond = 360f / Mathf.Max(0.01f, turnDuration * Pace);
        bool toCrown = spot == CrownIndex;
        float spinDegrees = toCrown ? degreesPerSecond * landsAt : Mathf.Ceil(degreesPerSecond * landsAt / 180f) * 180f;
        float spinTime = Mathf.Max(landsAt, spinDegrees / degreesPerSecond);

        Sequence sequence = DOTween.Sequence();
        if (spinTime > 0f)
        {
            sequence.Insert(0f, rt.DOLocalRotate(new Vector3(0f, spinDegrees, 0f), spinTime, RotateMode.FastBeyond360).SetEase(Ease.Linear));
            sequence.OnStart(() => AudioManager.Instance?.PlayPenguinWin());
        }
        sequence.Insert(waitFor, DOTween.To(() => 0f, t => rt.localPosition = Vector3.LerpUnclamped(from, to, t), 1f, flight).SetEase(Ease.Linear));
        sequence.Insert(waitFor, rt.DOSizeDelta(landedSize, flight).SetEase(Ease.InQuad));
        sequence.InsertCallback(landsAt, () =>
        {
            rt.localPosition = to;
            rt.sizeDelta = landedSize;
            LightSpot(spot);
            if (toCrown) PopAtCrown(penguin);
            else
            {
                Settle(penguin, target);
                SetSilhouette(spot, false);
            }
            if (onLanded != null && waitingForLanding.Remove(onLanded)) onLanded();
        });
        sequence.OnKill(() => flights.Remove(sequence));
        flights.Add(sequence);
    }

    // On its spot: under the landing point (it stays with the tree), the same size on screen, and the
    // spot's label hidden — the penguin replaces what is printed there.
    private void Settle(Image penguin, SpotSlot target)
    {
        if (target.valueText != null) target.valueText.enabled = false;
        if (target.landingPoint == null) return;

        RectTransform rt = penguin.rectTransform;
        float toPoint = Layer.lossyScale.y / Mathf.Max(0.0001f, target.landingPoint.lossyScale.y);
        Vector2 size = rt.sizeDelta * toPoint;
        rt.SetParent(target.landingPoint, false);
        rt.localPosition = Vector3.zero;
        rt.localScale = Vector3.one;
        rt.sizeDelta = size;
    }

    // At the crown: it grows a little and fades out, then goes back to the pool.
    private void PopAtCrown(Image penguin)
    {
        RectTransform rt = penguin.rectTransform;
        float time = crownPopTime * Pace;
        // Two plain tweens (not a sequence), so ReturnPenguin can kill them by their targets.
        rt.DOSizeDelta(rt.sizeDelta * 1.25f, time).SetEase(Ease.OutQuad);
        penguin.DOFade(0f, time).SetEase(Ease.Linear).OnComplete(() => ReturnPenguin(penguin));
    }

    private void LightSpot(int spot)
    {
        if (spot < 0 || spot >= spotLit.Length || spotLit[spot]) return;
        spotLit[spot] = true;
        // A drain still running (the tree emptied moments ago) ends first: its tweens hold the fills.
        FinishDrain();
        Image fill = spots[spot].fill;
        if (fill == null) return;
        fill.DOKill();
        fill.DOFillAmount(1f, lightTime * Pace).SetEase(Ease.OutQuad);
    }

    // Every penguin away (waiting, flying, landed, popping); the callbacks still waiting are run.
    private void StopPenguins()
    {
        for (int i = flights.Count - 1; i >= 0; i--) flights[i].Kill();
        flights.Clear();

        for (int i = penguinsOut.Count - 1; i >= 0; i--) ReturnPenguin(penguinsOut[i]);

        if (spots != null)
        {
            foreach (SpotSlot spot in spots)
            {
                if (spot?.valueText != null) spot.valueText.enabled = true;
            }
        }
        if (spots != null)
        {
            for (int i = 0; i < spots.Length; i++) SetSilhouette(i, true);
        }

        penguinsSent = 0;
        lastDeparture = float.NegativeInfinity;
        lastLanding = float.NegativeInfinity;

        if (waitingForLanding.Count == 0) return;
        var waiting = new List<Action>(waitingForLanding);
        waitingForLanding.Clear();
        foreach (Action callback in waiting) callback();
    }

    // A drain still running ends now: its spots empty and its callback runs.
    private void FinishDrain()
    {
        if (drain == null) return;
        Sequence running = drain;
        drain = null;
        running.Kill(complete: true);
        Action done = onDrained;
        onDrained = null;
        done?.Invoke();
    }

    private void SetSilhouette(int spot, bool show)
    {
        GameObject silhouette = spots != null && spot >= 0 && spot < spots.Length ? spots[spot]?.silhouette : null;
        if (silhouette != null) silhouette.SetActive(show);
    }

    private Image TakePenguin(RectTransform layer)
    {
        Image penguin;
        if (penguinPool.Count > 0)
        {
            penguin = penguinPool[penguinPool.Count - 1];
            penguinPool.RemoveAt(penguinPool.Count - 1);
        }
        else
        {
            var go = new GameObject("Flying Penguin", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = layer.gameObject.layer;
            penguin = go.GetComponent<Image>();
            penguin.raycastTarget = false;
            penguin.preserveAspect = true;
        }

        RectTransform rt = penguin.rectTransform;
        rt.SetParent(layer, false);
        rt.SetAsLastSibling();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = Vector3.one;
        penguin.sprite = penguinSprite;
        penguin.color = Color.white;
        penguin.gameObject.SetActive(true);
        penguinsOut.Add(penguin);
        return penguin;
    }

    private void ReturnPenguin(Image penguin)
    {
        if (penguin == null) return;
        penguin.DOKill();
        penguin.rectTransform.DOKill();
        penguin.gameObject.SetActive(false);
        penguin.rectTransform.SetParent(Layer, false);
        penguinsOut.Remove(penguin);
        if (!penguinPool.Contains(penguin)) penguinPool.Add(penguin);
    }

    private float SpriteAspect()
    {
        if (penguinSprite == null || penguinSprite.rect.height <= 0f) return 1f;
        return penguinSprite.rect.width / penguinSprite.rect.height;
    }

    private static float ToLocal(RectTransform space, float worldLength)
    {
        return worldLength / Mathf.Max(0.0001f, Mathf.Abs(space.lossyScale.y));
    }

    private static readonly Vector3[] corners = new Vector3[4];

    private static float SpotWorldHeight(SpotSlot spot)
    {
        RectTransform area = spot.fill != null ? spot.fill.rectTransform : spot.landingPoint != null ? spot.landingPoint.parent as RectTransform : null;
        if (area == null) return 0f;
        area.GetWorldCorners(corners);
        return Mathf.Abs(corners[1].y - corners[0].y);
    }

    private Vector3 LandingWorld(SpotSlot spot)
    {
        if (spot.landingPoint != null) return spot.landingPoint.position;
        if (spot.fill != null) return spot.fill.rectTransform.position;
        return transform.position;
    }

    private static string FormatLabel(TMP_Text label, string number)
    {
        if (string.IsNullOrEmpty(number) || label.spriteAsset == null) return number;
        // The sprite fonts have no "+": it stays a bold glyph of the text font, as the scene's crown has it.
        if (number[0] == '+') return "<b>+</b>" + SpriteTextFormatter.ToSpriteDigits(number.Substring(1));
        return SpriteTextFormatter.ToSpriteDigits(number);
    }

    private void OnDestroy()
    {
        for (int i = flights.Count - 1; i >= 0; i--) flights[i].Kill();
        drain?.Kill();
    }

    #region Play-mode tests (right-click the component)

    // Penguins from cells spread over the board, all bursting at once, as a group's would. Play mode only.
    [ContextMenu("Test: fly 3 penguins")]
    private void TestFlyThree() => TestFly(3);

    [ContextMenu("Test: fly 9 penguins (crown)")]
    private void TestFlyNine() => TestFly(9);

    [ContextMenu("Test: empty the tree")]
    private void TestClear()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[BonusTreeView] The tests run in Play mode."); return; }
        Clear(() => Debug.Log("[BonusTreeView] Test: the tree is empty."));
    }

    private void TestFly(int count)
    {
        if (!Application.isPlaying) { Debug.LogWarning("[BonusTreeView] The tests run in Play mode."); return; }
        GridView grid = FindFirstObjectByType<GridView>();
        var board = grid != null ? grid.transform as RectTransform : null;
        if (board == null) { Debug.LogWarning("[BonusTreeView] Test: no board in the scene to fly from."); return; }
        if (!isConfigured) { Debug.LogWarning("[BonusTreeView] Test: not configured yet (the init isn't in)."); return; }

        board.GetWorldCorners(corners);
        Vector3 bottomLeft = corners[0], topRight = corners[2];
        const int size = 6;
        float cellHeight = Mathf.Abs(topRight.y - bottomLeft.y) / size * 0.8f;
        int landed = 0;
        for (int i = 0; i < count; i++)
        {
            int column = (i * 5 + 1) % size, row = (i * 7 + 2) % size;
            var start = new Vector3(
                Mathf.Lerp(bottomLeft.x, topRight.x, (column + 0.5f) / size),
                Mathf.Lerp(bottomLeft.y, topRight.y, (row + 0.5f) / size),
                bottomLeft.z);
            AddPenguin(start, cellHeight, () =>
            {
                if (++landed == count) Debug.Log($"[BonusTreeView] Test: {count} penguins landed.");
            });
        }
    }

    #endregion
}
