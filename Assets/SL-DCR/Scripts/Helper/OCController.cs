using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using System.Collections.Generic;

public class OCController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private OrientationChange orientationChange;
    [SerializeField] private CanvasScaler canvasScaler;
    [SerializeField] private Transform slotObject;
    [SerializeField] private List<RectTransform> resizedObjects = new List<RectTransform>();

    [Header("Panel Toggle Settings")]
    [SerializeField] private GameObject landscapePanelObject;
    [SerializeField] private GameObject portraitPanelObject;

    [Header("Background Toggle Settings")]
    [SerializeField] private GameObject landscapeBackground;
    [SerializeField] private GameObject portraitBackground;

    [Header("Canvas Scaler Resolutions")]
    [SerializeField] private Vector2 landscapeReferenceResolution = new Vector2(1920f, 1080f);
    [SerializeField] private Vector2 portraitReferenceResolution = new Vector2(1080f, 1920f);

    [Header("Resized Object Dimensions")]
    [SerializeField] private Vector2 landscapeResizedObjectSize = new Vector2(1920f, 1080f);
    [SerializeField] private Vector2 portraitResizedObjectSize = new Vector2(1080f, 1920f);

    [Header("Slot Object Settings")]
    [SerializeField] private Vector3 landscapeSlotScale = Vector3.one;
    [SerializeField] private Vector3 portraitSlotScale = new Vector3(0.73f, 0.73f, 0.73f);
    [SerializeField] private Vector3 landscapeSlotPosition = Vector3.zero;
    [SerializeField] private Vector3 portraitSlotPosition = new Vector3(0f, -150f, 0f);

    [Header("Logo Object Settings")]
    [SerializeField] private RectTransform logoObject;
    [SerializeField] private Vector3 landscapeLogoScale = Vector3.one;
    [SerializeField] private Vector3 portraitLogoScale = new Vector3(1.27f, 1.27f, 1.27f);
    [SerializeField] private Vector2 landscapeLogoPosition = new Vector2(0f, 355f);
    [SerializeField] private Vector2 portraitLogoPosition = new Vector2(0f, 500f);

    [Header("Charcter Object Settings")]
    [SerializeField] private RectTransform charObj;
    [SerializeField] private Vector3 landscapeCharScale = Vector3.one;
    [SerializeField] private Vector3 portraitCharScale = new Vector3(1.27f, 1.27f, 1.27f);
    [SerializeField] private Vector2 landscapeCharPosition = new Vector2(0f, 355f);
    [SerializeField] private Vector2 portraitCharPosition = new Vector2(0f, 500f);


    [Header("Animation Settings")]
    [SerializeField] private float transitionDuration = 0.2f;

    private List<Tween> activeTweens = new List<Tween>();

    private void Awake()
    {
        if (orientationChange == null)
        {
            orientationChange = GetComponent<OrientationChange>();
            if (orientationChange == null)
            {
                orientationChange = Object.FindFirstObjectByType<OrientationChange>();
            }
        }
        if (canvasScaler == null && orientationChange != null)
        {
            canvasScaler = orientationChange.GetComponent<CanvasScaler>();
        }
    }

    private void OnEnable()
    {
        OrientationChange.OnOrientationChanged += HandleOrientationChange;
        if (orientationChange != null)
        {
            orientationChange.OnOrientationChangedInstance += HandleOrientationChange;
        }
    }

    private void OnDisable()
    {
        OrientationChange.OnOrientationChanged -= HandleOrientationChange;
        if (orientationChange != null)
        {
            orientationChange.OnOrientationChangedInstance -= HandleOrientationChange;
        }
    }

    private void HandleOrientationChange(OrientationChange.OrientationMode mode, int width, int height)
    {
        KillActiveTweens();

        bool isMobilePortrait = (mode == OrientationChange.OrientationMode.MobilePortrait);

        // 1. Toggle Landscape vs Portrait Panel Objects
        if (landscapePanelObject != null)
        {
            landscapePanelObject.SetActive(!isMobilePortrait);
        }
        if (portraitPanelObject != null)
        {
            portraitPanelObject.SetActive(isMobilePortrait);
        }

        // The shared square background stays active in both orientations.
        // landscapeBackground.SetActive(!isMobilePortrait);
        // portraitBackground.SetActive(isMobilePortrait);

        // 3. Update Canvas Scaler Reference Resolution
        if (canvasScaler != null)
        {
            Vector2 targetRefRes = isMobilePortrait ? portraitReferenceResolution : landscapeReferenceResolution;
            canvasScaler.referenceResolution = targetRefRes;
        }

        // 4. Resize Target RectTransforms
        Vector2 targetSize = isMobilePortrait ? portraitResizedObjectSize : landscapeResizedObjectSize;
        if (resizedObjects != null)
        {
            foreach (var rect in resizedObjects)
            {
                if (rect != null)
                {
                    // A fully stretched overlay gets its size from its parent.
                    Vector2 targetSizeDelta = rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one
                        ? Vector2.zero
                        : targetSize;
                    if (rect.sizeDelta == targetSizeDelta) continue;

                    if (transitionDuration > 0)
                    {
                        Tween t = rect.DOSizeDelta(targetSizeDelta, transitionDuration).SetEase(Ease.OutCubic);
                        activeTweens.Add(t);
                    }
                    else
                    {
                        rect.sizeDelta = targetSizeDelta;
                    }
                }
            }
        }

        // 5. Update Slot Object Scale and Position
        if (slotObject != null)
        {
            Vector3 targetScale = isMobilePortrait ? portraitSlotScale : landscapeSlotScale;
            Vector3 targetPosition = isMobilePortrait ? portraitSlotPosition : landscapeSlotPosition;

            if (transitionDuration > 0)
            {
                Tween scaleTween = slotObject.DOScale(targetScale, transitionDuration).SetEase(Ease.OutCubic);
                Tween posTween = slotObject.DOLocalMove(targetPosition, transitionDuration).SetEase(Ease.OutCubic);
                activeTweens.Add(scaleTween);
                activeTweens.Add(posTween);
            }
            else
            {
                slotObject.localScale = targetScale;
                slotObject.localPosition = targetPosition;
            }
        }

        // 6. Update Logo Object Scale and Position
        if (logoObject != null)
        {
            Vector3 targetScale = isMobilePortrait ? portraitLogoScale : landscapeLogoScale;
            Vector2 targetPosition = isMobilePortrait ? portraitLogoPosition : landscapeLogoPosition;

            if (transitionDuration > 0)
            {
                Tween scaleTween = logoObject.DOScale(targetScale, transitionDuration).SetEase(Ease.OutCubic);
                Tween posTween = logoObject.DOAnchorPos(targetPosition, transitionDuration).SetEase(Ease.OutCubic);
                activeTweens.Add(scaleTween);
                activeTweens.Add(posTween);
            }
            else
            {
                logoObject.localScale = targetScale;
                logoObject.anchoredPosition = targetPosition;
            }
        }



        // 7. Update Character Object Scale and Position
        if (charObj != null)
        {
            Vector3 targetScale = isMobilePortrait ? portraitCharScale : landscapeCharScale;
            Vector2 targetPosition = isMobilePortrait ? portraitCharPosition : landscapeCharPosition;

            if (transitionDuration > 0)
            {
                Tween scaleTween = charObj.DOScale(targetScale, transitionDuration).SetEase(Ease.OutCubic);
                Tween posTween = charObj.DOAnchorPos(targetPosition, transitionDuration).SetEase(Ease.OutCubic);
                activeTweens.Add(scaleTween);
                activeTweens.Add(posTween);
            }
            else
            {
                charObj.localScale = targetScale;
                charObj.anchoredPosition = targetPosition;
            }
        }

    }

    private void KillActiveTweens()
    {
        foreach (var t in activeTweens)
        {
            if (t != null && t.IsActive())
            {
                t.Kill();
            }
        }
        activeTweens.Clear();
    }
}
