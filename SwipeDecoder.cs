// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

namespace TrackpadKeys;

/// <summary>
/// Gesture ("swipe") typing in the spirit of SHARK2 (Zhai &amp; Kristensson): the finger path is compared with the
/// ideal path of each dictionary word (a polyline through its letters' key centres), both resampled to N points.
/// Two channels: location (absolute positions) and shape (positions relative to the path's own centroid,
/// so a hand that is shifted a bit still matches). Word frequency breaks ties.
/// </summary>
internal static class SwipeDecoder
{
    private const int N = 32;

    public static List<(string word, float score)> Decode(
        IReadOnlyList<(float x, float y)> path, IReadOnlyDictionary<char, (float x, float y)> centres,
        IEnumerable<(string word, float logF)> words, float sigmaMm, float freqWeight, int top = 4)
    {
        var res = new List<(string, float)>();
        if (path.Count < 2) return res;
        var p = Resample(path);
        var (pcx, pcy) = Centroid(p);
        float pathLen = Length(path);
        var (sx, sy) = path[0];
        var (ex, ey) = path[^1];
        float endR = 2.5f * sigmaMm;                     // start/end must be near the first/last letter
        float s2 = 2 * sigmaMm * sigmaMm;

        var tmpl = new List<(float x, float y)>(16);
        foreach (var (w, logF) in words)
        {
            if (w.Length < 2) continue;
            if (!centres.TryGetValue(w[0], out var c0) || !centres.TryGetValue(w[^1], out var c1)) continue;
            if (Sq(c0.x - sx, c0.y - sy) > endR * endR || Sq(c1.x - ex, c1.y - ey) > endR * endR) continue;

            tmpl.Clear();
            bool ok = true;
            foreach (char ch in w)
            {
                if (!centres.TryGetValue(ch, out var c)) { ok = false; break; }
                if (tmpl.Count == 0 || tmpl[^1] != c) tmpl.Add(c); // a double letter is one point on the path
            }
            if (!ok) continue;
            float tl = Length(tmpl);
            if (tmpl.Count == 1) { if (pathLen > 3 * sigmaMm) continue; }
            else if (pathLen < 0.4f * tl - sigmaMm || pathLen > 2.5f * tl + 2 * sigmaMm) continue;

            var t = Resample(tmpl);
            var (tcx, tcy) = Centroid(t);
            float loc = 0, shape = 0;
            for (int i = 0; i < N; i++)
            {
                loc += Sq(p[i].x - t[i].x, p[i].y - t[i].y);
                shape += Sq(p[i].x - pcx - (t[i].x - tcx), p[i].y - pcy - (t[i].y - tcy));
            }
            // ~8 "independent" observations per gesture; shape counts double so a shifted hand still works
            float score = -8f * (0.5f * loc + shape) / N / s2 + freqWeight * logF;
            res.Add((w, score));
        }
        res.Sort((a, b) => b.Item2.CompareTo(a.Item2));
        if (res.Count > top) res.RemoveRange(top, res.Count - top);
        return res;
    }

    private static float Sq(float dx, float dy) => dx * dx + dy * dy;

    private static float Length(IReadOnlyList<(float x, float y)> pts)
    {
        float l = 0;
        for (int i = 1; i < pts.Count; i++) l += MathF.Sqrt(Sq(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y));
        return l;
    }

    private static (float x, float y) Centroid((float x, float y)[] p)
    {
        float x = 0, y = 0;
        foreach (var q in p) { x += q.x; y += q.y; }
        return (x / p.Length, y / p.Length);
    }

    /// <summary>N points evenly spaced along the polyline.</summary>
    private static (float x, float y)[] Resample(IReadOnlyList<(float x, float y)> pts)
    {
        var r = new (float x, float y)[N];
        float total = Length(pts);
        if (pts.Count == 1 || total < 1e-3f) { Array.Fill(r, pts[0]); return r; }
        float step = total / (N - 1), acc = 0;
        int seg = 1;
        r[0] = pts[0];
        for (int i = 1; i < N; i++)
        {
            float target = i * step;
            while (seg < pts.Count)
            {
                float d = MathF.Sqrt(Sq(pts[seg].x - pts[seg - 1].x, pts[seg].y - pts[seg - 1].y));
                if (acc + d >= target || seg == pts.Count - 1)
                {
                    float f = d > 0 ? Math.Clamp((target - acc) / d, 0, 1) : 0;
                    r[i] = (pts[seg - 1].x + f * (pts[seg].x - pts[seg - 1].x), pts[seg - 1].y + f * (pts[seg].y - pts[seg - 1].y));
                    break;
                }
                acc += d; seg++;
            }
        }
        r[N - 1] = pts[^1];
        return r;
    }
}
