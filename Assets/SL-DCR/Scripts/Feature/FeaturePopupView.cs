using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Diamond Crush's free-games screens (FreeGames.md; the free-games reference, measured frame by frame
// 2026-12-24). The class keeps AT's name (its file is the owner's); AT's popups are gone.
//
//  - The board's wash: a copy of the board's frame image over the board at washAlpha (~0.65), so the
//    gems sink into the board's own background while the frame itself looks unchanged.
//  - "N / Free Games Awarded": with the wash, it grows from tiny to full at an even speed (~0.22 s),
//    holds (~3.5 s), then shrinks away (~0.2 s) as the wash goes. The count is text; "Free Games
//    Awarded" is an image (owner, 2026-12-24; no art yet: hidden while it has no sprite).
//  - The left board ("N FREE SPINS REMAINING"): fades in once the awarded text is up (~0.3 s), shows
//    the count, fades out at the hand-back (~0.4 s). Its art is a placeholder (DCRFreeGames: the box
//    with its text and a "0" baked in; BoardSetup covers the "0" and puts the count over it) until the
//    box and the text come as separate art.
//  - "You Are / Awesome! / total / Total Win": with the wash, it grows from tiny to full (~0.4 s) and
//    stays up until TAKE, then fades out with the wash and the left board (~0.4 s).
//
// The texts are the reference's look as placeholders until the art comes (measured 2026-12-24): one
// font built from sourceFont (Liberation Sans, made heavier by pushing each face out), a coloured face
// (with a gradient where the reference has one), a dark outline, then a gap and a thin cyan ring. The
// ring is a second copy of the text behind it, drawing an outline (TextMeshPro's one material can't
// leave a gap between two outlines) and a faint shade inside it that shows only in the gap. Sizes are in canvas units at the text's own size.
//
// A view only: GameManager calls in and is called back. Every reference is optional — anything
// unwired is skipped and its callback still runs, so a round never stalls on it.
public class FeaturePopupView : MonoBehaviour
{
    // One text's look. Public only so the Inspector can show it. Sizes in canvas units.
    [Serializable]
    public class TextLook
    {
        public TMP_Text text;
        [Tooltip("The face colour at the top of the letters.")]
        public Color faceTop = Color.white;
        [Tooltip("The face colour at the bottom of the letters (the same as the top: no gradient).")]
        public Color faceBottom = Color.white;
        public Color outline = Color.black;
        public float fontSize = 100f;
        public float characterSpacing;
        public float wordSpacing;
        [Tooltip("How far the face is pushed out past the letters (makes them heavier).")]
        public float faceGrow;
        [Tooltip("The outline's width, past the face.")]
        public float outlineSize;
        [Tooltip("The gap between the outline and the cyan ring (0: the ring touches the outline).")]
        public float ringGap;
        [Tooltip("The cyan ring's width (0: no ring).")]
        public float ringSize;

        // The copy behind the text that draws the ring (made at play).
        [NonSerialized] internal TMP_Text ring;
    }

    [Header("The Board's Wash")]
    [Tooltip("A copy of the board's frame image (SlotShed's), over the board; its alpha is the wash.")]
    [SerializeField] private Image boardWash;
    [Tooltip("The wash at its full (reference: ~0.65).")]
    [SerializeField] private float washAlpha = 0.65f;
    [SerializeField] private float washInTime = 0.15f;
    [SerializeField] private float washOutTime = 0.15f;

    [Header("N / Free Games Awarded")]
    [Tooltip("The count's and the label's parent: scaled from tiny to full and back.")]
    [SerializeField] private RectTransform awardedGroup;
    [SerializeField] private TextLook gamesCount = new TextLook
    {
        faceTop = new Color32(251, 252, 45, 255), faceBottom = new Color32(251, 252, 45, 255),
        outline = new Color32(185, 28, 10, 255), fontSize = 196f,
        faceGrow = 6f, outlineSize = 16f, ringGap = 11.5f, ringSize = 11f
    };
    [Tooltip("The \"Free Games Awarded\" art, under the count. Hidden while it has no sprite.")]
    [SerializeField] private Image gamesLabelImage;
    [Tooltip("The size it grows from and shrinks to, against its own.")]
    [SerializeField] private float awardedTinyScale = 0.05f;
    [SerializeField] private float awardedGrowTime = 0.22f;
    [SerializeField] private float awardedHold = 3.5f;
    [SerializeField] private float awardedShrinkTime = 0.2f;

    [Header("The Left Board (N FREE SPINS REMAINING)")]
    [Tooltip("The board's CanvasGroup (RemainingSpinDisplay): faded in and out.")]
    [SerializeField] private CanvasGroup remainingBoard;
    [Tooltip("The count, over the placeholder art's baked-in \"0\" (yellow, a thin black outline, no ring).")]
    [SerializeField] private TextLook boardCount = new TextLook
    {
        faceTop = new Color32(255, 246, 25, 255), faceBottom = new Color32(255, 200, 0, 255),
        outline = new Color32(0, 0, 0, 255), fontSize = 100f,
        faceGrow = 3f, outlineSize = 3f
    };
    [SerializeField] private float remainingFadeInTime = 0.3f;

    [Header("You Are Awesome! / Total Win")]
    [Tooltip("The four lines' parent: scaled from tiny to full; its CanvasGroup fades it out.")]
    [SerializeField] private RectTransform totalGroup;
    [SerializeField] private CanvasGroup totalCanvas;
    [SerializeField] private TextLook endYouAre = new TextLook
    {
        faceTop = new Color32(170, 255, 170, 255), faceBottom = new Color32(52, 254, 51, 255),
        outline = new Color32(10, 130, 60, 255), fontSize = 100f, characterSpacing = 2f,
        faceGrow = 3f, outlineSize = 6f, ringGap = 5f, ringSize = 6f
    };
    [SerializeField] private TextLook endAwesome = new TextLook
    {
        faceTop = new Color32(246, 222, 98, 255), faceBottom = new Color32(255, 234, 100, 255),
        outline = new Color32(205, 35, 10, 255), fontSize = 121f, characterSpacing = 2f,
        faceGrow = 3.7f, outlineSize = 6.8f, ringGap = 4.8f, ringSize = 6f
    };
    [SerializeField] private TextLook endAmount = new TextLook
    {
        faceTop = new Color32(254, 252, 45, 255), faceBottom = new Color32(254, 252, 45, 255),
        outline = new Color32(170, 30, 0, 255), fontSize = 114f, characterSpacing = 24f,
        faceGrow = 3.5f, outlineSize = 9.5f, ringGap = 10f, ringSize = 10f
    };
    [SerializeField] private TextLook endTotalWin = new TextLook
    {
        faceTop = new Color32(168, 253, 164, 255), faceBottom = new Color32(168, 253, 164, 255),
        outline = new Color32(7, 140, 56, 255), fontSize = 131f,
        faceGrow = 4f, outlineSize = 6f, ringGap = 1f, ringSize = 6f
    };
    [SerializeField] private float totalTinyScale = 0.05f;
    [SerializeField] private float totalGrowTime = 0.4f;
    [Tooltip("The hand-back: the total, the wash and the left board fading out together.")]
    [SerializeField] private float handBackFadeTime = 0.4f;

    [Header("The Texts' Look (placeholders)")]
    [Tooltip("The font the texts are built from (Liberation Sans, set by BoardSetup). Empty: each text keeps its own font.")]
    [SerializeField] private Font sourceFont;
    [SerializeField] private Color ringColor = new Color32(85, 215, 248, 255);
    [Tooltip("How soft the ring's edges are (canvas units; the reference's are nearly sharp).")]
    [SerializeField] private float ringEdgeSoftness = 0.5f;
    [Tooltip("A faint shade in the gap between the outline and the ring (the reference's gap is a darker blue than the board); alpha 0: none.")]
    [SerializeField] private Color gapShade = new Color(20f / 255f, 120f / 255f, 200f / 255f, 0.3f);

    private const string FontCharacters = "0123456789.,+-!? ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    // The built font: sampled at 90 with 40 of padding, so the widest look (the outline, the gap and
    // the ring past a pushed-out face) stays inside what the font's distance field holds.
    private const int FontSamplingSize = 90;
    private const int FontPadding = 40;

    private readonly List<Tween> tweens = new List<Tween>();
    private readonly List<Material> materials = new List<Material>();
    private TMP_FontAsset builtFont;
    private bool styled;

    #region Called by GameManager

    // Everything hidden, nothing running (init).
    internal void HideImmediate()
    {
        KillTweens();
        SetWash(0f);
        if (awardedGroup != null) awardedGroup.gameObject.SetActive(false);
        if (totalGroup != null) totalGroup.gameObject.SetActive(false);
        if (remainingBoard != null)
        {
            remainingBoard.alpha = 0f;
            remainingBoard.gameObject.SetActive(false);
        }
    }

    // "N / Free Games Awarded" with the wash: grows in, holds, shrinks away as the wash goes. onUp runs
    // as it reaches its full size (the trigger fades the left board in then), onClosed once it has gone.
    internal void ShowGamesAwarded(int games, Action onUp, Action onClosed, bool playAwardSound)
    {
        StyleTexts();
        if (awardedGroup == null)
        {
            onUp?.Invoke();
            onClosed?.Invoke();
            return;
        }

        SetText(gamesCount, Mathf.Max(0, games).ToString());
        if (gamesLabelImage != null)
        {
            gamesLabelImage.enabled = gamesLabelImage.sprite != null;
            gamesLabelImage.raycastTarget = false;
        }
        awardedGroup.DOKill();
        awardedGroup.localScale = Vector3.one * awardedTinyScale;
        awardedGroup.gameObject.SetActive(true);
        if (playAwardSound) AudioManager.Instance?.PlayFreeGamesAwarded();
        FadeWash(washAlpha, washInTime);

        Sequence sequence = DOTween.Sequence()
            .Append(awardedGroup.DOScale(1f, awardedGrowTime).SetEase(Ease.Linear))
            .AppendCallback(() => onUp?.Invoke())
            .AppendInterval(Mathf.Max(0f, awardedHold))
            .AppendCallback(() => FadeWash(0f, washOutTime))
            .Append(awardedGroup.DOScale(awardedTinyScale, awardedShrinkTime).SetEase(Ease.Linear))
            .OnComplete(() =>
            {
                awardedGroup.gameObject.SetActive(false);
                awardedGroup.localScale = Vector3.one;
                onClosed?.Invoke();
            });
        tweens.Add(sequence);
    }

    // The left board fades in (if it isn't up yet) showing this count.
    internal void ShowRemainingBoard(int remaining)
    {
        StyleTexts();
        SetRemaining(remaining);
        if (remainingBoard == null || (remainingBoard.gameObject.activeSelf && remainingBoard.alpha > 0.99f)) return;

        remainingBoard.DOKill();
        if (!remainingBoard.gameObject.activeSelf) remainingBoard.alpha = 0f;
        remainingBoard.gameObject.SetActive(true);
        tweens.Add(remainingBoard.DOFade(1f, remainingFadeInTime).SetEase(Ease.Linear));
    }

    // The left board's count, as it is.
    internal void SetRemaining(int remaining)
    {
        SetText(boardCount, Mathf.Max(0, remaining).ToString());
    }

    // "You Are / Awesome! / total / Total Win" with the wash: grows in; onUp runs at its full size. It
    // stays up until HandBack.
    internal void ShowTotal(double total, Action onUp)
    {
        StyleTexts();
        if (totalGroup == null)
        {
            onUp?.Invoke();
            return;
        }

        SetText(endAmount, total.ToString(SpriteTextFormatter.MoneyFormat));
        totalGroup.DOKill();
        if (totalCanvas != null)
        {
            totalCanvas.DOKill();
            totalCanvas.alpha = 1f;
        }
        totalGroup.localScale = Vector3.one * totalTinyScale;
        totalGroup.gameObject.SetActive(true);
        AudioManager.Instance?.PlayTotalWin();
        FadeWash(washAlpha, washInTime);

        tweens.Add(totalGroup.DOScale(1f, totalGrowTime).SetEase(Ease.Linear).OnComplete(() => onUp?.Invoke()));
    }

    // TAKE: the total, the wash and the left board fade out together; onGone once they have.
    internal void HandBack(Action onGone = null)
    {
        KillTweens();
        float time = handBackFadeTime;
        FadeWash(0f, time);

        if (totalGroup != null && totalGroup.gameObject.activeSelf)
        {
            if (totalCanvas != null) tweens.Add(totalCanvas.DOFade(0f, time).SetEase(Ease.Linear));
            else totalGroup.gameObject.SetActive(false);
        }
        if (remainingBoard != null && remainingBoard.gameObject.activeSelf)
        {
            tweens.Add(remainingBoard.DOFade(0f, time).SetEase(Ease.Linear));
        }

        tweens.Add(DOVirtual.DelayedCall(time, () =>
        {
            if (totalGroup != null) totalGroup.gameObject.SetActive(false);
            if (remainingBoard != null) remainingBoard.gameObject.SetActive(false);
            onGone?.Invoke();
        }, false));
    }

    #endregion

    #region The wash

    private void FadeWash(float alpha, float time)
    {
        if (boardWash == null) return;
        boardWash.DOKill();
        if (alpha > 0f) boardWash.gameObject.SetActive(true);
        if (time <= 0f)
        {
            SetWash(alpha);
            return;
        }
        Tween fade = boardWash.DOFade(alpha, time).SetEase(Ease.Linear);
        if (alpha <= 0f) fade.OnComplete(() => boardWash.gameObject.SetActive(false));
        tweens.Add(fade);
    }

    private void SetWash(float alpha)
    {
        if (boardWash == null) return;
        Color c = boardWash.color;
        c.a = alpha;
        boardWash.color = c;
        boardWash.raycastTarget = false;
        boardWash.gameObject.SetActive(alpha > 0f);
    }

    #endregion

    #region The texts' look

    // Once, before the first show: the font built from sourceFont, and each text's face, size,
    // spacing and materials (its ring copy made behind it).
    private void StyleTexts()
    {
        if (styled) return;
        styled = true;

        if (sourceFont != null)
        {
            builtFont = TMP_FontAsset.CreateFontAsset(sourceFont, FontSamplingSize, FontPadding, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 1024);
            if (builtFont != null)
            {
                builtFont.name = sourceFont.name + " (free games)";
                builtFont.TryAddCharacters(FontCharacters);
            }
            else
            {
                Debug.LogWarning($"[FeaturePopupView] Couldn't build the texts' font from '{sourceFont.name}' (its import needs Include Font Data); the texts keep their own.");
            }
        }

        Style(gamesCount);
        Style(boardCount);
        Style(endYouAre);
        Style(endAwesome);
        Style(endAmount);
        Style(endTotalWin);
    }

    private void Style(TextLook look)
    {
        if (look == null || look.text == null) return;
        TMP_Text text = look.text;

        TMP_FontAsset font = builtFont != null ? builtFont : text.font;
        if (font == null || font.material == null) return;
        if (text.font != font) text.font = font;

        float unitsPerField = UnitsPerField(font, look.fontSize);
        float grow = Mathf.Max(0f, look.faceGrow);
        float outline = Mathf.Max(0f, look.outlineSize);
        text.fontSharedMaterial = MakeMaterial(font, text.name + " (face)", grow, outline, look.outline, 0f, Color.white, unitsPerField);
        ApplyLayout(text, look);
        text.color = Color.white;
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(look.faceTop, look.faceTop, look.faceBottom, look.faceBottom);

        if (look.ringSize <= 0f) return;
        TMP_Text ring = look.ring != null ? look.ring : MakeRingCopy(text);
        look.ring = ring;
        ring.font = font;
        ring.fontSharedMaterial = MakeMaterial(font, text.name + " (ring)", grow + outline + Mathf.Max(0f, look.ringGap),
            look.ringSize, ringColor, Mathf.Max(0f, ringEdgeSoftness), gapShade, unitsPerField);
        ApplyLayout(ring, look);
        ring.color = Color.white;
        ring.enableVertexGradient = false;
        ring.text = text.text;
    }

    // The size, spacing and settings a text and its ring copy share.
    private static void ApplyLayout(TMP_Text text, TextLook look)
    {
        text.spriteAsset = null;
        text.enableAutoSizing = false;
        text.fontSize = look.fontSize;
        text.characterSpacing = look.characterSpacing;
        text.wordSpacing = look.wordSpacing;
        text.fontStyle = FontStyles.Normal;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
    }

    // A text with only the ring (and the gap's shade), as the text's sibling just before it (so drawn behind it), on
    // the same rect.
    private static TMP_Text MakeRingCopy(TMP_Text text)
    {
        RectTransform source = text.rectTransform;
        var go = new GameObject(text.name + " (ring)", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(source.parent, false);
        rt.SetSiblingIndex(source.GetSiblingIndex());
        rt.anchorMin = source.anchorMin;
        rt.anchorMax = source.anchorMax;
        rt.pivot = source.pivot;
        rt.anchoredPosition = source.anchoredPosition;
        rt.sizeDelta = source.sizeDelta;
        rt.localRotation = source.localRotation;
        rt.localScale = source.localScale;

        TextMeshProUGUI ring = go.AddComponent<TextMeshProUGUI>();
        ring.alignment = text.alignment;
        ring.overflowMode = text.overflowMode;
        ring.margin = text.margin;
        ring.lineSpacing = text.lineSpacing;
        return ring;
    }

    // Keeps a ring copy showing what its text shows.
    private static void SetText(TextLook look, string value)
    {
        if (look == null) return;
        if (look.text != null) look.text.text = value;
        if (look.ring != null) look.ring.text = value;
    }

    // Canvas units per unit of the font's distance field, at this size (the field spans twice the
    // font's padding, in its sampled pixels).
    private static float UnitsPerField(TMP_FontAsset font, float fontSize)
    {
        float sampled = font.faceInfo.pointSize > 0 ? font.faceInfo.pointSize : FontSamplingSize;
        float padding = font.atlasPadding > 0 ? font.atlasPadding : FontPadding;
        return Mathf.Max(0.01f, 2f * padding * fontSize / sampled);
    }

    // One material: the face pushed out by grow in faceColour, then a band of width band in
    // bandColour past it (canvas units). For the ring the face is the gap's shade (the text in front
    // covers all of it but the gap). No file is made: TextMeshPro's
    // "LiberationSans SDF - Outline" in Resources keeps the outline shader variant in the build.
    private Material MakeMaterial(TMP_FontAsset font, string name, float grow, float band, Color bandColour, float softness, Color faceColour, float unitsPerField)
    {
        var material = new Material(font.material) { name = name };

        // TextMeshPro scales every effect by (G - 1) / G (G the gradient scale) while their sum stays
        // within 1; undone here so the sizes come out as asked.
        float gradientScale = material.HasProperty(ShaderUtilities.ID_GradientScale) ? material.GetFloat(ShaderUtilities.ID_GradientScale) : FontPadding + 1f;
        float ratio = gradientScale > 1f ? (gradientScale - 1f) / gradientScale : 1f;
        float toField = 1f / (unitsPerField * ratio);
        float outlineWidth = band * toField;
        float dilate = (2f * grow + band) * toField;
        float soft = softness * toField;

        float weight = 0f;
        if (material.HasProperty(ShaderUtilities.ID_WeightNormal)) weight = Mathf.Max(material.GetFloat(ShaderUtilities.ID_WeightNormal), material.GetFloat(ShaderUtilities.ID_WeightBold)) / 4f;
        if (weight + dilate + outlineWidth + soft > 1f)
        {
            Debug.LogWarning($"[FeaturePopupView] '{name}' reaches past what the font holds; it will come out thinner than asked (lower the sizes or raise FontPadding).");
        }

        material.EnableKeyword(ShaderUtilities.Keyword_Outline);
        material.DisableKeyword(ShaderUtilities.Keyword_Underlay);
        material.SetColor(ShaderUtilities.ID_FaceColor, faceColour);
        material.SetColor(ShaderUtilities.ID_OutlineColor, bandColour);
        material.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
        material.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
        material.SetFloat(ShaderUtilities.ID_OutlineSoftness, soft);
        ShaderUtilities.GetPadding(material, false, false);
        materials.Add(material);
        return material;
    }

    #endregion

    // Killed without completing, so no callback of an interrupted screen ever fires.
    private void KillTweens()
    {
        foreach (Tween tween in tweens) tween?.Kill();
        tweens.Clear();
        if (awardedGroup != null) awardedGroup.DOKill();
        if (totalGroup != null) totalGroup.DOKill();
        if (totalCanvas != null) totalCanvas.DOKill();
        if (remainingBoard != null) remainingBoard.DOKill();
        if (boardWash != null) boardWash.DOKill();
    }

    private void OnDestroy()
    {
        KillTweens();
        foreach (Material material in materials) if (material != null) Destroy(material);
        materials.Clear();
    }
}
