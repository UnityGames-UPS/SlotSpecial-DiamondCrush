# Sprite number fonts: setting up a TMP Sprite Asset's glyph table

How to turn a sheet of number images (0–9, `.`, sometimes `x`) into a TextMeshPro Sprite Asset whose
digits are evenly spaced, sit on one baseline, and center properly in their text box. Written so a
programmer or an agent can do it from this file alone.

**Worked example:** `Assets/SL-DCR/Graphics/FontSprites/AT/AT-GoldText.asset` was set up this way
(2026-11-20). Its final values are in §6.

---

## 1. Why the defaults look wrong

When TMP creates a Sprite Asset from a sliced sheet, every glyph gets the raw cell as its metrics:
the advance equals the cell width, the glyph is centered on the sprite's pivot, and the cell's middle
sits on the baseline. Artists never draw the digits in the exact same place in each cell, so you get:

- **huge, uneven gaps**, because each digit advances by the full cell width (256 px for AT) and not
  by its visible width;
- **a wobbly baseline**, because the digits' bottoms sit at different heights in their cells (AT's
  varied by 12 px);
- **numbers sitting low in the text box**, because a sprite asset with no Face Info of its own
  borrows the *label font's* ascender and descender. The line box then becomes far taller than the
  digits, and "Middle" centers that box, not the digits.

The fix is to rewrite each glyph's metrics from the digit's **ink bounds** (the box around its
visible pixels) and to give the sprite asset its own Face Info.

## 2. How TMP places a sprite glyph

Each entry in the **Sprite Glyph Table** has two rows of numbers in the Inspector:

| Field | Meaning |
|---|---|
| Rect **X, Y, W, H** | Where the cell is in the texture (Unity coordinates, origin bottom-left). **Never change these.** |
| Metrics **W, H** | The quad's size. Keep them equal to the rect's W/H. |
| **BX** (bearing X) | From the pen position to the quad's **left** edge. Negative moves the quad left. |
| **BY** (bearing Y) | From the baseline **up** to the quad's **top** edge. |
| **AD** (advance) | How far the pen moves right after this glyph, i.e. the glyph's width in the text. |

All of these are in the sheet's pixels. The quad is always the whole cell, so BX/BY are
offsets that place the cell such that the *ink inside it* lands where you want.

The **Face Info** section at the top of the asset decides the scale and the line box:

- **Point Size = 0** (default): sprites are scaled so a cell's height equals the label font's ascent,
  and the line's ascender/descender come from **the font**. This makes centering wrong (§1).
- **Point Size > 0**: on-screen size of one sheet pixel = `Font Size / Point Size × Scale`, and the
  line's ascender/descender come from **this asset's Ascent Line / Descent Line**. Text alignment
  "Middle" then centers exactly between those two lines.

## 3. Prepare the sheet and the asset

1. **Lay the sheet out in reading order:** `0 1 2 3 4 5 6 7 8 9 .` (then `x` if the game needs it),
   left to right, top row first, all cells the same size. TMP numbers sprites in that order (top row
   first, then left to right), and `SpriteTextFormatter` relies on it:
   `<sprite=0>`…`<sprite=9>` are the digits, `<sprite=10>` is `.`, `<sprite=11>` is `x`.
2. **Import the PNG:** Texture Type *Sprite (2D and UI)*, Sprite Mode *Multiple*.
3. **Slice it** in the Sprite Editor: *Grid By Cell Count* (or *Cell Size*), no offset, no padding,
   pivot Center. Apply. Note the cell width and height.
4. **Create the Sprite Asset:** right-click the PNG → *Create → TextMeshPro → Sprite Asset*.
   Check that the **Sprite Character Table** lists the sprites as #0 = "0" … #10 = ".".
   The character table's Unicode can stay at 65534; the game uses `<sprite=N>`, not Unicode.

## 4. Measure the ink and compute the metrics

### 4.1 Run the measuring script

Save this as a `.ps1` file anywhere outside `Assets/` (it needs nothing installed; it uses .NET's
System.Drawing, which Windows PowerShell 5.1 includes):

```powershell
# Measure-SpriteSheet.ps1: prints each cell's ink box and the TMP glyph metrics for it.
param(
  [Parameter(Mandatory)][string]$Png,
  [Parameter(Mandatory)][int]$Cols,
  [Parameter(Mandatory)][int]$CellW,
  [Parameter(Mandatory)][int]$CellH,
  [Parameter(Mandatory)][int]$Count,
  [int[]]$OwnWidth    = @(10),            # sprites that get their own narrow width ('.', 'x')
  [int[]]$RoundBottom = @(0,3,5,6,8,9),   # digits whose bottom is a curve
  [int]$Gap         = 14,                 # space between the two widest digits
  [int]$Side        = 10,                 # space each side of an own-width sprite
  [int]$Overshoot   = 2,                  # how far round bottoms dip below the baseline
  [int]$AlphaCutoff = 20                  # alpha above this counts as ink
)
Add-Type -AssemblyName System.Drawing
$bmp = [System.Drawing.Bitmap]::FromFile((Resolve-Path $Png).Path)
$ink = @()
for ($i = 0; $i -lt $Count; $i++) {
  $cx = ($i % $Cols) * $CellW; $cy = [math]::Floor($i / $Cols) * $CellH
  $l = $CellW; $r = -1; $t = $CellH; $b = -1
  for ($y = 0; $y -lt $CellH; $y++) { for ($x = 0; $x -lt $CellW; $x++) {
    if ($bmp.GetPixel($cx + $x, $cy + $y).A -gt $AlphaCutoff) {
      if ($x -lt $l) { $l = $x }; if ($x -gt $r) { $r = $x }
      if ($y -lt $t) { $t = $y }; if ($y -gt $b) { $b = $y }
  } } }
  $ink += ,@($l, $r, $t, $b)
}
$bmp.Dispose()
$A = 0
for ($i = 0; $i -lt $Count; $i++) { if ($OwnWidth -notcontains $i) { $A = [math]::Max($A, $ink[$i][1] - $ink[$i][0] + 1) } }
$A += $Gap
$asc = -99999; $desc = 99999
for ($i = 0; $i -lt $Count; $i++) {
  $l, $r, $t, $b = $ink[$i]
  if ($OwnWidth -contains $i) { $ad = ($r - $l + 1) + 2 * $Side; $bx = $Side - $l; $by = $b + 1 }
  else {
    $ad = $A; $bx = $A / 2 - ($l + $r + 1) / 2
    $by = $b + 1; if ($RoundBottom -contains $i) { $by -= $Overshoot }
  }
  $asc = [math]::Max($asc, $by - $t); $desc = [math]::Min($desc, $by - $b - 1)
  "#{0,-3} ink x {1}-{2}, y {3}-{4}   ->  BX: {5}  BY: {6}  AD: {7}" -f $i, $l, $r, $t, $b, $bx, $by, $ad
}
"Face Info  ->  Ascent Line: $asc   Descent Line: $desc   Baseline: 0"
```

Run it with the sheet's grid (AT's sheet: 4 columns of 256 × 341 cells, 11 sprites):

```
powershell -NoProfile -ExecutionPolicy Bypass -File Measure-SpriteSheet.ps1 `
  -Png "Assets/SL-DCR/Graphics/FontSprites/AT/AT-GoldText.png" -Cols 4 -CellW 256 -CellH 341 -Count 11
```

For a sheet that also has `x` at #11, add `-OwnWidth 10,11`. Look at the sheet and set
`-RoundBottom` to the digits whose bottom is a curve in *that* font (0, 3, 5, 6, 8, 9 is typical;
a 2 with a curved tail or a 9 with a straight stem changes it). The script takes a few seconds per
sprite; that is normal.

It assumes the grid starts at the texture's top-left corner with no offset or padding (§3 step 3).
If the slicing used either, add them to `$cx` / `$cy`.

### 4.2 What the script computes (so you can do it by hand or adjust it)

From each cell, with columns counted from the cell's left and rows from the cell's **top**,
both inclusive: ink left `L`, right `R`, top `T`, bottom `B`.

**Digits: all the same width ("tabular" digits).** A win counter changes digits many times a second;
if each digit had its own width, the number would jitter sideways as it counts. So every digit gets
the same advance and is centered inside it:

- `AD = A` for every digit, where `A` = the widest digit's ink width + a gap (AT: 96 + 14 = **110**)
- `BX = A/2 − (L + R + 1)/2`, which centers the ink in the advance
- `BY = B + 1`, which puts the ink's bottom on the baseline
- for round-bottomed digits, `BY = B + 1 − 2`: they dip 2 px below the baseline. A curve that
  only touches the baseline looks like it floats; every real font does this ("overshoot").

**`.` and `x`: their own narrow width,** with a fixed space `s` each side (AT: 10):

- `AD = (R − L + 1) + 2s`, `BX = s − L`, `BY = B + 1`

**Face Info lines** (in sheet pixels, measured from the baseline):

- **Ascent Line** = the tallest ink top over all glyphs = max of `BY − T`
- **Descent Line** = the lowest ink bottom = min of `BY − B − 1` (0 or slightly negative)
- **Baseline** = 0

If you'd rather have proportional digits (for a number that never changes on screen), use the `.`
formulas for every digit. Expect the text width to change as the number changes.

## 5. Enter the values and set the size

### 5.1 Glyph metrics

Select the Sprite Asset → **Sprite Glyph Table** → for each glyph, type **BX, BY, AD** from the
script's output. Leave the rect and metrics **W/H** as they are.

(Alternatively, edit the `.asset` file as text: each glyph's `m_HorizontalBearingX`,
`m_HorizontalBearingY` and `m_HorizontalAdvance` under `m_GlyphTable`. Unity reimports it on focus.)

### 5.2 Face Info

Fill in **Ascent Line**, **Descent Line** and **Baseline** (0) from the script. Then set **Point
Size** (above 0, which turns on the asset's own metrics) and **Scale**. Choose them in one of two
ways:

- **New label, no size decided yet:** Point Size = Ascent Line − Descent Line, Scale = 1. The digits
  are then about as tall as the label's **Font Size**, which is easy to reason about.
- **Keep the size the label already has** (when switching an asset that had Point Size 0 and a label
  is already laid out): `Point Size / Scale = cell height × font Point Size / font Ascent Line`,
  taking the font values from the Face Info of the label's TMP **font** asset. If the field only
  takes whole numbers, round Point Size and set `Scale = rounded / exact`. AT-GoldText:
  `341 × 86 / 77.853516 = 376.68` (LiberationSans SDF), so Point Size **377**, Scale **1.000845**.

Line Height isn't shown in the Inspector (it's `m_LineHeight` in the file) and TMP doesn't use it
for a single-line label. AT sets it to 160.

## 6. Check it

1. On the label (TextMeshProUGUI): assign the Sprite Asset, set the vertical alignment to
   **Middle** (not *Geometry*: that centers the full cell quads, which are mostly empty), and type
   a test value straight into its text, e.g. `<sprite=1><sprite=0><sprite=8><sprite=10><sprite=4><sprite=5>`.
2. Look for: the same space between all digits, all bottoms level (round ones a hair lower),
   `.` close to its neighbours, and the number centered in the label's box.
3. To tune: change `-Gap` / `-Side` and rerun the script, or edit AD (and recompute BX) by hand.
   To move everything up or down, change Ascent/Descent Line, not the glyphs' BY.

**AT-GoldText's final values** (cells 256 × 341, sheet 1024 × 1024):

| # | Sprite | BX | BY | AD |
|---|---|---|---|---|
| 0 | 0 | −82 | 234 | 110 |
| 1 | 1 | −63.5 | 233 | 110 |
| 2 | 2 | −70.5 | 237 | 110 |
| 3 | 3 | −71.5 | 233 | 110 |
| 4 | 4 | −72.5 | 232 | 110 |
| 5 | 5 | −64 | 230 | 110 |
| 6 | 6 | −68 | 227 | 110 |
| 7 | 7 | −72 | 228 | 110 |
| 8 | 8 | −64.5 | 223 | 110 |
| 9 | 9 | −70 | 223 | 110 |
| 10 | . | −96 | 224 | 51 |

Face Info: Point Size 377, Scale 1.000845, Ascent Line 121, Descent Line −2, Baseline 0.

## 7. Traps

- **"Update Sprite Asset" is safe:** it keeps the metrics of sprites already in the table and only
  updates their rects. Sprites added to the sheet later get the bad defaults and need measuring.
- **Re-slicing the sheet** (new sprite IDs) or **recreating the asset** puts every glyph back on the
  defaults. Redo §4–§5.
- **Don't change a glyph's W/H or rect** to "trim" it: the rect is the texture lookup, and with
  Point Size 0 the scale is computed from H.
- **The sheet's cell order is the `<sprite=N>` order.** A sheet laid out differently needs either
  re-ordering or a change to `SpriteTextFormatter`.
- **With Point Size 0, the digits' size depends on the label's font.** After §5.2 it doesn't, so
  changing that font no longer resizes them; only Font Size does.
