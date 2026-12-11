// TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
// Copyright (c) 2026 AlterJuice. Created 2026-12-11.
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;
using static TrackpadKeys.Native;

namespace TrackpadKeys;

internal readonly record struct Contact(uint Id, float X, float Y);

/// <summary>Parses Windows Precision Touchpad HID reports of one device into finger contacts.</summary>
internal sealed class PtpDevice
{
    private readonly IntPtr _pp;              // preparsed data (kept for app lifetime)
    private readonly List<ushort> _fingerLinks = new();
    private readonly int _xMin, _xMax, _yMin, _yMax;
    private readonly ushort[] _usageBuf;

    private PtpDevice(IntPtr pp, int xMin, int xMax, int yMin, int yMax, List<ushort> links, uint maxUsages)
    {
        _pp = pp; _xMin = xMin; _xMax = xMax; _yMin = yMin; _yMax = yMax; _fingerLinks = links;
        _usageBuf = new ushort[Math.Max(maxUsages, 16)];
    }

    /// <summary>Returns a parser only for the Apple Magic Trackpad (not the laptop touchpad).</summary>
    public static PtpDevice? TryCreate(IntPtr hDevice)
    {
        uint size = 0;
        GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, IntPtr.Zero, ref size);
        if (size == 0) return null;
        IntPtr nameBuf = Marshal.AllocHGlobal((int)size * 2);
        string name;
        try
        {
            GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, nameBuf, ref size);
            name = Marshal.PtrToStringUni(nameBuf) ?? "";
        }
        finally { Marshal.FreeHGlobal(nameBuf); }

        bool apple = name.Contains("vid&0001004c", StringComparison.OrdinalIgnoreCase)
                  || name.Contains("vid_05ac", StringComparison.OrdinalIgnoreCase);
        if (!apple) return null;

        size = 0;
        GetRawInputDeviceInfo(hDevice, RIDI_PREPARSEDDATA, IntPtr.Zero, ref size);
        if (size == 0) return null;
        IntPtr pp = Marshal.AllocHGlobal((int)size);
        GetRawInputDeviceInfo(hDevice, RIDI_PREPARSEDDATA, pp, ref size);

        if (HidP_GetCaps(pp, out var caps) != HIDP_STATUS_SUCCESS || caps.UsagePage != 0x0D || caps.Usage != 0x05)
        {
            Marshal.FreeHGlobal(pp);
            return null;
        }

        ushort n = caps.NumberInputValueCaps;
        var vc = new byte[n * 72];
        HidP_GetValueCaps(HidP_Input, vc, ref n, pp);

        int xMin = 0, xMax = 1, yMin = 0, yMax = 1;
        var links = new SortedSet<ushort>();
        for (int i = 0; i < n; i++)
        {
            int o = i * 72;
            ushort page = BitConverter.ToUInt16(vc, o + 0);
            ushort link = BitConverter.ToUInt16(vc, o + 6);
            ushort usage = BitConverter.ToUInt16(vc, o + 56); // NotRange.Usage / Range.UsageMin
            int lmin = BitConverter.ToInt32(vc, o + 40);
            int lmax = BitConverter.ToInt32(vc, o + 44);
            if (page == 0x01 && usage == 0x30) { links.Add(link); xMin = lmin; xMax = lmax; }
            if (page == 0x01 && usage == 0x31) { yMin = lmin; yMax = lmax; }
        }
        if (links.Count == 0) { Marshal.FreeHGlobal(pp); return null; }

        uint maxUsages = Math.Max(HidP_MaxUsageListLength(HidP_Input, 0x0D, pp), HidP_MaxUsageListLength(HidP_Input, 0x09, pp));
        return new PtpDevice(pp, xMin, xMax, yMin, yMax, links.ToList(), maxUsages);
    }

    /// <summary>Parses one report. Returns false if it is not a touch report.</summary>
    public bool Parse(byte[] report, List<Contact> contacts, out bool button)
    {
        contacts.Clear();
        button = false;
        uint len = (uint)report.Length;
        if (HidP_GetUsageValue(HidP_Input, 0x0D, 0, 0x54, out uint count, _pp, report, len) != HIDP_STATUS_SUCCESS)
            return false;

        button = HasUsage(0x09, 0, 0x01, report);

        int n = Math.Min((int)count, _fingerLinks.Count);
        for (int i = 0; i < n; i++)
        {
            ushort link = _fingerLinks[i];
            if (!HasUsage(0x0D, link, 0x42, report)) continue; // tip switch
            HidP_GetUsageValue(HidP_Input, 0x01, link, 0x30, out uint x, _pp, report, len);
            HidP_GetUsageValue(HidP_Input, 0x01, link, 0x31, out uint y, _pp, report, len);
            HidP_GetUsageValue(HidP_Input, 0x0D, link, 0x51, out uint id, _pp, report, len);
            float nx = Math.Clamp(((int)x - _xMin) / (float)(_xMax - _xMin), 0f, 1f);
            float ny = Math.Clamp(((int)y - _yMin) / (float)(_yMax - _yMin), 0f, 1f);
            contacts.Add(new Contact(id, nx, ny));
        }
        return true;
    }

    private bool HasUsage(ushort page, ushort link, ushort usage, byte[] report)
    {
        uint len = (uint)_usageBuf.Length;
        if (HidP_GetUsages(HidP_Input, page, link, _usageBuf, ref len, _pp, report, (uint)report.Length) != HIDP_STATUS_SUCCESS)
            return false;
        for (int i = 0; i < len; i++)
            if (_usageBuf[i] == usage) return true;
        return false;
    }
}
