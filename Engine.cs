// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

namespace TrackpadKeys;

/// <summary>
/// Decides what a touch means:
///  - one finger, started in the keyboard zone, barely moved, short, NOT physically pressed -> type the key
///  - one finger that starts on the keyboard and slides -> a whole word (swipe typing, needs a word list)
///  - physical press (with haptic click) anywhere -> normal mouse click / drag-select, left to Windows
///  - 2+ fingers, anything that starts outside the keyboard zone -> normal Windows input
/// </summary>
internal sealed class Engine
{
    // Active area of the trackpad, mm (from settings; Magic Trackpad 2 / USB-C is about 160 x 115).
    public static float PadWmm { get; private set; } = 160f;
    public static float PadHmm { get; private set; } = 115f;

    public Settings Settings { get; private set; }
    private Profile P => Settings.Active;

    public float KeyboardWmm => Math.Min(PadWmm, P.WidthMm * P.Scale);
    public float KeyboardHmm => Layout.Rows.Length * P.RowHeightMm * P.Scale;
    public float KeyboardBottom => 1f - P.BottomGapMm / PadHmm;
    public float KeyboardTop => Math.Max(0f, KeyboardBottom - KeyboardHmm / PadHmm);
    public float KeyboardLeft => Math.Clamp(0.5f - KeyboardWmm / PadWmm / 2f + P.OffsetXMm / PadWmm, 0f, 1f - KeyboardWmm / PadWmm);
    public float KeyboardRight => KeyboardLeft + KeyboardWmm / PadWmm;

    public void ApplySettings(Settings s)
    {
        Settings = s;
        PadWmm = Math.Clamp(s.PadWidthMm, 20f, 400f);
        PadHmm = Math.Clamp(s.PadHeightMm, 20f, 400f);
        Layout.UseSet(P.Layout);
        _overlay.AlwaysVisible = s.HintMode == "always";
        _overlay.TimeoutMs = s.HintTimeoutMs;
        if (_overlay.AlwaysVisible) _overlay.ShowIdle(this);
        else if (s.HintMode == "off") _overlay.Hide();
        else _overlay.HideSoon();
    }

    public bool InKeyboard(float x, float y) =>
        y >= KeyboardTop && y <= KeyboardBottom && x >= KeyboardLeft && x <= KeyboardRight;

    /// <summary>The key under a pad point (0..1 coordinates).</summary>
    public Key? KeyAt(float x, float y) => InKeyboard(x, y) ? Layout.Hit(ToKeyboardX(x), ToKeyboardY(y)) : null;

    /// <summary>Pad coordinates (0..1) -> keyboard-local coordinates (0..1).</summary>
    public float ToKeyboardX(float x) => (x - KeyboardLeft) / (KeyboardRight - KeyboardLeft);
    public float ToKeyboardY(float y) => (y - KeyboardTop) / (KeyboardBottom - KeyboardTop);

    private bool HintOn => Settings.HintMode != "off";
    public float TapMoveMm { get; set; } = 3f;
    public int TapMaxMs { get; set; } = 350;

    public bool Paused { get; set; }
    public bool InvertY { get; set; }
    public bool Debug { get; set; }

    public Layout Layout { get; } = new();
    private readonly OverlayForm _overlay;

    private bool _inGesture, _button, _kbStart;
    private DateTime _start;
    private float _sx, _sy, _lx, _ly, _maxDisp;
    private int _maxFingers;
    private DateTime _lastKeyTapEnd = DateTime.MinValue;

    public Engine(OverlayForm overlay, Settings settings)
    {
        _overlay = overlay;
        Settings = settings;
        ApplySettings(settings);
    }

    public void OnFrame(List<Contact> contacts, bool button)
    {
        if (Paused)
        {
            _inGesture = false;
            _overlay.HideSoon();
            return;
        }

        if (contacts.Count > 0)
        {
            var c = contacts[0];
            float x = c.X, y = InvertY ? 1f - c.Y : c.Y;
            if (!_inGesture)
            {
                _inGesture = true;
                _start = DateTime.UtcNow;
                _sx = _lx = x; _sy = _ly = y;
                _maxDisp = 0; _maxFingers = 0; _button = false;
                _kbStart = InKeyboard(x, y);
                _lastKeyTapEnd = DateTime.MinValue;
                _path.Clear();
            }
            _maxFingers = Math.Max(_maxFingers, contacts.Count);
            _button |= button;
            if (contacts.Count == 1)
            {
                _lx = x; _ly = y;
                float dx = (x - _sx) * PadWmm, dy = (y - _sy) * PadHmm;
                _maxDisp = Math.Max(_maxDisp, MathF.Sqrt(dx * dx + dy * dy));
                if (_kbStart && _maxFingers == 1)
                {
                    float xm = x * PadWmm, ym = y * PadHmm;
                    if (_path.Count == 0 || MathF.Abs(_path[^1].x - xm) + MathF.Abs(_path[^1].y - ym) > 0.5f)
                        _path.Add((xm, ym));
                }
            }

            if (Debug || HintOn)
                _overlay.ShowFinger(this, _lx, _ly, $"x={_lx * PadWmm:0}mm y={_ly * PadHmm:0}mm fingers={contacts.Count} moved={_maxDisp:0.0}mm pressed={button}");
        }
        else if (_inGesture)
        {
            _inGesture = false;
            var now = DateTime.UtcNow;

            if (RecordTaps && _maxFingers == 1 && !_button && _maxDisp < TapMoveMm &&
                (now - _start).TotalMilliseconds < TapMaxMs)
                LogTap();
            if (IsKeyTap(now))
            {
                _lastKeyTapEnd = now;
                var key = DecideKey(_lx, _ly);
                if (key != null)
                {
                    HandleKey(key, _lx * PadWmm, _ly * PadHmm);
                    _overlay.Flash(key);
                }
            }
            else if (IsSwipe)
            {
                _lastKeyTapEnd = now; // no stray click after the gesture
                DoSwipe();
            }
            else if (Settings.SwipeTyping && Layout.Dict != null && Model == null && _kbStart && _maxFingers == 1 &&
                     !_button && _maxDisp >= SwipeMinMm && (Debug || HintOn))
                _overlay.ShowMessage(this, string.Format(Strings.T("overlay.noWords"), Layout.Dict)); // say why nothing was typed
            else if (_button) ResetText(); // a real click probably moved the text cursor
            _overlay.HideSoon();
        }
    }

    // ---- language help: letter weighting while typing, word correction after space ----
    /// <summary>Loaded word lists by language id ("uk", "en", ...); a layer picks one with "dict".</summary>
    public Dictionary<string, LanguageModel> Models { get; } = new();
    public LanguageModel? Model => Layout.Dict is { } d && Models.TryGetValue(d, out var m) ? m : null;
    private string _history = "";                                   // recent text we typed (lower-case)
    private readonly List<(float x, float y, string text)> _word = new(); // taps of the current word
    private (string typed, string corrected)? _lastCorrection;

    private bool LanguageOn => Settings.Autocorrect && Model != null;

    /// <summary>Every key of the current layout with its centre and size in pad millimetres.</summary>
    private IEnumerable<(Key key, float x, float y, float w, float h)> KeyBoxesMm()
    {
        float kl = KeyboardLeft * PadWmm, kt = KeyboardTop * PadHmm;
        float kw = (KeyboardRight - KeyboardLeft) * PadWmm, kh = (KeyboardBottom - KeyboardTop) * PadHmm;
        foreach (var (k, rc) in Layout.Geometry())
            if (k.Action != KeyAction.None)
                yield return (k, kl + (rc.X + rc.Width / 2) * kw, kt + (rc.Y + rc.Height / 2) * kh, rc.Width * kw, rc.Height * kh);
    }

    private Dictionary<char, (float x, float y)> LetterCentres()
    {
        var d = new Dictionary<char, (float, float)>();
        foreach (var (k, x, y, _, _) in KeyBoxesMm())
            if (k.Action == KeyAction.Char && k.Text.Length == 1) d.TryAdd(char.ToLowerInvariant(k.Text[0]), (x, y));
        return d;
    }

    /// <summary>
    /// Picks the key for a tap. Plain geometry, unless language help is on: then nearby keys compete,
    /// scored by distance (finger scatter) plus how likely each letter is after what was typed so far.
    /// </summary>
    private Key? DecideKey(float x01, float y01)
    {
        var geometric = KeyAt(x01, y01);
        if (geometric == null || !LanguageOn) return geometric;

        float xm = x01 * PadWmm, ym = y01 * PadHmm;
        float lmOther = MathF.Log(1f / 36f);
        Key? best = geometric;
        float bestScore = float.NegativeInfinity;
        foreach (var (k, cx, cy, w, h) in KeyBoxesMm())
        {
            float sx = Math.Max(Settings.SigmaXMm, w / 2), sy = Math.Max(Settings.SigmaYMm, h / 2);
            float dx = (xm - cx) / sx, dy = (ym - cy) / sy;
            if (dx * dx + dy * dy > 9) continue; // only keys within ~3 sigma compete
            float lm = k.Action switch
            {
                KeyAction.Char when k.Text.Length == 1 && char.IsLetter(k.Text[0]) || k.Text == "'" =>
                    MathF.Log(Model!.PChar(_history, char.ToLowerInvariant(k.Text[0]))),
                KeyAction.Space => MathF.Log(Model!.PChar(_history, ' ')),
                _ => lmOther,
            };
            float score = -(dx * dx + dy * dy) / 2 + Settings.LetterWeight * lm;
            if (score > bestScore) { bestScore = score; best = k; }
        }
        return best;
    }

    /// <summary>Testing: feed one recorded tap (pad mm) through the same decision path as a real tap.</summary>
    public void ReplayTap(float xMm, float yMm)
    {
        var key = DecideKey(xMm / PadWmm, yMm / PadHmm);
        if (key != null) HandleKey(key, xMm, yMm);
    }

    private void ResetText()
    {
        _history = "";
        _word.Clear();
        _lastCorrection = null;
    }

    private void PushHistory(string s)
    {
        _history = (_history + s.ToLowerInvariant());
        if (_history.Length > 12) _history = _history[^12..];
    }

    private static void Backspaces(int n)
    {
        for (int i = 0; i < n; i++) Native.SendVk(0x08);
    }

    /// <summary>Presses a key and keeps track of the current word, correcting it when space is pressed.</summary>
    private void HandleKey(Key key, float xm, float ym)
    {
        string? swiped = _lastSwipe;
        _lastSwipe = null;
        switch (key.Action)
        {
            case KeyAction.Back when swiped != null:
                // backspace right after a swipe removes the whole swiped word
                Backspaces(swiped.Length);
                _history = _history.Length >= swiped.Length ? _history[..^swiped.Length] : "";
                return;

            case KeyAction.Back:
                if (_lastCorrection is { } c)
                {
                    // undo the correction: put back exactly what was typed (the space stays)
                    Backspaces(c.corrected.Length + 1);
                    Native.SendUnicode(c.typed + " ");
                    _history = _history.Length >= c.corrected.Length + 1 ? _history[..^(c.corrected.Length + 1)] : "";
                    PushHistory(c.typed + " ");
                    _lastCorrection = null;
                    _word.Clear();
                    return;
                }
                Layout.Press(key);
                if (_word.Count > 0) _word.RemoveAt(_word.Count - 1);
                if (_history.Length > 0) _history = _history[..^1];
                return;

            case KeyAction.Space:
                _lastCorrection = null;
                if (LanguageOn && _word.Count > 0) CorrectWord();
                Layout.Press(key);
                PushHistory(" ");
                _word.Clear();
                return;

            case KeyAction.Char:
                _lastCorrection = null;
                string t = Layout.TypedText(key);
                Layout.Press(key);
                if (t.Length == 1 && (char.IsLetter(t[0]) || t == "'"))
                {
                    _word.Add((xm, ym, t));
                    PushHistory(t);
                }
                else
                {
                    _word.Clear(); // punctuation ends the word, no correction
                    PushHistory(" ");
                }
                return;

            case KeyAction.Enter:
                Layout.Press(key);
                ResetText();
                return;

            default:
                _lastCorrection = null;
                Layout.Press(key);
                return;
        }
    }

    private void CorrectWord()
    {
        string typed = string.Concat(_word.Select(w => w.text));
        string lower = typed.ToLowerInvariant();
        string best = Model!.BestWord(_word.Select(w => (w.x, w.y)).ToList(), lower, LetterCentres(),
            Settings.SigmaXMm, Settings.SigmaYMm, Settings.WordWeight);
        if (best == lower) return;
        string output = char.IsUpper(typed[0]) ? char.ToUpperInvariant(best[0]) + best[1..] : best;
        Backspaces(typed.Length);
        Native.SendUnicode(output);
        _history = _history.Length >= typed.Length ? _history[..^typed.Length] : "";
        PushHistory(output);
        _lastCorrection = (typed, output);
    }

    // ---- tap log for analysis (taps.csv next to the exe) ----
    public bool RecordTaps { get; set; }
    public static string TapLogPath => Path.Combine(AppContext.BaseDirectory, "taps.csv");

    private void LogTap()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var key = KeyAt(_lx, _ly);
        if (!File.Exists(TapLogPath))
            File.WriteAllText(TapLogPath, "time,profile,layout,layer,x_mm,y_mm,kb_x,kb_y,key\n");
        File.AppendAllText(TapLogPath, string.Format(inv, "{0:HH:mm:ss.fff},{1},{2},{3},{4:0.0},{5:0.0},{6:0.000},{7:0.000},{8}\n",
            DateTime.Now, Settings.ActiveProfile, Layout.Set, Layout.LayerId,
            _lx * PadWmm, _ly * PadHmm, ToKeyboardX(_lx), ToKeyboardY(_ly),
            key == null ? "-" : Layout.LabelOf(key).Replace(",", "comma")));
    }

    private bool IsKeyTap(DateTime now) =>
        _kbStart && _maxFingers == 1 && !_button && _maxDisp < TapMoveMm &&
        (now - _start).TotalMilliseconds < TapMaxMs;

    /// <summary>Single finger resting where a tap would count, not moving and not physically pressed.</summary>
    private bool KeyCandidate => _inGesture && _kbStart && _maxFingers == 1 && !_button && _maxDisp < TapMoveMm;

    // Called from the mouse hook after pending touch data has been drained, so _button is up to date:
    // a physical press passes through, the click Windows synthesizes for a light tap is swallowed.
    public bool ShouldSwallowClick() =>
        !Paused && !_button && (KeyCandidate || (DateTime.UtcNow - _lastKeyTapEnd).TotalMilliseconds < 700);

    public bool ShouldSwallowMove() => !Paused && (KeyCandidate || SwipeCandidate);

    // ---- swipe typing: one finger starts on the keyboard and slides through the letters of a word ----
    public const float SwipeMinMm = 6f; // shorter slides are neither a tap nor a word
    private readonly List<(float x, float y)> _path = new();
    public IReadOnlyList<(float x, float y)> SwipePath => _path; // pad mm, for the overlay trail
    private string? _lastSwipe;                                  // text the last swipe inserted (word + space)

    private bool SwipeOn => Settings.SwipeTyping && Model != null;
    private bool SwipeCandidate => SwipeOn && _inGesture && _kbStart && _maxFingers == 1 && !_button;
    private bool IsSwipe => SwipeOn && _kbStart && _maxFingers == 1 && !_button && _maxDisp >= SwipeMinMm && _path.Count >= 2;

    private void DoSwipe()
    {
        var found = SwipeDecoder.Decode(_path, LetterCentres(), Model!.Words, Settings.SwipeSigmaMm, Settings.SwipeFreqWeight);
        LogSwipe(found);
        if (found.Count == 0) return;
        if (_word.Count > 0) HandleKey(new Key("space", KeyAction.Space), 0, 0); // finish a word typed by taps
        string w = found[0].word;
        if (Layout.Shift) { w = char.ToUpperInvariant(w[0]) + w[1..]; Layout.Shift = false; }
        Native.SendUnicode(w + " ");
        PushHistory(w + " ");
        _word.Clear();
        _lastCorrection = null;
        _lastSwipe = w + " ";
        if (Debug || HintOn) _overlay.ShowSwipe(this, string.Join("  ", found.Select(f => f.word)));
    }

    /// <summary>Testing: decode a path (pad mm) without typing anything.</summary>
    public List<(string word, float score)> TestSwipe(IReadOnlyList<(float x, float y)> path) =>
        SwipeDecoder.Decode(path, LetterCentres(), Model!.Words, Settings.SwipeSigmaMm, Settings.SwipeFreqWeight);
    public IReadOnlyDictionary<char, (float x, float y)> Centres => LetterCentres();

    private void LogSwipe(List<(string word, float score)> found)
    {
        if (!RecordTaps) return;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string file = Path.Combine(AppContext.BaseDirectory, "swipes.csv");
        // time = finger lifted, start = finger down (both local time)
        if (!File.Exists(file)) File.WriteAllText(file, "time,profile,words,path,start\n");
        File.AppendAllText(file, string.Format(inv, "{0:HH:mm:ss.fff},{1},{2},{3},{4:HH:mm:ss.fff}\n", DateTime.Now, Settings.ActiveProfile,
            string.Join(" ", found.Select(f => f.word)),
            string.Join(" ", _path.Select(p => string.Format(inv, "{0:0.0};{1:0.0}", p.x, p.y))),
            _start.ToLocalTime()));
    }
}
