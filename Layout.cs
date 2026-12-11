// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace TrackpadKeys;

internal enum KeyAction { Char, Shift, Back, Enter, Space, Lang, Layer, None }

/// <param name="Shifted">What the key types with Shift (null = upper-case of Text).</param>
/// <param name="Target">For Layer keys: the id of the layer it switches to.</param>
internal sealed record Key(string Label, KeyAction Action, string Text = "", float W = 1f, string? Shifted = null, string? Target = null);

/// <summary>One layer of a keyboard file, e.g. "UA", "EN" or "?123".</summary>
internal sealed class LayerDef
{
    public string Id { get; set; } = "";
    public bool Cycle { get; set; } = true;   // reached with the {lang} key; false for e.g. a symbols layer
    public string? Dict { get; set; }         // e.g. "uk": words/uk.txt (if present) helps on this layer
    public string[] Rows { get; set; } = [];
}

/// <summary>A keyboard file from the layouts folder.</summary>
internal sealed class LayoutDef
{
    public string Name { get; set; } = "";
    public List<LayerDef> Layers { get; set; } = new();
}

/// <summary>
/// Keyboard layouts, loaded from layouts/*.json. Each row is a line of space-separated keys:
///   й        a key that types "й" (Shift: "Й")
///   1/!      types "1", with Shift "!"
///   {back} {enter} {shift} {space} {lang} {gap}   special keys; {space:6} = six key widths wide
///   {layer:?123}  switches to the layer "?123" and back
/// Coordinates are normalized to the keyboard zone; every row is stretched to the full width.
/// </summary>
internal sealed class Layout
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "layouts");

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>All keyboard files: file name without .json -> definition.</summary>
    public static Dictionary<string, LayoutDef> LoadAll()
    {
        var all = new Dictionary<string, LayoutDef>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(Folder)) return all;
        foreach (var f in Directory.GetFiles(Folder, "*.json").OrderBy(f => f))
        {
            try
            {
                var d = JsonSerializer.Deserialize<LayoutDef>(File.ReadAllText(f), Json);
                if (d != null && d.Layers.Count > 0) all[Path.GetFileNameWithoutExtension(f)] = d;
            }
            catch { /* a broken file is skipped; the others still load */ }
        }
        return all;
    }

    private static readonly Dictionary<string, string> Legacy = new() { ["pc"] = "ua-en-pc", ["phone"] = "ua-en-phone" };

    private (LayerDef def, Key[][] rows)[] _layers = [];
    private int _layer, _langLayer; // current layer; last {lang} layer (to come back from symbols)

    public string Set { get; private set; } = "";
    public string Name { get; private set; } = "";
    public bool Shift { get; set; }

    /// <summary>Switches to a keyboard file (by name). Falls back to the first one found, or a built-in QWERTY.</summary>
    public void UseSet(string set)
    {
        var all = LoadAll();
        if (Legacy.TryGetValue(set, out var l) && !all.ContainsKey(set)) set = l;
        if (!all.TryGetValue(set, out var def))
        {
            (set, def) = all.TryGetValue("ua-en-pc", out var d0) ? ("ua-en-pc", d0)
                       : all.Count > 0 ? (all.Keys.First(), all.Values.First()) : ("builtin", Builtin);
        }
        Set = set;
        Name = def.Name;
        _layers = def.Layers.Select(x => (x, x.Rows.Select(ParseRow).ToArray())).ToArray();
        _layer = _langLayer = 0;
        Shift = false;
    }

    private static readonly LayoutDef Builtin = new()
    {
        Name = "QWERTY",
        Layers = { new LayerDef { Id = "EN", Rows = [
            "`/~ 1/! 2/@ 3/# 4/$ 5/% 6/^ 7/& 8/* 9/( 0/) -/_ =/+ {back:1.5}",
            "q w e r t y u i o p [/{ ]/} \\/|",
            "a s d f g h j k l ;/: '/\" {enter:1.75}",
            "{shift:1.5} z x c v b n m ,/< ./> //? {shift:1.5}",
            "{lang:1.5} - {space:7} ? !"] } },
    };

    private static Key[] ParseRow(string row) =>
        row.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(ParseKey).ToArray();

    private static Key ParseKey(string t)
    {
        if (t.Length > 2 && t[0] == '{' && t[^1] == '}')
        {
            var p = t[1..^1].Split(':');
            float W(int i, float def) =>
                p.Length > i && float.TryParse(p[i], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var w) ? w : def;
            switch (p[0].ToLowerInvariant())
            {
                case "back": return new Key("⌫", KeyAction.Back, W: W(1, 1.5f));
                case "enter": return new Key("↵", KeyAction.Enter, W: W(1, 1.75f));
                case "shift": return new Key("⇧", KeyAction.Shift, W: W(1, 1.5f));
                case "space": return new Key("␣", KeyAction.Space, W: W(1, 6f));
                case "lang": return new Key("🌐", KeyAction.Lang, W: W(1, 1.5f));
                case "gap": return new Key("", KeyAction.None, W: W(1, 0.5f));
                case "layer" when p.Length > 1: return new Key(p[1], KeyAction.Layer, W: W(2, 1.5f), Target: p[1]);
            }
        }
        // "1/!" = "1", Shift "!"; a lone "/" is just a slash
        int slash = t.IndexOf('/', 1);
        return slash > 0 && slash < t.Length - 1
            ? new Key(t[..slash], KeyAction.Char, t[..slash], 1f, t[(slash + 1)..])
            : new Key(t, KeyAction.Char, t);
    }

    private LayerDef Current => _layers[_layer].def;
    public string LayerId => _layers.Length > 0 ? Current.Id : "";
    public Key[][] Rows => _layers.Length > 0 ? _layers[_layer].rows : [];

    /// <summary>Layers reached with {lang}, with their rows (for printing two alphabets on one key).</summary>
    public IEnumerable<(string id, Key[][] rows)> LangLayers =>
        _layers.Where(l => l.def.Cycle).Select(l => (l.def.Id, l.rows));

    private string Typed(Key k) => !Shift ? k.Text : k.Shifted ?? k.Text.ToUpperInvariant();

    /// <summary>What pressing this Char key would type right now (respecting Shift).</summary>
    public string TypedText(Key k) => Typed(k);

    /// <summary>Word list of the current layer ("uk", "en", ...) for language help and swipe typing, or null.</summary>
    public string? Dict => _layers.Length > 0 ? Current.Dict : null;

    /// <summary>Every word list any keyboard file asks for.</summary>
    public static IEnumerable<string> AllDicts() =>
        LoadAll().Values.SelectMany(d => d.Layers).Select(l => l.Dict).OfType<string>().Distinct();

    public string LabelOf(Key k) => k.Action switch
    {
        KeyAction.Char => Typed(k),
        KeyAction.Layer => LayerId == k.Target ? "ABC" : k.Label,
        KeyAction.Lang => _layers.Length > 0 ? _layers[_langLayer].def.Id : "🌐",
        _ => k.Label,
    };

    public IEnumerable<(Key key, RectangleF rect)> Geometry() => Geometry(Rows);

    public static IEnumerable<(Key key, RectangleF rect)> Geometry(Key[][] rows)
    {
        float rh = 1f / Math.Max(1, rows.Length);
        for (int r = 0; r < rows.Length; r++)
        {
            float total = rows[r].Sum(k => k.W);
            float x = 0;
            foreach (var k in rows[r])
            {
                float w = k.W / total;
                yield return (k, new RectangleF(x, r * rh, w, rh));
                x += w;
            }
        }
    }

    public Key? Hit(float x, float y)
    {
        foreach (var (k, rc) in Geometry())
            if (x >= rc.Left && x < rc.Right && y >= rc.Top && y < rc.Bottom)
                return k.Action == KeyAction.None ? null : k;
        return null;
    }

    public void Press(Key k)
    {
        switch (k.Action)
        {
            case KeyAction.Char:
                Native.SendUnicode(Typed(k));
                Shift = false;
                break;
            case KeyAction.Space: Native.SendVk(0x20); break;
            case KeyAction.Back: Native.SendVk(0x08); break;
            case KeyAction.Enter: Native.SendVk(0x0D); break;
            case KeyAction.Shift: Shift = !Shift; break;
            case KeyAction.Lang:
                // next layer that takes part in the cycle
                for (int i = 1; i <= _layers.Length; i++)
                {
                    int n = (_langLayer + i) % _layers.Length;
                    if (_layers[n].def.Cycle) { _layer = _langLayer = n; break; }
                }
                Shift = false;
                break;
            case KeyAction.Layer:
                int target = Array.FindIndex(_layers, l => l.def.Id == k.Target);
                _layer = target < 0 || _layer == target ? _langLayer : target;
                Shift = false;
                break;
        }
    }
}
