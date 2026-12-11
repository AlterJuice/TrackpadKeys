// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Net;
using System.Text;

namespace TrackpadKeys;

/// <summary>
/// A printable 1:1 template of the active profile: the trackpad outline and every key at its real size and place,
/// as an HTML page with an SVG drawn in millimetres. Print at 100% to make a sticker or an overlay.
/// </summary>
internal static class PrintTemplate
{
    private const float Margin = 10f; // mm around the trackpad outline

    public static string Write(Engine e)
    {
        var inv = CultureInfo.InvariantCulture;
        string F(float v) => v.ToString("0.##", inv);
        string X(string s) => WebUtility.HtmlEncode(s);

        float pw = Engine.PadWmm, ph = Engine.PadHmm;
        float kl = e.KeyboardLeft * pw, kt = e.KeyboardTop * ph;
        float kw = (e.KeyboardRight - e.KeyboardLeft) * pw, kh = (e.KeyboardBottom - e.KeyboardTop) * ph;
        float w = pw + 2 * Margin, h = ph + 2 * Margin + 14;

        var langs = e.Layout.LangLayers.ToList();
        var main = langs.Count > 0 ? langs[0].rows : e.Layout.Rows;
        // a second alphabet is printed small in the corner when its rows have the same keys count
        var second = langs.Skip(1).Select(l => l.rows)
            .FirstOrDefault(r => r.Length == main.Length && r.Select(x => x.Length).SequenceEqual(main.Select(x => x.Length)));
        var secondKeys = second == null ? null : Layout.Geometry(second).Select(g => g.key).ToList();
        string langLabel = string.Join("/", langs.Select(l => l.id));

        var svg = new StringBuilder();
        svg.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{F(w)}mm' height='{F(h)}mm' viewBox='0 0 {F(w)} {F(h)}'>");
        svg.Append($"<g transform='translate({F(Margin)},{F(Margin)})' font-family='Segoe UI, Arial, sans-serif'>");
        // trackpad outline = cut line
        svg.Append($"<rect x='0' y='0' width='{F(pw)}' height='{F(ph)}' rx='5' fill='none' stroke='#000' stroke-width='0.3' stroke-dasharray='2 1.2'/>");

        int i = 0;
        foreach (var (k, rc) in Layout.Geometry(main))
        {
            var sk = secondKeys?[i++];
            if (k.Action == KeyAction.None) continue;
            float x = kl + rc.X * kw, y = kt + rc.Y * kh, cw = rc.Width * kw, ch = rc.Height * kh;
            float fs = Math.Min(cw, ch) * 0.42f;
            svg.Append($"<rect x='{F(x + 0.4f)}' y='{F(y + 0.4f)}' width='{F(cw - 0.8f)}' height='{F(ch - 0.8f)}' rx='1.2' fill='none' stroke='#888' stroke-width='0.2'/>");
            string label = k.Action switch
            {
                KeyAction.Char => k.Text.ToUpperInvariant(),
                KeyAction.Lang => langLabel,
                _ => k.Label,
            };
            if (k.Action == KeyAction.Lang) fs *= 0.6f;
            svg.Append($"<text x='{F(x + cw / 2)}' y='{F(y + ch / 2)}' font-size='{F(fs)}' text-anchor='middle' dominant-baseline='central'>{X(label)}</text>");
            if (k.Action == KeyAction.Char && k.Shifted != null && k.Shifted != k.Text.ToUpperInvariant())
                svg.Append($"<text x='{F(x + 1.2f)}' y='{F(y + 1.2f)}' font-size='{F(fs * 0.5f)}' dominant-baseline='hanging' fill='#555'>{X(k.Shifted)}</text>");
            if (sk != null && sk.Action == KeyAction.Char && sk.Text != k.Text)
                svg.Append($"<text x='{F(x + cw - 1.2f)}' y='{F(y + ch - 1.2f)}' font-size='{F(fs * 0.55f)}' text-anchor='end' fill='#1a5fb4'>{X(sk.Text.ToUpperInvariant())}</text>");
        }
        svg.Append("</g>");

        // 50 mm control ruler under the outline
        float ry = Margin + ph + 8;
        svg.Append($"<g stroke='#000' stroke-width='0.3'><line x1='{F(Margin)}' y1='{F(ry)}' x2='{F(Margin + 50)}' y2='{F(ry)}'/>");
        for (int t = 0; t <= 50; t += 10)
            svg.Append($"<line x1='{F(Margin + t)}' y1='{F(ry - (t % 50 == 0 ? 2.5f : 1.5f))}' x2='{F(Margin + t)}' y2='{F(ry)}'/>");
        svg.Append($"</g><text x='{F(Margin + 53)}' y='{F(ry)}' font-size='3' font-family='Segoe UI, Arial'>{X(Strings.T("print.ruler"))}</text>");
        svg.Append("</svg>");

        var p = e.Settings.Active;
        string html = $@"<!DOCTYPE html>
<html><head><meta charset='utf-8'><title>TrackpadKeys — {X(p.Name)}</title>
<style>
@page {{ size: A4 landscape; margin: 8mm; }}
body {{ font-family: 'Segoe UI', Arial, sans-serif; margin: 0; }}
.note {{ font-size: 11pt; margin: 0 0 4mm; }}
@media print {{ .screen {{ display: none; }} }}
</style></head><body>
<p class='note'><b>TrackpadKeys</b> · {X(p.Name)} · {X(e.Layout.Name)} · {F(pw)}×{F(ph)} mm</p>
<p class='note screen'>{Strings.T("print.note")}</p>
{svg}
</body></html>";

        string file = Path.Combine(AppContext.BaseDirectory, $"print-{Safe(e.Settings.ActiveProfile)}.html");
        File.WriteAllText(file, html, new UTF8Encoding(false));
        return file;
    }

    private static string Safe(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
}
