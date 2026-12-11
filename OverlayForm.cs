// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

namespace TrackpadKeys;

/// <summary>
/// Click-through, non-activating hint: the whole trackpad drawn to scale, with the keyboard
/// and the finger at their real positions on it.
/// </summary>
internal sealed class OverlayForm : Form
{
    private const float PxPerMm = 3.2f;
    private const int Pad = 6; // frame around the trackpad outline
    private static int PadWpx => (int)(Engine.PadWmm * PxPerMm);
    private static int PadHpx => (int)(Engine.PadHmm * PxPerMm);

    private readonly System.Windows.Forms.Timer _hideTimer = new() { Interval = 1200 };
    private readonly System.Windows.Forms.Timer _flashTimer = new() { Interval = 160 };
    private readonly Font _keyFont = new("Segoe UI Symbol", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font _smallFont = new("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);

    private Engine? _engine;
    private float _fx = -1, _fy = -1;
    private string _debug = "";
    private Key? _flash;
    private string _swipeText = "";

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(14, 14, 16);
        Opacity = 0.9;
        DoubleBuffered = true;
        Size = new Size(PadWpx + 2 * Pad, PadHpx + 2 * Pad);
        _hideTimer.Tick += (_, _) => { _hideTimer.Stop(); Hide(); };
        _flashTimer.Tick += (_, _) => { _flashTimer.Stop(); _flash = null; Invalidate(); };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // layered | transparent (click-through) | noactivate | toolwindow | topmost
            cp.ExStyle |= 0x80000 | 0x20 | 0x08000000 | 0x80 | 0x8;
            return cp;
        }
    }

    public void ShowFinger(Engine e, float x, float y, string debug)
    {
        _engine = e; _fx = x; _fy = y; _debug = e.Debug ? debug : "";
        _hideTimer.Stop();
        var size = new Size(PadWpx + 2 * Pad, PadHpx + 2 * Pad);
        if (Size != size) { Size = size; if (Visible) Hide(); } // pad size changed in settings
        if (!Visible)
        {
            var wa = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - 24);
            Show();
        }
        Invalidate();
    }

    /// <summary>"always": never auto-hide; otherwise hide this many ms after the finger lifts.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool AlwaysVisible { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int TimeoutMs { get => _hideTimer.Interval; set => _hideTimer.Interval = Math.Max(200, value); }

    /// <summary>Show the pad without a finger (used for "always" mode).</summary>
    public void ShowIdle(Engine e) => ShowFinger(e, -1, -1, "");

    public void HideSoon()
    {
        _fx = _fy = -1;
        Invalidate();
        _hideTimer.Stop();
        if (!AlwaysVisible) _hideTimer.Start();
    }

    /// <summary>Show the words a swipe was decoded into (first one was typed).</summary>
    public void ShowSwipe(Engine e, string words)
    {
        _engine = e; _swipeText = Strings.T("overlay.swipe") + words;
        Invalidate();
    }

    /// <summary>A one-line message in the hint's title line (until the next swipe).</summary>
    public void ShowMessage(Engine e, string text)
    {
        _engine = e; _swipeText = text;
        Invalidate();
    }

    public void Flash(Key k)
    {
        _flash = k;
        _flashTimer.Stop();
        _flashTimer.Start();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pe)
    {
        if (_engine == null) return;
        var g = pe.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TranslateTransform(Pad, Pad);
        var e = _engine;

        // trackpad surface
        using (var surface = new SolidBrush(Color.FromArgb(38, 38, 44)))
            g.FillRectangle(surface, 0, 0, PadWpx, PadHpx);
        using (var edge = new Pen(Color.FromArgb(90, 90, 100), 1.5f))
            g.DrawRectangle(edge, 0, 0, PadWpx, PadHpx);
        g.DrawString(_debug.Length > 0 ? _debug : _swipeText.Length > 0 ? _swipeText : Strings.T("overlay.hint"),
            _smallFont, Brushes.Gray, 6, 4);

        using var keyBrush = new SolidBrush(Color.FromArgb(150, 58, 58, 68));
        using var hoverBrush = new SolidBrush(Color.FromArgb(70, 110, 200));
        using var flashBrush = new SolidBrush(Color.FromArgb(90, 190, 110));
        using var activeBrush = new SolidBrush(Color.FromArgb(150, 120, 60));
        using var textBrush = new SolidBrush(Color.Gainsboro);
        Key? hover = _fx >= 0 ? e.KeyAt(_fx, _fy) : null;

        void DrawKey(Key k, RectangleF r)
        {
            var brush = k == _flash ? flashBrush
                      : k == hover ? hoverBrush
                      : (k.Action == KeyAction.Shift && e.Layout.Shift) ? activeBrush
                      : keyBrush;
            g.FillRectangle(brush, r);
            var label = e.Layout.LabelOf(k);
            var sz = g.MeasureString(label, _keyFont);
            g.DrawString(label, _keyFont, textBrush, r.X + (r.Width - sz.Width) / 2, r.Y + (r.Height - sz.Height) / 2);
        }

        {
            // keyboard at its real place on the pad
            float kx = e.KeyboardLeft * PadWpx, ky = e.KeyboardTop * PadHpx;
            float kw = (e.KeyboardRight - e.KeyboardLeft) * PadWpx, kh = (e.KeyboardBottom - e.KeyboardTop) * PadHpx;
            foreach (var (k, rc) in e.Layout.Geometry())
            {
                if (k.Action == KeyAction.None) continue;
                DrawKey(k, new RectangleF(kx + rc.X * kw + 1, ky + rc.Y * kh + 1, rc.Width * kw - 2, rc.Height * kh - 2));
            }
        }

        // trail of the last one-finger slide (swipe typing)
        if (e.SwipePath.Count >= 2)
        {
            using var trail = new Pen(Color.FromArgb(200, 255, 140, 60), 3f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
            g.DrawLines(trail, e.SwipePath.Select(p => new PointF(p.x * PxPerMm, p.y * PxPerMm)).ToArray());
        }

        // finger at its real position, anywhere on the pad
        if (_fx >= 0)
        {
            float px = _fx * PadWpx, py = _fy * PadHpx;
            g.FillEllipse(Brushes.OrangeRed, px - 5, py - 5, 10, 10);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _hideTimer.Dispose(); _flashTimer.Dispose(); _keyFont.Dispose(); _smallFont.Dispose(); }
        base.Dispose(disposing);
    }
}
