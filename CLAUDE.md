# TrackpadKeys: notes for development

Windows tray app (C#, .NET 9, WinForms) that turns an Apple Magic Trackpad into a keyboard.
Needs a Precision Touchpad driver for the trackpad (e.g. vitoplantamura/MagicTrackpad2ForWindows).

## Conventions
- Everything in English: UI, code, comments. Other UI languages only as `lang/<id>.json`.
- Every source file starts with the copyright header (MIT, AlterJuice). Keep it in new files.
- Word lists (`words/*.txt`) and personal files (`settings.json`, `taps.csv`, `swipes.csv`) are never committed.
- Commits in this repo use the author `AlterJuice <32757860+AlterJuice@users.noreply.github.com>` (repo-local git config).

## Build, run, release
- `dotnet build -c Release`, then run `bin\Release\net9.0-windows\TrackpadKeys.exe`.
  Stop the running app first, or the build cannot replace the exe.
- Release: `git tag vX.Y.Z && git push origin vX.Y.Z`. The workflow `.github/workflows/release.yml` builds a
  single self-contained exe, zips it with `layouts`, `lang`, `tools` and the docs, attests provenance, and publishes the release.

## Code map
- `PtpDevice.cs`: Raw Input / HID parsing of the touchpad reports (Apple devices only).
- `Engine.cs`: what a touch means (tap = key, slide from the keyboard = swipe word, press = mouse click), language help, logs.
- `Layout.cs`: keyboard files `layouts/*.json` (row syntax: `й`, `1/!`, `{back}`, `{space:7}`, `{lang}`, `{layer:?123}`, `{gap}`).
  A layer's `"dict": "en"` picks `words/en.txt`.
- `LanguageModel.cs`: word list -> letter 4-gram model + word frequencies. `SwipeDecoder.cs`: SHARK2-style path matching.
- `OverlayForm.cs`: on-screen hint, trackpad to scale. `PrintTemplate.cs`: 1:1 printable HTML/SVG.
- `Settings.cs`: `settings.json` next to the exe (profiles: keyboard size/place in mm; `padWidthMm`/`padHeightMm`).
- `Strings.cs`: UI text (English built in, `lang/*.json` override). `Program.cs`: tray menu, mouse hook, test modes.

## Test modes (no trackpad needed)
- `TrackpadKeys.exe --swipetest <profile> <noise mm> <out.txt> [en]`: simulated sloppy swipes, prints top-1/top-4 accuracy.
- `TrackpadKeys.exe --replay <taps.csv> <from HH:mm:ss> <to HH:mm:ss> <profile> <out.txt> [nolang]`: re-types logged taps.
- `TrackpadKeys.exe --print <profile>`: writes the print template (path in `print-path.txt`).

## Demo videos
With "Log taps" on, `taps.csv` / `swipes.csv` hold millisecond times. Screen recording start = file mtime minus duration;
Pixel phone videos have the UTC start time in the file name (`PXL_YYYYMMDD_HHMMSSmmm`). Cut both to the first logged event
and stack them with ffmpeg (phone: `transpose=2`, crop to the trackpad).
