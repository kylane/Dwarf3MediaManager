# Dwarf3 on-disk format — confirmed notes

Confirmed against a real sample library at `H:\Astro` (97 session folders, ~10,000 FITS files),
not just DWARFLAB's published docs. Update this file whenever a real device or new sample data
reveals something different from what's written here.

## Session folder naming

```
DWARF_RAW_{TELE|WIDE}_{TARGET}_EXP_{exp}_GAIN_{gain}_{yyyy-MM-dd-HH-mm-ss-fff}
DWARF_RAW_{TELE|WIDE}_MOSAIC_{TARGET}_EXP_{exp}_GAIN_{gain}_{yyyy-MM-dd-HH-mm-ss-fff}   (mosaic parent)
DWARF_RAW_{TELE|WIDE}_{TARGET}(N)_EXP_{exp}_GAIN_{gain}_{yyyy-MM-dd-HH-mm-ss-fff}       (mosaic subview tile, nested one level under its parent)
```

- The millisecond-precision timestamp suffix makes the folder name itself a reliable, unique
  dedup key — no collisions across 97 real folders.
- `{TARGET}` can contain spaces (`C 2025 R3 PANSTARRS`, `HIP 79642`) — never split on whitespace
  when parsing.
- Camera is only encoded here (`TELE`/`WIDE`), not inside `shotsInfo.json`. Sample: 89 TELE / 8 WIDE.

## Session folder contents (non-mosaic)

```
<session>/
  <Target>_<exp>s<gain>_<ir>_<yyyyMMdd-HHmmssfff>_<tempC>C.fits   (one per raw sub-frame)
  Thumbnail/
    <same base name>.jpg                                          (one per raw sub-frame — used as thumbnail fallback)
  shotsInfo.json                                                  (may be ABSENT — see below)
  stacked.jpg                                                      (may be ABSENT if stacking never completed)
  stacked_thumbnail.jpg                                            (PRIMARY thumbnail source — may be ABSENT)
  stacked-16_<...>.png / .fits                                     (16-bit linear stack, single + stacked)
  img_reference.png
  img_stacked_all.tif
  img_stacked_counter.png
```

~10% of real sessions were missing `shotsInfo.json` and/or `stacked_thumbnail.jpg` (aborted/failed
captures). A couple were **completely empty** (0 bytes, no files at all). None of these cases should
throw — they're normal, expected states, not errors.

The app (not the telescope) may add a `mineral/` subfolder to a session in the album, holding
mineral moon output (`hero.jpg`, `share.png`, plus PNG/TIFF).

## Mosaic session contents

```
<mosaic session>/                                    (e.g. DWARF_RAW_TELE_MOSAIC_HIP 79642_EXP_45_GAIN_60_...)
  shotsInfo.json            (has an extra "mosaicInfo" block — see below)
  stacked.jpg
  stacked_thumbnail.jpg
  stacked-16_<...>.zip      (16-bit stack shipped as a zip in mosaic case, not a flat file)
  DWARF_RAW_TELE_{Target}(1)_EXP_..._GAIN_..._<ts>/      (subview tile 1 — FITS + Thumbnail/ only, NO shotsInfo.json/stacked output)
  DWARF_RAW_TELE_{Target}(2)_EXP_..._GAIN_..._<ts>/      (subview tile 2)
  ... (one folder per mosaic tile)
```

**Mosaic subview folders are NOT separate catalog sessions.** They belong to their parent mosaic
session — copy their FITS frames as part of the parent's `ImportedPath`, don't scan them as
top-level `DWARF_RAW_*` folders in their own right (the scanner must recurse one level into a
`_MOSAIC_` folder rather than treating everything inside as siblings).

## shotsInfo.json schema (confirmed keys, flat object)

```json
{
  "DEC": -26.431930502961556,
  "RA": 16.490109320706463,
  "binning": "1*1",
  "exp": "5",
  "format": "FITS",
  "gain": 60,
  "ir": "Astro",
  "maxTemp": 29,
  "minTemp": 26,
  "shotsStacked": 200,
  "shotsTaken": 200,
  "shotsToTake": 200,
  "target": "Antares"
}
```

- `DEC`/`RA` are `0.0` for solar-system targets (Moon) — not missing, just zero. Don't treat 0 as "no data."
- `exp` is a **string**, not always a plain number: `"5"`, `"90"`, but also shutter-speed style
  `"1/125"` for Moon/planetary shots, and decimal seconds like `"0.0166667"`. Parse defensively:
  keep the raw string always, only derive a numeric seconds value when it parses as a plain
  double.
- `ir` is a free string, not a boolean — observed values: `"Astro"`, `"VIS"`, `"Duo-Band"`.
- No single "sensor temperature" field — it's `minTemp`/`maxTemp` (integers, degrees C) covering
  the session's range.
- `shotsToTake` = target frame count, `shotsTaken` = frames actually captured, `shotsStacked` =
  frames that passed quality checks and got stacked. All three can differ (e.g. a session with
  `shotsToTake: 300, shotsTaken: 40, shotsStacked: 20` was aborted early).
- Mosaic sessions add a `mosaicInfo` object (`currentSubviewId`, `subviewInfo[]` with each tile's
  `coord`/`id`/device-absolute `path`, `subviewShotsToTake`, `viewCols`/`viewRows`, `viewScaleX`/`viewScaleY`).
  The `path` values are the device's own absolute paths (`/DWARF3/Astronomy/...`) — not usable
  directly on a PC, informational only. Don't rely on them; match subview folders by their actual
  relative path on the copied drive instead.
- Always store the raw JSON text verbatim in the catalog in addition to any parsed fields — this
  schema was reverse-engineered from samples, not an official spec, so there will be surprises.

## Folder types NOT present in the sample (but documented by DWARFLAB)

`Astronomy/STARTRAILS`, `Astronomy/Restacked`, `Astronomy/Solving_Failed`, `Astronomy/CALI_FRAME`,
and the camera-roll folders (`Burst`, `Normal Photos`, `Panoramas`, `Videos`) at the drive root
weren't present in `H:\Astro` (Ky only copied the deep-sky `DWARF_RAW` sessions). The importer
should skip/log unrecognized folder types defensively rather than crash, but v1 doesn't invest in
cataloging them until real need shows up.

## Drive detection

Real Dwarf3 units mount as a plain exFAT mass-storage drive over USB-C, with an `Astronomy` folder
at the drive root. Detect by checking for that folder's presence rather than relying on a volume
label (labels can be renamed by the user). Not yet validated against a live device — only against
the manually-copied `H:\Astro` sample, which is a partial copy (just the `DWARF_RAW` contents, not
a full drive root), so it's imported via the manual "Select Folder" path rather than auto-detection.
