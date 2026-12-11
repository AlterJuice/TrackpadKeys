// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace TrackpadKeys;

/// <summary>
/// User interface text. English is built in; other languages are flat JSON files in the "lang" folder
/// (e.g. lang/uk.json) that override any of these keys. Missing keys fall back to English.
/// </summary>
internal static class Strings
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "lang");

    private static readonly Dictionary<string, string> English = new()
    {
        ["language.name"] = "English",
        ["menu.profile"] = "Profile",
        ["menu.keyboard"] = "Keyboard",
        ["menu.openLayouts"] = "Open keyboards folder",
        ["menu.print"] = "Print template 1:1",
        ["menu.autocorrect"] = "Word correction",
        ["menu.swipe"] = "Swipe typing",
        ["menu.noWordList"] = " (no word list)",
        ["menu.pause"] = "Pause",
        ["menu.hint"] = "On-screen hint",
        ["hint.always"] = "Always",
        ["hint.timeout"] = "Hide after touch",
        ["hint.off"] = "Off",
        ["menu.language"] = "Language",
        ["menu.openSettings"] = "Open settings",
        ["menu.reload"] = "Reload settings",
        ["menu.record"] = "Log taps (for analysis)",
        ["menu.invert"] = "Flip top/bottom",
        ["menu.debug"] = "Debug (coordinates)",
        ["menu.exit"] = "Exit",
        ["msg.noInput"] = "Could not connect to the trackpad input.",
        ["msg.welcome"] = "Light tap: a letter. Press until it clicks: a mouse click. Right-click this icon for the menu.",
        ["overlay.hint"] = "trackpad to scale · tap: letter · press: click",
        ["overlay.swipe"] = "swipe: ",
        ["overlay.noWords"] = "swipe needs a word list: words\\{0}.txt",
        ["print.note"] = "Print at <b>100%</b> scale (turn off “fit to page”), then check the 50 mm ruler. " +
                         "The dashed line is the trackpad outline: cut along it.",
        ["print.ruler"] = "50 mm: check with a ruler",
    };

    private static Dictionary<string, string> _current = new(English);
    public static string Language { get; private set; } = "en";

    public static string T(string key) => _current.TryGetValue(key, out var s) ? s : key;

    /// <summary>Switches the UI language ("en" or the name of a file in the lang folder).</summary>
    public static void Use(string language)
    {
        _current = new(English);
        Language = "en";
        var file = Path.Combine(Folder, language + ".json");
        if (language == "en" || !File.Exists(file)) return;
        try
        {
            var extra = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file),
                new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (extra == null) return;
            foreach (var (k, v) in extra) _current[k] = v;
            Language = language;
        }
        catch { /* a broken file leaves English */ }
    }

    /// <summary>English plus every lang/*.json file: (id, name shown in the menu).</summary>
    public static IEnumerable<(string id, string name)> Available()
    {
        yield return ("en", "English");
        if (!Directory.Exists(Folder)) yield break;
        foreach (var f in Directory.GetFiles(Folder, "*.json").OrderBy(f => f))
        {
            string id = Path.GetFileNameWithoutExtension(f), name = id;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(f),
                    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                if (doc.RootElement.TryGetProperty("language.name", out var n)) name = n.GetString() ?? id;
            }
            catch { }
            yield return (id, name);
        }
    }
}
