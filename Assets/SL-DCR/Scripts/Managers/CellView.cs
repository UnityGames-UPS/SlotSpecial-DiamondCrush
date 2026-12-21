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

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        symbolImage.raycastTarget = false;
        burstEffectImage.raycastTarget = false;
        winAmountText.textWrappingMode = TextWrappingModes.NoWrap;
        winAmountText.raycastTarget = false;
        multiplierText.textWrappingMode = TextWrappingModes.NoWrap;
        multiplierText.raycastTarget = false;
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

    // A wild of a same-type pair turning into the Persisting Wild where it stands.
    internal void PlayTransformAnimation(int symbol, Sprite sprite, float duration)
    {
        Setup(symbol, sprite);

        activeSequence = DOTween.Sequence();
        activeSequence.Append(rectTransform.DOScale(0.7f, duration * 0.35f).SetEase(Ease.InQuad));
        activeSequence.Append(rectTransform.DOScale(1.15f, duration * 0.35f).SetEase(Ease.OutBack));
        activeSequence.Append(rectTransform.DOScale(Vector3.one, duration * 0.30f).SetEase(Ease.OutQuad));
    }

    internal void PlayExplodeAnimation(Sprite[] burstFrames, Action<CellView> onComplete, Sprite[] symbolFrames = null)
    {
        KillActiveTweens();

        winAmountText.gameObject.SetActive(false);
        multiplierText.gameObject.SetActive(false);
        HideSpine();

        activeSequence = DOTween.Sequence();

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
    private IEnumerator PlayFramesOnce(Image target, Sprite[] frames, float fps, float maxDuration)
    {
        float total = Mathf.Min(frames.Length / fps, maxDuration);
        int lastFrame = Mathf.Min(frames.Length, Mathf.CeilToInt(total * fps)) - 1;
        int shown = -1;
        float elapsed = 0f;

        while (elapsed < total)
        {
            int index = Mathf.Min((int)(elapsed * fps), lastFrame);
            if (index != shown && target != null)
            {
                target.sprite = frames[index];
                shown = index;
            }
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (shown != lastFrame && target != null) target.sprite = frames[lastFrame];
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
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        canvasGroup.alpha = 1f;
    }

    private void KillActiveTweens()
    {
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
