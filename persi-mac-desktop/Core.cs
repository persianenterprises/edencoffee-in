using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Persi Mac Desktop v1 - macOS-inspired desktop ecosystem for Windows 11 64-bit (x64) only
// Native C# WinForms, compiles with the C# compiler built into Windows.
// Original implementation/assets. External-window traffic lights + Genie/Zoom
// animations are provided by the bundled PersiMacButtons.exe engine.
namespace PersiMacDesktop
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        static Mutex mutex;
        [STAThread]
        static void Main(string[] args)
        {
            // Windows 11 64-bit (x64) ONLY. Refuse Windows 10 / 32-bit / ARM64.
            // Environment.OSVersion lies without a manifest, so read the real
            // build from the registry (CurrentBuildNumber >= 22000 == Win11).
            if (!Environment.Is64BitOperatingSystem || !Environment.Is64BitProcess)
            { MessageBox.Show("Persi Mac Desktop requires Windows 11 64-bit (x64).", "Persi Mac Desktop"); return; }
            int build = 0;
            try {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    if (k != null) int.TryParse(Convert.ToString(k.GetValue("CurrentBuildNumber")), out build);
            } catch { }
            if (build < 22000)
            { MessageBox.Show("Persi Mac Desktop requires Windows 11 (build 22000+). Detected build: " + build, "Persi Mac Desktop"); return; }
            if (args != null && args.Length > 0 && args[0] == "--restore-taskbar")
            { ShellReplacement.ForceRestore(); return; }
            bool created;
            mutex = new Mutex(true, "PersiMacDesktopSingleInstance", out created);
            if (!created) return;
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            SettingsStore.Load();
            Theme.Dark = SettingsStore.Get("dark", "1") == "1";
            Shell.StartButtonsEngine();
            Application.Run(new ShellContext());
        }
    }

    public static class Theme
    {
        public static bool Dark = true;
        public static Color Bg() { return Dark ? Color.FromArgb(30, 30, 32) : Color.FromArgb(246, 246, 248); }
        public static Color Panel() { return Dark ? Color.FromArgb(44, 44, 48) : Color.White; }
        public static Color TextCol() { return Dark ? Color.FromArgb(245, 245, 247) : Color.FromArgb(29, 29, 31); }
        public static Color SubText() { return Dark ? Color.FromArgb(174, 174, 178) : Color.FromArgb(110, 110, 115); }
        public static Color Accent() { return Color.FromArgb(10, 132, 255); }
        public static Color Hairline() { return Dark ? Color.FromArgb(72, 72, 76) : Color.FromArgb(220, 220, 224); }
        public static Font F(float size, bool bold)
        {
            return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        }
        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    public static class SettingsStore
    {
        static Dictionary<string, string> map = new Dictionary<string, string>();
        static string FilePath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PersiMacDesktop");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.ini");
        }
        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath())) return;
                foreach (string line in File.ReadAllLines(FilePath()))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) map[line.Substring(0, i)] = line.Substring(i + 1);
                }
            }
            catch { }
        }
        public static string Get(string key, string def)
        {
            string v; return map.TryGetValue(key, out v) ? v : def;
        }
        public static void Set(string key, string val) { map[key] = val; }
        public static void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, string> kv in map) sb.AppendLine(kv.Key + "=" + kv.Value);
                File.WriteAllText(FilePath(), sb.ToString());
            }
            catch { }
        }
    }

    public static class Native2
    {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        public static void Key(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); keybd_event(vk, 0, 2, UIntPtr.Zero); }
        public static string ForegroundApp()
        {
            try
            {
                IntPtr h = GetForegroundWindow(); uint pid;
                GetWindowThreadProcessId(h, out pid);
                Process p = Process.GetProcessById((int)pid);
                string n = p.ProcessName;
                if (n == "PersiMacDesktop") return Shell.ActiveAppName;
                if (n.Length > 0) return char.ToUpper(n[0]) + n.Substring(1);
            }
            catch { }
            return "Finder";
        }
    }

    public static class Shell
    {
        public static string ActiveAppName = "Finder";
        public static MenuBarForm MenuBar;
        public static DockForm Dock;
        static FinderForm finder;
        static SettingsForm settings;
        static DesktopForm desktop;
        static List<string[]> notifications = new List<string[]>();

        public static void StartButtonsEngine()
        {
            try
            {
                string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PersiMacButtons.exe");
                if (File.Exists(exe) && Process.GetProcessesByName("PersiMacButtons").Length == 0)
                    Process.Start(exe);
            }
            catch { }
        }
        public static void Launch(string target)
        {
            if (string.IsNullOrEmpty(target)) return;
            try { Process.Start(target); }
            catch (Exception ex) { Notify("Could not open", target + " - " + ex.Message); }
        }
        public static void OpenFinder(string path)
        {
            ActiveAppName = "Finder";
            if (finder == null || finder.IsDisposed) finder = new FinderForm(path);
            ShowWindow(finder);
        }
        public static void OpenSettings()
        {
            ActiveAppName = "Settings";
            if (settings == null || settings.IsDisposed) settings = new SettingsForm();
            ShowWindow(settings);
        }
        public static void ShowDesktop()
        {
            ActiveAppName = "Desktop";
            if (desktop == null || desktop.IsDisposed) desktop = new DesktopForm();
            ShowWindow(desktop);
        }
        static void ShowWindow(MacWindow w)
        {
            if (!w.Visible) { w.Opacity = 0; w.Show(); w.AnimateOpen(); }
            else if (w.WindowState == FormWindowState.Minimized) w.WindowState = FormWindowState.Normal;
            w.BringToFront(); w.Activate();
            if (MenuBar != null) MenuBar.Invalidate();
        }
        public static void ShowSpotlight() { new SpotlightForm().Show(); }
        public static void ShowLaunchpad() { new LaunchpadForm().Show(); }
        public static void ShowControlCenter() { new ControlCenterForm().Show(); }
        public static void ShowNotifications() { new NotificationCenterForm().Show(); }
        public static void ShowMissionControl() { new MissionControlForm().Show(); }
        public static void ApplyTheme()
        {
            SettingsStore.Set("dark", Theme.Dark ? "1" : "0"); SettingsStore.Save();
            if (MenuBar != null) MenuBar.Invalidate();
            if (Dock != null) { Dock.Relayout(); Dock.Invalidate(); }
            foreach (Form f in Application.OpenForms) f.Invalidate(true);
        }
        public static void Notify(string title, string body)
        {
            notifications.Insert(0, new string[] { title, body, DateTime.Now.ToString("HH:mm") });
            if (SettingsStore.Get("dnd", "0") == "1") return;
            try { new BannerForm(title, body).Show(); } catch { }
        }
        public static List<string[]> GetNotifications() { return new List<string[]>(notifications); }
        public static void ClearNotifications() { notifications.Clear(); }
    }

    // ---------- Window manager: internal macOS-style windows ----------
    public class MacWindow : Form
    {
        protected Panel Content;
        string title;
        bool maximized = false;
        Rectangle restoreBounds;
        Point dragOffset; bool dragging = false;
        int hoverBtn = -1; // 0 close 1 min 2 max
        System.Windows.Forms.Timer animTimer;
        Rectangle animFrom, animTo; double animT; int animKind; //0 open 1 close 2 minimize
        bool resizing = false; Point resizeStart; Size sizeStart;

        public MacWindow(string title, int w, int h)
        {
            this.title = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(w, h);
            MinimumSize = new Size(420, 300);
            DoubleBuffered = true;
            BackColor = Theme.Bg();
            ShowInTaskbar = true;
            Content = new Panel();
            Content.Location = new Point(0, 38);
            Content.Size = new Size(w, h - 38);
            Content.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Content.BackColor = Theme.Bg();
            Controls.Add(Content);
            MouseDown += OnTitleDown; MouseMove += OnTitleMove; MouseUp += delegate { dragging = false; resizing = false; };
            MouseDoubleClick += delegate(object s, MouseEventArgs e) { if (e.Y < 38) ToggleMax(); };
            Resize += delegate { ApplyRounded(); Invalidate(); };
            Activated += delegate { Shell.ActiveAppName = title; if (Shell.MenuBar != null) Shell.MenuBar.Invalidate(); Invalidate(); };
            ApplyRounded();
        }
        public void SetWindowTitle(string t) { title = t; Text = t; Invalidate(); }
        void ApplyRounded()
        {
            if (maximized) { Region = null; return; }
            try { Region = new Region(Theme.Rounded(new Rectangle(0, 0, Width, Height), 12)); } catch { }
        }
        Rectangle BtnRect(int i) { return new Rectangle(14 + i * 20, 13, 12, 12); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            BackColor = Theme.Bg(); Content.BackColor = Theme.Bg();
            using (SolidBrush b = new SolidBrush(Theme.Panel())) g.FillRectangle(b, 0, 0, Width, 38);
            using (Pen p = new Pen(Theme.Hairline())) g.DrawLine(p, 0, 38, Width, 38);
            Color[] cols = new Color[] { Color.FromArgb(255, 95, 87), Color.FromArgb(254, 188, 46), Color.FromArgb(40, 200, 64) };
            Color[] rims = new Color[] { Color.FromArgb(224, 68, 62), Color.FromArgb(222, 161, 35), Color.FromArgb(26, 171, 41) };
            bool active = Form.ActiveForm == this;
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = BtnRect(i);
                using (SolidBrush b = new SolidBrush(active ? cols[i] : Color.FromArgb(200, 200, 205))) g.FillEllipse(b, r);
                using (Pen p = new Pen(active ? rims[i] : Color.FromArgb(180, 180, 185))) g.DrawEllipse(p, r);
                if (hoverBtn >= 0 && active)
                {
                    using (Pen p = new Pen(Color.FromArgb(90, 0, 0, 0), 1.4f))
                    {
                        int cx = r.X + 6, cy = r.Y + 6;
                        if (i == 0) { g.DrawLine(p, cx - 3, cy - 3, cx + 3, cy + 3); g.DrawLine(p, cx + 3, cy - 3, cx - 3, cy + 3); }
                        if (i == 1) g.DrawLine(p, cx - 3, cy, cx + 3, cy);
                        if (i == 2) { g.DrawLine(p, cx - 3, cy, cx + 3, cy); g.DrawLine(p, cx, cy - 3, cx, cy + 3); }
                    }
                }
            }
            using (Font f = Theme.F(10, true))
            using (SolidBrush b = new SolidBrush(Theme.TextCol()))
            {
                SizeF s = g.MeasureString(title, f);
                g.DrawString(title, f, b, (Width - s.Width) / 2, 11);
            }
            // resize grip
            using (Pen p = new Pen(Theme.SubText()))
            {
                g.DrawLine(p, Width - 14, Height - 4, Width - 4, Height - 14);
                g.DrawLine(p, Width - 9, Height - 4, Width - 4, Height - 9);
            }
        }
        void OnTitleDown(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < 3; i++) if (BtnRect(i).Contains(e.Location))
            {
                if (i == 0) AnimateClose();
                else if (i == 1) AnimateMinimize();
                else ToggleMax();
                return;
            }
            if (e.X > Width - 18 && e.Y > Height - 18 && !maximized)
            { resizing = true; resizeStart = Cursor.Position; sizeStart = Size; return; }
            if (e.Y < 38 && !maximized) { dragging = true; dragOffset = new Point(e.X, e.Y); }
        }
        void OnTitleMove(object s, MouseEventArgs e)
        {
            int hb = -1;
            for (int i = 0; i < 3; i++) if (BtnRect(i).Contains(e.Location)) hb = i;
            if (hb != hoverBtn) { hoverBtn = hb; Invalidate(new Rectangle(0, 0, 90, 38)); }
            if (dragging) Location = new Point(Cursor.Position.X - dragOffset.X, Math.Max(28, Cursor.Position.Y - dragOffset.Y));
            if (resizing)
            {
                int w = Math.Max(MinimumSize.Width, sizeStart.Width + Cursor.Position.X - resizeStart.X);
                int h = Math.Max(MinimumSize.Height, sizeStart.Height + Cursor.Position.Y - resizeStart.Y);
                Size = new Size(w, h);
            }
        }
        public void ToggleMax()
        {
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (!maximized) { restoreBounds = Bounds; Bounds = new Rectangle(wa.X, wa.Y + 28, wa.Width, wa.Height - 28); maximized = true; }
            else { Bounds = restoreBounds; maximized = false; }
            ApplyRounded(); Invalidate();
        }
        void StartAnim(int kind, Rectangle to, int ms)
        {
            animKind = kind; animFrom = Bounds; animTo = to; animT = 0;
            if (animTimer != null) animTimer.Stop();
            animTimer = new System.Windows.Forms.Timer(); animTimer.Interval = 15;
            double step = 15.0 / ms;
            animTimer.Tick += delegate
            {
                animT += step;
                double t = Math.Min(1, animT);
                double e = 1 - Math.Pow(1 - t, 3); // ease-out cubic, Mac-like
                Bounds = new Rectangle(
                    (int)(animFrom.X + (animTo.X - animFrom.X) * e),
                    (int)(animFrom.Y + (animTo.Y - animFrom.Y) * e),
                    Math.Max(60, (int)(animFrom.Width + (animTo.Width - animFrom.Width) * e)),
                    Math.Max(40, (int)(animFrom.Height + (animTo.Height - animFrom.Height) * e)));
                Opacity = animKind == 0 ? t : 1 - t * 0.9;
                if (t >= 1)
                {
                    animTimer.Stop(); Opacity = 1;
                    if (animKind == 1) Close();
                    else if (animKind == 2) { Hide(); Bounds = animFrom; }
                }
            };
            animTimer.Start();
        }
        public void AnimateOpen()
        {
            Rectangle target = Bounds;
            int w = (int)(target.Width * 0.92), h = (int)(target.Height * 0.92);
            Bounds = new Rectangle(target.X + (target.Width - w) / 2, target.Y + (target.Height - h) / 2, w, h);
            StartAnim(0, target, 220);
        }
        public void AnimateClose()
        {
            Rectangle b = Bounds;
            StartAnim(1, new Rectangle(b.X + b.Width / 10, b.Y + b.Height / 10, (int)(b.Width * 0.8), (int)(b.Height * 0.8)), 200);
        }
        public void AnimateMinimize()
        {
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            StartAnim(2, new Rectangle(wa.X + wa.Width / 2 - 40, wa.Bottom - 30, 80, 24), 520); // genie-inspired pour to Dock
            Shell.Notify(title, "Minimized to Dock - click its Dock icon to restore.");
        }
    }

    // ---------- Menu Bar ----------
    public class MenuBarForm : Form
    {
        System.Windows.Forms.Timer timer;
        List<KeyValuePair<Rectangle, string>> zones = new List<KeyValuePair<Rectangle, string>>();
        public MenuBarForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false; TopMost = true; DoubleBuffered = true;
            Rectangle wa = Screen.PrimaryScreen.Bounds;
            Bounds = new Rectangle(wa.X, wa.Y, wa.Width, 28);
            timer = new System.Windows.Forms.Timer(); timer.Interval = 1000;
            timer.Tick += delegate { Invalidate(); }; timer.Start();
            MouseClick += OnClickBar;
        }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } // tool window, no Alt-Tab
        }
        string Clock()
        {
            return SettingsStore.Get("clockSeconds", "0") == "1"
                ? DateTime.Now.ToString("ddd d MMM  HH:mm:ss")
                : DateTime.Now.ToString("ddd d MMM  HH:mm");
        }
        string Battery()
        {
            try
            {
                PowerStatus ps = SystemInformation.PowerStatus;
                if (ps.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery) return "";
                return ((int)(ps.BatteryLifePercent * 100)) + "%";
            }
            catch { return ""; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            zones.Clear();
            using (SolidBrush b = new SolidBrush(Theme.Dark ? Color.FromArgb(235, 38, 38, 42) : Color.FromArgb(235, 248, 248, 250)))
                g.FillRectangle(b, ClientRectangle);
            string app = Native2.ForegroundApp();
            string[] left = new string[] { "\u25CF", app, "File", "Edit", "View", "Window", "Help" };
            int x = 14;
            for (int i = 0; i < left.Length; i++)
            {
                using (Font f = Theme.F(10, i <= 1))
                using (SolidBrush b = new SolidBrush(Theme.TextCol()))
                {
                    SizeF s = g.MeasureString(left[i], f);
                    g.DrawString(left[i], f, b, x, 5);
                    zones.Add(new KeyValuePair<Rectangle, string>(new Rectangle(x - 4, 0, (int)s.Width + 10, 28), "L:" + left[i]));
                    x += (int)s.Width + 18;
                }
            }
            string[] right = new string[] { Clock(), "\u25CE", "\u2699", "\uD83D\uDD0A", Battery(), "BT", "Wi-Fi" };
            string[] rkeys = new string[] { "clock", "spotlight", "control", "volume", "battery", "bluetooth", "wifi" };
            int rx = Width - 14;
            for (int i = 0; i < right.Length; i++)
            {
                if (right[i].Length == 0) continue;
                using (Font f = Theme.F(10, false))
                using (SolidBrush b = new SolidBrush(Theme.TextCol()))
                {
                    SizeF s = g.MeasureString(right[i], f);
                    rx -= (int)s.Width;
                    g.DrawString(right[i], f, b, rx, 5);
                    zones.Add(new KeyValuePair<Rectangle, string>(new Rectangle(rx - 4, 0, (int)s.Width + 10, 28), "R:" + rkeys[i]));
                    rx -= 16;
                }
            }
        }
        void Menu(string[] items, Action<string> act, Point at)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.BackColor = Theme.Panel(); m.ForeColor = Theme.TextCol();
            foreach (string it in items)
            {
                string captured = it;
                ToolStripMenuItem mi = new ToolStripMenuItem(it);
                mi.Click += delegate { act(captured); };
                m.Items.Add(mi);
            }
            m.Show(this, at);
        }
        void OnClickBar(object s, MouseEventArgs e)
        {
            foreach (KeyValuePair<Rectangle, string> z in zones)
            {
                if (!z.Key.Contains(e.Location)) continue;
                string k = z.Value; Point at = new Point(z.Key.X, 28);
                if (k == "L:\u25CF") Menu(new string[] { "About This Mac (Persi)", "System Settings...", "App Store (Microsoft Store)", "Force Quit... (Task Manager)", "Sleep", "Restart...", "Shut Down...", "Lock Screen", "Quit Persi Mac Desktop" }, delegate(string it)
                {
                    if (it.StartsWith("About")) Shell.Notify("Persi Mac Desktop v1", "macOS-inspired shell for Windows. Original implementation.");
                    else if (it.StartsWith("System")) Shell.OpenSettings();
                    else if (it.StartsWith("App Store")) Shell.Launch("ms-windows-store:");
                    else if (it.StartsWith("Force")) Shell.Launch("taskmgr.exe");
                    else if (it == "Sleep") Application.SetSuspendState(PowerState.Suspend, false, false);
                    else if (it.StartsWith("Restart")) { if (MessageBox.Show("Restart Windows now?", "Persi", MessageBoxButtons.YesNo) == DialogResult.Yes) Shell.Launch("shutdown.exe /r /t 0"); }
                    else if (it.StartsWith("Shut")) { if (MessageBox.Show("Shut down Windows now?", "Persi", MessageBoxButtons.YesNo) == DialogResult.Yes) Shell.Launch("shutdown.exe /s /t 0"); }
                    else if (it.StartsWith("Lock")) Shell.Launch("rundll32.exe user32.dll,LockWorkStation");
                    else if (it.StartsWith("Quit")) Application.Exit();
                }, at);
                else if (k.StartsWith("L:File")) Menu(new string[] { "New Finder Window", "Open Desktop", "Close Window" }, delegate(string it)
                { if (it.Contains("Finder")) Shell.OpenFinder(null); else if (it.Contains("Desktop")) Shell.ShowDesktop(); else SendKeys.SendWait("%{F4}"); }, at);
                else if (k.StartsWith("L:Edit")) Menu(new string[] { "Undo", "Redo", "Cut", "Copy", "Paste", "Select All" }, delegate(string it)
                {
                    string[] keys = new string[] { "^z", "^y", "^x", "^c", "^v", "^a" };
                    string[] names = new string[] { "Undo", "Redo", "Cut", "Copy", "Paste", "Select All" };
                    SendKeys.SendWait(keys[Array.IndexOf(names, it)]);
                }, at);
                else if (k.StartsWith("L:View")) Menu(new string[] { "Launchpad", "Mission Control", "Spotlight", "Toggle Dark / Light" }, delegate(string it)
                {
                    if (it == "Launchpad") Shell.ShowLaunchpad();
                    else if (it == "Mission Control") Shell.ShowMissionControl();
                    else if (it == "Spotlight") Shell.ShowSpotlight();
                    else { Theme.Dark = !Theme.Dark; Shell.ApplyTheme(); }
                }, at);
                else if (k.StartsWith("L:Window")) Menu(new string[] { "Minimize", "Zoom", "Bring All to Front" }, delegate(string it)
                { Shell.ShowMissionControl(); }, at);
                else if (k.StartsWith("L:Help")) Menu(new string[] { "Persi Help", "Keyboard Shortcuts" }, delegate(string it)
                { Shell.Notify("Shortcuts", "Alt+Space Spotlight. Ctrl+Alt+L Launchpad. Ctrl+Alt+D Desktop. Ctrl+Alt+M pause Mac buttons."); }, at);
                else if (k == "R:spotlight") Shell.ShowSpotlight();
                else if (k == "R:control" || k == "R:wifi" || k == "R:bluetooth" || k == "R:volume" || k == "R:battery") Shell.ShowControlCenter();
                else if (k == "R:clock") Shell.ShowNotifications();
                else Shell.OpenFinder(null); // app name
                return;
            }
        }
    }

    // ---------- Dock ----------
    public class DockItem
    {
        public string Name, Glyph, Target, ProcessName;
        public Action Act;
        public Color Tint;
        public DockItem(string n, string g, Color t, string target, string proc) { Name = n; Glyph = g; Tint = t; Target = target; ProcessName = proc; }
    }
    public class DockForm : Form
    {
        public List<DockItem> Items = new List<DockItem>();
        int hover = -1; Point mouse;
        System.Windows.Forms.Timer timer;
        HashSet<string> running = new HashSet<string>();
        int dragIndex = -1; Point dragStart;
        const int Base = 52, Gap = 8, Pad = 10;
        public DockForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false; TopMost = true; DoubleBuffered = true;
            BuildItems(); Relayout();
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                mouse = e.Location; hover = IndexAt(e.Location); Invalidate();
                if (dragIndex >= 0 && Math.Abs(e.X - dragStart.X) > Base)
                {
                    int to = IndexAt(e.Location);
                    if (to >= 0 && to != dragIndex) { DockItem it = Items[dragIndex]; Items.RemoveAt(dragIndex); Items.Insert(to, it); dragIndex = to; SaveOrder(); }
                }
            };
            MouseLeave += delegate { hover = -1; Invalidate(); };
            MouseDown += delegate(object s, MouseEventArgs e) { dragIndex = IndexAt(e.Location); dragStart = e.Location; };
            MouseUp += OnDockUp;
            timer = new System.Windows.Forms.Timer(); timer.Interval = 1500;
            timer.Tick += delegate { RefreshRunning(); AutoHideTick(); }; timer.Start();
            RefreshRunning();
        }
        protected override CreateParams CreateParams
        { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
        void BuildItems()
        {
            Items.Clear();
            Items.Add(new DockItem("Finder", "\u263A", Color.FromArgb(64, 156, 255), null, "explorer"));
            Items[0].Act = delegate { Shell.OpenFinder(null); };
            Items.Add(new DockItem("Launchpad", "\u25A6", Color.FromArgb(120, 120, 128), null, null));
            Items[1].Act = delegate { Shell.ShowLaunchpad(); };
            Items.Add(new DockItem("Chrome", "\u25CF", Color.FromArgb(66, 133, 244), "chrome.exe", "chrome"));
            Items.Add(new DockItem("Edge", "e", Color.FromArgb(0, 120, 215), "msedge.exe", "msedge"));
            Items.Add(new DockItem("WhatsApp", "\u2706", Color.FromArgb(37, 211, 102), "https://web.whatsapp.com", null));
            Items.Add(new DockItem("Notepad", "\u270E", Color.FromArgb(255, 204, 0), "notepad.exe", "notepad"));
            Items.Add(new DockItem("Calculator", "=", Color.FromArgb(90, 90, 96), "calc.exe", "CalculatorApp"));
            Items.Add(new DockItem("Paint", "\u270D", Color.FromArgb(255, 149, 0), "mspaint.exe", "mspaint"));
            Items.Add(new DockItem("Desktop", "\u25A3", Color.FromArgb(88, 86, 214), null, null));
            Items[8].Act = delegate { Shell.ShowDesktop(); };
            Items.Add(new DockItem("Settings", "\u2699", Color.FromArgb(142, 142, 147), null, null));
            Items[9].Act = delegate { Shell.OpenSettings(); };
            Items.Add(new DockItem("Downloads", "\u2193", Color.FromArgb(52, 199, 89), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), null));
            Items.Add(new DockItem("Trash", "\u267B", Color.FromArgb(174, 174, 178), "shell:RecycleBinFolder", null));
            string order = SettingsStore.Get("dockOrder", "");
            if (order.Length > 0)
            {
                List<DockItem> sorted = new List<DockItem>();
                foreach (string n in order.Split(',')) foreach (DockItem it in Items) if (it.Name == n && !sorted.Contains(it)) sorted.Add(it);
                foreach (DockItem it in Items) if (!sorted.Contains(it)) sorted.Add(it);
                Items = sorted;
            }
        }
        void SaveOrder()
        {
            List<string> names = new List<string>();
            foreach (DockItem it in Items) names.Add(it.Name);
            SettingsStore.Set("dockOrder", string.Join(",", names.ToArray())); SettingsStore.Save();
        }
        public void Relayout()
        {
            string pos = SettingsStore.Get("dockPos", "Bottom");
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int len = Pad * 2 + Items.Count * Base + (Items.Count - 1) * Gap + 14; // separator space
            int thick = Base + Pad * 2 + 14;
            if (pos == "Left") Bounds = new Rectangle(wa.X + 6, wa.Y + (wa.Height - len) / 2, thick, len);
            else if (pos == "Right") Bounds = new Rectangle(wa.Right - thick - 6, wa.Y + (wa.Height - len) / 2, thick, len);
            else Bounds = new Rectangle(wa.X + (wa.Width - len) / 2, wa.Bottom - thick - 6, len, thick);
            try { Region = new Region(Theme.Rounded(new Rectangle(0, 0, Width, Height), 22)); } catch { }
        }
        bool Vertical() { string p = SettingsStore.Get("dockPos", "Bottom"); return p == "Left" || p == "Right"; }
        Rectangle ItemRect(int i)
        {
            int off = Pad + i * (Base + Gap) + (i >= Items.Count - 2 ? 14 : 0);
            if (Vertical()) return new Rectangle(Pad, off, Base, Base);
            return new Rectangle(off, Pad, Base, Base);
        }
        int IndexAt(Point p)
        {
            for (int i = 0; i < Items.Count; i++) if (ItemRect(i).Contains(p)) return i;
            return -1;
        }
        void RefreshRunning()
        {
            running.Clear();
            foreach (DockItem it in Items)
                if (it.ProcessName != null)
                    try { if (Process.GetProcessesByName(it.ProcessName).Length > 0) running.Add(it.Name); } catch { }
            Invalidate();
        }
        void AutoHideTick()
        {
            if (SettingsStore.Get("dockAutoHide", "0") != "1") { if (!Visible) Show(); return; }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Point c = Cursor.Position;
            bool near = Bounds.Contains(c) || c.Y >= wa.Bottom - 4 || c.X <= wa.X + 4 || c.X >= wa.Right - 4;
            if (near && !Visible) Show();
            else if (!near && Visible) Hide();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Theme.Dark ? Color.FromArgb(210, 44, 44, 48) : Color.FromArgb(210, 240, 240, 244)))
            using (GraphicsPath p = Theme.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 22))
            { g.FillPath(b, p); using (Pen pen = new Pen(Theme.Hairline())) g.DrawPath(pen, p); }
            bool magnify = SettingsStore.Get("dockMagnify", "1") == "1";
            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle r = ItemRect(i);
                double scale = 1;
                if (magnify && hover >= 0)
                {
                    int d = Math.Abs(i - hover);
                    scale = d == 0 ? 1.45 : d == 1 ? 1.22 : d == 2 ? 1.08 : 1;
                }
                int sz = (int)(Base * scale);
                Rectangle ir = new Rectangle(r.X + (Base - sz) / 2, r.Y + (Base - sz) / 2 - (Vertical() ? 0 : (sz - Base) / 2), sz, sz);
                using (LinearGradientBrush b = new LinearGradientBrush(ir, ControlPaint.Light(Items[i].Tint, 0.25f), Items[i].Tint, 90f))
                using (GraphicsPath p = Theme.Rounded(ir, (int)(sz * 0.24)))
                    g.FillPath(b, p);
                using (Font f = Theme.F(sz * 0.42f, true))
                using (SolidBrush b = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat(); sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(Items[i].Glyph, f, b, ir, sf);
                }
                if (running.Contains(Items[i].Name))
                    using (SolidBrush b = new SolidBrush(Theme.TextCol()))
                        g.FillEllipse(b, r.X + Base / 2 - 2, Vertical() ? r.Bottom + 2 : Height - 8, 4, 4);
                if (i == hover)
                    using (Font f = Theme.F(9, false))
                    using (SolidBrush b = new SolidBrush(Theme.TextCol()))
                    {
                        SizeF s = g.MeasureString(Items[i].Name, f);
                        float tx = Vertical() ? Width + 4 : r.X + Base / 2 - s.Width / 2;
                        float ty = Vertical() ? r.Y + Base / 2 - 8 : -2;
                        if (!Vertical()) { /* tooltip drawn inside top edge */ ty = 1; }
                        g.DrawString(Items[i].Name, f, b, Math.Max(2, tx), ty);
                    }
            }
            // separator before Downloads/Trash
            using (Pen p = new Pen(Theme.Hairline()))
            {
                Rectangle r = ItemRect(Items.Count - 2);
                if (Vertical()) g.DrawLine(p, 12, r.Y - 8, Width - 12, r.Y - 8);
                else g.DrawLine(p, r.X - 8, 12, r.X - 8, Height - 12);
            }
        }
        void OnDockUp(object s, MouseEventArgs e)
        {
            int i = IndexAt(e.Location); dragIndex = -1;
            if (i < 0) return;
            DockItem it = Items[i];
            if (e.Button == MouseButtons.Right)
            {
                ContextMenuStrip m = new ContextMenuStrip();
                m.Items.Add("Open " + it.Name, null, delegate { Activate(it); });
                m.Items.Add("Show in Finder", null, delegate { Shell.OpenFinder(null); });
                m.Items.Add("Dock Settings...", null, delegate { Shell.OpenSettings(); });
                m.Show(this, e.Location);
            }
            else if (e.Button == MouseButtons.Left) Activate(it);
        }
        void Activate(DockItem it)
        {
            Shell.ActiveAppName = it.Name;
            if (it.Act != null) it.Act();
            else Shell.Launch(it.Target);
            if (Shell.MenuBar != null) Shell.MenuBar.Invalidate();
        }
    }

    // ---------- Notification banner ----------
    public class BannerForm : Form
    {
        System.Windows.Forms.Timer timer; int ticks = 0;
        public BannerForm(string title, string body)
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; DoubleBuffered = true;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(340, 76);
            Location = new Point(wa.Right - 356, wa.Y + 40);
            BackColor = Theme.Panel();
            Label t = new Label(); t.Text = title; t.Font = Theme.F(10, true); t.ForeColor = Theme.TextCol();
            t.Location = new Point(14, 10); t.AutoSize = true; Controls.Add(t);
            Label b = new Label(); b.Text = body; b.Font = Theme.F(9, false); b.ForeColor = Theme.SubText();
            b.Location = new Point(14, 32); b.Size = new Size(312, 36); Controls.Add(b);
            try { Region = new Region(Theme.Rounded(new Rectangle(0, 0, Width, Height), 16)); } catch { }
            Click += delegate { Close(); };
            timer = new System.Windows.Forms.Timer(); timer.Interval = 100;
            timer.Tick += delegate { ticks++; if (ticks > 45) { timer.Stop(); Close(); } };
            timer.Start();
        }
        protected override CreateParams CreateParams
        { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
    }


    // ---------- Complete replacement: hide Windows taskbar/icons, reserve space ----------
    public static class ShellReplacement
    {
        [DllImport("user32.dll", CharSet=CharSet.Auto)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet=CharSet.Auto)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr child, string cls, string title);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT2 rc; public IntPtr lParam; }
        [StructLayout(LayoutKind.Sequential)] struct RECT2 { public int Left, Top, Right, Bottom; }
        const int SW_HIDE = 0, SW_SHOW = 5;
        public static bool Enabled { get { return SettingsStore.Get("replaceMode", "1") == "1"; } }
        public static void Apply()
        {
            bool on = Enabled;
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero) ShowWindow(tray, on ? SW_HIDE : SW_SHOW);
            IntPtr secondary = FindWindow("Shell_SecondaryTrayWnd", null);
            if (secondary != IntPtr.Zero) ShowWindow(secondary, on ? SW_HIDE : SW_SHOW);
            IntPtr start = FindWindow("Button", "Start");
            if (start != IntPtr.Zero) ShowWindow(start, on ? SW_HIDE : SW_SHOW);
            if (SettingsStore.Get("hideIcons", "1") == "1" || !on)
            {
                IntPtr progman = FindWindow("Progman", null);
                IntPtr defView = progman == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                IntPtr icons = defView == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
                if (icons != IntPtr.Zero) ShowWindow(icons, on ? SW_HIDE : SW_SHOW);
            }
        }
        public static void Restore() { SettingsStore.Set("replaceMode","0"); Apply(); SettingsStore.Set("replaceMode", Enabled ? "1" : "0"); }
        public static void ForceRestore()
        {
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero) ShowWindow(tray, SW_SHOW);
            IntPtr secondary = FindWindow("Shell_SecondaryTrayWnd", null);
            if (secondary != IntPtr.Zero) ShowWindow(secondary, SW_SHOW);
            IntPtr progman = FindWindow("Progman", null);
            IntPtr defView = progman == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            IntPtr icons = defView == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
            if (icons != IntPtr.Zero) ShowWindow(icons, SW_SHOW);
        }
        public static void ReserveSpace(Form form, bool top)
        {
            // AppBar registration reserves menu-bar (top) / Dock (bottom) space so
            // maximized Windows apps do not go underneath them.
            try
            {
                APPBARDATA d = new APPBARDATA();
                d.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                d.hWnd = form.Handle; d.uCallbackMessage = 0x0400 + 77;
                SHAppBarMessage(0x00000000, ref d); // ABM_NEW
                Rectangle b = Screen.PrimaryScreen.Bounds;
                d.uEdge = top ? 1u : 3u; // ABE_TOP / ABE_BOTTOM
                d.rc.Left = b.X; d.rc.Right = b.Right;
                if (top) { d.rc.Top = b.Y; d.rc.Bottom = b.Y + 28; }
                else { d.rc.Bottom = b.Bottom; d.rc.Top = b.Bottom - 92; }
                SHAppBarMessage(0x00000002, ref d); // ABM_QUERYPOS
                SHAppBarMessage(0x00000003, ref d); // ABM_SETPOS
            }
            catch { }
        }
        public static void ReleaseSpace(Form form)
        {
            try
            {
                APPBARDATA d = new APPBARDATA();
                d.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); d.hWnd = form.Handle;
                SHAppBarMessage(0x00000001, ref d); // ABM_REMOVE
            }
            catch { }
        }
    }

    // ---------- Shell context: tray + hotkeys ----------
    public class ShellContext : ApplicationContext
    {
        NotifyIcon tray;
        Form hotkeyHost;
        public ShellContext()
        {
            Shell.MenuBar = new MenuBarForm(); Shell.MenuBar.Show();
            Shell.Dock = new DockForm(); Shell.Dock.Show();
            ShellReplacement.ReserveSpace(Shell.MenuBar, true);
            if (SettingsStore.Get("dockPos", "Bottom") == "Bottom") ShellReplacement.ReserveSpace(Shell.Dock, false);
            ShellReplacement.Apply();
            Application.ApplicationExit += delegate { ShellReplacement.ForceRestore(); };
            System.Windows.Forms.Timer guard = new System.Windows.Forms.Timer();
            guard.Interval = 2000;
            guard.Tick += delegate { if (ShellReplacement.Enabled) ShellReplacement.Apply(); };
            guard.Start();
            tray = new NotifyIcon();
            tray.Icon = SystemIcons.Application;
            tray.Text = "Persi Mac Desktop";
            ContextMenuStrip m = new ContextMenuStrip();
            m.Items.Add("Finder", null, delegate { Shell.OpenFinder(null); });
            m.Items.Add("Launchpad", null, delegate { Shell.ShowLaunchpad(); });
            m.Items.Add("Spotlight (Alt+Space)", null, delegate { Shell.ShowSpotlight(); });
            m.Items.Add("Mission Control", null, delegate { Shell.ShowMissionControl(); });
            m.Items.Add("Desktop", null, delegate { Shell.ShowDesktop(); });
            m.Items.Add("Settings...", null, delegate { Shell.OpenSettings(); });
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem replaceItem = new ToolStripMenuItem("Complete Replacement (hide taskbar)");
            replaceItem.Checked = ShellReplacement.Enabled;
            replaceItem.Click += delegate
            {
                bool on = !ShellReplacement.Enabled;
                SettingsStore.Set("replaceMode", on ? "1" : "0"); SettingsStore.Save();
                replaceItem.Checked = on; ShellReplacement.Apply();
                Shell.Notify("Complete Replacement " + (on ? "ON" : "OFF"), on ? "Windows taskbar + desktop icons hidden." : "Windows taskbar restored.");
            };
            m.Items.Add(replaceItem);
            m.Items.Add("Restore Windows Taskbar", null, delegate { ShellReplacement.ForceRestore(); });
            m.Items.Add("Quit Persi Mac Desktop (restores taskbar)", null, delegate { ShellReplacement.ForceRestore(); Application.Exit(); });
            tray.ContextMenuStrip = m; tray.Visible = true;
            tray.DoubleClick += delegate { Shell.OpenFinder(null); };
            hotkeyHost = new HotkeyForm(); hotkeyHost.Show();
            Shell.Notify("Persi Mac Desktop", "Complete replacement ON: taskbar hidden. Alt+Space Spotlight. Tray right-click to restore/quit.");
        }
        protected override void Dispose(bool disposing)
        {
            if (tray != null) tray.Dispose();
            base.Dispose(disposing);
        }
    }
    public class HotkeyForm : Form
    {
        public HotkeyForm()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false;
            Size = new Size(1, 1); Location = new Point(-100, -100); Opacity = 0;
            Load += delegate
            {
                Native2.RegisterHotKey(Handle, 1, 0x0001, 0x20); // Alt+Space
                Native2.RegisterHotKey(Handle, 2, 0x0002 | 0x0001, (uint)Keys.L);
                Native2.RegisterHotKey(Handle, 3, 0x0002 | 0x0001, (uint)Keys.D);
                Native2.RegisterHotKey(Handle, 4, 0x0002 | 0x0001, (uint)Keys.N);
            };
        }
        protected override void WndProc(ref Message msg)
        {
            if (msg.Msg == 0x0312)
            {
                int id = msg.WParam.ToInt32();
                if (id == 1) Shell.ShowSpotlight();
                else if (id == 2) Shell.ShowLaunchpad();
                else if (id == 3) Shell.ShowDesktop();
                else if (id == 4) Shell.ShowNotifications();
            }
            base.WndProc(ref msg);
        }
    }
}
