# TrackpadKeys

English · [Українська](README.uk.md)

<video src="https://github.com/user-attachments/assets/cd46654e-0f15-4994-aa4c-d1c865340116">
  Swipe typing on a Magic Trackpad: the hand on the trackpad above, the screen below
</video>

<p align="center"><i>Swiping "hello how is it going" on a bare trackpad. Top: the hand, bottom: the on-screen hint and Notepad.</i></p>

Turns an Apple Magic Trackpad into a keyboard on Windows. The keyboard lives right on the trackpad surface, and its template can be printed at 1:1 scale as a sticker or an overlay.

- **light one-finger tap**: the letter under the finger;
- **press until it clicks** (haptic click): a normal mouse click, selection, dragging;
- **moving** a finger that starts outside the keyboard: the cursor; **2+ fingers**: the usual Windows gestures;
- **swipe over the keyboard**: a whole word (only with a word list, see below);
- on-screen hint: the trackpad to scale, with the keys and your finger at their real positions.

## Download

Get the latest zip from [Releases](https://github.com/AlterJuice/TrackpadKeys/releases), unpack it anywhere and run `TrackpadKeys.exe` (.NET is included). Windows SmartScreen may warn because the exe is not code-signed: choose "More info → Run anyway". Every release is built on GitHub from this code; you can check a download with `gh attestation verify <zip> --repo AlterJuice/TrackpadKeys`.

## Requirements

- Windows 10/11;
- a Magic Trackpad (tested with the USB-C Magic Trackpad) with a Precision Touchpad driver, for example [vitoplantamura/MagicTrackpad2ForWindows](https://github.com/vitoplantamura/MagicTrackpad2ForWindows);
- [.NET 9 SDK](https://dotnet.microsoft.com/download) to build it.

```
dotnet build -c Release
bin\Release\net9.0-windows\TrackpadKeys.exe
```

The app lives in the system tray: right-click its icon for the menu.

## Keyboards

Keyboards are JSON files in the `layouts` folder (menu → Keyboard → Open keyboards folder). Included:

| file | what it is |
|---|---|
| `en-qwerty.json` | English QWERTY |
| `ua-en-pc.json` | Ukrainian + English, like a Windows keyboard |
| `ua-en-phone.json` | phone-like (Gboard proportions), with a symbols layer |

To make your own, copy a file and edit its rows. Each row lists keys separated by spaces:

| write | key |
|---|---|
| `q` | types "q" (with Shift: "Q") |
| `1/!` | types "1", with Shift "!" |
| `{back}` `{enter}` `{shift}` `{space}` | Backspace, Enter, Shift, space |
| `{lang}` | next language (next layer with `"cycle": true`) |
| `{layer:?123}` | switches to the layer `?123` and back |
| `{gap}` | empty space |
| `{space:7}` | any special key with a width, in normal key widths |

Every row is stretched to the full keyboard width. The keyboard's size and place on the trackpad come from the **profile** in `settings.json`: `widthMm`, `rowHeightMm`, `bottomGapMm`, `offsetXMm`, `scale`.

## Printing 1:1

Menu → Print template 1:1 opens a page in your browser. Print it at **100%** scale (turn off "fit to page") and check the 50 mm ruler. The dashed line is the trackpad outline. Works for paper, clear sticker film, a cutting plotter or a laser cutter.

The trackpad's active area is set in `settings.json` (`padWidthMm`, `padHeightMm`, 160 × 115 mm by default). Check it on your trackpad before printing a sticker.

## Interface language

The interface is in English. Other languages are files in the `lang` folder (menu → Language). Ukrainian is included (`lang/uk.json`). To add a language, copy that file, translate the values and keep the keys.

## Word lists (optional)

Swipe typing and word correction need a word-frequency list for the language of the current keyboard layer (`"dict": "en"` in the layout file means `words/en.txt`). The lists are not part of this repository. Download them with:

```
powershell -ExecutionPolicy Bypass -File tools\get-wordlists.ps1 en uk
```

They come from [hermitdave/FrequencyWords](https://github.com/hermitdave/FrequencyWords) (CC BY-SA 4.0). Any list with one `word frequency` per line works.

## License

[MIT](LICENSE) © 2026 [AlterJuice](https://github.com/AlterJuice). Every source file carries this copyright notice. Please keep it when you copy or adapt the code.
