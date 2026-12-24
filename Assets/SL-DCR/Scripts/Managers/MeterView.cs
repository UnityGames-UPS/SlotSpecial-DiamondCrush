using System;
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
// game's board drops in, LightTo as each pay phase's cells burst (GridView reports it), ResetMeter
// again once the last cascade is over (owner, 2026-12-24).
//
// As in the reference (owner, 2026-12-23): each burst fills the meter up to its new point at once,
// and it waits there for the next one. Only the sections it has passed are lit, each whole (owner,
// 2026-12-24); the current one stays unlit under its label. The section the meter is in — the highest with a slice lit —
// is the current one: its label shows the reached sprite font and breathes (grows and shrinks, over
// and over) until the meter moves on; every other label shows the normal sprite font, at rest.
// Emptying the meter puts every label back.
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
        [Tooltip("The section's lit part: an Image of type Filled. Lit whole (fill 1) once the meter has passed the section, otherwise off (fill 0).")]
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

    [Header("Label Fonts")]
    [Tooltip("The labels' sprite font (white): sprites 0-9 the digits, 10 the decimal point (SpriteGlyphTable.md). Empty: each label keeps its own (plain text when it has none).")]
    [SerializeField] private TMP_SpriteAsset labelSprites;
    [Tooltip("The current section's label sprite font (yellow), laid out like the one above. Empty: the current label keeps the normal font.")]
    [SerializeField] private TMP_SpriteAsset reachedLabelSprites;

    [Header("Current Label Breathing")]
    [Tooltip("How big the current section's label grows at the top of each breath (1 = no breathing). Reference: about 1.33.")]
    [SerializeField] private float breathScale = 1.33f;
    [Tooltip("One whole breath, up and back down, in seconds. Reference: about 1.03.")]
    [SerializeField] private float breathPeriod = 1.03f;

    // The init's sections, bottom first.
    private readonly List<MeterSection> sectionConfigs = new List<MeterSection>(12);
    // Slices before each section (sectionStart[i] = the slices of sections 0 .. i-1).
    private int[] sectionStart = Array.Empty<int>();

    private int shownSlices;
    // The section the meter is in: the highest with a slice lit (-1: empty).
    private int currentSection = -1;
    // Each label's own scale and normal sprite font, taken when configured.
    private Vector3[] labelBaseScales = Array.Empty<Vector3>();
    private TMP_SpriteAsset[] labelBaseSprites = Array.Empty<TMP_SpriteAsset>();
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

        if (labelBaseScales.Length != slotCount)
        {
            labelBaseScales = new Vector3[slotCount];
            labelBaseSprites = new TMP_SpriteAsset[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                TMP_Text label = sections[i]?.valueText;
                if (label == null) continue;
                labelBaseScales[i] = label.transform.localScale;
                if (labelSprites != null) label.spriteAsset = labelSprites;
                labelBaseSprites[i] = label.spriteAsset;
            }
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

    // Empty: a new game starts at slice 0.
    internal void ResetMeter()
    {
        ShowLit(0);
    }

    // A pay phase's burst: the meter fills up to the server's slice count at once. Never lowers the
    // meter: only ResetMeter does.
    internal void LightTo(int slicesLit)
    {
        if (!isConfigured || slicesLit <= shownSlices) return;
        ShowLit(slicesLit);
    }

    // Show this many slices lit.
    private void ShowLit(int slicesLit)
    {
        shownSlices = Mathf.Max(0, slicesLit);
        Draw(shownSlices);
        SetCurrentSection(SectionOf(shownSlices));
    }

    // Only the sections the meter has passed are lit, whole (the reference, owner 2026-12-24): those
    // below the current one. The current section stays unlit under its label, however many of its
    // slices are lit. Past the last slice every section is lit, the top one too.
    private void Draw(int slicesLit)
    {
        if (sections == null) return;

        int current = SectionOf(slicesLit);
        bool full = false;
        if (sectionConfigs.Count > 0)
        {
            int last = sectionConfigs.Count - 1;
            full = slicesLit >= sectionStart[last] + sectionConfigs[last].slices;
        }

        for (int i = 0; i < sections.Length; i++)
        {
            Image fill = sections[i]?.fill;
            if (fill == null) continue;

            bool lit = i < sectionConfigs.Count && sectionConfigs[i].slices > 0 && (full || i < current);
            fill.fillAmount = lit ? 1f : 0f;
        }
    }

    // The section the given slice count has reached: the highest with a slice lit, -1 when empty.
    // Past the last slice it stays the top section.
    private int SectionOf(int slicesLit)
    {
        int section = -1;
        for (int i = 0; i < sectionConfigs.Count; i++)
        {
            if (slicesLit > sectionStart[i] && sectionConfigs[i].slices > 0) section = i;
        }
        return section;
    }

    // The old current label goes back to the normal font at rest; the new one takes the reached font
    // and starts breathing (Update).
    private void SetCurrentSection(int section)
    {
        if (section == currentSection) return;
        SetLabelReached(currentSection, false);
        currentSection = section;
        SetLabelReached(currentSection, true);
    }

    private void SetLabelReached(int index, bool reached)
    {
        if (index < 0 || index >= labelBaseScales.Length) return;
        TMP_Text label = sections[index]?.valueText;
        if (label == null) return;

        label.transform.localScale = labelBaseScales[index];

        // The fonts share their sprite layout, so the label's text stays as it is.
        TMP_SpriteAsset normal = labelBaseSprites[index];
        label.spriteAsset = reached && normal != null && reachedLabelSprites != null ? reachedLabelSprites : normal;
    }

    // The current label breathes on one clock: at rest at the start of each period, breathScale halfway.
    private void Update()
    {
        if (currentSection < 0 || currentSection >= labelBaseScales.Length) return;
        if (breathScale == 1f || breathPeriod <= 0f) return;
        TMP_Text label = sections[currentSection]?.valueText;
        if (label == null) return;

        float phase = Time.time / breathPeriod * 2f * Mathf.PI;
        float grow = (breathScale - 1f) * (0.5f - 0.5f * Mathf.Cos(phase));
        label.transform.localScale = labelBaseScales[currentSection] * (1f + grow);
    }

    private static string FormatValue(TMP_Text label, double value)
    {
        if (label.spriteAsset == null) return value.ToString(SpriteTextFormatter.MoneyFormat);
        return SpriteTextFormatter.ToSpriteMoney(value);
    }

    private void OnDisable()
    {
        // Back at rest; the current label picks up its breathing again when enabled.
        if (currentSection >= 0 && currentSection < labelBaseScales.Length)
        {
            TMP_Text label = sections[currentSection]?.valueText;
            if (label != null) label.transform.localScale = labelBaseScales[currentSection];
        }
    }
}
