// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrackpadKeys;

/// <summary>One keyboard setup. Sizes are in millimetres before scaling.</summary>
internal sealed class Profile
{
    public string Name { get; set; } = "";
    public string Layout { get; set; } = "ua-en-pc"; // a file name from the layouts folder, without .json
    public float Scale { get; set; } = 1f;       // multiplies key width and height
    public float RowHeightMm { get; set; } = 18f;
    public float WidthMm { get; set; } = 160f;   // whole keyboard width (clamped to the pad)
    public float BottomGapMm { get; set; } = 18f; // free strip under the bottom row (plain mouse)
    public float OffsetXMm { get; set; } = 0f;   // shift right (+) / left (-) from the centre
}

internal sealed class Settings
{
    public string ActiveProfile { get; set; } = "full";
    // Active (touch-sensitive) area of the trackpad, mm. Used for the on-screen hint and for 1:1 printing.
    public float PadWidthMm { get; set; } = 160f;
    public float PadHeightMm { get; set; } = 115f;
    public string UiLanguage { get; set; } = "en";   // "en" or a file name from the lang folder, e.g. "uk"
    public string HintMode { get; set; } = "always"; // "always" | "timeout" | "off"
    public int HintTimeoutMs { get; set; } = 5000;

    // Language help (Ukrainian): likely letters get bigger invisible targets; words are corrected after space.
    public bool Autocorrect { get; set; } = true;
    // Swipe typing: one finger that starts on the keyboard and slides draws a whole word.
    public bool SwipeTyping { get; set; } = true;
    public float SwipeSigmaMm { get; set; } = 7f;     // how far the path may wander from the key centres
    public float SwipeFreqWeight { get; set; } = 0.6f; // how much word frequency matters for swipes
    public float LetterWeight { get; set; } = 0.5f; // how much letter probability bends the key choice
    public float WordWeight { get; set; } = 0.8f;   // how much word frequency matters in correction
    public float SigmaXMm { get; set; } = 6f;       // typical finger scatter, mm
    public float SigmaYMm { get; set; } = 5f;

    public Dictionary<string, Profile> Profiles { get; set; } = new()
    {
        ["full"] = new Profile { Name = "Full width", Layout = "ua-en-pc", RowHeightMm = 15f, WidthMm = 160f, BottomGapMm = 4f },
        ["pc"] = new Profile { Name = "Compact", Layout = "ua-en-pc", RowHeightMm = 15.5f, WidthMm = 140f, BottomGapMm = 6f },
        // Measured from Gboard on Pixel 8 Pro: 69.2 mm wide, 8.5 mm rows (here 1.25x larger).
        ["phone"] = new Profile { Name = "Phone-like", Layout = "ua-en-phone", Scale = 1.25f, RowHeightMm = 8.5f, WidthMm = 69.2f, BottomGapMm = 10f },
    };

    [JsonIgnore]
    public Profile Active => Profiles.TryGetValue(ActiveProfile, out var p) ? p : Profiles.Values.First();

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "settings.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json);
                if (s != null && s.Profiles.Count > 0) return s;
            }
        }
        catch { /* broken file -> defaults */ }
        var d = new Settings();
        d.Save();
        return d;
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
}
