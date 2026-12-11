// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;
using static TrackpadKeys.Native;

namespace TrackpadKeys;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // TrackpadKeys.exe --replay <taps.csv> <from HH:mm:ss> <to HH:mm:ss> <profile> <out.txt> [nolang]
        if (args.Length >= 6 && args[0] == "--replay")
        {
            Replay(args);
            return;
        }
        // TrackpadKeys.exe --swipetest <profile> <noise mm> <out.txt>  (simulated sloppy swipes)
        if (args.Length >= 4 && args[0] == "--swipetest")
        {
            SwipeTest(args);
            return;
        }
        // TrackpadKeys.exe --print <profile>  (writes the 1:1 template, prints its path)
        if (args.Length >= 2 && args[0] == "--print")
        {
            var settings = Settings.Load();
            settings.ActiveProfile = args[1];
            settings.HintMode = "off";
            using var overlay = new OverlayForm();
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "print-path.txt"), PrintTemplate.Write(new Engine(overlay, settings)));
            return;
        }
        using var mutex = new Mutex(true, "TrackpadKeys_SingleInstance", out bool created);
        if (!created) return;
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }

    private static void SwipeTest(string[] a)
    {
        var settings = Settings.Load();
        settings.ActiveProfile = a[1];
        settings.HintMode = "off";
        using var overlay = new OverlayForm();
        var engine = new Engine(overlay, settings);
        foreach (var lang in Layout.AllDicts())
            if (LanguageModel.TryLoad(lang) is { } m) engine.Models[lang] = m;
        float noise = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
        var c = engine.Centres;
        var rnd = new Random(1);
        float G() => (float)(Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble()));
        bool en = a.Length > 4 && a[4] == "en";
        if (en) engine.Layout.Press(new Key("", KeyAction.Lang)); // switch to the next language layer
        c = engine.Centres;
        string text = en
            ? "tomorrow i want to wake up early and have breakfast on the balcony while the sun is not too hot " +
              "the cat was sitting on the window and watching the snow fall hello what are you doing tonight"
            : "завтра я хочу прокинутися рано і поснідати на балконі поки сонце ще не дуже гаряче " +
                      "кіт сидів на підвіконні і дивився як за вікном падає сніг привіт що робиш сьогодні ввечері";
        var sb = new System.Text.StringBuilder();
        int ok = 0, top4 = 0, n = 0;
        foreach (var w in text.Split(' ').Where(w => w.Length >= 2))
        {
            float ox = G() * noise * 0.5f, oy = G() * noise * 0.5f; // whole-hand offset
            var verts = w.Select(ch => (x: c[ch].x + ox + G() * noise, y: c[ch].y + oy + G() * noise)).ToList();
            var path = new List<(float x, float y)>();
            for (int i = 0; i + 1 < verts.Count; i++)
                for (int k = 0; k < 10; k++)
                    path.Add((verts[i].x + (verts[i + 1].x - verts[i].x) * k / 10f, verts[i].y + (verts[i + 1].y - verts[i].y) * k / 10f));
            path.Add(verts[^1]);
            var r = engine.TestSwipe(path);
            n++;
            if (r.Count > 0 && r[0].word == w) ok++;
            if (r.Any(x => x.word == w)) top4++;
            sb.AppendLine($"{w,-14} -> {string.Join(" ", r.Select(x => x.word))}");
        }
        sb.AppendLine($"top1 {ok}/{n}  top4 {top4}/{n}");
        File.WriteAllText(a[3], sb.ToString());
    }

    private static void Replay(string[] a)
    {
        var settings = Settings.Load();
        settings.ActiveProfile = a[4];
        settings.HintMode = "off";
        settings.Autocorrect = !(a.Length > 6 && a[6] == "nolang");
        using var overlay = new OverlayForm();
        var engine = new Engine(overlay, settings);
        foreach (var lang in Layout.AllDicts())
            if (LanguageModel.TryLoad(lang) is { } m) engine.Models[lang] = m;
        Native.Capture = new System.Text.StringBuilder();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var line in File.ReadLines(a[1]).Skip(1))
        {
            var p = line.Split(',');
            if (string.CompareOrdinal(p[0], a[2]) < 0 || string.CompareOrdinal(p[0], a[3]) > 0) continue;
            engine.ReplayTap(float.Parse(p[4], inv), float.Parse(p[5], inv));
        }
        File.WriteAllText(a[5], Native.Capture.ToString());
    }
}

internal sealed class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly OverlayForm _overlay;
    private readonly Engine _engine;
    private readonly RawInputWindow _input;
    private readonly MouseHook _hook;

    public TrayApp()
    {
        var settings = Settings.Load();
        Strings.Use(settings.UiLanguage);
        _overlay = new OverlayForm();
        _engine = new Engine(_overlay, settings);
        _input = new RawInputWindow(_engine);
        _hook = new MouseHook(_engine, _input);

        var ui = SynchronizationContext.Current;
        Task.Run(() => Layout.AllDicts().Select(l => (l, m: LanguageModel.TryLoad(l))).Where(x => x.m != null).ToList())
            .ContinueWith(t => ui?.Post(_ =>
        {
            foreach (var (l, m) in t.Result) _engine.Models[l] = m!;
            BuildMenu();
        }, null));

        _tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "TrackpadKeys", Visible = true };
        BuildMenu();

        if (!_input.Registered || !_hook.Installed)
            MessageBox.Show(Strings.T("msg.noInput"), "TrackpadKeys");
        else
            _tray.ShowBalloonTip(2500, "TrackpadKeys", Strings.T("msg.welcome"), ToolTipIcon.Info);
    }

    private static string T(string key) => Strings.T(key);

    private void Apply()
    {
        _engine.Settings.Save();
        _engine.ApplySettings(_engine.Settings);
        BuildMenu();
    }

    /// <summary>(Re)creates the tray menu, e.g. after the language or the profile changed.</summary>
    private void BuildMenu()
    {
        var s = _engine.Settings;
        ToolStripMenuItem Item(string key, EventHandler click) => new(T(key), null, click);
        ToolStripMenuItem Toggle(string key, bool on, Action<bool> set)
        {
            var item = new ToolStripMenuItem(T(key)) { CheckOnClick = true, Checked = on };
            item.CheckedChanged += (_, _) => set(item.Checked);
            return item;
        }
        ToolStripMenuItem Choice(string text, bool on, Action pick) => new(text, null, (_, _) => pick()) { Checked = on };
        ToolStripMenuItem Sub(string key, IEnumerable<ToolStripItem> items)
        {
            var m = new ToolStripMenuItem(T(key));
            m.DropDownItems.AddRange(items.ToArray());
            return m;
        }

        var profiles = Sub("menu.profile", s.Profiles.Select(kv =>
            Choice(kv.Value.Name.Length > 0 ? kv.Value.Name : kv.Key, kv.Key == s.ActiveProfile, () => { s.ActiveProfile = kv.Key; Apply(); })));

        var keyboards = Sub("menu.keyboard", Layout.LoadAll()
            .Select(kv => (ToolStripItem)Choice(kv.Value.Name.Length > 0 ? kv.Value.Name : kv.Key, kv.Key == _engine.Layout.Set,
                () => { s.Active.Layout = kv.Key; Apply(); }))
            .Append(new ToolStripSeparator())
            .Append(Item("menu.openLayouts", (_, _) =>
            {
                Directory.CreateDirectory(Layout.Folder);
                System.Diagnostics.Process.Start("explorer.exe", $"\"{Layout.Folder}\"");
            })));

        var print = Item("menu.print", (_, _) =>
        {
            var file = PrintTemplate.Write(_engine);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true });
        });

        string noWords = _engine.Models.Count == 0 ? T("menu.noWordList") : "";
        var autocorrect = Toggle("menu.autocorrect", s.Autocorrect, v => { s.Autocorrect = v; s.Save(); });
        var swipe = Toggle("menu.swipe", s.SwipeTyping, v => { s.SwipeTyping = v; s.Save(); });
        autocorrect.Text += noWords;
        swipe.Text += noWords;

        var hint = Sub("menu.hint", new[] { "always", "timeout", "off" }.Select(mode =>
            Choice(T("hint." + mode), s.HintMode == mode, () => { s.HintMode = mode; Apply(); })));

        var language = Sub("menu.language", Strings.Available().Select(l =>
            Choice(l.name, l.id == Strings.Language, () => { s.UiLanguage = l.id; Strings.Use(l.id); Apply(); })));

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[]
        {
            profiles, keyboards, print, new ToolStripSeparator(),
            autocorrect, swipe,
            Toggle("menu.pause", _engine.Paused, v => _engine.Paused = v),
            hint, language, new ToolStripSeparator(),
            Item("menu.openSettings", (_, _) => System.Diagnostics.Process.Start("notepad.exe", $"\"{Settings.FilePath}\"")),
            Item("menu.reload", (_, _) => { _engine.ApplySettings(Settings.Load()); Strings.Use(_engine.Settings.UiLanguage); BuildMenu(); }),
            Toggle("menu.record", _engine.RecordTaps, v => _engine.RecordTaps = v),
            Toggle("menu.invert", _engine.InvertY, v => _engine.InvertY = v),
            Toggle("menu.debug", _engine.Debug, v => _engine.Debug = v),
            new ToolStripSeparator(),
            Item("menu.exit", (_, _) => ExitThread()),
        });
        var old = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = menu;
        old?.Dispose();
    }

    protected override void ExitThreadCore()
    {
        _hook.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _input.DestroyHandle();
        _overlay.Close();
        base.ExitThreadCore();
    }
}

/// <summary>Hidden window receiving WM_INPUT from all Precision Touchpads, even in background.</summary>
internal sealed class RawInputWindow : NativeWindow
{
    private readonly Engine _engine;
    private readonly Dictionary<IntPtr, PtpDevice?> _devices = new();
    private readonly List<Contact> _contacts = new();
    private IntPtr _buf = Marshal.AllocHGlobal(4096);
    private int _bufSize = 4096;

    public bool Registered { get; }

    public RawInputWindow(Engine engine)
    {
        _engine = engine;
        CreateHandle(new CreateParams { Caption = "TrackpadKeysInput" });
        var rid = new[]
        {
            new RAWINPUTDEVICE { usUsagePage = 0x0D, usUsage = 0x05, dwFlags = RIDEV_INPUTSINK, hwndTarget = Handle },
        };
        Registered = RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_INPUT) OnInput(m.LParam);
        base.WndProc(ref m);
    }

    private bool _draining;

    /// <summary>Processes touch reports that are already queued, so decisions use the freshest state.</summary>
    public void DrainPending()
    {
        if (_draining) return;
        _draining = true;
        try
        {
            while (PeekMessage(out var msg, Handle, WM_INPUT, WM_INPUT, PM_REMOVE))
            {
                OnInput(msg.lParam);
                var m = Message.Create(msg.hwnd, (int)msg.message, msg.wParam, msg.lParam);
                DefWndProc(ref m);
            }
        }
        finally { _draining = false; }
    }

    private void OnInput(IntPtr hRaw)
    {
        uint hdr = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        uint size = 0;
        GetRawInputData(hRaw, RID_INPUT, IntPtr.Zero, ref size, hdr);
        if (size == 0) return;
        if (size > _bufSize)
        {
            Marshal.FreeHGlobal(_buf);
            _bufSize = (int)size;
            _buf = Marshal.AllocHGlobal(_bufSize);
        }
        if (GetRawInputData(hRaw, RID_INPUT, _buf, ref size, hdr) == unchecked((uint)-1)) return;

        var header = Marshal.PtrToStructure<RAWINPUTHEADER>(_buf);
        if (header.dwType != RIM_TYPEHID) return;

        if (!_devices.TryGetValue(header.hDevice, out var dev))
            _devices[header.hDevice] = dev = PtpDevice.TryCreate(header.hDevice);
        if (dev == null) return; // not the Magic Trackpad (e.g. laptop touchpad)

        int off = (int)hdr;
        int sizeHid = Marshal.ReadInt32(_buf, off);
        int count = Marshal.ReadInt32(_buf, off + 4);
        for (int i = 0; i < count; i++)
        {
            var report = new byte[sizeHid];
            Marshal.Copy(_buf + off + 8 + i * sizeHid, report, 0, sizeHid);
            if (dev.Parse(report, _contacts, out bool button))
                _engine.OnFrame(_contacts, button);
        }
    }
}

/// <summary>Swallows the mouse click / tiny cursor jitter that Windows produces for a key tap.</summary>
internal sealed class MouseHook : IDisposable
{
    private readonly Engine _engine;
    private readonly RawInputWindow _input;
    private readonly HookProc _proc; // keep delegate alive
    private readonly IntPtr _hook;
    private bool _swallowUp;

    public bool Installed => _hook != IntPtr.Zero;

    public MouseHook(Engine engine, RawInputWindow input)
    {
        _engine = engine;
        _input = input;
        _proc = Callback;
        _hook = SetWindowsHookEx(WH_MOUSE_LL, _proc, GetModuleHandle(null), 0);
    }

    private IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            int flags = Marshal.ReadInt32(lParam, 12); // MSLLHOOKSTRUCT.flags
            if ((flags & LLMHF_INJECTED) == 0)
            {
                int msg = (int)wParam;
                if (msg == WM_LBUTTONDOWN)
                {
                    _input.DrainPending(); // make sure we've seen the press/lift report behind this click
                    if (_engine.ShouldSwallowClick()) { _swallowUp = true; return 1; }
                }
                if (msg == WM_LBUTTONUP && _swallowUp) { _swallowUp = false; return 1; }
                if (msg == WM_MOUSEMOVE && _engine.ShouldSwallowMove()) return 1;
            }
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
    }
}
