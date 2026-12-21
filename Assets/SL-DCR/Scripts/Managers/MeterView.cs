using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The Pay Per Symbol meter (GameExplanation.md §2 "The Pay Per Symbol meter"): 12 sections, bottom
// first, each shown as a Filled image and a value label. Every destroyed symbol lights the next slice;
// the slices come from the server (each pay phase's meterSlicesAfter, the result's meter at the end) —
// the meter never counts them itself. It starts empty every game (free games included). Past the top
// section's last slice it stays full: further symbols keep paying the top value (owner to decide
// whether anything shows that, ToDo "Rules to settle").
//
// GameManager drives it: Configure / ShowSectionValues on init and on a bet change, ResetMeter as a
// game's board drops in, LightTo as each pay phase's cells burst (GridView reports it), ShowLit with
// the result's own figure once the board settles.
public class MeterView : MonoBehaviour
{
    // What a section's label shows (owner to choose, ToDo "Rules to settle"). Public only so the Inspector can
    // show it.
    public enum ValueDisplay
    {
        // The server's displayValueAtReferenceBet: the value at bet 1, whatever the bet.
        AtReferenceBet,
        // The cash a slice pays at the bet being played: valueMultiplier x the bet (the result's
        // meterBet once a result is in — in the free games, the triggering game's bet).
        AtCurrentBet
    }

    // One section's visuals.
    [Serializable]
    public class SectionSlot
    {
        [Tooltip("The section's lit part: an Image of type Filled (vertical, origin bottom). Its fill is the share of the section's slices lit.")]
        public Image fill;
        [Tooltip("The section's value. Optional.")]
        public TMP_Text valueText;
    }

    [Header("Hierarchy Bindings")]
    [Tooltip("The 12 sections, BOTTOM FIRST (section 0 is the lowest, worth the least).")]
    [SerializeField] private SectionSlot[] sections;

    [Header("Display")]
    [Tooltip("What the section labels show: the value at bet 1 (the server's display value) or the cash a slice pays at the current bet.")]
    [SerializeField] private ValueDisplay valueDisplay = ValueDisplay.AtReferenceBet;

    [Header("Timings")]
    [Tooltip("The time between two slices lighting.")]
    [SerializeField] private float sliceInterval = 0.03f;
    [Tooltip("The longest a pay phase's slices take to light, at the normal pace (about the board's burst).")]
    [SerializeField] private float maxLightDuration = 0.35f;
    [Tooltip("The same at the quick pace (Turbo / Quick Spin).")]
    [SerializeField] private float maxLightDurationQuick = 0.15f;

    // The init's sections, bottom first.
    private readonly List<MeterSection> sectionConfigs = new List<MeterSection>(12);
    // Slices before each section (sectionStart[i] = the slices of sections 0 .. i-1).
    private int[] sectionStart = Array.Empty<int>();

    private int shownSlices;
    private int targetSlices;
    private Coroutine lightRoutine;
    private bool isQuickSpinMode;
    private bool isSlamStopRequested;
    private bool isConfigured;

    // The meter's sections from the init. Call once the init is in, before anything is shown.
    internal void Configure(GameConfig config)
    {
        sectionConfigs.Clear();
        if (config?.meterSections != null) sectionConfigs.AddRange(config.meterSections);

        sectionStart = new int[sectionConfigs.Count];
        int slicesBelow = 0;
        for (int i = 0; i < sectionConfigs.Count; i++)
        {
            sectionStart[i] = slicesBelow;
            slicesBelow += Mathf.Max(0, sectionConfigs[i].slices);
        }

        int slotCount = sections != null ? sections.Length : 0;
        if (slotCount != sectionConfigs.Count)
        {
            Debug.LogError($"[MeterView] The init has {sectionConfigs.Count} meter sections but {slotCount} are wired — the extra ones stay empty or unshown.");
        }

        isConfigured = true;
        ResetMeter();
    }

    // The section labels at this bet. The bet is only used when they show the cash at the current bet.
    internal void ShowSectionValues(double bet)
    {
        if (!isConfigured || sections == null) return;

        for (int i = 0; i < sections.Length; i++)
        {
            TMP_Text label = sections[i]?.valueText;
            if (label == null) continue;

            if (i >= sectionConfigs.Count)
            {
                label.text = string.Empty;
                continue;
            }

            MeterSection section = sectionConfigs[i];
            double value = valueDisplay == ValueDisplay.AtReferenceBet
                ? section.displayValueAtReferenceBet
                : section.valueMultiplier * bet;
            label.text = FormatValue(label, value);
        }
    }

    internal void SetQuickSpinMode(bool isQuick)
    {
        isQuickSpinMode = isQuick;
    }

    // STOP: any lighting jumps to its end, and the rest of the game lights at once.
    internal void RequestSlamStop()
    {
        isSlamStopRequested = true;
        ShowLit(targetSlices);
    }

    internal void ResetSlamStop()
    {
        isSlamStopRequested = false;
    }

    // Empty: a new game starts at slice 0.
    internal void ResetMeter()
    {
        ShowLit(0);
    }

    // Light up to the server's slice count, one slice at a time (at once after STOP). Never lowers
    // the meter: only ResetMeter and ShowLit do.
    internal void LightTo(int slicesLit)
    {
        if (!isConfigured || slicesLit <= targetSlices) return;
        targetSlices = slicesLit;

        if (isSlamStopRequested || !isActiveAndEnabled)
        {
            ShowLit(targetSlices);
            return;
        }

        if (lightRoutine == null) lightRoutine = StartCoroutine(LightRoutine());
    }

    // Show this many slices lit at once, stopping any lighting.
    internal void ShowLit(int slicesLit)
    {
        if (lightRoutine != null)
        {
            StopCoroutine(lightRoutine);
            lightRoutine = null;
        }

        targetSlices = Mathf.Max(0, slicesLit);
        shownSlices = targetSlices;
        Draw(shownSlices);
    }

    private IEnumerator LightRoutine()
    {
        while (shownSlices < targetSlices)
        {
            // Spread what is left over at most the phase's light time, never slower than sliceInterval.
            int remaining = targetSlices - shownSlices;
            float maxDuration = isQuickSpinMode ? maxLightDurationQuick : maxLightDuration;
            float interval = Mathf.Min(sliceInterval, maxDuration / remaining);

            shownSlices++;
            Draw(shownSlices);

            if (interval > 0f) yield return new WaitForSeconds(interval);
        }

        lightRoutine = null;
    }

    // Each section's fill = its share of the lit slices. Past the last slice every section is full.
    private void Draw(int slicesLit)
    {
        if (sections == null) return;

        for (int i = 0; i < sections.Length; i++)
        {
            Image fill = sections[i]?.fill;
            if (fill == null) continue;

            float amount = 0f;
            if (i < sectionConfigs.Count && sectionConfigs[i].slices > 0)
            {
                int litInSection = Mathf.Clamp(slicesLit - sectionStart[i], 0, sectionConfigs[i].slices);
                amount = (float)litInSection / sectionConfigs[i].slices;
            }
            fill.fillAmount = amount;
        }
    }

    private static string FormatValue(TMP_Text label, double value)
    {
        if (label.spriteAsset == null) return value.ToString(SpriteTextFormatter.MoneyFormat);
        return SpriteTextFormatter.ToSpriteMoney(value);
    }

    private void OnDisable()
    {
        // A stopped coroutine can't finish its lighting: show where it was going.
        if (lightRoutine != null) ShowLit(targetSlices);
    }
}
