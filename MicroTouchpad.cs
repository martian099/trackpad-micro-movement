// MicroTouchpad: tray app that restores tiny, slow touchpad movements that Windows'
// precision touchpad processing drops. Reads raw touchpad contacts (Raw Input, no admin)
// and nudges the cursor itself only while the finger is moving slowly and Windows is
// not moving the cursor. Clicks and taps are protected by undoing recent nudges.
// Build: see README ("Build it yourself"); the icons in icon\ are embedded.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program {
  [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
  [STAThread] static void Main() {
    bool created; var mutex = new System.Threading.Mutex(true, "MicroTouchpad.SingleInstance", out created);
    if (!created) return;
    try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
    Application.Run(new TrayContext());
    GC.KeepAlive(mutex);
  }
}

class TrayContext : ApplicationContext {
  NotifyIcon icon; RawWindow win; Settings s = Settings.Load();
  public TrayContext() {
    win = new RawWindow(s);
    if (Settings.RunAtStartup) Settings.RunAtStartup = true;   // re-point startup entry if the exe was moved
    int sz = SystemInformation.SmallIconSize.Width;
    iconOn = LoadIcon("icon.ico", sz); iconOff = LoadIcon("icon-off.ico", sz);
    icon = new NotifyIcon { Icon = iconOn, Visible = true };
    var menu = new ContextMenuStrip();
    var en = new ToolStripMenuItem("Enabled") { Checked = s.Enabled, CheckOnClick = true };
    en.CheckedChanged += (a, b) => { s.Enabled = en.Checked; s.Save(); UpdateText(); };
    menu.Items.Add(en);
    var gain = new ToolStripMenuItem("Strength (pixels per mm)");
    foreach (int g in new[] { 10, 15, 20, 25, 30, 35, 40, 100 }) {
      var it = new ToolStripMenuItem(g.ToString()) { Checked = s.Gain == g, Tag = g };
      it.Click += (a, b) => {
        s.Gain = (int)((ToolStripMenuItem)a).Tag; s.Save();
        foreach (ToolStripMenuItem x in gain.DropDownItems) x.Checked = (int)x.Tag == s.Gain;
        UpdateText();
      };
      gain.DropDownItems.Add(it);
    }
    menu.Items.Add(gain);
    var speed = new ToolStripMenuItem("Works below finger speed (mm per second)");
    foreach (int v in new[] { 2, 3, 4, 5, 6, 7, 8, 10, 12, 15 }) {
      var it = new ToolStripMenuItem(v == 4 ? "4 (default)" : v.ToString()) { Checked = s.MaxSpeed == v, Tag = v };
      it.Click += (a, b) => {
        s.MaxSpeed = (int)((ToolStripMenuItem)a).Tag; s.Save();
        foreach (ToolStripMenuItem x in speed.DropDownItems) x.Checked = (int)x.Tag == s.MaxSpeed;
      };
      speed.DropDownItems.Add(it);
    }
    menu.Items.Add(speed);
    var start = new ToolStripMenuItem("Start with Windows") { Checked = Settings.RunAtStartup, CheckOnClick = true };
    start.CheckedChanged += (a, b) => Settings.RunAtStartup = start.Checked;
    menu.Items.Add(start);
    menu.Items.Add(new ToolStripSeparator());
    menu.Items.Add("Exit", null, (a, b) => { icon.Visible = false; win.DestroyHandle(); ExitThread(); });
    icon.ContextMenuStrip = menu;
    UpdateText();
  }
  Icon iconOn, iconOff;
  static Icon LoadIcon(string name, int size) {
    using (var st = typeof(TrayContext).Assembly.GetManifestResourceStream(name))
      return st == null ? SystemIcons.Application : new Icon(st, size, size);
  }
  void UpdateText() {
    icon.Text = "MicroTouchpad: " + (s.Enabled ? "on" : "off") + ", strength " + s.Gain;
    icon.Icon = s.Enabled ? iconOn : iconOff;
  }
}

class Settings {
  const string Key = @"Software\MicroTouchpad", Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
  public bool Enabled = true; public int Gain = 20;
  public int MaxSpeed = 4;   // mm/s: at or above this Windows handles movement itself
  public static Settings Load() {
    var s = new Settings();
    using (var k = Registry.CurrentUser.OpenSubKey(Key)) if (k != null) {
      s.Enabled = (int)k.GetValue("Enabled", 1) != 0; s.Gain = (int)k.GetValue("Gain", 20);
      s.MaxSpeed = (int)k.GetValue("MaxSpeed", 4);
    }
    return s;
  }
  public void Save() {
    using (var k = Registry.CurrentUser.CreateSubKey(Key)) { k.SetValue("Enabled", Enabled ? 1 : 0); k.SetValue("Gain", Gain); k.SetValue("MaxSpeed", MaxSpeed); }
  }
  public static bool RunAtStartup {
    get { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue("MicroTouchpad") != null; }
    set { using (var k = Registry.CurrentUser.CreateSubKey(Run)) { if (value) k.SetValue("MicroTouchpad", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("MicroTouchpad", false); } }
  }
}

class RawWindow : NativeWindow {
  const double TouchDelayMs = 60;    // no nudges right after touchdown (taps)
  const double WinQuietMs = 30;      // Windows must not have moved the cursor for this long
  const double UndoWindowMs = 250;   // nudges this recent are undone on click / short tap
  const double AfterButtonMs = 150;  // no nudges this long after a button release
  const double SpeedWindowMs = 100;  // finger speed is measured over this window

  [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
  [StructLayout(LayoutKind.Sequential)] struct RAWINPUTHEADER { public uint Type, Size; public IntPtr Device, wParam; }
  [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] struct HIDP_CAPS {
    public ushort Usage, UsagePage, InLen, OutLen, FeatLen;
    public ushort r0, r1, r2, r3, r4, r5, r6, r7, r8, r9, r10, r11, r12, r13, r14, r15, r16;
    public ushort NumLink, NumInBtn, NumInVal, NumInIdx, NumOutBtn, NumOutVal, NumOutIdx, NumFeatBtn, NumFeatVal, NumFeatIdx;
  }
  [StructLayout(LayoutKind.Sequential)] struct HIDP_VALUE_CAPS {
    public ushort UsagePage; public byte ReportID, IsAlias; public ushort BitField, LinkCollection, LinkUsage, LinkUsagePage;
    public byte IsRange, IsStringRange, IsDesignatorRange, IsAbsolute, HasNull, Reserved;
    public ushort BitSize, ReportCount, q0, q1, q2, q3, q4;
    public uint UnitsExp, Units; public int LogicalMin, LogicalMax, PhysicalMin, PhysicalMax;
    public ushort Usage, u1, u2, u3, u4, u5, u6, u7;
  }
  [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
  [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint hdr);
  [DllImport("user32.dll")] static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, IntPtr data, ref uint size);
  [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
  [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, out HIDP_CAPS caps);
  [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int t, [Out] HIDP_VALUE_CAPS[] caps, ref ushort len, IntPtr pp);
  [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int t, ushort page, ushort link, ushort usage, out uint v, IntPtr pp, IntPtr rep, uint len);
  [DllImport("hid.dll")] static extern int HidP_GetUsages(int t, ushort page, ushort link, [Out] ushort[] list, ref uint len, IntPtr pp, IntPtr rep, uint rlen);
  const int OK = 0x00110000;
  static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER));

  class Dev { public IntPtr pp; public List<ushort> fingers = new List<ushort>(); public double mmX = 0.033, mmY = 0.033; }
  struct Sample { public double t, x, y; }
  struct Nudge { public double t; public int dx, dy; }

  readonly Dictionary<IntPtr, Dev> devs = new Dictionary<IntPtr, Dev>();
  readonly Settings s; readonly Stopwatch sw = Stopwatch.StartNew();
  readonly ushort[] usages = new ushort[32];            // reused for every HID usage query
  IntPtr buf = IntPtr.Zero; uint bufSize;                // reused raw input buffer
  readonly Sample[] hist = new Sample[64]; int hHead, hCount;  // ring buffer for speed
  readonly List<Nudge> nudges = new List<Nudge>();

  bool down, havePrev, button, haveCursor;
  double touchStart, lastWinMove = -1e9, buttonUpAt = -1e9, px, py, accX, accY;
  POINT lastCursor;

  public RawWindow(Settings settings) {
    s = settings;
    CreateHandle(new CreateParams());
    var r = new[] { new RAWINPUTDEVICE { UsagePage = 0x0D, Usage = 0x05, Flags = 0x100, Target = Handle } };
    RegisterRawInputDevices(r, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
  }

  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x00FF && s.Enabled) { try { OnRawInput(m.LParam); } catch { } }
    base.WndProc(ref m);
  }

  Dev GetDev(IntPtr h) {
    Dev d; if (devs.TryGetValue(h, out d)) return d;
    d = new Dev(); uint sz = 0; GetRawInputDeviceInfo(h, 0x20000005, IntPtr.Zero, ref sz);
    d.pp = Marshal.AllocHGlobal((int)sz); GetRawInputDeviceInfo(h, 0x20000005, d.pp, ref sz);
    HIDP_CAPS caps; HidP_GetCaps(d.pp, out caps);
    ushort n = caps.NumInVal; var vc = new HIDP_VALUE_CAPS[n]; HidP_GetValueCaps(0, vc, ref n, d.pp);
    for (int i = 0; i < n; i++) {
      if (vc[i].UsagePage != 1 || (vc[i].Usage != 0x30 && vc[i].Usage != 0x31)) continue;
      double unit = ((vc[i].Units & 0xF) == 1 && ((vc[i].Units >> 4) & 0xF) == 1) ? 10.0 : 25.4;
      int ex = (int)(vc[i].UnitsExp & 0xF); if (ex > 7) ex -= 16;
      double mm = (vc[i].PhysicalMax - vc[i].PhysicalMin) * Math.Pow(10, ex) * unit / Math.Max(1, vc[i].LogicalMax - vc[i].LogicalMin);
      if (vc[i].Usage == 0x30) { d.mmX = mm; if (!d.fingers.Contains(vc[i].LinkCollection)) d.fingers.Add(vc[i].LinkCollection); }
      else d.mmY = mm;
    }
    d.fingers.Sort(); devs[h] = d; return d;
  }

  void OnRawInput(IntPtr h) {
    uint sz = 0;
    GetRawInputData(h, 0x10000003, IntPtr.Zero, ref sz, HeaderSize);
    if (sz > bufSize) { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); buf = Marshal.AllocHGlobal((int)sz); bufSize = sz; }
    if (GetRawInputData(h, 0x10000003, buf, ref sz, HeaderSize) != sz) return;
    if ((uint)Marshal.ReadInt32(buf) != 2) return;  // RIM_TYPEHID
    Dev d = GetDev(Marshal.ReadIntPtr(buf, 8)); if (d.fingers.Count == 0) return;
    uint each = (uint)Marshal.ReadInt32(buf, (int)HeaderSize), count = (uint)Marshal.ReadInt32(buf, (int)HeaderSize + 4);
    for (uint k = 0; k < count; k++) Report(d, new IntPtr(buf.ToInt64() + HeaderSize + 8 + k * each), each);
  }

  bool HasUsage(Dev d, ushort page, ushort link, ushort usage, IntPtr rep, uint len) {
    uint ul = (uint)usages.Length;
    if (HidP_GetUsages(0, page, link, usages, ref ul, d.pp, rep, len) != OK) return false;
    for (int i = 0; i < ul; i++) if (usages[i] == usage) return true;
    return false;
  }

  void Report(Dev d, IntPtr rep, uint len) {
    double now = sw.Elapsed.TotalMilliseconds;
    POINT cur; GetCursorPos(out cur);
    if (haveCursor && (cur.X != lastCursor.X || cur.Y != lastCursor.Y)) { lastWinMove = now; accX = accY = 0; }
    lastCursor = cur; haveCursor = true;

    // diving-board click: undo nudges from the finger roll just before the press
    bool btn = HasUsage(d, 0x09, 0, 1, rep, len);
    if (btn && !button) UndoRecent(now);
    if (!btn && button) buttonUpAt = now;
    button = btn;

    ushort link = d.fingers[0];
    uint xr = 0, yr = 0;
    bool tip = HasUsage(d, 0x0D, link, 0x42, rep, len)
      && HidP_GetUsageValue(0, 1, link, 0x30, out xr, d.pp, rep, len) == OK
      && HidP_GetUsageValue(0, 1, link, 0x31, out yr, d.pp, rep, len) == OK;
    if (!tip) {
      if (down && now - touchStart < 300) UndoRecent(now);   // short tap: undo nudges
      down = havePrev = false; hCount = 0; nudges.Clear(); accX = accY = 0;
      return;
    }

    uint cc; int fingers = 0;
    if (HidP_GetUsageValue(0, 0x0D, 0, 0x54, out cc, d.pp, rep, len) == OK && cc > 0) fingers = (int)cc;
    else foreach (var l in d.fingers) if (HasUsage(d, 0x0D, l, 0x42, rep, len)) fingers++;

    double x = xr * d.mmX, y = yr * d.mmY;
    if (!down) { down = true; touchStart = now; }
    hHead = (hHead + 1) % hist.Length; hist[hHead] = new Sample { t = now, x = x, y = y }; if (hCount < hist.Length) hCount++;
    if (!havePrev || fingers != 1) { px = x; py = y; havePrev = fingers == 1; accX = accY = 0; return; }
    double dx = x - px, dy = y - py; px = x; py = y;
    if (dx == 0 && dy == 0) return;

    if (button || now - touchStart <= TouchDelayMs || now - buttonUpAt <= AfterButtonMs
        || now - lastWinMove <= WinQuietMs || Speed(now) >= s.MaxSpeed) { accX = accY = 0; return; }

    accX += dx * s.Gain; accY += dy * s.Gain;
    int ix = (int)accX, iy = (int)accY;
    if (ix == 0 && iy == 0) return;
    accX -= ix; accY -= iy;
    SetCursorPos(cur.X + ix, cur.Y + iy);
    POINT after; GetCursorPos(out after); lastCursor = after;
    nudges.RemoveAll(OldNudge(now));
    nudges.Add(new Nudge { t = now, dx = after.X - cur.X, dy = after.Y - cur.Y });
  }

  // finger speed (mm/s) between now and the oldest sample within SpeedWindowMs
  double Speed(double now) {
    int i = hHead, oldest = hHead;
    for (int k = 1; k < hCount; k++) { i = (i - 1 + hist.Length) % hist.Length; if (now - hist[i].t > SpeedWindowMs) break; oldest = i; }
    double span = (now - hist[oldest].t) / 1000.0;
    if (span < 0.03) return 0;
    double ddx = hist[hHead].x - hist[oldest].x, ddy = hist[hHead].y - hist[oldest].y;
    return Math.Sqrt(ddx * ddx + ddy * ddy) / span;
  }

  double cutoff;
  Predicate<Nudge> oldNudge;
  Predicate<Nudge> OldNudge(double now) { cutoff = now - UndoWindowMs; return oldNudge ?? (oldNudge = n => n.t < cutoff); }

  void UndoRecent(double now) {
    int ux = 0, uy = 0;
    foreach (var n in nudges) if (now - n.t <= UndoWindowMs) { ux += n.dx; uy += n.dy; }
    nudges.Clear(); accX = accY = 0;
    if (ux == 0 && uy == 0) return;
    POINT cur; GetCursorPos(out cur);
    SetCursorPos(cur.X - ux, cur.Y - uy);
    GetCursorPos(out lastCursor);
  }
}
