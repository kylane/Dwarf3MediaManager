# Dwarf3 Media Manager

A Windows desktop app for cataloging and importing astrophotography sessions captured by a [Dwarf3](https://www.dwarflab.com/) smart telescope.

![Dwarf3 Media Manager](Dwarf3MediaManager.png)

## What This Does

The Dwarf3 stores every capture as a folder on its own mass-storage drive, with no built-in way to browse, rate, or manage them once you've got more than a handful. This app gives you a proper library: a **Library** tab for everything you've already imported, and an **On Telescope** tab that shows what's actually on the device right now — including sessions you've already imported, clearly flagged, so you always know what's safe to clear off the drive.

Your album folder (a plain directory of session folders plus a SQLite catalog) is the entire source of truth. Move it, back it up, or plug it into another PC and the whole library comes with it — no separate database server, no cloud dependency.

## Features

- **Import from the device** — plug the Dwarf3 in over USB-C, and connected-device detection is automatic. Copy sessions in, or copy-then-remove to free up space on the telescope, with a batch conflict dialog (overwrite/skip, with an apply-to-all option) if something's already been imported.
- **Star ratings & tags** on every session, plus free-text search across target, camera, status, and tags.
- **Targets view** — fold the whole library into one card per target, showing total integration time, session count, and best rating, right from the sort dropdown.
- **In-window full-size preview** — click any thumbnail to see the stacked image at full resolution without leaving the app.
- **Mineral moon** — on a moon session with a FITS stack, one button makes a colour-enhanced image and uses it as the session's picture. Output goes in a `mineral` subfolder, including a 2x upscaled `share.png` that **Open share image** shows in Explorer; the telescope's files are left alone, and you can switch back at any time. The button hides once the images exist; remove the hero image to make them again. Needs Python 3: `py -3 -m pip install -r tools/mineral-moon/requirements.txt`.
- **AstroWizard and StackingWizard** — one click opens a session's stacked FITS in AstroWizard, or starts StackingWizard with its folder picker on that session (it takes no launch arguments, so the app sets `last_folder` in its settings file). Set where they live in Settings; by default the album folder.
- **Reveal in Explorer** — jump straight to a session's folder in the album, scrolled into view, from its card.
- **Self-healing catalog** — sessions whose folder has vanished (renamed, deleted, replaced by a re-capture) get pruned automatically on refresh, with a dismissable banner telling you what happened.
- **Your own captures as backgrounds** — the app's background art shuffles between bundled space-telescope imagery and your own stacked images.

## Tech Stack

- **UI**: WPF (.NET 8), MVVM via [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [MaterialDesignInXaml](http://materialdesigninxaml.net/) for theming
- **Storage**: SQLite via EF Core — the catalog database lives inside the album folder itself
- **Format**: the Dwarf3's on-disk layout isn't officially documented; it was reverse-engineered from a real ~100-session sample library (see [`docs/dwarf3-format-notes.md`](docs/dwarf3-format-notes.md))

## Getting Started

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download) and Windows (WPF).

```bash
dotnet build                                                                   # build everything
dotnet run --project src/Dwarf3MediaManager.App/Dwarf3MediaManager.App.csproj  # run the app
dotnet test                                                                    # run tests
```

On first launch, set your album folder in Settings (defaults to `H:\Astro`) — that's where imported sessions and the catalog database will live.

## How It Works

Three projects under `src/`:

- **`Dwarf3MediaManager.Core`** — no UI dependencies. Scanning the device (`Dwarf3SessionScanner`), mapping scanned sessions into catalog rows (`SessionMapper`), copying/importing (`SessionImporter`), and reconciling anything sitting in the album that isn't cataloged yet (`AlbumReconciler`).
- **`Dwarf3MediaManager.App`** — WPF, MVVM, no DI container — `App.xaml.cs` is the entire composition root.
- **`Dwarf3MediaManager.Core.Tests`** — xUnit.

`CatalogRepository` opens a short-lived EF Core `DbContext` per call rather than holding one open for the app's lifetime, which avoids the usual EF Core footguns in a WPF app with overlapping async calls.

## License

MIT — see [LICENSE](LICENSE).
