using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Spine.Unity;

// One animation slot on the board's animation layer (2026-12-10: the board itself is plain Images,
// GridView): it shows a cell's symbol while it pulses, bursts, blasts or turns into the Persisting Wild,
// and is hidden otherwise. Ported from Sweet Bonanza's CellView (2026-12-09) with only what Diamond
// Crush needs changed: symbols are the init's ids, not SBZ's enum; the money text uses this project's
// SpriteTextFormatter; SBZ's multiplier bombs and its Lollipop scatter (scale, landing bounce, trigger
// animation) are left out — Diamond Crush has neither. SBZ's own issues are kept as they are (owner).
// The serialized field names are SBZ's, so the imported prefab (SL-SBZ/Prefabs/CellView.prefab) keeps
// its wiring.
[SelectionBase]
[RequireComponent(typeof(RectTransform))]
public class CellView : MonoBehaviour
{
    [Header("Components")]
    [SerializeField] private Image symbolImage;
    // SBZ's bomb multiplier text, used for Diamond Crush's x10 / x100 (ShowMultiplier).
    [SerializeField] private TMP_Text multiplierText;
    [SerializeField] private TMP_Text winAmountText;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform rectTransform;

    [Tooltip("Optional: a Spine child (SkeletonGraphic + SpineAnimController), saved off. Used when the symbol has a Spine animation (GridView.symbolSpines); otherwise its frames play.")]
    [SerializeField] private SpineAnimController spineAnimation;

    [Header("Visual Effects")]
    [SerializeField] private Image burstEffectImage;
    [SerializeField] private Sprite candyBurstSprite;

    [Header("Glow")]
    [Tooltip("GlowShape: an Image child of SymbolImage stretched to fill it, raycast off, saved OFF. While the symbol glows it shows the symbol's still sprite — no halo — scaled to the gem in the current frame, as the shape of the wash.")]
    [SerializeField] private Image glowShape;
    [Tooltip("The Mask on GlowShape (Show Mask Graphic off): GlowWhite takes the still gem's shape.")]
    [SerializeField] private Mask glowMask;
    [Tooltip("A plain white Image, a child of GlowShape stretched to fill it, raycast off. While the symbol glows it is tinted the symbol's glow colour (GridView) and its alpha rises and falls with the swell.")]
    [SerializeField] private Image glowWhite;

    private const float BurstFps = 45f;

    private int currentSymbol = -1;
    private Sprite baseSymbolSprite;
    private Sequence activeSequence;
    private Coroutine activeAnimRoutine;
    private Coroutine activeBurstRoutine;
    private Action pendingComplete;
    private Action pendingImpact;
    private Action<CellView> pendingCellComplete;
    private TweenCallback cachedOnComplete;
    private TweenCallback cachedOnImpact;
    private TweenCallback cachedOnExplodeComplete;
    private TweenCallback cachedOnClearComplete;
    // A waiting wild's shake: a rattle either way, a pause, again.
    private Sequence shakeLoop;
    private TweenCallback cachedResetCell;

    private readonly System.Collections.Generic.List<CanvasRenderer> cachedRenderers = new System.Collections.Generic.List<CanvasRenderer>(8);
    private bool isRendererDirty;
    private int textAssignedFrame = -1;
    private bool isClippingActive;
    private Rect currentClipRect;

    private void Awake()
    {
        cachedRenderers.Clear();
        GetComponentsInChildren(true, cachedRenderers);
        cachedOnComplete = () =>
        {
            var cb = pendingComplete;
            pendingComplete = null;
            cb?.Invoke();
        };
        cachedOnImpact = () =>
        {
            var cb = pendingImpact;
            pendingImpact = null;
            cb?.Invoke();
        };
        cachedOnExplodeComplete = () =>
        {
            // Back to rest, so a number left on the cell sits at its own size
            rectTransform.localScale = Vector3.one;
            rectTransform.localRotation = Quaternion.identity;
            if (symbolImage != null)
            {
                symbolImage.enabled = false;
                symbolImage.transform.localScale = Vector3.one;
            }
            if (burstEffectImage != null)
            {
                burstEffectImage.enabled = false;
                burstEffectImage.color = Color.white;
            }
            var cb = pendingCellComplete;
            pendingCellComplete = null;
            cb?.Invoke(this);
        };
        cachedOnClearComplete = () =>
        {
            var cb = pendingCellComplete;
            pendingCellComplete = null;
            cb?.Invoke(this);
        };
        cachedResetCell = ResetCell;

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        symbolImage.raycastTarget = false;
        burstEffectImage.raycastTarget = false;
        winAmountText.textWrappingMode = TextWrappingModes.NoWrap;
        winAmountText.raycastTarget = false;
        multiplierText.textWrappingMode = TextWrappingModes.NoWrap;
        multiplierText.raycastTarget = false;
    }

    internal TMP_FontAsset WinNumberFont => winAmountText != null ? winAmountText.font : null;

    // The win number's look (GridView.StyleCellNumbers): a plain font in place of the sprite digits,
    // with the shared outline material. Set the font first: it resets the material.
    internal void StyleWinNumber(TMP_FontAsset font, Material material, float size, float spacing, Color colour)
    {
        if (winAmountText == null) return;
        if (font != null && winAmountText.font != font) winAmountText.font = font;
        winAmountText.spriteAsset = null;
        if (material != null) winAmountText.fontSharedMaterial = material;
        winAmountText.enableAutoSizing = false;
        winAmountText.fontSize = size;
        winAmountText.characterSpacing = spacing;
        winAmountText.fontStyle = FontStyles.Normal;
        winAmountText.color = colour;
    }

    // The symbol id shown (from the init's symbol table); -1 when empty.
    internal int CurrentSymbol => currentSymbol;
    internal RectTransform RectTransform => rectTransform;

    internal void Setup(int symbol, Sprite sprite)
    {
        KillActiveTweens();

        HideSpine();
        currentSymbol = symbol;
        baseSymbolSprite = sprite;

        symbolImage.sprite = sprite;
        symbolImage.color = Color.white;
        symbolImage.enabled = sprite != null;
        symbolImage.transform.localScale = Vector3.one;

        multiplierText.gameObject.SetActive(false);
        winAmountText.gameObject.SetActive(false);

        burstEffectImage.enabled = false;
        burstEffectImage.transform.localScale = Vector3.one;

        canvasGroup.alpha = 1f;
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
    }

    internal void PlayWinAnimation(Sprite[] frames, float duration, double winAmount, Action onComplete)
    {
        KillActiveTweens();
        if (transform.parent != null && transform.GetSiblingIndex() < transform.parent.childCount - 1)
        {
            transform.SetAsLastSibling();
        }

        activeSequence = DOTween.Sequence();
        activeSequence.Append(rectTransform.DOScale(1.24f, 0.16f).SetEase(Ease.OutBack));
        activeSequence.Append(rectTransform.DOScale(1.08f, 0.14f).SetEase(Ease.InOutQuad));
        activeSequence.Append(rectTransform.DOScale(1.18f, 0.14f).SetEase(Ease.OutQuad));
        activeSequence.Append(rectTransform.DOScale(Vector3.one, 0.10f).SetEase(Ease.OutQuad));

        if (winAmount > 0)
        {
            winAmountText.text = FormatWinAmount(winAmount);
            winAmountText.gameObject.SetActive(true);
            MarkRenderersDirty();
            winAmountText.transform.DOKill();
            winAmountText.transform.localScale = Vector3.zero;
            winAmountText.rectTransform.anchoredPosition = Vector2.zero;

            activeSequence.Join(winAmountText.transform.DOScale(1.25f, 0.18f).SetEase(Ease.OutBack));
            activeSequence.Join(winAmountText.rectTransform.DOAnchorPosY(45f, duration).SetEase(Ease.OutQuad));
        }

        if (frames != null && frames.Length > 0 && gameObject.activeInHierarchy)
        {
            activeAnimRoutine = StartCoroutine(CycleFrames(frames, duration, baseSymbolSprite));
        }

        if (onComplete != null)
        {
            pendingComplete = onComplete;
            activeSequence.OnComplete(cachedOnComplete);
        }
    }

    // The groups' glow for a symbol without frames (WinSequence.mp4, measured 2026-12-23): the symbol
    // snaps to startScale, then swings to peakScale and back, swing seconds each way at an even speed,
    // over and over until EndGlow. glowWhite, masked to the symbol's still shape and tinted colour — a
    // light version of the gem's own colour, so it brightens in its colour instead of washing white —
    // follows the swing: clear at startScale, peakAlpha at peakScale. Without GlowShape wired, only the
    // swing.
    internal void PlayGlow(Color colour, float startScale, float peakScale, float swing, float peakAlpha)
    {
        KillActiveTweens();
        if (transform.parent != null && transform.GetSiblingIndex() < transform.parent.childCount - 1)
        {
            transform.SetAsLastSibling();
        }

        rectTransform.localScale = Vector3.one * startScale;

        bool tint = peakAlpha > 0f && StartWash(baseSymbolSprite, colour);

        float d = Mathf.Max(0.01f, swing);
        activeSequence = DOTween.Sequence();
        activeSequence.Append(rectTransform.DOScale(peakScale, d).SetEase(Ease.Linear));
        if (tint) activeSequence.Join(glowWhite.DOFade(peakAlpha, d).SetEase(Ease.Linear));
        activeSequence.SetLoops(-1, LoopType.Yoyo);
    }

    // The groups' glow from the gem's own frames (Graphics/Animations/DiamondCrush): frames 0 to
    // glowCount - 1, once, at fps — it swells with a soft halo, shrinks back and rests — on the symbol
    // image scaled by frameScale (the frames draw the gem at 90% of its board sprite). The frames
    // lighten the gem far less than the video (brightness +6% against +33%), so the wash is laid over
    // them as in the code glow: glowWhite, tinted colour, masked to the still sprite (no halo) on
    // GlowShape, which is scaled to the gem in each frame (shapeScales, measured by Board Setup); its
    // alpha follows the swell — clear at rest, peakAlpha at the largest frame. No shapeScales or no
    // GlowShape: the frames alone. The last glow frame holds until EndGlow.
    internal void PlayGlowFrames(Sprite[] frames, int glowCount, float fps, float frameScale, float[] shapeScales, Color colour, float peakAlpha)
    {
        KillActiveTweens();
        if (transform.parent != null && transform.GetSiblingIndex() < transform.parent.childCount - 1)
        {
            transform.SetAsLastSibling();
        }

        rectTransform.localScale = Vector3.one;
        symbolImage.enabled = true;
        symbolImage.transform.localScale = Vector3.one * frameScale;
        symbolImage.sprite = frames[0];

        int count = Mathf.Min(glowCount, frames.Length);
        bool wash = peakAlpha > 0f && shapeScales != null && shapeScales.Length >= count && StartWash(baseSymbolSprite, colour);
        if (wash) ShowWashAt(shapeScales, 0, count, peakAlpha);

        if (gameObject.activeInHierarchy)
        {
            activeAnimRoutine = StartCoroutine(GlowFramesRoutine(frames, count, fps, wash ? shapeScales : null, peakAlpha));
        }
    }

    private IEnumerator GlowFramesRoutine(Sprite[] frames, int count, float fps, float[] shapeScales, float peakAlpha)
    {
        if (count <= 0 || fps <= 0f) yield break;

        int last = count - 1;
        int shown = 0;
        float elapsed = 0f;
        while (shown < last)
        {
            yield return null;
            elapsed += Time.deltaTime;
            int index = Mathf.Min((int)(elapsed * fps), last);
            if (index == shown) continue;
            shown = index;
            symbolImage.sprite = frames[index];
            if (shapeScales != null) ShowWashAt(shapeScales, index, count, peakAlpha);
        }
        activeAnimRoutine = null;
    }

    // The wash's shape and colour on: GlowShape shows the still sprite, its Mask on, GlowWhite tinted
    // colour, clear. False when GlowShape isn't wired or there is no still sprite.
    private bool StartWash(Sprite stillSprite, Color colour)
    {
        if (glowShape == null || glowMask == null || glowWhite == null || stillSprite == null) return false;

        glowShape.sprite = stillSprite;
        glowShape.transform.localScale = Vector3.one;
        glowMask.showMaskGraphic = false;
        glowMask.enabled = true;
        glowShape.gameObject.SetActive(true);
        glowWhite.color = new Color(colour.r, colour.g, colour.b, 0f);
        glowWhite.gameObject.SetActive(true);
        MarkRenderersDirty();
        return true;
    }

    // Frame index of count: the shape at that frame's gem size; the wash's alpha by how far the gem has
    // swollen (0 at the first frame's size, peakAlpha at the largest).
    private void ShowWashAt(float[] shapeScales, int index, int count, float peakAlpha)
    {
        float rest = shapeScales[0];
        float peak = rest;
        for (int i = 1; i < count; i++) peak = Mathf.Max(peak, shapeScales[i]);

        float scale = shapeScales[index];
        glowShape.transform.localScale = new Vector3(scale, scale, 1f);
        float swell = peak > rest ? Mathf.Clamp01((scale - rest) / (peak - rest)) : 0f;
        Color c = glowWhite.color;
        c.a = peakAlpha * swell;
        glowWhite.color = c;
    }

    // The group's time is up: straight back to rest, mid-swing, as in the reference (no settle) — the
    // code glow or the frames. Only the glow stops: a multiplier still popping in (ShowMultiplier)
    // carries on.
    internal void EndGlow()
    {
        if (activeSequence != null && activeSequence.IsActive()) activeSequence.Kill();
        activeSequence = null;
        if (activeAnimRoutine != null)
        {
            StopCoroutine(activeAnimRoutine);
            activeAnimRoutine = null;
        }
        StopGlow();
        rectTransform.localScale = Vector3.one;
        symbolImage.transform.localScale = Vector3.one;
        if (baseSymbolSprite != null) symbolImage.sprite = baseSymbolSprite;
    }

    internal bool IsShaking => shakeLoop != null && shakeLoop.IsActive();

    // A wild waiting for its turn (owner, 2026-12-19): it rattles either way by angle degrees, pauses
    // and rattles again, until its turn (PlayWindUp), it goes back to the board (ResetCell) or STOP.
    internal void PlayShake(float angle)
    {
        KillActiveTweens();
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;

        shakeLoop = DOTween.Sequence();
        shakeLoop.Append(rectTransform.DOLocalRotate(new Vector3(0f, 0f, angle), 0.05f).SetEase(Ease.OutQuad));
        shakeLoop.Append(rectTransform.DOLocalRotate(new Vector3(0f, 0f, -angle), 0.10f).SetEase(Ease.InOutQuad));
        shakeLoop.Append(rectTransform.DOLocalRotate(new Vector3(0f, 0f, angle * 0.5f), 0.08f).SetEase(Ease.InOutQuad));
        shakeLoop.Append(rectTransform.DOLocalRotate(Vector3.zero, 0.05f).SetEase(Ease.OutQuad));
        shakeLoop.AppendInterval(0.18f);
        shakeLoop.SetLoops(-1, LoopType.Restart);
    }

    // A wild's turn: it stops shaking and pops up, ready to burst.
    internal void PlayWindUp(float duration)
    {
        KillActiveTweens();
        if (transform.parent != null && transform.GetSiblingIndex() < transform.parent.childCount - 1)
        {
            transform.SetAsLastSibling();
        }

        float d = Mathf.Max(0.05f, duration);
        activeSequence = DOTween.Sequence();
        activeSequence.Append(rectTransform.DOScale(1.3f, d * 0.6f).SetEase(Ease.OutBack));
        activeSequence.Append(rectTransform.DOScale(1.15f, d * 0.4f).SetEase(Ease.InOutQuad));
    }

    // A cell the green lightning covers (the bolts are GridView's): it turns tint, with a small punch,
    // until it bursts.
    internal void PlayCharge(Color tint)
    {
        symbolImage.color = tint;
        rectTransform.DOKill();
        rectTransform.localScale = Vector3.one;
        rectTransform.DOPunchScale(new Vector3(0.12f, 0.12f, 0f), 0.15f, 6, 0.5f);
    }

    private void StopShake()
    {
        if (shakeLoop == null) return;
        shakeLoop.Kill();
        shakeLoop = null;
        if (rectTransform != null) rectTransform.localRotation = Quaternion.identity;
    }

    // The wash off: GlowShape (with its Mask and GlowWhite) goes (the mask costs draw calls, so it is
    // on only while glowing).
    private void StopGlow()
    {
        if (glowShape != null && glowShape.gameObject.activeSelf)
        {
            glowShape.gameObject.SetActive(false);
            glowShape.transform.localScale = Vector3.one;
        }
    }

    // The amount in the win text's digit sprites (this project's SpriteTextFormatter: 0-9 the digits,
    // 10 the point — the same indices as SBZ's), or as plain text when the text has no sprite asset.
    private string FormatWinAmount(double amount)
    {
        if (winAmountText.spriteAsset == null) return amount.ToString(SpriteTextFormatter.MoneyFormat);
        return SpriteTextFormatter.ToSpriteMoney(amount);
    }

    internal bool CanPlaySpine => spineAnimation != null;

    // The symbol's Spine animation, looping, in place of its image. False (nothing shown) when there is
    // no Spine child or the asset has no clip: the caller plays the frames instead.
    internal bool PlaySpine(SkeletonDataAsset asset)
    {
        if (spineAnimation == null || asset == null) return false;

        spineAnimation.SetSkeletonData(asset);
        if (spineAnimation.GetAnimationDuration() <= 0f) return false;

        spineAnimation.gameObject.SetActive(true);
        symbolImage.enabled = false;
        spineAnimation.Stop();
        spineAnimation.Play(true);
        return true;
    }

    private void HideSpine()
    {
        if (spineAnimation == null || !spineAnimation.gameObject.activeSelf) return;
        spineAnimation.Stop();
        spineAnimation.gameObject.SetActive(false);
        if (symbolImage != null) symbolImage.enabled = baseSymbolSprite != null;
    }

    // The server's multiplier on this cell (x10 on a Blue watermark or for Premium10X, x100 for both),
    // shown while it pulses; it goes when the cell is destroyed. Call after PlayWinAnimation.
    internal void ShowMultiplier(int multiplier)
    {
        if (multiplier <= 1) return;

        multiplierText.text = multiplierText.spriteAsset == null
            ? "x" + multiplier
            : SpriteTextFormatter.ToSpriteMultiplier(multiplier);
        multiplierText.gameObject.SetActive(true);
        MarkRenderersDirty();
        multiplierText.transform.DOKill();
        multiplierText.transform.localScale = Vector3.zero;
        multiplierText.transform.DOScale(1f, 0.18f).SetEase(Ease.OutBack);
    }

    // An activated wild's blast: frames on the burst image, over the symbol, which stays. Call after
    // PlayWinAnimation (which would stop it). The burst image is the glass burst's, at its size.
    internal void PlayBlastEffect(Sprite[] frames, float maxDuration)
    {
        if (frames == null || frames.Length == 0 || !gameObject.activeInHierarchy) return;

        if (activeBurstRoutine != null) StopCoroutine(activeBurstRoutine);
        burstEffectImage.DOKill();
        burstEffectImage.color = Color.white;
        burstEffectImage.transform.localScale = new Vector3(3f, 3f, 3f);
        burstEffectImage.sprite = frames[0];
        activeBurstRoutine = StartCoroutine(BlastRoutine(frames, maxDuration));
    }

    private IEnumerator BlastRoutine(Sprite[] frames, float maxDuration)
    {
        burstEffectImage.enabled = true;
        yield return PlayFramesOnce(burstEffectImage, frames, BurstFps, maxDuration);
        burstEffectImage.enabled = false;
        activeBurstRoutine = null;
    }

    // A wild's explosion frames up to the blast (GridView.wildExplosionFrames): frames 0 to blastStart - 1,
    // once at fps, on the symbol image scaled by frameScale (the frames' canvas is bigger than the
    // still's, the wild the same size in both). In place of PlayWindUp; the last charge frame holds
    // until PlayWildBlastAndReturn or PlayBreakAnimation (from blastStart) carries on.
    internal void PlayWildCharge(Sprite[] frames, int blastStart, float fps, float frameScale)
    {
        KillActiveTweens();
        if (transform.parent != null && transform.GetSiblingIndex() < transform.parent.childCount - 1)
        {
            transform.SetAsLastSibling();
        }

        HideSpine();
        burstEffectImage.enabled = false;
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        symbolImage.enabled = true;
        symbolImage.transform.localScale = Vector3.one * frameScale;
        symbolImage.sprite = frames[0];

        if (gameObject.activeInHierarchy)
        {
            activeAnimRoutine = StartCoroutine(BreakFramesRoutine(frames, 0, blastStart, Mathf.Max(1f, fps)));
        }
    }

    // A wild that stays: its explosion's blast, frames blastStart to stayLast (the wild whole again),
    // then the still sprite at its own size grows back from returnScale over returnDuration. Left on
    // the still wild for GridView to hide (HideSlot), the board item showing again.
    internal void PlayWildBlastAndReturn(Sprite[] frames, int blastStart, int stayLast, float fps, float frameScale, float returnScale, float returnDuration)
    {
        KillActiveTweens();
        HideSpine();
        burstEffectImage.enabled = false;
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        symbolImage.enabled = true;
        symbolImage.transform.localScale = Vector3.one * frameScale;
        symbolImage.sprite = frames[blastStart];

        float rate = Mathf.Max(1f, fps);
        int count = Mathf.Clamp(stayLast - blastStart + 1, 1, frames.Length - blastStart);

        activeSequence = DOTween.Sequence();
        activeSequence.AppendInterval(count / rate);
        activeSequence.AppendCallback(() =>
        {
            if (activeAnimRoutine != null)
            {
                StopCoroutine(activeAnimRoutine);
                activeAnimRoutine = null;
            }
            symbolImage.sprite = baseSymbolSprite;
            symbolImage.enabled = baseSymbolSprite != null;
            symbolImage.transform.localScale = Vector3.one * returnScale;
        });
        activeSequence.Append(symbolImage.transform.DOScale(1f, Mathf.Max(0.01f, returnDuration)).SetEase(Ease.OutBack));

        if (gameObject.activeInHierarchy) activeAnimRoutine = StartCoroutine(BreakFramesRoutine(frames, blastStart, count, rate));
    }

    // A wild of a same-type pair turning into the Persisting Wild where it stands.
    internal void PlayTransformAnimation(int symbol, Sprite sprite, float duration)
    {
        Setup(symbol, sprite);

        activeSequence = DOTween.Sequence();
        activeSequence.Append(rectTransform.DOScale(0.7f, duration * 0.35f).SetEase(Ease.InQuad));
        activeSequence.Append(rectTransform.DOScale(1.15f, duration * 0.35f).SetEase(Ease.OutBack));
        activeSequence.Append(rectTransform.DOScale(Vector3.one, duration * 0.30f).SetEase(Ease.OutQuad));
    }

    // The burst. numberToLeave > 0: the cell's win appears as the symbol goes, and stays (IsShowingNumber)
    // after the burst until FadeOutNumber or ResetCell (the reference video, 2026-12-22).
    internal void PlayExplodeAnimation(Sprite[] burstFrames, Action<CellView> onComplete, Sprite[] symbolFrames = null, double numberToLeave = 0)
    {
        KillActiveTweens();

        winAmountText.gameObject.SetActive(false);
        multiplierText.gameObject.SetActive(false);
        HideSpine();

        activeSequence = DOTween.Sequence();

        if (numberToLeave > 0)
        {
            winAmountText.text = FormatWinAmount(numberToLeave);
            winAmountText.rectTransform.anchoredPosition = Vector2.zero;
            winAmountText.transform.localScale = Vector3.zero;
            winAmountText.gameObject.SetActive(true);
            MarkRenderersDirty();
            activeSequence.Insert(0.12f, winAmountText.transform.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
        }


        // 1. Symbol pops up slightly, then shrinks to zero
        activeSequence.Append(symbolImage.transform.DOScale(1.25f, 0.08f).SetEase(Ease.OutQuad));
        activeSequence.Append(symbolImage.transform.DOScale(0f, 0.12f).SetEase(Ease.InBack));

        // 2. Play the glass shatter burst animation starting right as fruit reaches peak pop (0.08s delay)
        burstEffectImage.enabled = false;
        burstEffectImage.color = Color.white;
        burstEffectImage.transform.localScale = new Vector3(3f, 3f, 3f);

        if (burstFrames != null && burstFrames.Length > 0 && gameObject.activeInHierarchy)
        {
            burstEffectImage.sprite = burstFrames[0];
            activeBurstRoutine = StartCoroutine(CycleBurstFrames(burstFrames, 0.28f, 0.1f));
        }
        else
        {
            burstEffectImage.sprite = candyBurstSprite;
        }

        activeSequence.Join(burstEffectImage.DOFade(0f, 0.06f).SetDelay(0.30f).SetEase(Ease.InQuad));

        pendingCellComplete = onComplete;
        activeSequence.OnComplete(cachedOnExplodeComplete);
    }

    // The Bonus (the penguin) as it bursts: it doesn't break — it leaves for the tree (BonusTreeView
    // flies a penguin from here, over this cell), so the symbol goes at once. As PlayExplodeAnimation:
    // numberToLeave > 0 leaves the cell's win (IsShowingNumber), and onComplete is told at the end.
    internal void PlayLeave(Action<CellView> onComplete, double numberToLeave = 0)
    {
        KillActiveTweens();

        winAmountText.gameObject.SetActive(false);
        multiplierText.gameObject.SetActive(false);
        HideSpine();
        burstEffectImage.enabled = false;

        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        symbolImage.enabled = false;
        symbolImage.transform.localScale = Vector3.one;
        MarkRenderersDirty();

        activeSequence = DOTween.Sequence();
        if (numberToLeave > 0)
        {
            winAmountText.text = FormatWinAmount(numberToLeave);
            winAmountText.rectTransform.anchoredPosition = Vector2.zero;
            winAmountText.transform.localScale = Vector3.zero;
            winAmountText.gameObject.SetActive(true);
            MarkRenderersDirty();
            activeSequence.Insert(0.12f, winAmountText.transform.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
        }
        // As long as a burst, so the cell's end comes at the same time as the others'
        activeSequence.AppendInterval(0.3f);

        pendingCellComplete = onComplete;
        activeSequence.OnComplete(cachedOnExplodeComplete);
    }

    // The burst of a gem with frames (WinSequence.mp4): its break frames, from breakStart to the end,
    // once at fps on the symbol image scaled by frameScale; the cell's win appears underneath
    // (winAmountText is the cell's first child) a frame in, as the gem cracks, and the shards fly over
    // it. Then the symbol image goes. As PlayExplodeAnimation: the number stays (IsShowingNumber) until
    // FadeOutNumber or ResetCell, and onComplete is told at the end.
    internal void PlayBreakAnimation(Sprite[] frames, int breakStart, float fps, float frameScale, Action<CellView> onComplete, double numberToLeave = 0)
    {
        KillActiveTweens();

        winAmountText.gameObject.SetActive(false);
        multiplierText.gameObject.SetActive(false);
        HideSpine();
        burstEffectImage.enabled = false;

        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        symbolImage.enabled = true;
        symbolImage.transform.localScale = Vector3.one * frameScale;
        symbolImage.sprite = frames[breakStart];

        float rate = Mathf.Max(1f, fps);
        int count = frames.Length - breakStart;

        activeSequence = DOTween.Sequence();
        activeSequence.AppendInterval(count / rate);

        if (numberToLeave > 0)
        {
            winAmountText.text = FormatWinAmount(numberToLeave);
            winAmountText.rectTransform.anchoredPosition = Vector2.zero;
            winAmountText.transform.localScale = Vector3.zero;
            winAmountText.gameObject.SetActive(true);
            MarkRenderersDirty();
            activeSequence.Insert(1f / rate, winAmountText.transform.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
        }

        if (gameObject.activeInHierarchy) activeAnimRoutine = StartCoroutine(BreakFramesRoutine(frames, breakStart, count, rate));

        pendingCellComplete = onComplete;
        activeSequence.OnComplete(cachedOnExplodeComplete);
    }

    private IEnumerator BreakFramesRoutine(Sprite[] frames, int first, int count, float fps)
    {
        yield return PlayFrameRange(symbolImage, frames, first, count, fps, float.MaxValue);
        activeAnimRoutine = null;
    }

    internal void PlayFallAnimation(Vector2 targetAnchoredPos, float duration, Action onComplete, float delay = 0f, Sprite[] animFrames = null)
    {
        KillActiveTweens();
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        canvasGroup.alpha = 1f;
        symbolImage.enabled = true;
        if (baseSymbolSprite != null) symbolImage.sprite = baseSymbolSprite;
        burstEffectImage.enabled = false;
        burstEffectImage.color = Color.white;
        burstEffectImage.transform.localScale = Vector3.one;
        winAmountText.gameObject.SetActive(false);

        activeSequence = DOTween.Sequence();
        if (delay > 0) activeSequence.AppendInterval(delay);

        float fallDuration = duration * 0.74f;
        // High velocity downward fall with subtle vertical stretch (strictly upright, no tilt)
        activeSequence.Append(rectTransform.DOAnchorPos(targetAnchoredPos, fallDuration).SetEase(Ease.InQuad));
        activeSequence.Join(rectTransform.DOScale(new Vector3(0.95f, 1.06f, 1f), fallDuration * 0.65f).SetEase(Ease.InQuad));

        // Crisp vertical gummy squash on landing
        activeSequence.Append(rectTransform.DOScale(new Vector3(1.14f, 0.86f, 1f), 0.07f).SetEase(Ease.OutQuad));
        // Elastic rebound and settle
        activeSequence.Append(rectTransform.DOScale(new Vector3(0.98f, 1.02f, 1f), 0.06f).SetEase(Ease.InOutQuad));
        activeSequence.Append(rectTransform.DOScale(Vector3.one, 0.05f).SetEase(Ease.OutQuad));

        // Play the 3D frame animation during tumble fall
        if (animFrames != null && animFrames.Length > 0 && gameObject.activeInHierarchy)
        {
            activeAnimRoutine = StartCoroutine(CycleFrames(animFrames, fallDuration, baseSymbolSprite, delay));
        }

        if (onComplete != null)
        {
            pendingComplete = onComplete;
            activeSequence.OnComplete(cachedOnComplete);
        }
    }

    internal void PlayDropInAnimation(Vector2 targetAnchoredPos, float delay, float duration, Action onComplete, Sprite[] animFrames = null, Action onImpact = null)
    {
        KillActiveTweens();
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        canvasGroup.alpha = 1f;
        symbolImage.enabled = true;
        if (baseSymbolSprite != null) symbolImage.sprite = baseSymbolSprite;
        burstEffectImage.enabled = false;
        burstEffectImage.color = Color.white;
        burstEffectImage.transform.localScale = Vector3.one;
        winAmountText.gameObject.SetActive(false);

        activeSequence = DOTween.Sequence();
        if (delay > 0) activeSequence.AppendInterval(delay);

        // 1. Initial fall with vertical acceleration and subtle vertical jelly stretch (strictly upright track alignment)
        float fallDuration = duration * 0.74f;
        activeSequence.Append(rectTransform.DOAnchorPos(targetAnchoredPos, fallDuration).SetEase(Ease.InQuad));
        activeSequence.Join(rectTransform.DOScale(new Vector3(0.92f, 1.10f, 1f), fallDuration * 0.65f).SetEase(Ease.InQuad));

        if (onImpact != null)
        {
            pendingImpact = onImpact;
            activeSequence.AppendCallback(cachedOnImpact);
        }

        // 2. Pure vertical gummy squash on impact (no rotation / tilting)
        activeSequence.Append(rectTransform.DOScale(new Vector3(1.16f, 0.84f, 1f), 0.07f).SetEase(Ease.OutQuad));

        // 3. Elastic rebound bounce
        activeSequence.Append(rectTransform.DOScale(new Vector3(0.96f, 1.04f, 1f), 0.07f).SetEase(Ease.InOutQuad));

        // 4. Settle back to upright rest state
        activeSequence.Append(rectTransform.DOScale(Vector3.one, 0.06f).SetEase(Ease.OutQuad));

        // 5. Play the 3D frame animation while dropping
        if (animFrames != null && animFrames.Length > 0 && gameObject.activeInHierarchy)
        {
            activeAnimRoutine = StartCoroutine(CycleFrames(animFrames, fallDuration, baseSymbolSprite, delay));
        }

        if (onComplete != null)
        {
            pendingComplete = onComplete;
            activeSequence.OnComplete(cachedOnComplete);
        }
    }

    internal void PlayClearDropAnimation(float delay, float duration, Action<CellView> onComplete)
    {
        KillActiveTweens();
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        activeSequence = DOTween.Sequence();
        if (delay > 0) activeSequence.AppendInterval(delay);

        // Plunge cleanly down past the bottom mask boundary with acceleration
        float targetY = rectTransform.anchoredPosition.y - 1100f;
        activeSequence.Append(rectTransform.DOAnchorPosY(targetY, duration).SetEase(Ease.InQuad));
        activeSequence.Join(rectTransform.DOScale(new Vector3(0.90f, 1.12f, 1f), duration * 0.7f).SetEase(Ease.InQuad));
        if (onComplete != null)
        {
            pendingCellComplete = onComplete;
            activeSequence.OnComplete(cachedOnClearComplete);
        }
    }

    private IEnumerator CycleFrames(Sprite[] frames, float duration, Sprite defaultSprite = null, float startDelay = 0f)
    {
        if (frames == null || frames.Length == 0) yield break;

        float delayElapsed = 0f;
        while (delayElapsed < startDelay)
        {
            yield return null;
            delayElapsed += Time.deltaTime;
        }

        float elapsed = 0f;
        // Constant, smooth 24 FPS symbol playback rate.
        // Never hyper-accelerate symbol frames when reel drop / tumble is fast.
        const float SYMBOL_ANIM_FPS = 24f;
        float frameRate = 1f / SYMBOL_ANIM_FPS;
        float frameTimer = 0f;
        int index = 0;
        int lastSpriteIndex = -1;

        while (elapsed < duration)
        {
            int frameIndex = index % frames.Length;
            if (frameIndex != lastSpriteIndex && symbolImage != null)
            {
                symbolImage.sprite = frames[frameIndex];
                lastSpriteIndex = frameIndex;
            }

            yield return null;
            elapsed += Time.deltaTime;
            frameTimer += Time.deltaTime;

            if (frameTimer >= frameRate)
            {
                int advance = Mathf.Max(1, Mathf.FloorToInt(frameTimer / frameRate));
                index += advance;
                frameTimer -= advance * frameRate;
            }
        }

        if (symbolImage != null)
        {
            symbolImage.sprite = defaultSprite != null ? defaultSprite : baseSymbolSprite;
        }
        activeAnimRoutine = null;
    }

    private IEnumerator CycleBurstFrames(Sprite[] frames, float duration, float delay = 0f)
    {
        if (frames == null || frames.Length == 0) yield break;

        float delayElapsed = 0f;
        while (delayElapsed < delay)
        {
            yield return null;
            delayElapsed += Time.deltaTime;
        }

        if (burstEffectImage != null)
        {
            burstEffectImage.enabled = true;
        }

        yield return PlayFramesOnce(burstEffectImage, frames, BurstFps, duration);
        activeBurstRoutine = null;
    }

    /// <summary>
    /// Plays a sprite sequence once at a fixed FPS driven by elapsed time, so it takes the same
    /// time on slow and fast devices (frames are skipped instead of the animation slowing down).
    /// </summary>
    internal static IEnumerator PlayFramesOnce(Image target, Sprite[] frames, float fps, float maxDuration)
    {
        return PlayFrameRange(target, frames, 0, frames.Length, fps, maxDuration);
    }

    // The same for count frames from first (the gems' glow, then their break, are one sequence).
    private static IEnumerator PlayFrameRange(Image target, Sprite[] frames, int first, int count, float fps, float maxDuration)
    {
        count = Mathf.Min(count, frames.Length - first);
        if (count <= 0 || fps <= 0f) yield break;

        float total = Mathf.Min(count / fps, maxDuration);
        int lastFrame = Mathf.Min(count, Mathf.CeilToInt(total * fps)) - 1;
        int shown = -1;
        float elapsed = 0f;

        while (elapsed < total)
        {
            int index = Mathf.Min((int)(elapsed * fps), lastFrame);
            if (index != shown && target != null)
            {
                target.sprite = frames[first + index];
                shown = index;
            }
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (shown != lastFrame && target != null) target.sprite = frames[first + lastFrame];
    }

    // A burst cell still showing its win.
    internal bool IsShowingNumber => winAmountText != null && winAmountText.gameObject.activeSelf && currentSymbol >= 0;

    // The screen's end: the number left on the cell fades, then the slot is reset. 0: at once.
    internal void FadeOutNumber(float duration)
    {
        KillActiveTweens();
        if (duration <= 0f || !gameObject.activeInHierarchy)
        {
            ResetCell();
            return;
        }

        activeSequence = DOTween.Sequence();
        activeSequence.Append(canvasGroup.DOFade(0f, duration).SetEase(Ease.InQuad));
        activeSequence.OnComplete(cachedResetCell);
    }

    internal void ResetCell()
    {
        KillActiveTweens();
        HideSpine();
        currentSymbol = -1;
        baseSymbolSprite = null;
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
        symbolImage.sprite = null;
        symbolImage.enabled = false;
        symbolImage.transform.localScale = Vector3.one;
        multiplierText.gameObject.SetActive(false);
        winAmountText.gameObject.SetActive(false);
        burstEffectImage.enabled = false;
        burstEffectImage.color = Color.white;
        burstEffectImage.transform.localScale = Vector3.one;
    }

    internal void CompleteAnimation()
    {
        HideSpine();
        StopGlow();
        StopShake();
        if (activeAnimRoutine != null)
        {
            StopCoroutine(activeAnimRoutine);
            activeAnimRoutine = null;
        }
        if (activeBurstRoutine != null)
        {
            StopCoroutine(activeBurstRoutine);
            activeBurstRoutine = null;
        }
        burstEffectImage.enabled = false;
        if (activeSequence != null && activeSequence.IsActive())
        {
            activeSequence.Kill();
            activeSequence = null;
        }
        if (baseSymbolSprite != null) symbolImage.sprite = baseSymbolSprite;
        symbolImage.enabled = true;
        symbolImage.transform.localScale = Vector3.one;
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        canvasGroup.alpha = 1f;
    }

    private void KillActiveTweens()
    {
        StopGlow();
        StopShake();
        pendingComplete = null;
        pendingImpact = null;
        pendingCellComplete = null;

        if (activeAnimRoutine != null)
        {
            StopCoroutine(activeAnimRoutine);
            activeAnimRoutine = null;
        }

        if (activeBurstRoutine != null)
        {
            StopCoroutine(activeBurstRoutine);
            activeBurstRoutine = null;
        }

        if (activeSequence != null && activeSequence.IsActive()) activeSequence.Kill();
        activeSequence = null;

        if (multiplierText != null) multiplierText.transform.DOKill();
        if (winAmountText != null) winAmountText.transform.DOKill();
        if (burstEffectImage != null) burstEffectImage.DOKill();
        if (rectTransform != null) rectTransform.DOKill();
        if (canvasGroup != null) canvasGroup.DOKill();
    }

    internal void SetClipRect(Rect rect, bool enabled)
    {
        isClippingActive = enabled;
        currentClipRect = rect;

        if (!enabled)
        {
            if (isRendererDirty)
            {
                RefreshRenderers();
            }

            for (int i = 0; i < cachedRenderers.Count; i++)
            {
                var cr = cachedRenderers[i];
                if (cr != null) cr.DisableRectClipping();
            }
        }
        else
        {
            if (isRendererDirty && Time.frameCount > textAssignedFrame)
            {
                RefreshRenderers();
            }

            for (int i = 0; i < cachedRenderers.Count; i++)
            {
                var cr = cachedRenderers[i];
                if (cr != null) cr.EnableRectClipping(rect);
            }
        }
    }

    internal void RefreshClipIfDirty()
    {
        if (!isRendererDirty) return;
        if (Time.frameCount <= textAssignedFrame) return;

        RefreshRenderers();
        if (isClippingActive)
        {
            for (int i = 0; i < cachedRenderers.Count; i++)
            {
                var cr = cachedRenderers[i];
                if (cr != null) cr.EnableRectClipping(currentClipRect);
            }
        }
    }

    private void RefreshRenderers()
    {
        cachedRenderers.Clear();
        GetComponentsInChildren(true, cachedRenderers);
        isRendererDirty = false;
    }

    private void MarkRenderersDirty()
    {
        isRendererDirty = true;
        textAssignedFrame = Time.frameCount;
    }

    private void OnDisable()
    {
        KillActiveTweens();
    }

    private void OnDestroy()
    {
        KillActiveTweens();
        SetClipRect(Rect.zero, false);
        cachedRenderers.Clear();
    }
}
