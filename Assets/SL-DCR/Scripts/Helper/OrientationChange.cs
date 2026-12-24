using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using System;
using System.Collections;

public class OrientationChange : MonoBehaviour
{
    public enum OrientationMode
    {
        Landscape,
        DesktopPortrait,
        MobilePortrait
    }

    [Header("UI References")]
    [SerializeField] private RectTransform UIWrapper;
    [SerializeField] private CanvasScaler CanvasScaler;

    [Header("Transition Settings")]
    [SerializeField] private float transitionDuration = 0.2f;
    [SerializeField] private float waitForRotation = 0.2f;

    [Header("Orientation Settings")]
    [SerializeField] private bool enablePortrait = true;

    [Header("Device Detection Settings")]
    [SerializeField] private string androidKeyword = "MB";
    [SerializeField] private string iphoneKeyword = "IP";
    [SerializeField] private string mobileKeyword = "mobile";
    [SerializeField] private string currentDevice = "";

    public static event Action<OrientationMode, int, int> OnOrientationChanged;
    public event Action<OrientationMode, int, int> OnOrientationChangedInstance;

    private Tween matchTween;
    private Tween rotationTween;
    private Coroutine rotationRoutine;
    private bool isLandscape;
    private OrientationMode currentMode = OrientationMode.Landscape;

    private int lastWidth = 0;
    private int lastHeight = 0;

    public string CurrentDevice => currentDevice;
    public OrientationMode CurrentMode => currentMode;
    public bool IsLandscape => isLandscape;
    public bool IsMobile => IsMobileDevice();
    public bool EnablePortrait
    {
        get => enablePortrait;
        set
        {
            enablePortrait = value;
            ApplyMatch(lastWidth > 0 ? lastWidth : Screen.width, lastHeight > 0 ? lastHeight : Screen.height);
        }
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            ApplyMatch(lastWidth > 0 ? lastWidth : Screen.width, lastHeight > 0 ? lastHeight : Screen.height);
        }
    }

    private void Awake()
    {
    }

    private void Start()
    {
        ApplyMatch(Screen.width, Screen.height);
    }

    private void DeviceCheck(string device)
    {
        DiviceCheck(device);
    }

    private void DiviceCheck(string device)
    {
        Debug.Log($"[OrientationChange] Device detected: {device}");
        currentDevice = device;
        int w = lastWidth > 0 ? lastWidth : Screen.width;
        int h = lastHeight > 0 ? lastHeight : Screen.height;
        ApplyMatch(w, h);
    }

    private bool IsMobileDevice()
    {
        if (!string.IsNullOrEmpty(currentDevice))
        {
            string dev = currentDevice.ToLower();
            if (dev.Contains("desktop"))
            {
                return false;
            }
            return (!string.IsNullOrEmpty(androidKeyword) && dev.Contains(androidKeyword.ToLower())) ||
                   (!string.IsNullOrEmpty(iphoneKeyword) && dev.Contains(iphoneKeyword.ToLower())) ||
                   (!string.IsNullOrEmpty(mobileKeyword) && dev.Contains(mobileKeyword.ToLower()));
        }
#if UNITY_EDITOR
        return true;
#else
        return Application.isMobilePlatform || SystemInfo.deviceType == DeviceType.Handheld;
#endif
    }

    private void SwitchDisplay(string dimensions)
    {
        if (rotationRoutine != null) StopCoroutine(rotationRoutine);
        rotationRoutine = StartCoroutine(RotationCoroutine(dimensions));
    }

    private IEnumerator RotationCoroutine(string dimensions)
    {
        yield return new WaitForSecondsRealtime(waitForRotation);
        string[] parts = dimensions.Split(',');
        if (parts.Length == 2 && int.TryParse(parts[0], out int width) && int.TryParse(parts[1], out int height) && width > 0 && height > 0)
        {
            ApplyMatch(width, height);
        }
        else
        {
            Debug.LogWarning("Unity: Invalid format received in SwitchDisplay");
        }
    }

    private void ApplyMatch(int width, int height)
    {
        lastWidth = width;
        lastHeight = height;
        isLandscape = width > height;
        bool isMobile = IsMobileDevice();
        bool portraitViewport = height > width;

        // Gold 777 keeps its landscape presentation and public event contract,
        // even when that presentation is fitted into a portrait-shaped viewport.
        currentMode = OrientationMode.Landscape;

        Quaternion targetRotation = portraitViewport
            ? Quaternion.Euler(0f, 0f, -90f)
            : Quaternion.identity;
        if (UIWrapper != null)
        {
            if (rotationTween != null && rotationTween.IsActive()) rotationTween.Kill();
            rotationTween = UIWrapper.DOLocalRotateQuaternion(targetRotation, transitionDuration).SetEase(Ease.OutCubic);

            // The wrapper is rotated in portrait, so it needs the canvas size with width/height swapped;
            // otherwise a stretched wrapper keeps the portrait rect and overflows the screen sideways.
            // Canvas size in units = screen pixels / scaleFactor; these are the scale factors the match tween below ends on.
            float targetScale = portraitViewport
                ? Mathf.Min(width / 1080f, height / 1920f)
                : Mathf.Min(width / 1920f, height / 1080f);
            Vector2 canvasSize = new Vector2(width, height) / targetScale;
            UIWrapper.anchorMin = UIWrapper.anchorMax = UIWrapper.pivot = new Vector2(0.5f, 0.5f);
            UIWrapper.anchoredPosition = Vector2.zero;
            UIWrapper.sizeDelta = portraitViewport ? new Vector2(canvasSize.y, canvasSize.x) : canvasSize;
        }

        if (CanvasScaler != null)
        {
            CanvasScaler.referenceResolution = new Vector2(1920f, 1080f);

            float targetMatch = portraitViewport
                ? CalculateTargetMatch(OrientationMode.DesktopPortrait, width, height)
                : CalculateTargetMatch(OrientationMode.Landscape, width, height);

            if (matchTween != null && matchTween.IsActive()) matchTween.Kill();
            matchTween = DOTween.To(() => CanvasScaler.matchWidthOrHeight, x => CanvasScaler.matchWidthOrHeight = x, targetMatch, transitionDuration).SetEase(Ease.InOutQuad);
        }

        Debug.Log($"[OrientationChange] Dimensions: {width}x{height}, Mode: {currentMode}, isLandscape: {isLandscape}, isMobile: {isMobile}");

        OnOrientationChanged?.Invoke(currentMode, width, height);
        OnOrientationChangedInstance?.Invoke(currentMode, width, height);
    }

    private float CalculateTargetMatch(OrientationMode mode, int width, int height)
    {
        if (mode == OrientationMode.Landscape)
        {
            float scaleW = (float)width / 1920f;
            float scaleH = (float)height / 1080f;
            return (scaleW <= scaleH) ? 0f : 1f;
        }
        else if (mode == OrientationMode.MobilePortrait)
        {
            float scaleW = (float)width / 1080f;
            float scaleH = (float)height / 1920f;
            return (scaleW <= scaleH) ? 0f : 1f;
        }
        else
        {
            float targetScale = Mathf.Min((float)width / 1080f, (float)height / 1920f);
            float logWidth = Mathf.Log((float)width / 1920f, 2f);
            float logHeight = Mathf.Log((float)height / 1080f, 2f);

            float diff = logHeight - logWidth;
            if (Mathf.Abs(diff) < 0.0001f) return 0.5f;

            float logTarget = Mathf.Log(targetScale, 2f);
            float match = (logTarget - logWidth) / diff;
            return Mathf.Clamp01(match);
        }
    }

    private void Update()
    {
        if (Screen.width != lastWidth || Screen.height != lastHeight)
        {
            ApplyMatch(Screen.width, Screen.height);
        }

#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.Space))
        {
            int w = lastHeight > 0 ? lastHeight : Screen.height;
            int h = lastWidth > 0 ? lastWidth : Screen.width;
            SwitchDisplay(w + "," + h);
        }
        if (Input.GetKeyDown(KeyCode.M))
        {
            string nextDevice = IsMobileDevice() ? "desktop" : "mobile";
            DiviceCheck(nextDevice);
        }
#endif
    }
}
