using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Persi Mac Buttons v4 - LEFT ONLY + Mac animations (Chrome fix)
// Exact macOS traffic lights on the top-left of the active window:
//   12px circles, 8px gap, #FF5F57 / #FEBC2E / #28C840, darker 1px rims,
//   glyphs (x, -, +) appear on hover like macOS, pressed state darkens.
// The right-side Windows caption buttons are hidden by a cover strip that
// samples the titlebar colour row-by-row (so light/dark/gradient titlebars
// match) and blocks clicks to the buttons underneath. Optional tray toggle
// "Strong hide" also removes WS_SYSMENU/WS_MINIMIZEBOX/WS_MAXIMIZEBOX from
// the window style (classic Win32 windows) and restores it on pause/exit.
namespace PersiMacButtons
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayApp());
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    static class Native
    {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hWnd);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out RECT rect, int size);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int value, int size);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

        public static void SetTransitionsDisabled(IntPtr h, bool disabled)
        {
            try { int v = disabled ? 1 : 0; DwmSetWindowAttribute(h, 3, ref v, 4); } catch { }
        }

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004,
                          SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040;
        public const int GWL_STYLE = -16;
        public const int WS_CAPTION = 0x00C00000, WS_SYSMENU = 0x00080000,
                         WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000;
        const uint WM_CLOSE = 0x0010, WM_NCLBUTTONDOWN = 0x00A1;
        public const int SW_MINIMIZE = 6, SW_MAXIMIZE = 3, SW_RESTORE = 9, HTCAPTION = 2;
        public const int SW_HIDE = 0, SW_SHOW = 5, SW_SHOWNA = 8;

        public static bool TryGetFrameRect(IntPtr h, out RECT r)
        {
            // DWM extended frame bounds = visible window rect without drop shadow.
            try
            {
                if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT))) == 0
                    && r.Right > r.Left && r.Bottom > r.Top)
                    return true;
            }
            catch { }
            return GetWindowRect(h, out r);
        }

        public static float ScaleFor(IntPtr h)
        {
            try
            {
                uint dpi = GetDpiForWindow(h);
                if (dpi >= 72 && dpi <= 384) return dpi / 96f;
            }
            catch { }
            return 1f;
        }

        public static void Close(IntPtr h) { PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }
        public static void Minimize(IntPtr h) { ShowWindow(h, SW_MINIMIZE); }
        public static void ToggleMaximize(IntPtr h) { ShowWindow(h, IsZoomed(h) ? SW_RESTORE : SW_MAXIMIZE); }
        public static void DragWindow(IntPtr h)
        {
            ReleaseCapture();
            SendMessage(h, WM_NCLBUTTONDOWN, new IntPtr(HTCAPTION), IntPtr.Zero);
        }
    }

    class TrayApp : ApplicationContext
    {
        private NotifyIcon tray;
        private OverlayForm overlay;
        private CoverForm cover;
        private System.Windows.Forms.Timer timer;
        private bool paused = false;
        private bool strongHide = false;
        private IntPtr target = IntPtr.Zero;
        private string lastCoverKey = "";
        private readonly Dictionary<IntPtr, int> originalStyles = new Dictionary<IntPtr, int>();
        private ToolStripMenuItem strongItem;
        private AnimationForm anim;
        private System.Windows.Forms.Timer scanTimer;
        private bool animationsOn = true;
        private bool animating = false;
        private bool seeding = true;
        private IntPtr animTarget = IntPtr.Zero;
        private bool targetHiddenByAnim = false;
        private IntPtr pendingClose = IntPtr.Zero;
        private DateTime pendingCloseSince = DateTime.MinValue;
        private readonly HashSet<IntPtr> knownSeen = new HashSet<IntPtr>();
        private readonly HashSet<IntPtr> animatedOpen = new HashSet<IntPtr>();
        private readonly HashSet<IntPtr> transitionsOff = new HashSet<IntPtr>();
        private readonly Dictionary<IntPtr, bool> knownIconic = new Dictionary<IntPtr, bool>();
        private readonly Dictionary<IntPtr, DateTime> firstSeen = new Dictionary<IntPtr, DateTime>();

        public TrayApp()
        {
            overlay = new OverlayForm();
            overlay.ActionClicked += OnAction;
            overlay.Show();

            cover = new CoverForm();
            cover.DragRequested += delegate { if (target != IntPtr.Zero) Native.DragWindow(target); };
            cover.DoubleClickRequested += delegate { if (target != IntPtr.Zero) OnAction(2); };
            anim = new AnimationForm();
            cover.Show();

            var menu = new ContextMenuStrip();
            var pauseItem = new ToolStripMenuItem("Pause / Resume  (Ctrl+Alt+M)");
            pauseItem.Click += delegate { TogglePause(); };
            menu.Items.Add(pauseItem);
            strongItem = new ToolStripMenuItem("Strong hide right buttons (window style)");
            strongItem.CheckOnClick = true;
            strongItem.Click += delegate
            {
                strongHide = strongItem.Checked;
                if (!strongHide) RestoreAllStyles();
            };
            menu.Items.Add(strongItem);
            var animItem = new ToolStripMenuItem("Mac animations (Genie / Zoom / Open / Close)");
            animItem.Checked = true;
            animItem.CheckOnClick = true;
            animItem.Click += delegate
            {
                animationsOn = animItem.Checked;
                if (!animationsOn) RestoreTransitions();
            };
            menu.Items.Add(animItem);
            menu.Items.Add(new ToolStripSeparator());
            var exitItem = new ToolStripMenuItem("Exit Persi Mac Buttons");
            exitItem.Click += delegate { ExitApp(); };
            menu.Items.Add(exitItem);

            tray = new NotifyIcon();
            tray.Icon = SystemIcons.Application;
            tray.Text = "Persi Mac Buttons v4 - left only + Mac animations";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.ShowBalloonTip(2500, "Persi Mac Buttons",
                "Mac buttons + Mac animations: Genie minimize, Zoom, Open/Close. Ctrl+Alt+M = pause.",
                ToolTipIcon.Info);

            Native.RegisterHotKey(overlay.Handle, 1, 0x0002 | 0x0001, (uint)Keys.M); // Ctrl+Alt+M
            overlay.HotkeyPressed += delegate { TogglePause(); };

            ScanWindows(); // seed: windows already open get no opening animation
            seeding = false;

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 30;
            timer.Tick += delegate { Follow(); };
            timer.Start();
            scanTimer = new System.Windows.Forms.Timer();
            scanTimer.Interval = 400;
            scanTimer.Tick += delegate { ScanWindows(); CheckPendingClose(); };
            scanTimer.Start();
        }

        void TogglePause()
        {
            paused = !paused;
            if (paused)
            {
                overlay.HideOverlay();
                cover.HideOverlay();
                RestoreAllStyles();
                RestoreTransitions();
                lastCoverKey = "";
            }
        }

        void RestoreTransitions()
        {
            foreach (IntPtr h in transitionsOff)
                if (Native.IsWindow(h)) Native.SetTransitionsDisabled(h, false);
            transitionsOff.Clear();
        }

        void DisableTransitions(IntPtr h)
        {
            if (transitionsOff.Add(h)) Native.SetTransitionsDisabled(h, true);
        }

        void ExitApp()
        {
            timer.Stop();
            scanTimer.Stop();
            if (targetHiddenByAnim && animTarget != IntPtr.Zero && Native.IsWindow(animTarget))
                Native.ShowWindow(animTarget, Native.SW_SHOW);
            RestoreAllStyles();
            RestoreTransitions();
            Native.UnregisterHotKey(overlay.Handle, 1);
            tray.Visible = false;
            tray.Dispose();
            cover.Close();
            overlay.Close();
            ExitThread();
        }

        bool IsOurs(IntPtr h) { return h == overlay.Handle || h == cover.Handle; }

        bool IsExcluded(IntPtr h)
        {
            if (h == IntPtr.Zero || IsOurs(h)) return true;
            if (!Native.IsWindow(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            var sb = new StringBuilder(256);
            Native.GetClassName(h, sb, 256);
            string cls = sb.ToString();
            return cls == "Shell_TrayWnd" || cls == "Progman" || cls == "WorkerW" ||
                   cls == "Shell_SecondaryTrayWnd" || cls == "NotifyIconOverflowWindow" ||
                   cls == "Windows.UI.Core.CoreWindow";
        }

        // Chrome/Edge/Electron draw their own titlebar and do NOT carry
        // WS_CAPTION, so requiring it hid the buttons on exactly those
        // apps. They do carry WS_SYSMENU + minimize/maximize boxes.
        bool HasWindowControls(IntPtr h)
        {
            int style = Native.GetWindowLong(h, Native.GWL_STYLE);
            return (style & (Native.WS_CAPTION | Native.WS_SYSMENU |
                             Native.WS_MINIMIZEBOX | Native.WS_MAXIMIZEBOX)) != 0;
        }

        void HideBoth()
        {
            overlay.HideOverlay();
            cover.HideOverlay();
            lastCoverKey = "";
        }

        void Follow()
        {
            if (paused) return;
            if (animating) { overlay.HideOverlay(); cover.HideOverlay(); return; }
            IntPtr fg = Native.GetForegroundWindow();
            if (!IsOurs(fg) && !IsExcluded(fg)) target = fg;
            if (target == IntPtr.Zero || IsExcluded(target)) { HideBoth(); return; }

            if (!HasWindowControls(target)) { HideBoth(); return; }

            RECT r;
            if (!Native.TryGetFrameRect(target, out r)) { HideBoth(); return; }
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w < 260 || h < 140) { HideBoth(); return; }

            Rectangle screen = Screen.FromHandle(target).Bounds;
            if (!Native.IsZoomed(target) &&
                r.Left <= screen.Left && r.Top <= screen.Top &&
                r.Right >= screen.Right && r.Bottom >= screen.Bottom)
            { HideBoth(); return; } // true fullscreen (maximized still shows)

            if (animationsOn)
            {
                DisableTransitions(target);
                bool wasIconic;
                if (knownIconic.TryGetValue(target, out wasIconic) && wasIconic)
                {
                    knownIconic[target] = false;
                    StartGenie(target, false); // restore: reverse Genie out of taskbar
                    return;
                }
                if (knownSeen.Add(target))
                {
                    firstSeen[target] = DateTime.Now;
                    animatedOpen.Add(target);
                    StartOpen(target);
                    return;
                }
                DateTime seenAt;
                if (!animatedOpen.Contains(target) &&
                    firstSeen.TryGetValue(target, out seenAt) &&
                    seenAt != DateTime.MinValue &&
                    (DateTime.Now - seenAt).TotalMilliseconds < 1600)
                {
                    animatedOpen.Add(target);
                    StartOpen(target);
                    return;
                }
            }
            if (strongHide) ApplyStrongHide(target);

            float s = Native.ScaleFor(target);

            // Exact Mac position: 13px from left edge, 10px from top (at 100%),
            // so the 12px circles sit centred in a 32px titlebar like macOS.
            overlay.SetScale(s);
            int btnX = Math.Max(screen.Left, r.Left) + (int)Math.Round(11 * s);
            int btnY = Math.Max(screen.Top, r.Top) + (int)Math.Round(8 * s);
            overlay.PlaceAt(btnX, btnY);

            // Right cover: Windows caption buttons are 46x32 each at 100%.
            int coverW = (int)Math.Round(138 * s);
            int coverH = (int)Math.Round(32 * s);
            int coverX = Math.Min(screen.Right, r.Right) - coverW;
            cover.SetScale(s, coverW, coverH);

            string key = target.ToInt64() + ":" + r.Left + "," + r.Top + "," + r.Right + "," + coverH;
            if (key != lastCoverKey)
            {
                lastCoverKey = key;
                cover.HideOverlay(); // don't sample our own cover
                cover.SetRows(SampleTitlebarRows(coverX, Math.Max(screen.Top, r.Top), coverH, s));
            }
            cover.PlaceAt(coverX, Math.Max(screen.Top, r.Top));
        }

        // Average the colour of each titlebar row just left of the caption
        // buttons, so the cover matches light/dark/gradient titlebars.
        Color[] SampleTitlebarRows(int coverX, int top, int coverH, float s)
        {
            Color[] rows = new Color[coverH];
            int stripW = Math.Max(6, (int)Math.Round(14 * s));
            int x = coverX - stripW - (int)Math.Round(2 * s);
            try
            {
                using (Bitmap bmp = new Bitmap(stripW, coverH))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                        g.CopyFromScreen(x, top, 0, 0, new Size(stripW, coverH));
                    for (int y = 0; y < coverH; y++)
                    {
                        long rr = 0, gg = 0, bb = 0; int n = 0;
                        for (int xx = 1; xx < stripW - 1; xx++)
                        {
                            Color c = bmp.GetPixel(xx, y);
                            rr += c.R; gg += c.G; bb += c.B; n++;
                        }
                        rows[y] = n > 0
                            ? Color.FromArgb((int)(rr / n), (int)(gg / n), (int)(bb / n))
                            : Color.FromArgb(243, 243, 243);
                    }
                }
            }
            catch
            {
                for (int y = 0; y < coverH; y++) rows[y] = Color.FromArgb(243, 243, 243);
            }
            return rows;
        }

        void ApplyStrongHide(IntPtr h)
        {
            if (originalStyles.ContainsKey(h)) return;
            int style = Native.GetWindowLong(h, Native.GWL_STYLE);
            originalStyles[h] = style;
            int stripped = style & ~(Native.WS_SYSMENU | Native.WS_MINIMIZEBOX | Native.WS_MAXIMIZEBOX);
            Native.SetWindowLong(h, Native.GWL_STYLE, stripped);
            Native.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER |
                Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
        }

        void RestoreAllStyles()
        {
            foreach (KeyValuePair<IntPtr, int> kv in originalStyles)
            {
                if (!Native.IsWindow(kv.Key)) continue;
                Native.SetWindowLong(kv.Key, Native.GWL_STYLE, kv.Value);
                Native.SetWindowPos(kv.Key, IntPtr.Zero, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER |
                    Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
            }
            originalStyles.Clear();
        }

        void OnAction(int which)
        {
            if (target == IntPtr.Zero || animating) return;
            if (!animationsOn)
            {
                if (which == 0) Native.Close(target);
                else if (which == 1) Native.Minimize(target);
                else Native.ToggleMaximize(target);
                return;
            }
            if (which == 0) StartClose(target);
            else if (which == 1) StartGenie(target, true);
            else StartZoom(target);
        }

        // ---------- Mac animations ----------
        // Snapshot the real window, hide it, animate the snapshot exactly
        // like macOS (Genie warp / Zoom morph / scale-fade), then apply
        // the real window action. Native Windows transitions are disabled
        // on managed windows so the two animations never fight.

        Bitmap Capture(IntPtr h, out Rectangle rect)
        {
            rect = Rectangle.Empty;
            RECT r;
            if (!Native.TryGetFrameRect(h, out r)) return null;
            rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            if (rect.Width < 40 || rect.Height < 40) return null;
            overlay.HideOverlay(); cover.HideOverlay();
            Application.DoEvents();
            Thread.Sleep(25);
            try
            {
                Bitmap bmp = new Bitmap(rect.Width, rect.Height);
                using (Graphics g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(rect.Left, rect.Top, 0, 0, rect.Size);
                return Downscale(bmp);
            }
            catch { return null; }
        }

        Bitmap CapturePrint(IntPtr h, Rectangle rect)
        {
            try
            {
                Bitmap bmp = new Bitmap(rect.Width, rect.Height);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    bool ok = Native.PrintWindow(h, hdc, 2); // PW_RENDERFULLCONTENT
                    g.ReleaseHdc(hdc);
                    if (!ok) { bmp.Dispose(); return null; }
                }
                // Reject blank/black results (some GPU apps).
                long sum = 0; int n = 0;
                for (int y = 8; y < bmp.Height; y += Math.Max(8, bmp.Height / 12))
                    for (int x = 8; x < bmp.Width; x += Math.Max(8, bmp.Width / 12))
                    { Color c = bmp.GetPixel(x, y); sum += c.R + c.G + c.B; n++; }
                if (n == 0 || sum / n < 12) { bmp.Dispose(); return null; }
                return Downscale(bmp);
            }
            catch { return null; }
        }

        static Bitmap Downscale(Bitmap bmp)
        {
            if (bmp.Width <= 1600) return bmp;
            int w = 1600, h = (int)((long)bmp.Height * 1600 / bmp.Width);
            Bitmap small = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(bmp, 0, 0, w, h);
            }
            bmp.Dispose();
            return small;
        }

        PointF TaskbarDest(Rectangle rect)
        {
            float cx = rect.Left + rect.Width / 2f;
            IntPtr bar = Native.FindWindow("Shell_TrayWnd", null);
            RECT br;
            if (bar != IntPtr.Zero && Native.GetWindowRect(bar, out br))
            {
                int bw = br.Right - br.Left, bh = br.Bottom - br.Top;
                if (bw >= bh) // top or bottom taskbar
                {
                    float x = Math.Max(br.Left + 44, Math.Min(br.Right - 44, cx));
                    float y = br.Top > rect.Top + rect.Height / 2 ? br.Top + 4 : br.Bottom - 4;
                    return new PointF(x, y);
                }
                float yy = Math.Max(br.Top + 44, Math.Min(br.Bottom - 44, rect.Top + rect.Height / 2f));
                float xx = br.Left > rect.Left + rect.Width / 2 ? br.Left + 4 : br.Right - 4;
                return new PointF(xx, yy);
            }
            Rectangle wa = Screen.FromRectangle(rect).WorkingArea;
            return new PointF(cx, wa.Bottom - 4);
        }

        void BeginAnim(IntPtr h, bool hidesTarget)
        {
            animating = true;
            animTarget = h;
            targetHiddenByAnim = hidesTarget;
            overlay.HideOverlay(); cover.HideOverlay();
            lastCoverKey = "";
        }

        void EndAnim()
        {
            animating = false;
            targetHiddenByAnim = false;
            animTarget = IntPtr.Zero;
        }

        void StartOpen(IntPtr h)
        {
            Rectangle rect; Bitmap bmp = Capture(h, out rect);
            if (bmp == null) return;
            DisableTransitions(h);
            BeginAnim(h, true);
            Native.ShowWindow(h, Native.SW_HIDE);
            anim.Play(AnimKind.Open, bmp, null, rect, rect, PointF.Empty, delegate
            {
                Native.ShowWindow(h, Native.SW_SHOW);
                Native.SetForegroundWindow(h);
                EndAnim();
            });
        }

        void StartClose(IntPtr h)
        {
            Rectangle rect; Bitmap bmp = Capture(h, out rect);
            if (bmp == null) { Native.Close(h); return; }
            DisableTransitions(h);
            BeginAnim(h, true);
            Native.ShowWindow(h, Native.SW_HIDE);
            anim.Play(AnimKind.Close, bmp, null, rect, rect, PointF.Empty, delegate
            {
                Native.Close(h);
                pendingClose = h;
                pendingCloseSince = DateTime.Now;
                EndAnim();
            });
        }

        void StartGenie(IntPtr h, bool minimize)
        {
            Rectangle rect; Bitmap bmp = Capture(h, out rect);
            if (bmp == null)
            {
                if (minimize) Native.Minimize(h);
                return;
            }
            DisableTransitions(h);
            PointF dest = TaskbarDest(rect);
            BeginAnim(h, true);
            Native.ShowWindow(h, Native.SW_HIDE);
            anim.Play(minimize ? AnimKind.GenieMinimize : AnimKind.GenieRestore,
                bmp, null, rect, rect, dest, delegate
            {
                if (minimize)
                {
                    Native.ShowWindow(h, Native.SW_MINIMIZE);
                    knownIconic[h] = true;
                }
                else
                {
                    Native.ShowWindow(h, Native.SW_SHOW);
                    Native.SetForegroundWindow(h);
                }
                EndAnim();
            });
        }

        void StartZoom(IntPtr h)
        {
            Rectangle from; Bitmap before = Capture(h, out from);
            if (before == null) { Native.ToggleMaximize(h); return; }
            DisableTransitions(h);
            BeginAnim(h, true);
            Native.ShowWindow(h, Native.SW_HIDE);
            Native.ToggleMaximize(h);
            Thread.Sleep(60);
            RECT r2; Rectangle to = from;
            if (Native.TryGetFrameRect(h, out r2))
                to = Rectangle.FromLTRB(r2.Left, r2.Top, r2.Right, r2.Bottom);
            Bitmap after = CapturePrint(h, to);
            if (after == null)
            {
                Native.ShowWindow(h, Native.SW_SHOWNA);
                Thread.Sleep(40);
                Rectangle dummy; after = Capture(h, out dummy);
                Native.ShowWindow(h, Native.SW_HIDE);
            }
            if (after == null)
            {
                before.Dispose();
                Native.ShowWindow(h, Native.SW_SHOW);
                Native.SetForegroundWindow(h);
                EndAnim();
                return;
            }
            anim.Play(AnimKind.Zoom, before, after, from, to, PointF.Empty, delegate
            {
                Native.ShowWindow(h, Native.SW_SHOW);
                Native.SetForegroundWindow(h);
                EndAnim();
            });
        }

        void ScanWindows()
        {
            Native.EnumWindows(delegate(IntPtr h, IntPtr lp)
            {
                if (IsOurs(h)) return true;
                if (!HasWindowControls(h)) return true;
                if (!Native.IsWindowVisible(h) && !Native.IsIconic(h)) return true;
                var sb = new StringBuilder(256);
                Native.GetClassName(h, sb, 256);
                string cls = sb.ToString();
                if (cls == "Shell_TrayWnd" || cls == "Progman" || cls == "WorkerW" ||
                    cls == "Shell_SecondaryTrayWnd" || cls == "NotifyIconOverflowWindow")
                    return true;
                if (knownSeen.Add(h))
                    firstSeen[h] = seeding ? DateTime.MinValue : DateTime.Now;
                if (!animating || h != animTarget)
                    knownIconic[h] = Native.IsIconic(h);
                return true;
            }, IntPtr.Zero);
            // Forget dead handles.
            var dead = new List<IntPtr>();
            foreach (IntPtr h in knownSeen) if (!Native.IsWindow(h)) dead.Add(h);
            foreach (IntPtr h in dead)
            {
                knownSeen.Remove(h); knownIconic.Remove(h);
                firstSeen.Remove(h); animatedOpen.Remove(h);
            }
        }

        void CheckPendingClose()
        {
            if (pendingClose == IntPtr.Zero) return;
            IntPtr h = pendingClose;
            if (!Native.IsWindow(h) || Native.IsWindowVisible(h))
            { pendingClose = IntPtr.Zero; return; }
            // Still hidden: either a save dialog appeared (restore the
            // window behind it) or the app hid to tray (leave it).
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            bool sibling = false;
            Native.EnumWindows(delegate(IntPtr w, IntPtr lp)
            {
                if (w == h || !Native.IsWindowVisible(w)) return true;
                uint p2; Native.GetWindowThreadProcessId(w, out p2);
                if (p2 != pid) return true;
                RECT r;
                if (Native.GetWindowRect(w, out r) && r.Right - r.Left > 120 && r.Bottom - r.Top > 60)
                    sibling = true;
                return !sibling;
            }, IntPtr.Zero);
            if (sibling)
            {
                Native.ShowWindow(h, Native.SW_SHOWNA);
                pendingClose = IntPtr.Zero;
            }
            else if ((DateTime.Now - pendingCloseSince).TotalSeconds > 3)
                pendingClose = IntPtr.Zero;
        }
    }

    enum AnimKind { Open, Close, Zoom, GenieMinimize, GenieRestore }

    // Full-alpha layered overlay that plays the macOS window animations
    // on a snapshot of the real window:
    //  Open          scale 0.90 -> 1 + fade in          (~220ms)
    //  Close         scale 1 -> 0.92 + fade out         (~200ms)
    //  Zoom          rect morph + crossfade             (~320ms)
    //  GenieMinimize mesh warp pouring into the taskbar (~560ms)
    //  GenieRestore  the same warp in reverse
    class AnimationForm : Form
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObj);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(
            IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int Cx, Cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }

        private System.Windows.Forms.Timer timer;
        private AnimKind kind;
        private Bitmap before, after;
        private Rectangle from, to, bounds;
        private PointF dest;
        private DateTime started;
        private int duration;
        private Action done;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED
                cp.ExStyle |= 0x00000020; // WS_EX_TRANSPARENT (click-through)
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        public AnimationForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-5000, -5000);
            Size = new Size(10, 10);
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 15;
            timer.Tick += delegate { Frame(); };
        }

        public void Play(AnimKind k, Bitmap b, Bitmap a, Rectangle f, Rectangle t,
                         PointF d, Action onDone)
        {
            kind = k; before = b; after = a; from = f; to = t; dest = d; done = onDone;
            duration = k == AnimKind.Open ? 220 :
                       k == AnimKind.Close ? 200 :
                       k == AnimKind.Zoom ? 320 : 560;
            bounds = Rectangle.Union(f, t);
            if (k == AnimKind.GenieMinimize || k == AnimKind.GenieRestore)
                bounds = Rectangle.Union(bounds,
                    new Rectangle((int)d.X - 60, (int)d.Y - 10, 120, 20));
            bounds.Inflate(48, 48);
            bounds.Intersect(SystemInformation.VirtualScreen);
            Location = bounds.Location;
            Size = bounds.Size;
            if (!Visible) Show();
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, bounds.Left, bounds.Top,
                bounds.Width, bounds.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            started = DateTime.Now;
            Frame();
            timer.Start();
        }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static float EaseOutCubic(float t) { t = Clamp01(t); float u = 1 - t; return 1 - u * u * u; }
        static float EaseInCubic(float t) { t = Clamp01(t); return t * t * t; }
        static float EaseInOutCubic(float t)
        {
            t = Clamp01(t);
            return t < 0.5f ? 4 * t * t * t : 1 - (float)Math.Pow(-2 * t + 2, 3) / 2f;
        }
        static float Smooth(float a, float b, float t)
        {
            float x = Clamp01((t - a) / (b - a));
            return x * x * (3 - 2 * x);
        }
        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        RectangleF Local(Rectangle r)
        {
            return new RectangleF(r.Left - bounds.Left, r.Top - bounds.Top, r.Width, r.Height);
        }
        static RectangleF ScaleAboutCenter(RectangleF r, float s)
        {
            float w = r.Width * s, h = r.Height * s;
            return new RectangleF(r.Left + (r.Width - w) / 2f,
                                  r.Top + (r.Height - h) / 2f, w, h);
        }

        void Frame()
        {
            float t = (float)(DateTime.Now - started).TotalMilliseconds / duration;
            bool last = t >= 1f;
            t = Clamp01(t);
            using (Bitmap frame = new Bitmap(bounds.Width, bounds.Height,
                       System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(frame))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    if (kind == AnimKind.Open)
                    {
                        float e = EaseOutCubic(t);
                        DrawWindow(g, before, ScaleAboutCenter(Local(from), Lerp(0.90f, 1f, e)), e);
                    }
                    else if (kind == AnimKind.Close)
                    {
                        float e = EaseInCubic(t);
                        DrawWindow(g, before, ScaleAboutCenter(Local(from), Lerp(1f, 0.92f, e)),
                                   1f - EaseInCubic(t));
                    }
                    else if (kind == AnimKind.Zoom)
                    {
                        float e = EaseInOutCubic(t);
                        RectangleF a = Local(from), b = Local(to);
                        RectangleF r = new RectangleF(
                            Lerp(a.Left, b.Left, e), Lerp(a.Top, b.Top, e),
                            Lerp(a.Width, b.Width, e), Lerp(a.Height, b.Height, e));
                        DrawWindow(g, after, r, 1f);
                        if (t < 0.45f) DrawWindow(g, before, r, 1f - t / 0.45f);
                    }
                    else
                    {
                        float p = kind == AnimKind.GenieMinimize ? t : 1f - t;
                        DrawGenie(g, before, Local(from),
                            new PointF(dest.X - bounds.Left, dest.Y - bounds.Top), p);
                    }
                }
                Push(frame);
            }
            if (last)
            {
                timer.Stop();
                Hide();
                if (before != null) before.Dispose();
                if (after != null) after.Dispose();
                before = after = null;
                Action cb = done; done = null;
                if (cb != null) cb();
            }
        }

        static GraphicsPath Rounded(RectangleF r, float rad)
        {
            rad = Math.Max(0, Math.Min(rad, Math.Min(r.Width, r.Height) / 2f));
            var path = new GraphicsPath();
            if (rad < 1) { path.AddRectangle(r); return path; }
            float d = rad * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        void DrawWindow(Graphics g, Bitmap bmp, RectangleF r, float alpha)
        {
            if (bmp == null || alpha <= 0.003f || r.Width < 2 || r.Height < 2) return;
            float rad = 10f * Math.Min(1f, r.Width / Math.Max(1f, from.Width));
            // Soft Mac-like drop shadow.
            for (int i = 5; i >= 1; i--)
            {
                RectangleF sr = r;
                sr.Inflate(i * 2.2f, i * 2.2f);
                sr.Offset(0, 6 + i);
                using (GraphicsPath sp = Rounded(sr, rad + i * 2))
                using (var sb = new SolidBrush(Color.FromArgb((int)(14 * alpha), 0, 0, 0)))
                    g.FillPath(sb, sp);
            }
            using (GraphicsPath clip = Rounded(r, rad))
            {
                GraphicsState state = g.Save();
                g.SetClip(clip);
                var cm = new System.Drawing.Imaging.ColorMatrix();
                cm.Matrix33 = Clamp01(alpha);
                using (var ia = new System.Drawing.Imaging.ImageAttributes())
                {
                    ia.SetColorMatrix(cm);
                    g.DrawImage(bmp, Rectangle.Round(r), 0, 0, bmp.Width, bmp.Height,
                                GraphicsUnit.Pixel, ia);
                }
                g.Restore(state);
                using (var pen = new Pen(Color.FromArgb((int)(46 * alpha), 0, 0, 0), 1f))
                    g.DrawPath(pen, clip);
            }
        }

        // Genie warp: horizontal mesh strips. The sides bend toward the
        // taskbar slot first (bottom rows narrow earliest, cosine sides),
        // then the window slides down the funnel and fades at the end --
        // the two-phase shape of the real macOS Genie effect.
        void DrawGenie(Graphics g, Bitmap bmp, RectangleF r, PointF slot, float p)
        {
            if (bmp == null) return;
            float bend = Smooth(0f, 0.55f, p);
            float slide = Smooth(0.30f, 1f, p);
            float alpha = 1f - Smooth(0.86f, 1f, p);
            if (alpha <= 0.003f) return;
            const int strips = 56;
            float slotW = 52f;
            var cm = new System.Drawing.Imaging.ColorMatrix();
            cm.Matrix33 = alpha;
            using (var ia = new System.Drawing.Imaging.ImageAttributes())
            {
                ia.SetColorMatrix(cm);
                for (int i = 0; i < strips; i++)
                {
                    float v0 = i / (float)strips, v1 = (i + 1) / (float)strips;
                    float v = (v0 + v1) / 2f;
                    // Width: bottom narrows first; cosine side profile.
                    float narrow = bend * (0.12f + 0.88f * (float)Math.Pow(v, 1.6));
                    float w = Lerp(r.Width, slotW, narrow);
                    // Centre drifts to the slot, bottom rows leading.
                    float cx = Lerp(r.Left + r.Width / 2f, slot.X,
                                    bend * (0.20f + 0.80f * v));
                    cx = Lerp(cx, slot.X, slide * 0.55f);
                    // Vertical: strips compress and pour toward the slot.
                    float topY = Lerp(r.Top, slot.Y - r.Height * 0.06f, slide);
                    float heightNow = r.Height * (1f - slide * 0.94f);
                    float y0 = topY + v0 * heightNow;
                    float y1 = topY + v1 * heightNow;
                    if (y1 > slot.Y + 2 && p > 0.5f) y1 = slot.Y + 2;
                    if (y1 <= y0) continue;
                    RectangleF dst = new RectangleF(cx - w / 2f, y0, w, y1 - y0 + 1f);
                    g.DrawImage(bmp, Rectangle.Round(dst),
                        0, v0 * bmp.Height, bmp.Width, (v1 - v0) * bmp.Height,
                        GraphicsUnit.Pixel, ia);
                }
            }
        }

        void Push(Bitmap frame)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBitmap = frame.GetHbitmap(Color.FromArgb(0));
            IntPtr old = SelectObject(memDc, hBitmap);
            var dst = new POINT { X = bounds.Left, Y = bounds.Top };
            var size = new SIZE { Cx = bounds.Width, Cy = bounds.Height };
            var src = new POINT { X = 0, Y = 0 };
            var blend = new BLENDFUNCTION { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src,
                                0, ref blend, 2); // ULW_ALPHA
            SelectObject(memDc, old);
            DeleteObject(hBitmap);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }


    // Exact macOS traffic lights: 12px diameter, 8px gap (20px pitch).
    class OverlayForm : Form
    {
        public event Action<int> ActionClicked;
        public event Action HotkeyPressed;
        private int hover = -1;
        private int pressed = -1;
        private float glyphAlpha = 0f;
        private System.Windows.Forms.Timer fadeTimer;
        private float scale = 1f;
        private static readonly Color Key = Color.FromArgb(255, 0, 255);
        private static readonly Color[] Fills =
        {
            Color.FromArgb(0xFF, 0x5F, 0x57), // close red
            Color.FromArgb(0xFE, 0xBC, 0x2E), // minimize yellow
            Color.FromArgb(0x28, 0xC8, 0x40)  // zoom green
        };
        private static readonly Color[] Rims =
        {
            Color.FromArgb(0xE0, 0x44, 0x3E),
            Color.FromArgb(0xDE, 0xA1, 0x23),
            Color.FromArgb(0x1A, 0xAB, 0x29)
        };
        private static readonly Color[] Glyphs =
        {
            Color.FromArgb(0x4D, 0x00, 0x00),
            Color.FromArgb(0x99, 0x57, 0x00),
            Color.FromArgb(0x00, 0x65, 0x00)
        };

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Key;
            TransparencyKey = Key;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-500, -500);
            DoubleBuffered = true;
            Cursor = Cursors.Default; // macOS keeps the normal arrow
            SetScale(1f);
            fadeTimer = new System.Windows.Forms.Timer();
            fadeTimer.Interval = 15;
            fadeTimer.Tick += delegate
            {
                float targetA = hover >= 0 ? 1f : 0f;
                if (Math.Abs(glyphAlpha - targetA) < 0.02f)
                { glyphAlpha = targetA; fadeTimer.Stop(); }
                else glyphAlpha += (targetA - glyphAlpha) * 0.35f;
                Invalidate();
            };
        }

        public void SetScale(float s)
        {
            if (Math.Abs(s - scale) < 0.01f && Width > 0) { scale = s; return; }
            scale = s;
            // 2px padding so anti-aliased rims are not clipped;
            // PlaceAt is offset by the same 2px in TrayApp.
            Size = new Size((int)Math.Round(56 * s), (int)Math.Round(16 * s));
            Invalidate();
        }

        float D { get { return 12f * scale; } }
        float Pitch { get { return 20f * scale; } } // 12 + 8 gap

        RectangleF CircleRect(int i)
        {
            float pad = 2f * scale;
            return new RectangleF(pad + i * Pitch, pad, D, D);
        }

        public void PlaceAt(int x, int y)
        {
            if (!Visible) Show();
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, x, y, 0, 0,
                Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }

        public void HideOverlay() { if (Visible) Hide(); }

        static Color Darken(Color c, float f)
        {
            return Color.FromArgb((int)(c.R * f), (int)(c.G * f), (int)(c.B * f));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < 3; i++)
            {
                RectangleF r = CircleRect(i);
                Color fill = pressed == i ? Darken(Fills[i], 0.82f) : Fills[i];
                using (var b = new SolidBrush(fill)) g.FillEllipse(b, r);
                using (var p = new Pen(Rims[i], Math.Max(1f, scale)))
                    g.DrawEllipse(p, r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);

                if (glyphAlpha > 0.02f) // macOS fades all three glyphs in on group hover
                {
                    float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                    float a = 2.6f * scale; // glyph half-size, like the real 12px buttons
                    Color gc = Color.FromArgb((int)(255 * glyphAlpha), Glyphs[i]);
                    using (var p = new Pen(gc, Math.Max(1.1f, 1.2f * scale)))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        if (i == 0) // x
                        {
                            g.DrawLine(p, cx - a, cy - a, cx + a, cy + a);
                            g.DrawLine(p, cx + a, cy - a, cx - a, cy + a);
                        }
                        else if (i == 1) // -
                        {
                            g.DrawLine(p, cx - a - 0.6f * scale, cy, cx + a + 0.6f * scale, cy);
                        }
                        else // + (zoom)
                        {
                            g.DrawLine(p, cx - a, cy, cx + a, cy);
                            g.DrawLine(p, cx, cy - a, cx, cy + a);
                        }
                    }
                }
            }
        }

        int Hit(Point p)
        {
            for (int i = 0; i < 3; i++)
            {
                RectangleF r = CircleRect(i);
                double cx = r.X + r.Width / 2.0, cy = r.Y + r.Height / 2.0;
                double dx = p.X - cx, dy = p.Y - cy;
                double rad = D / 2.0 + 3 * scale;
                if (dx * dx + dy * dy <= rad * rad) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            if (h != hover) { hover = h; fadeTimer.Start(); Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1; pressed = -1; fadeTimer.Start(); Invalidate(); base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressed = Hit(e.Location); Invalidate(); base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            bool fire = pressed >= 0 && h == pressed;
            int which = pressed;
            pressed = -1; Invalidate();
            if (fire && ActionClicked != null) ActionClicked(which);
            base.OnMouseUp(e);
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_HOTKEY = 0x0312;
            if (m.Msg == WM_HOTKEY && HotkeyPressed != null) HotkeyPressed();
            base.WndProc(ref m);
        }
    }

    // Opaque strip over the right-side Windows caption buttons.
    // Painted with sampled titlebar row colours; blocks their clicks;
    // drag = move window, double-click = maximize/restore, like a titlebar.
    class CoverForm : Form
    {
        public event Action DragRequested;
        public event Action DoubleClickRequested;
        private Color[] rows = null;
        private float scale = 1f;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        public CoverForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-500, -500);
            DoubleBuffered = true;
            BackColor = Color.FromArgb(243, 243, 243);
        }

        public void SetScale(float s, int w, int h)
        {
            scale = s;
            if (Width != w || Height != h)
            {
                Size = new Size(w, h);
                // Round only the top-right corner (Windows 11 window corner).
                float rad = 8f * s;
                using (var path = new GraphicsPath())
                {
                    path.AddLine(0, 0, w - rad, 0);
                    path.AddArc(w - 2 * rad, 0, 2 * rad, 2 * rad, -90, 90);
                    path.AddLine(w, h, 0, h);
                    path.CloseFigure();
                    Region = new Region(path);
                }
            }
        }

        public void SetRows(Color[] r)
        {
            rows = r;
            Invalidate();
        }

        public void PlaceAt(int x, int y)
        {
            if (!Visible) Show();
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, x, y, 0, 0,
                Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }

        public void HideOverlay() { if (Visible) Hide(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (rows == null || rows.Length == 0)
            {
                using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
                return;
            }
            for (int y = 0; y < Height; y++)
            {
                Color c = rows[Math.Min(y, rows.Length - 1)];
                using (var b = new SolidBrush(c)) g.FillRectangle(b, 0, y, Width, 1);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.Clicks >= 2)
                {
                    if (DoubleClickRequested != null) DoubleClickRequested();
                }
                else if (DragRequested != null) DragRequested();
            }
            base.OnMouseDown(e);
        }
    }
}
