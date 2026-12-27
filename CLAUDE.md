# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A Windows desktop app (WPF, .NET 8) for cataloging and importing astrophotography sessions captured by a Dwarf3 smart telescope. It has two main views: a **Library** tab (sessions already cataloged/imported) and an **On Telescope** tab (sessions found on a connected device that haven't been imported yet).

The on-disk format this app reads is not an official spec — it was reverse-engineered from a real ~97-session sample library. **`docs/dwarf3-format-notes.md` is the authoritative reference** for folder naming, mosaic handling, and the `shotsInfo.json` schema. Read it before touching `Dwarf3SessionScanner`, and update it if real device/sample data reveals something different from what's documented.

## Commands

```bash
dotnet build                                                                   # build everything
dotnet run --project src/Dwarf3MediaManager.App/Dwarf3MediaManager.App.csproj  # run the app
dotnet test                                                                    # run tests
```

EF Core migrations (add from repo root; the design-time factory targets a throwaway `design-time-catalog.db`, not a real album):

```bash
dotnet ef migrations add <Name> --project src/Dwarf3MediaManager.Core --startup-project src/Dwarf3MediaManager.Core
```

There is no CI/lint config in this repo yet — `dotnet build` warnings are the only signal.

## Architecture

Three projects under `src/`: `Dwarf3MediaManager.Core` (no UI dependencies — models, EF Core catalog, scanning/import logic, settings), `Dwarf3MediaManager.App` (WPF, MVVM), `Dwarf3MediaManager.Core.Tests` (xUnit: catalog upsert and overwrite-import safety).

### The album is the source of truth

`AppSettings.AlbumPath` (default `H:\Astro`, user-configurable via the Settings dialog) is a single folder that holds **both** the imported session folders **and** the SQLite catalog DB (`Dwarf3MediaManager.catalog.db`, created via `CatalogRepository.CreateOptions`). This makes the whole library portable — move the folder/drive and everything comes with it. When the album path changes at runtime, `MainViewModel.ApplySettings` tears down and rebuilds `CatalogRepository`/`SessionImporter`/child view models against the new path rather than mutating in place.

### Core/Import — scan, map, import, reconcile

- `Dwarf3SessionScanner` — walks a root folder (a device root with `Astronomy\DWARF_RAW_*`, or a flat folder of `DWARF_RAW_*` directly) and parses folder names + `shotsInfo.json` into `ScannedSession` DTOs. Skips unrecognized folder types defensively rather than throwing (per the format notes, ~10% of real sessions are missing files or empty — that's normal, not an error).
- `SessionMapper` — the one place that maps `ScannedSession` → the catalog `Session` entity. Both `SessionImporter` and `AlbumReconciler` go through this to stay in sync.
- `SessionImporter` — copies a scanned session's files from device → album (with `IProgress<double>` reporting), then upserts via `SessionMapper`.
- `AlbumReconciler` — scans the album path itself and catalogs anything sitting there that isn't in the DB yet, without copying (source == destination already). This runs at the top of `LibraryViewModel.LoadAsync`, so sessions dropped into the album folder outside the app still show up in Library.

Overwrite imports build the new copy in `.importing-<name>` beside the old folder and swap it in only when complete, carrying `mineral/` across, so a failed or cancelled copy changes nothing.

### Mineral moon (hero images)

`tools/mineral-moon/mineral_moon.py` is tested processing code: don't change it casually. It also writes `share.png` (2x Lanczos of the vivid result) for the card's "Open share image" button. The App csproj copies it and `requirements.txt` to `mineral-moon/` in the output. `Core/Processing/MineralMoonRunner` runs it (`py -3`, then `python`), writing only into the session's `mineral/` subfolder. `Session.HeroImagePath` is used wherever the file exists (card, preview, Targets view). `UpsertSessionAsync` carries over the user-set fields (`Rating`, `TagsRaw`, `HeroImagePath`); add any new one there too.

### External tools

`Core/Tools/ExternalTools` locates AstroWizard/StackingWizard (Settings path, else the album folder). AstroWizard takes a file path argument; StackingWizard takes none, so its `%APPDATA%` settings file is edited (only `last_folder`/`last_place`) before launch.

### Core/Catalog — per-call DbContext

`CatalogRepository` takes a `DbContextOptions<Dwarf3DbContext>` (not a `DbContext` instance) and opens a short-lived context per method call. It's held as a long-lived object across the app's lifetime, so don't reintroduce a shared long-lived `DbContext` here — that's the EF Core footgun this pattern avoids in a WPF app with overlapping async calls.

### App — MVVM, manual composition root, no DI container

`App.xaml.cs.OnStartup` is the entire composition root — it loads settings, builds `CatalogRepository`/`SessionImporter`, constructs `MainViewModel`, and shows `MainWindow`. It shows `Views/SplashWindow` first and loads the library before the main window (the telescope scan runs after); `LibraryViewModel.LoadStatus` is the splash text, so keep slow load steps off the UI thread and give each one a status. There's no DI container; wiring changes happen by hand in `MainViewModel` (see `BuildServices`/`ApplySettings`).

ViewModels use CommunityToolkit.Mvvm source generators (`[ObservableProperty]`, `[RelayCommand]`) — a `private` field like `_isLoading` generates a public `IsLoading` property, and a method like `LoadAsync()` generates a `LoadCommand`. `DeviceViewModel` exposes a `SessionsImported` event that `MainViewModel` wires to `Library.LoadCommand` so importing on the Device tab refreshes the Library tab.

UI theme is MaterialDesignInXaml (v5.3.2). Note for this version specifically: `<materialDesign:BundledTheme>` alone only gives you the color palette — the named control styles (`MaterialDesignRaisedButton`, `MaterialDesignOutlinedTextBox`, etc.) come from a separately-merged `MaterialDesign2.Defaults.xaml` (see `App.xaml`). Brand colors are applied by overriding the `PrimaryHue*Brush`/`SecondaryHue*Brush` keys directly in `App.xaml` after the merge, rather than relying on `BundledTheme`'s fixed named-swatch palette.

`backgrounds/*.jpg` (space telescope PR images) are copied to the app's output `Backgrounds/` folder via a `Content` item in the csproj; `BackgroundImagePicker` picks one at random on each launch.

### Gotcha: implicit usings don't include System.IO here

The WPF app project's implicit usings do not pull in `System.IO` — `Directory`/`Path`/`File` need an explicit `using System.IO;` in App-project files (this has bitten every helper/viewmodel that touches the filesystem so far).
