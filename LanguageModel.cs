// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

namespace TrackpadKeys;

/// <summary>
/// Ukrainian language knowledge from a word-frequency list (uk_words.txt: word TAB frequency-per-million):
///  - a character 4-gram model: how likely each next letter is after the last few letters;
///  - a word list for whole-word correction after space.
/// </summary>
internal sealed class LanguageModel
{
    private const int Order = 4; // context of up to 3 previous characters
    private const string Alphabet = "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя' ";

    private readonly Dictionary<string, (Dictionary<char, float> next, float total)> _ctx = new();
    private readonly Dictionary<int, List<(string word, float logF)>> _byLen = new();
    private readonly Dictionary<string, float> _logF = new();

    public IEnumerable<(string word, float logF)> Words => _byLen.Values.SelectMany(l => l);

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "uk_words.txt");

    public static LanguageModel? TryLoad()
    {
        if (!File.Exists(FilePath)) return null;
        var m = new LanguageModel();
        foreach (var line in File.ReadLines(FilePath))
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0 || !float.TryParse(line.AsSpan(tab + 1), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float f) || f <= 0) continue;
            string w = line[..tab];
            float logF = MathF.Log(f);
            m._logF[w] = logF;
            if (!m._byLen.TryGetValue(w.Length, out var list)) m._byLen[w.Length] = list = new();
            list.Add((w, logF));

            // character n-grams; weight dampened so the most frequent words don't dominate
            float wt = MathF.Log(1f + f);
            string s = new string(' ', Order - 1) + w + " ";
            for (int i = Order - 1; i < s.Length; i++)
                for (int n = 0; n < Order; n++)
                {
                    string c = s.Substring(i - n, n);
                    if (!m._ctx.TryGetValue(c, out var e)) e = (new Dictionary<char, float>(), 0f);
                    e.next[s[i]] = e.next.GetValueOrDefault(s[i]) + wt;
                    m._ctx[c] = (e.next, e.total + wt);
                }
        }
        return m;
    }

    /// <summary>P(next char | previous text), interpolated over context lengths 0..3.</summary>
    public float PChar(string history, char ch)
    {
        string h = new string(' ', Order - 1) + history;
        float p = 1f / Alphabet.Length;
        for (int n = 0; n < Order; n++)
        {
            string c = h.Substring(h.Length - n, n);
            if (!_ctx.TryGetValue(c, out var e)) continue;
            float lam = e.total / (e.total + e.next.Count);
            p = lam * e.next.GetValueOrDefault(ch) / e.total + (1 - lam) * p;
        }
        return p;
    }

    /// <summary>
    /// Best dictionary word for a sequence of taps (pad mm), given where each letter's centre is.
    /// Returns the typed word itself unless a dictionary word explains the taps clearly better.
    /// </summary>
    public string BestWord(IReadOnlyList<(float x, float y)> taps, string typed,
        IReadOnlyDictionary<char, (float x, float y)> centres, float sx, float sy, float weight)
    {
        float Spatial(char ch, int i)
        {
            if (!centres.TryGetValue(ch, out var c)) return -1e6f;
            float dx = (taps[i].x - c.x) / sx, dy = (taps[i].y - c.y) / sy;
            return -(dx * dx + dy * dy) / 2;
        }

        float unknown = MathF.Log(1e-4f);
        float bestScore = weight * _logF.GetValueOrDefault(typed, unknown);
        for (int i = 0; i < typed.Length; i++) bestScore += Spatial(typed[i], i);
        string best = typed;

        if (!_byLen.TryGetValue(taps.Count, out var list)) return best;
        foreach (var (w, logF) in list)
        {
            float s = weight * logF;
            for (int i = 0; i < w.Length && s > bestScore; i++) s += Spatial(w[i], i);
            if (s > bestScore) { bestScore = s; best = w; }
        }
        return best;
    }
}
