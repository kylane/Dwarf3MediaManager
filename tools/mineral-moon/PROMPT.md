# Add a "Mineral moon" button

Add a button to the Library session card that runs `tools/mineral-moon/mineral_moon.py` on that session's stack and makes the result the session's hero image. Read CLAUDE.md and docs/dwarf3-format-notes.md first.

## The script (already tested, treat it as finished)

    python mineral_moon.py STACK.fits --detail STACK.png --out OUTDIR --hero OUTDIR/hero.jpg

- STACK is `stacked-16_*.fits` in the session folder. `--detail` is the matching `stacked-16_*.png`; leave it off if there isn't one.
- It writes subtle and vivid PNG and TIFF files to OUTDIR. `--hero` also saves the vivid version as a JPEG.
- A non-zero exit means failure, with the reason on stderr. A `WARNING:` line on stdout means it succeeded without the extra sharpening.
- Needs the packages in `requirements.txt` beside it. It takes a while on a full frame, so it must not block the UI.

## Behaviour

- Show the button only for moon sessions (target name contains "Moon") that have a `stacked-16_*.fits`.
- OUTDIR is a `mineral` subfolder of the session folder. Never modify or overwrite the telescope's own files.
- Add a nullable `HeroImagePath` to `Session`, with an EF migration. The card thumbnail, the click-to-preview image and the Targets view use it when the file exists, and fall back to what they do now when it doesn't.
- `UpsertSessionAsync` copies every value from a freshly scanned session, so make sure a re-import doesn't wipe `HeroImagePath`. It currently looks as though it would wipe `Rating` and `TagsRaw` too: check, and fix all three if so.
- While it runs, show progress on that card and disable its button. Report errors through the existing banner, including a clear message if Python or a package is missing, with the pip command to fix it.
- Let the user remove the hero image and go back to the original thumbnail.
- Find Python via `py -3`, then `python`. Pass arguments with `ProcessStartInfo.ArgumentList`, not a concatenated string, because the file names have spaces.
- Copy the script and requirements to the build output from the App csproj.

## Done when

`dotnet build` has no new warnings, `dotnet test` passes (add tests for preserving the user fields on upsert), and running the app on a real moon session produces the hero image. Update CLAUDE.md and README.md to mention the feature. Don't commit until I've tried it.
