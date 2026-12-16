using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
namespace PersiMacDesktop {
    // ------------------------------------------------------------------
    // Shared helpers for the five overlay panels.
    // Everything here targets C# 5 / .NET Framework WinForms only.
    // ------------------------------------------------------------------
    internal static class PanelsUi {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo); private const uint KEYEVENTF_KEYUP = 0x0002;
        public static void SendCombo(params byte[] virtualKeys) {
            try {
                if (virtualKeys == null || virtualKeys.Length == 0)
                    return;
                int i;
                for (i = 0; i < virtualKeys.Length; i++)
                    keybd_event(virtualKeys[i], 0, 0, UIntPtr.Zero);
                System.Threading.Thread.Sleep(60);
                for (i = virtualKeys.Length - 1; i >= 0; i--)
                    keybd_event(virtualKeys[i], 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
            catch {
                // Media / desktop keys are best-effort; never crash a panel.
            }
        }
        public static GraphicsPath RoundedPath(Rectangle rect, int radius) {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || rect.Width <= 0 || rect.Height <= 0) {
                path.AddRectangle(rect); return path;
            }
            int d = radius * 2;
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90); path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90); path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure(); return path;
        }
        public static void ApplyRounded(Control control, int radius) {
            try {
                if (control == null || control.Width <= 0 || control.Height <= 0)
                    return;
                using (GraphicsPath path = RoundedPath(new Rectangle(0, 0, control.Width, control.Height), radius)) {
                    control.Region = new Region(path);
                }
            }
            catch {
            }
        }
        public static Label MakeLabel(string text, float size, bool bold, Color color) {
            Label label = new Label(); label.Text = text == null ? "" : text;
            label.Font = Theme.F(size, bold); label.ForeColor = color;
            label.BackColor = Color.Transparent; label.AutoSize = false;
            label.TextAlign = ContentAlignment.MiddleLeft; return label;
        }
        public static Button MakeButton(string text, float size, bool bold) {
            Button button = new Button(); button.Text = text == null ? "" : text;
            button.Font = Theme.F(size, bold); button.ForeColor = Theme.TextCol();
            button.BackColor = Theme.Bg(); button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0; button.FlatAppearance.MouseOverBackColor = Theme.Accent();
            button.FlatAppearance.MouseDownBackColor = Theme.Accent(); button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false; return button;
        }
        public static Panel MakeCard() {
            Panel card = new Panel(); card.BackColor = Theme.Bg();
            card.ForeColor = Theme.TextCol(); return card;
        }
        public static Bitmap SafeIconBitmap(string path, int size) {
            try {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;
                Icon icon = Icon.ExtractAssociatedIcon(path);
                if (icon == null)
                    return null;
                using (icon) {
                    Bitmap source = icon.ToBitmap();
                    if (source == null)
                        return null;
                    if (source.Width == size && source.Height == size)
                        return source;
                    Bitmap scaled = new Bitmap(size, size);
                    using (Graphics g = Graphics.FromImage(scaled)) {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.DrawImage(source, 0, 0, size, size);
                    }
                    source.Dispose(); return scaled;
                }
            }
            catch {
                return null;
            }
        }
        public static string SafeFileName(string path) {
            try {
                string name = Path.GetFileNameWithoutExtension(path);
                if (string.IsNullOrEmpty(name))
                    name = Path.GetFileName(path);
                return name == null ? "" : name;
            }
            catch {
                return path == null ? "" : path;
            }
        }
        public static List<string> SafeGetFiles(string folder, string pattern, bool recursive, int cap) {
            List<string> results = new List<string>();
            if (string.IsNullOrEmpty(folder) || cap <= 0)
                return results;
            try {
                if (!Directory.Exists(folder))
                    return results;
                SearchOption option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                string[] files = Directory.GetFiles(folder, pattern, option); int i;
                for (i = 0; i < files.Length && results.Count < cap; i++)
                    results.Add(files[i]);
            }
            catch {
                // Unreadable folders are skipped silently.
            }
            return results;
        }
        public static List<string> StartMenuShortcuts(int cap) {
            List<string> all = new List<string>();
            string[] roots = new string[] {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
            };
            int r;
            for (r = 0; r < roots.Length; r++) {
                if (string.IsNullOrEmpty(roots[r]))
                    continue;
                string programs = Path.Combine(roots[r], "Programs"); string root = Directory.Exists(programs) ? programs : roots[r];
                List<string> found = SafeGetFiles(root, "*.lnk", true, cap); int i;
                for (i = 0; i < found.Count && all.Count < cap; i++)
                    all.Add(found[i]);
            }
            return all;
        }
        public static string DownloadsFolder() {
            try {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (string.IsNullOrEmpty(profile))
                    return "";
                return Path.Combine(profile, "Downloads");
            }
            catch {
                return "";
            }
        }
    }
    // Base form: borderless, topmost, fade-in, Esc to close, optional
    // click-outside (deactivate) to close, rounded corners.
    public abstract class PanelForm : Form {
        protected double TargetOpacity; protected int CornerRadius;
        protected bool CloseOnDeactivate; private Timer _fadeTimer;
        private DateTime _openedAt;
        protected PanelForm() {
            TargetOpacity = 0.97; CornerRadius = 18;
            CloseOnDeactivate = true; _openedAt = DateTime.Now;
            FormBorderStyle = FormBorderStyle.None; TopMost = true;
            ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            KeyPreview = true; Opacity = 0.0;
            BackColor = Theme.Panel(); ForeColor = Theme.TextCol();
            Font = Theme.F(10f, false); DoubleBuffered = true;
            _fadeTimer = new Timer(); _fadeTimer.Interval = 15;
            _fadeTimer.Tick += OnFadeTick;
        }
        protected virtual bool HandlePanelKey(KeyEventArgs e) {
            return false;
        }
        protected override void OnLoad(EventArgs e) {
            base.OnLoad(e); _openedAt = DateTime.Now;
            PanelsUi.ApplyRounded(this, CornerRadius);
            try { _fadeTimer.Start(); }
            catch { Opacity = TargetOpacity; }
        }
        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            if (CornerRadius > 0)
                PanelsUi.ApplyRounded(this, CornerRadius);
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            if (HandlePanelKey(e)) {
                e.Handled = true; e.SuppressKeyPress = true;
                return;
            }
            if (e.KeyCode == Keys.Escape) {
                e.Handled = true; e.SuppressKeyPress = true;
                Close(); return;
            }
            base.OnKeyDown(e);
        }
        protected override void OnDeactivate(EventArgs e) {
            base.OnDeactivate(e);
            if (!CloseOnDeactivate)
                return;
            // Ignore the deactivation that can race with first showing.
            if ((DateTime.Now - _openedAt).TotalMilliseconds < 350)
                return;
            try { Close(); }
            catch { }
        }
        protected override void Dispose(bool disposing) {
            if (disposing && _fadeTimer != null) {
                try {
                    _fadeTimer.Stop(); _fadeTimer.Dispose();
                }
                catch { }
                _fadeTimer = null;
            }
            base.Dispose(disposing);
        }
        private void OnFadeTick(object sender, EventArgs e) {
            try {
                double next = Opacity + 0.09;
                if (next >= TargetOpacity) {
                    Opacity = TargetOpacity; _fadeTimer.Stop();
                }
                else {
                    Opacity = next;
                }
            }
            catch {
                try { _fadeTimer.Stop(); }
                catch { }
            }
        }
        protected void RecolorControls() {
            BackColor = Theme.Panel(); ForeColor = Theme.TextCol();
            RecolorRecursive(this); Invalidate(true);
        }
        private void RecolorRecursive(Control parent) {
            int i;
            for (i = 0; i < parent.Controls.Count; i++) {
                Control child = parent.Controls[i]; string tag = child.Tag as string;
                if (child is Label) {
                    child.ForeColor = tag == "sub" ? Theme.SubText() : Theme.TextCol();
                }
                else if (child is Button) {
                    Button b = (Button)child;
                    if (tag != "accent") {
                        b.BackColor = Theme.Bg(); b.ForeColor = Theme.TextCol();
                    }
                }
                else if (child is Panel) {
                    if (tag != "keep")
                        child.BackColor = Theme.Bg();
                }
                else if (child is TextBox) {
                    child.BackColor = Theme.Bg(); child.ForeColor = Theme.TextCol();
                }
                if (child.Controls.Count > 0)
                    RecolorRecursive(child);
            }
        }
    }
    // ==================================================================
    // 1) Spotlight
    // ==================================================================
    public class SpotlightForm : PanelForm {
        private class SpotlightItem {
            public string Title; public string Subtitle;
            public string Path; public string Builtin;
        }
        private TextBox _searchBox; private Panel _resultsPanel;
        private Label _hintLabel; private List<SpotlightItem> _index;
        private List<SpotlightItem> _results; private List<Panel> _rows;
        private int _selected;
        public SpotlightForm() {
            Text = "Spotlight"; Width = 680;
            Height = 470; CornerRadius = 24;
            TargetOpacity = 0.98; CloseOnDeactivate = true;
            Rectangle area = Screen.PrimaryScreen.WorkingArea; Left = area.Left + (area.Width - Width) / 2;
            Top = area.Top + Math.Max(40, area.Height / 6); _index = new List<SpotlightItem>();
            _results = new List<SpotlightItem>(); _rows = new List<Panel>();
            _selected = 0; BuildUi();
            BuildIndex(); RefreshResults("");
        }
        private void BuildUi() {
            Panel pill = PanelsUi.MakeCard(); pill.Tag = "keep";
            pill.BackColor = Theme.Bg(); pill.SetBounds(16, 16, Width - 32, 56);
            Controls.Add(pill); PanelsUi.ApplyRounded(pill, 28);
            Label glyph = PanelsUi.MakeLabel("\u2315", 20f, false, Theme.SubText()); glyph.Tag = "sub";
            glyph.TextAlign = ContentAlignment.MiddleCenter; glyph.SetBounds(8, 4, 48, 48);
            pill.Controls.Add(glyph); _searchBox = new TextBox();
            _searchBox.BorderStyle = BorderStyle.None; _searchBox.Font = Theme.F(17f, false);
            _searchBox.BackColor = Theme.Bg(); _searchBox.ForeColor = Theme.TextCol();
            _searchBox.SetBounds(60, 13, pill.Width - 76, 34); _searchBox.TextChanged += OnSearchTextChanged;
            pill.Controls.Add(_searchBox); _resultsPanel = new Panel();
            _resultsPanel.Tag = "keep"; _resultsPanel.BackColor = Theme.Panel();
            _resultsPanel.SetBounds(16, 84, Width - 32, Height - 124); _resultsPanel.AutoScroll = true;
            Controls.Add(_resultsPanel);
            _hintLabel = PanelsUi.MakeLabel("Up / Down to choose    Enter to open    Esc to close",
                8.5f, false, Theme.SubText());
            _hintLabel.Tag = "sub"; _hintLabel.TextAlign = ContentAlignment.MiddleCenter;
            _hintLabel.SetBounds(16, Height - 34, Width - 32, 22); Controls.Add(_hintLabel);
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            try {
                Activate(); _searchBox.Focus();
                _searchBox.SelectAll();
            }
            catch { }
        }
        private void AddBuiltin(string title, string subtitle, string key) {
            SpotlightItem item = new SpotlightItem(); item.Title = title;
            item.Subtitle = subtitle; item.Path = "";
            item.Builtin = key; _index.Add(item);
        }
        private void BuildIndex() {
            _index.Clear(); AddBuiltin("Finder", "Built-in", "finder");
            AddBuiltin("Settings", "Built-in", "settings"); AddBuiltin("Launchpad", "Built-in", "launchpad");
            AddBuiltin("Control Center", "Built-in", "control"); AddBuiltin("Mission Control", "Built-in", "mission");
            AddBuiltin("Desktop", "Built-in", "desktop");
            try {
                List<string> shortcuts = PanelsUi.StartMenuShortcuts(1500); int i;
                for (i = 0; i < shortcuts.Count; i++) {
                    SpotlightItem item = new SpotlightItem(); item.Title = PanelsUi.SafeFileName(shortcuts[i]);
                    item.Subtitle = "Application"; item.Path = shortcuts[i];
                    item.Builtin = "";
                    if (item.Title.Length > 0)
                        _index.Add(item);
                }
            }
            catch { }
            string[] folders = new string[] {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                PanelsUi.DownloadsFolder()
            };
            int f;
            for (f = 0; f < folders.Length; f++)
                IndexFolder(folders[f]);
        }
        private void IndexFolder(string folder) {
            if (string.IsNullOrEmpty(folder))
                return;
            try {
                if (!Directory.Exists(folder))
                    return;
                AddFiles(PanelsUi.SafeGetFiles(folder, "*", false, 300)); string[] subFolders = new string[0];
                try { subFolders = Directory.GetDirectories(folder); }
                catch { subFolders = new string[0]; }
                int i;
                for (i = 0; i < subFolders.Length && i < 80; i++)
                    AddFiles(PanelsUi.SafeGetFiles(subFolders[i], "*", false, 120));
            }
            catch { }
        }
        private void AddFiles(List<string> files) {
            int i;
            for (i = 0; i < files.Count && _index.Count < 4000; i++) {
                SpotlightItem item = new SpotlightItem(); item.Title = Path.GetFileName(files[i]);
                item.Subtitle = files[i]; item.Path = files[i];
                item.Builtin = "";
                if (!string.IsNullOrEmpty(item.Title))
                    _index.Add(item);
            }
        }
        private void OnSearchTextChanged(object sender, EventArgs e) {
            RefreshResults(_searchBox.Text);
        }
        private void RefreshResults(string query) {
            string q = query == null ? "" : query.Trim().ToLowerInvariant(); _results.Clear();
            if (q.Length == 0) {
                int i;
                for (i = 0; i < _index.Count && _results.Count < 8; i++) {
                    if (!string.IsNullOrEmpty(_index[i].Builtin))
                        _results.Add(_index[i]);
                }
            }
            else {
                List<SpotlightItem> starts = new List<SpotlightItem>(); List<SpotlightItem> contains = new List<SpotlightItem>();
                int i;
                for (i = 0; i < _index.Count; i++) {
                    string title = _index[i].Title == null ? "" : _index[i].Title.ToLowerInvariant();
                    if (title.StartsWith(q))
                        starts.Add(_index[i]);
                    else if (title.Contains(q))
                        contains.Add(_index[i]);
                }
                for (i = 0; i < starts.Count && _results.Count < 12; i++)
                    _results.Add(starts[i]);
                for (i = 0; i < contains.Count && _results.Count < 12; i++)
                    _results.Add(contains[i]);
            }
            _selected = _results.Count > 0 ? 0 : -1; RenderRows();
        }
        private void RenderRows() {
            _resultsPanel.SuspendLayout();
            try {
                while (_resultsPanel.Controls.Count > 0) {
                    Control old = _resultsPanel.Controls[0]; _resultsPanel.Controls.RemoveAt(0);
                    old.Dispose();
                }
                _rows.Clear();
                if (_results.Count == 0) {
                    Label none = PanelsUi.MakeLabel("No results", 12f, false, Theme.SubText()); none.Tag = "sub";
                    none.TextAlign = ContentAlignment.MiddleCenter; none.SetBounds(0, 30, _resultsPanel.Width - 20, 32);
                    _resultsPanel.Controls.Add(none); return;
                }
                int i;
                for (i = 0; i < _results.Count; i++) {
                    Panel row = BuildRow(_results[i], i); row.SetBounds(4, 4 + i * 54, _resultsPanel.Width - 28, 50);
                    _resultsPanel.Controls.Add(row); _rows.Add(row);
                }
                HighlightSelection();
            }
            finally {
                _resultsPanel.ResumeLayout();
            }
        }
        private Panel BuildRow(SpotlightItem item, int index) {
            Panel row = new Panel(); row.Tag = "keep";
            row.Cursor = Cursors.Hand; row.BackColor = Theme.Panel();
            PictureBox picture = new PictureBox(); picture.SizeMode = PictureBoxSizeMode.Zoom;
            picture.BackColor = Color.Transparent; picture.SetBounds(10, 9, 32, 32);
            Bitmap icon = PanelsUi.SafeIconBitmap(item.Path, 32);
            if (icon != null)
                picture.Image = icon;
            row.Controls.Add(picture); Label title = PanelsUi.MakeLabel(item.Title, 12.5f, false, Theme.TextCol());
            title.SetBounds(54, 4, row.Width - 70, 24); title.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            row.Controls.Add(title); Label sub = PanelsUi.MakeLabel(item.Subtitle, 8.5f, false, Theme.SubText());
            sub.Tag = "sub"; sub.SetBounds(54, 27, row.Width - 70, 18);
            sub.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top; row.Controls.Add(sub);
            int captured = index;
            EventHandler click = delegate(object sender, EventArgs e) {
                _selected = captured; LaunchSelected();
            };
            EventHandler enter = delegate(object sender, EventArgs e) {
                _selected = captured; HighlightSelection();
            };
            row.Click += click; row.MouseEnter += enter;
            picture.Click += click; picture.MouseEnter += enter;
            title.Click += click; title.MouseEnter += enter;
            sub.Click += click; sub.MouseEnter += enter;
            return row;
        }
        private void HighlightSelection() {
            int i;
            for (i = 0; i < _rows.Count; i++) {
                bool active = i == _selected; _rows[i].BackColor = active ? Theme.Accent() : Theme.Panel();
                int c;
                for (c = 0; c < _rows[i].Controls.Count; c++) {
                    Label label = _rows[i].Controls[c] as Label;
                    if (label != null) {
                        string tag = label.Tag as string;
                        if (active)
                            label.ForeColor = Color.White;
                        else
                            label.ForeColor = tag == "sub" ? Theme.SubText() : Theme.TextCol();
                    }
                }
                PanelsUi.ApplyRounded(_rows[i], 10);
            }
            if (_selected >= 0 && _selected < _rows.Count) {
                try { _resultsPanel.ScrollControlIntoView(_rows[_selected]); }
                catch { }
            }
        }
        protected override bool HandlePanelKey(KeyEventArgs e) {
            if (e.KeyCode == Keys.Down) {
                if (_results.Count > 0) {
                    _selected = Math.Min(_results.Count - 1, _selected + 1); HighlightSelection();
                }
                return true;
            }
            if (e.KeyCode == Keys.Up) {
                if (_results.Count > 0) {
                    _selected = Math.Max(0, _selected - 1); HighlightSelection();
                }
                return true;
            }
            if (e.KeyCode == Keys.Enter) {
                LaunchSelected(); return true;
            }
            return false;
        }
        private void LaunchSelected() {
            if (_selected < 0 || _selected >= _results.Count)
                return;
            SpotlightItem item = _results[_selected]; Close();
            try {
                if (item.Builtin == "finder")
                    Shell.OpenFinder(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                else if (item.Builtin == "settings")
                    Shell.OpenSettings();
                else if (item.Builtin == "launchpad")
                    Shell.ShowLaunchpad();
                else if (item.Builtin == "control")
                    Shell.ShowControlCenter();
                else if (item.Builtin == "mission")
                    Shell.ShowMissionControl();
                else if (item.Builtin == "desktop")
                    Shell.ShowDesktop();
                else if (!string.IsNullOrEmpty(item.Path))
                    Shell.Launch(item.Path);
            }
            catch { }
        }
    }
    // ==================================================================
    // 2) Launchpad
    // ==================================================================
    public class LaunchpadForm : PanelForm {
        private class AppItem {
            public string Name; public string Path;
        }
        private TextBox _searchBox; private Panel _gridPanel;
        private Label _pageLabel; private Button _prevButton;
        private Button _nextButton; private List<AppItem> _apps;
        private List<AppItem> _filtered; private int _page;
        private const int PageSize = 35;
        public LaunchpadForm() {
            Text = "Launchpad"; CornerRadius = 0;
            TargetOpacity = 0.97; CloseOnDeactivate = false;
            BackColor = Color.FromArgb(24, 24, 28); ForeColor = Color.White;
            Rectangle bounds = Screen.PrimaryScreen.Bounds; SetBounds(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
            _apps = new List<AppItem>(); _filtered = new List<AppItem>();
            _page = 0; LoadApps();
            BuildUi(); ApplyFilter("");
        }
        private void LoadApps() {
            Dictionary<string, bool> seen = new Dictionary<string, bool>();
            try {
                List<string> shortcuts = PanelsUi.StartMenuShortcuts(2000); int i;
                for (i = 0; i < shortcuts.Count; i++) {
                    string name = PanelsUi.SafeFileName(shortcuts[i]);
                    if (name.Length == 0)
                        continue;
                    string key = name.ToLowerInvariant();
                    if (seen.ContainsKey(key))
                        continue;
                    seen[key] = true; AppItem app = new AppItem();
                    app.Name = name; app.Path = shortcuts[i];
                    _apps.Add(app);
                }
            }
            catch { }
            _apps.Sort(delegate(AppItem a, AppItem b) {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }
        private void BuildUi() {
            Panel pill = new Panel(); pill.Tag = "keep";
            pill.BackColor = Color.FromArgb(52, 52, 58); pill.SetBounds((Width - 360) / 2, 44, 360, 42);
            Controls.Add(pill); PanelsUi.ApplyRounded(pill, 21);
            Label glyph = PanelsUi.MakeLabel("\u2315", 14f, false, Color.FromArgb(190, 190, 198)); glyph.Tag = "sub";
            glyph.TextAlign = ContentAlignment.MiddleCenter; glyph.SetBounds(6, 3, 36, 36);
            pill.Controls.Add(glyph); _searchBox = new TextBox();
            _searchBox.BorderStyle = BorderStyle.None; _searchBox.Font = Theme.F(13f, false);
            _searchBox.BackColor = Color.FromArgb(52, 52, 58); _searchBox.ForeColor = Color.White;
            _searchBox.SetBounds(44, 9, 300, 26);
            _searchBox.TextChanged += delegate(object sender, EventArgs e) {
                _page = 0; ApplyFilter(_searchBox.Text);
            };
            pill.Controls.Add(_searchBox); _gridPanel = new Panel();
            _gridPanel.Tag = "keep"; _gridPanel.BackColor = Color.Transparent;
            _gridPanel.SetBounds(60, 120, Width - 120, Height - 220); _gridPanel.AutoScroll = true;
            _gridPanel.Click += OnBackgroundClick; Controls.Add(_gridPanel);
            _prevButton = PanelsUi.MakeButton("<", 14f, true); _prevButton.SetBounds(Width / 2 - 110, Height - 74, 52, 40);
            _prevButton.Click += delegate(object sender, EventArgs e) {
                if (_page > 0) {
                    _page--; RenderPage();
                }
            };
            Controls.Add(_prevButton); _pageLabel = PanelsUi.MakeLabel("", 10f, false, Color.White);
            _pageLabel.TextAlign = ContentAlignment.MiddleCenter; _pageLabel.SetBounds(Width / 2 - 50, Height - 74, 100, 40);
            Controls.Add(_pageLabel); _nextButton = PanelsUi.MakeButton(">", 14f, true);
            _nextButton.SetBounds(Width / 2 + 58, Height - 74, 52, 40);
            _nextButton.Click += delegate(object sender, EventArgs e) {
                if ((_page + 1) * PageSize < _filtered.Count) {
                    _page++; RenderPage();
                }
            };
            Controls.Add(_nextButton); Click += OnBackgroundClick;
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            try {
                Activate(); _searchBox.Focus();
            }
            catch { }
        }
        private void OnBackgroundClick(object sender, EventArgs e) {
            Close();
        }
        private void ApplyFilter(string query) {
            string q = query == null ? "" : query.Trim().ToLowerInvariant(); _filtered.Clear();
            int i;
            for (i = 0; i < _apps.Count; i++) {
                if (q.Length == 0 || _apps[i].Name.ToLowerInvariant().Contains(q))
                    _filtered.Add(_apps[i]);
            }
            RenderPage();
        }
        private void RenderPage() {
            _gridPanel.SuspendLayout();
            try {
                while (_gridPanel.Controls.Count > 0) {
                    Control old = _gridPanel.Controls[0]; _gridPanel.Controls.RemoveAt(0);
                    old.Dispose();
                }
                int columns = Math.Max(4, _gridPanel.Width / 150); int cellW = _gridPanel.Width / columns;
                int cellH = 132; int start = _page * PageSize;
                int end = Math.Min(_filtered.Count, start + PageSize); int i;
                for (i = start; i < end; i++) {
                    int slot = i - start; int col = slot % columns;
                    int row = slot / columns; Button tile = BuildTile(_filtered[i]);
                    tile.SetBounds(col * cellW + 10, row * cellH + 8, cellW - 20, cellH - 16); _gridPanel.Controls.Add(tile);
                }
                if (_filtered.Count == 0) {
                    Label none = PanelsUi.MakeLabel("No applications found", 13f, false, Color.White); none.TextAlign = ContentAlignment.MiddleCenter;
                    none.SetBounds(0, 40, _gridPanel.Width, 36); _gridPanel.Controls.Add(none);
                }
                int pages = Math.Max(1, (int)Math.Ceiling(_filtered.Count / (double)PageSize));
                if (_page >= pages)
                    _page = pages - 1;
                _pageLabel.Text = string.Format("{0} / {1}", _page + 1, pages); _prevButton.Enabled = _page > 0;
                _nextButton.Enabled = _page + 1 < pages;
            }
            finally {
                _gridPanel.ResumeLayout();
            }
        }
        private Button BuildTile(AppItem app) {
            Button tile = new Button(); tile.Text = app.Name;
            tile.Font = Theme.F(10f, false); tile.ForeColor = Color.White;
            tile.BackColor = Color.Transparent; tile.FlatStyle = FlatStyle.Flat;
            tile.FlatAppearance.BorderSize = 0; tile.FlatAppearance.MouseOverBackColor = Color.FromArgb(58, 58, 66);
            tile.FlatAppearance.MouseDownBackColor = Color.FromArgb(72, 72, 82); tile.Cursor = Cursors.Hand;
            tile.UseVisualStyleBackColor = false; tile.TextImageRelation = TextImageRelation.ImageAboveText;
            tile.ImageAlign = ContentAlignment.MiddleCenter; tile.TextAlign = ContentAlignment.BottomCenter;
            Bitmap icon = PanelsUi.SafeIconBitmap(app.Path, 52);
            if (icon != null)
                tile.Image = icon;
            string path = app.Path;
            tile.Click += delegate(object sender, EventArgs e) {
                Close();
                try { Shell.Launch(path); }
                catch { }
            };
            return tile;
        }
        protected override bool HandlePanelKey(KeyEventArgs e) {
            if (e.KeyCode == Keys.PageDown) {
                if ((_page + 1) * PageSize < _filtered.Count) {
                    _page++; RenderPage();
                }
                return true;
            }
            if (e.KeyCode == Keys.PageUp) {
                if (_page > 0) {
                    _page--; RenderPage();
                }
                return true;
            }
            return false;
        }
    }
    // ==================================================================
    // 3) Control Center
    // ==================================================================
    public class ControlCenterForm : PanelForm {
        private bool _wifiOn; private bool _bluetoothOn;
        private bool _dndOn; private Button _wifiButton;
        private Button _bluetoothButton; private Button _dndButton;
        private Button _themeButton; private Label _batteryLabel;
        private Label _brightnessLabel; private TrackBar _brightnessBar;
        public ControlCenterForm() {
            Text = "Control Center"; Width = 340;
            Height = 520; CornerRadius = 22;
            TargetOpacity = 0.98; CloseOnDeactivate = true;
            Rectangle area = Screen.PrimaryScreen.WorkingArea; Left = area.Right - Width - 12;
            Top = area.Top + 40; _wifiOn = SettingsStore.Get("wifi_sim", "1") == "1";
            _bluetoothOn = SettingsStore.Get("bluetooth_sim", "0") == "1"; _dndOn = SettingsStore.Get("dnd", "0") == "1";
            BuildUi(); RefreshToggles();
        }
        private Panel AddCard(int y, int height) {
            Panel card = PanelsUi.MakeCard(); card.SetBounds(14, y, Width - 28, height);
            Controls.Add(card); PanelsUi.ApplyRounded(card, 16);
            return card;
        }
        private Button AddToggleRow(Panel card, int y, string title, string subtitle, EventHandler handler) {
            Label name = PanelsUi.MakeLabel(title, 11.5f, true, Theme.TextCol()); name.SetBounds(14, y + 2, 190, 24);
            card.Controls.Add(name); Label sub = PanelsUi.MakeLabel(subtitle, 8.5f, false, Theme.SubText());
            sub.Tag = "sub"; sub.SetBounds(14, y + 25, 200, 18);
            card.Controls.Add(sub); Button toggle = PanelsUi.MakeButton("Off", 9.5f, true);
            toggle.SetBounds(card.Width - 76, y + 6, 62, 34); toggle.Click += handler;
            card.Controls.Add(toggle); PanelsUi.ApplyRounded(toggle, 17);
            return toggle;
        }
        private void BuildUi() {
            Label heading = PanelsUi.MakeLabel("Control Center", 13f, true, Theme.TextCol()); heading.SetBounds(18, 12, Width - 36, 28);
            Controls.Add(heading); Panel connectivity = AddCard(48, 150);
            _wifiButton = AddToggleRow(connectivity, 8, "Wi-Fi", "Simulated - does not change Windows",
                delegate(object sender, EventArgs e) {
                    _wifiOn = !_wifiOn; SettingsStore.Set("wifi_sim", _wifiOn ? "1" : "0");
                    SettingsStore.Save(); RefreshToggles();
                });
            _bluetoothButton = AddToggleRow(connectivity, 56, "Bluetooth", "Simulated - does not change Windows",
                delegate(object sender, EventArgs e) {
                    _bluetoothOn = !_bluetoothOn; SettingsStore.Set("bluetooth_sim", _bluetoothOn ? "1" : "0");
                    SettingsStore.Save(); RefreshToggles();
                });
            _dndButton = AddToggleRow(connectivity, 104, "Focus", "Do Not Disturb",
                delegate(object sender, EventArgs e) {
                    _dndOn = !_dndOn; SettingsStore.Set("dnd", _dndOn ? "1" : "0");
                    SettingsStore.Save(); RefreshToggles();
                });
            Panel appearance = AddCard(210, 58);
            _themeButton = AddToggleRow(appearance, 8, "Dark Mode", "Applies to Persi immediately",
                delegate(object sender, EventArgs e) {
                    try {
                        Theme.Dark = !Theme.Dark; SettingsStore.Set("dark", Theme.Dark ? "1" : "0");
                        SettingsStore.Save(); Shell.ApplyTheme();
                    }
                    catch { }
                    RecolorControls(); RefreshToggles();
                });
            Panel sound = AddCard(280, 92); Label soundTitle = PanelsUi.MakeLabel("Sound", 11.5f, true, Theme.TextCol());
            soundTitle.SetBounds(14, 8, 200, 24); sound.Controls.Add(soundTitle);
            Label soundSub = PanelsUi.MakeLabel("Real Windows volume keys", 8.5f, false, Theme.SubText()); soundSub.Tag = "sub";
            soundSub.SetBounds(14, 31, 220, 18); sound.Controls.Add(soundSub);
            Button down = PanelsUi.MakeButton("Volume -", 9.5f, false); down.SetBounds(14, 52, 88, 32);
            down.Click += delegate(object sender, EventArgs e) { PanelsUi.SendCombo(0xAE); };
            sound.Controls.Add(down); Button mute = PanelsUi.MakeButton("Mute", 9.5f, false);
            mute.SetBounds(112, 52, 80, 32);
            mute.Click += delegate(object sender, EventArgs e) { PanelsUi.SendCombo(0xAD); };
            sound.Controls.Add(mute); Button up = PanelsUi.MakeButton("Volume +", 9.5f, false);
            up.SetBounds(202, 52, 88, 32);
            up.Click += delegate(object sender, EventArgs e) { PanelsUi.SendCombo(0xAF); };
            sound.Controls.Add(up); Panel display = AddCard(384, 78);
            Label brightTitle = PanelsUi.MakeLabel("Brightness", 11.5f, true, Theme.TextCol()); brightTitle.SetBounds(14, 6, 150, 24);
            display.Controls.Add(brightTitle); _brightnessLabel = PanelsUi.MakeLabel("Simulated 70%", 8.5f, false, Theme.SubText());
            _brightnessLabel.Tag = "sub"; _brightnessLabel.TextAlign = ContentAlignment.MiddleRight;
            _brightnessLabel.SetBounds(display.Width - 140, 6, 126, 24); display.Controls.Add(_brightnessLabel);
            _brightnessBar = new TrackBar(); _brightnessBar.Minimum = 0;
            _brightnessBar.Maximum = 100; _brightnessBar.Value = 70;
            _brightnessBar.TickStyle = TickStyle.None; _brightnessBar.BackColor = Theme.Bg();
            _brightnessBar.SetBounds(10, 34, display.Width - 20, 36);
            _brightnessBar.ValueChanged += delegate(object sender, EventArgs e) {
                _brightnessLabel.Text = string.Format("Simulated {0}%", _brightnessBar.Value);
            };
            display.Controls.Add(_brightnessBar); _batteryLabel = PanelsUi.MakeLabel(BatteryText(), 10f, false, Theme.SubText());
            _batteryLabel.Tag = "sub"; _batteryLabel.TextAlign = ContentAlignment.MiddleCenter;
            _batteryLabel.SetBounds(14, 472, Width - 28, 28); Controls.Add(_batteryLabel);
        }
        private string BatteryText() {
            try {
                PowerStatus status = SystemInformation.PowerStatus; float percent = status.BatteryLifePercent;
                string charge = status.PowerLineStatus == PowerLineStatus.Online
                    ? "plugged in" : "on battery";
                if (percent < 0f || percent > 1f)
                    return "Battery: unknown (" + charge + ")";
                return string.Format("Battery: {0}% ({1})",
                    (int)Math.Round(percent * 100f), charge);
            }
            catch {
                return "Battery: unknown";
            }
        }
        private void StyleToggle(Button button, bool on) {
            if (button == null)
                return;
            button.Text = on ? "On" : "Off"; button.Tag = on ? "accent" : "";
            button.BackColor = on ? Theme.Accent() : Theme.Bg(); button.ForeColor = on ? Color.White : Theme.TextCol();
            PanelsUi.ApplyRounded(button, 17);
        }
        private void RefreshToggles() {
            StyleToggle(_wifiButton, _wifiOn); StyleToggle(_bluetoothButton, _bluetoothOn);
            StyleToggle(_dndButton, _dndOn); StyleToggle(_themeButton, Theme.Dark);
            if (_batteryLabel != null)
                _batteryLabel.Text = BatteryText();
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            try { Activate(); }
            catch { }
        }
    }
    // ==================================================================
    // 4) Notification Center
    // ==================================================================
    public class NotificationCenterForm : PanelForm {
        private Panel _listPanel; private Label _dndLabel;
        private Button _dndButton;
        public NotificationCenterForm() {
            Text = "Notification Center"; Width = 372;
            CornerRadius = 22; TargetOpacity = 0.98;
            CloseOnDeactivate = true; Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Height = Math.Max(560, area.Height - 64); Left = area.Right - Width - 12;
            Top = area.Top + 40; BuildUi();
            RefreshNotifications(); RefreshDnd();
        }
        private void BuildUi() {
            DateTime now = DateTime.Now; Label date = PanelsUi.MakeLabel(now.ToString("dddd, d MMMM"), 15f, true, Theme.TextCol());
            date.SetBounds(18, 14, Width - 36, 30); Controls.Add(date);
            Label time = PanelsUi.MakeLabel(now.ToString("h:mm tt"), 11f, false, Theme.SubText()); time.Tag = "sub";
            time.SetBounds(18, 44, Width - 36, 24); Controls.Add(time);
            Panel calendar = PanelsUi.MakeCard(); calendar.SetBounds(14, 76, Width - 28, 212);
            Controls.Add(calendar); PanelsUi.ApplyRounded(calendar, 16);
            BuildCalendar(calendar, now); Panel weather = PanelsUi.MakeCard();
            weather.SetBounds(14, 300, Width - 28, 74); Controls.Add(weather);
            PanelsUi.ApplyRounded(weather, 16); Label weatherTitle = PanelsUi.MakeLabel("Weather", 11.5f, true, Theme.TextCol());
            weatherTitle.SetBounds(14, 8, weather.Width - 28, 24); weather.Controls.Add(weatherTitle);
            Label weatherBody = PanelsUi.MakeLabel("Weather unavailable offline",
                10f, false, Theme.SubText());
            weatherBody.Tag = "sub"; weatherBody.SetBounds(14, 34, weather.Width - 28, 24);
            weather.Controls.Add(weatherBody); Panel focus = PanelsUi.MakeCard();
            focus.SetBounds(14, 386, Width - 28, 58); Controls.Add(focus);
            PanelsUi.ApplyRounded(focus, 16);
            _dndLabel = PanelsUi.MakeLabel("Focus / Do Not Disturb: Off",
                10.5f, true, Theme.TextCol());
            _dndLabel.SetBounds(14, 8, focus.Width - 110, 42); focus.Controls.Add(_dndLabel);
            _dndButton = PanelsUi.MakeButton("Toggle", 9.5f, true); _dndButton.SetBounds(focus.Width - 92, 12, 78, 34);
            _dndButton.Click += delegate(object sender, EventArgs e) {
                bool on = SettingsStore.Get("dnd", "0") == "1"; SettingsStore.Set("dnd", on ? "0" : "1");
                SettingsStore.Save(); RefreshDnd();
            };
            focus.Controls.Add(_dndButton); PanelsUi.ApplyRounded(_dndButton, 12);
            Label heading = PanelsUi.MakeLabel("Notifications", 12f, true, Theme.TextCol()); heading.SetBounds(18, 456, 180, 26);
            Controls.Add(heading); Button clear = PanelsUi.MakeButton("Clear All", 9.5f, false);
            clear.SetBounds(Width - 118, 452, 96, 32);
            clear.Click += delegate(object sender, EventArgs e) {
                try { Shell.ClearNotifications(); }
                catch { }
                RefreshNotifications();
            };
            Controls.Add(clear); PanelsUi.ApplyRounded(clear, 12);
            _listPanel = new Panel(); _listPanel.Tag = "keep";
            _listPanel.BackColor = Theme.Panel(); _listPanel.SetBounds(14, 490, Width - 28, Math.Max(80, Height - 506));
            _listPanel.AutoScroll = true; Controls.Add(_listPanel);
        }
        private void BuildCalendar(Panel calendar, DateTime now) {
            Label month = PanelsUi.MakeLabel(now.ToString("MMMM yyyy"), 11.5f, true, Theme.TextCol());
            month.SetBounds(14, 8, calendar.Width - 28, 24); calendar.Controls.Add(month);
            string[] days = new string[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" }; int cellW = (calendar.Width - 28) / 7;
            int i;
            for (i = 0; i < 7; i++) {
                Label header = PanelsUi.MakeLabel(days[i], 8.5f, true, Theme.SubText()); header.Tag = "sub";
                header.TextAlign = ContentAlignment.MiddleCenter; header.SetBounds(14 + i * cellW, 36, cellW, 20);
                calendar.Controls.Add(header);
            }
            DateTime first = new DateTime(now.Year, now.Month, 1); int offset = (int)first.DayOfWeek;
            int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month); int day;
            for (day = 1; day <= daysInMonth; day++) {
                int slot = offset + day - 1; int col = slot % 7;
                int row = slot / 7;
                Label cell = PanelsUi.MakeLabel(day.ToString(), 9.5f, day == now.Day,
                    day == now.Day ? Color.White : Theme.TextCol());
                cell.TextAlign = ContentAlignment.MiddleCenter; cell.SetBounds(14 + col * cellW + 3, 60 + row * 24, cellW - 6, 22);
                if (day == now.Day) {
                    cell.BackColor = Theme.Accent(); PanelsUi.ApplyRounded(cell, 11);
                }
                calendar.Controls.Add(cell);
            }
        }
        private void RefreshDnd() {
            bool on = SettingsStore.Get("dnd", "0") == "1";
            if (_dndLabel != null)
                _dndLabel.Text = "Focus / Do Not Disturb: " + (on ? "On" : "Off");
            if (_dndButton != null) {
                _dndButton.Text = on ? "Turn Off" : "Turn On"; _dndButton.Tag = on ? "accent" : "";
                _dndButton.BackColor = on ? Theme.Accent() : Theme.Bg(); _dndButton.ForeColor = on ? Color.White : Theme.TextCol();
                PanelsUi.ApplyRounded(_dndButton, 12);
            }
        }
        private void RefreshNotifications() {
            if (_listPanel == null)
                return;
            _listPanel.SuspendLayout();
            try {
                while (_listPanel.Controls.Count > 0) {
                    Control old = _listPanel.Controls[0]; _listPanel.Controls.RemoveAt(0);
                    old.Dispose();
                }
                List<string[]> rows = null;
                try { rows = Shell.GetNotifications(); }
                catch { rows = null; }
                if (rows == null || rows.Count == 0) {
                    Label empty = PanelsUi.MakeLabel("No notifications", 10.5f, false, Theme.SubText()); empty.Tag = "sub";
                    empty.TextAlign = ContentAlignment.MiddleCenter; empty.SetBounds(0, 24, _listPanel.Width - 20, 28);
                    _listPanel.Controls.Add(empty); return;
                }
                int y = 2; int i;
                for (i = 0; i < rows.Count; i++) {
                    string[] row = rows[i]; string title = row != null && row.Length > 0 && row[0] != null ? row[0] : "";
                    string body = row != null && row.Length > 1 && row[1] != null ? row[1] : "";
                    string when = row != null && row.Length > 2 && row[2] != null ? row[2] : ""; Panel card = PanelsUi.MakeCard();
                    card.SetBounds(2, y, _listPanel.Width - 24, 76); _listPanel.Controls.Add(card);
                    PanelsUi.ApplyRounded(card, 14); Label titleLabel = PanelsUi.MakeLabel(title, 10.5f, true, Theme.TextCol());
                    titleLabel.SetBounds(12, 6, card.Width - 110, 22); card.Controls.Add(titleLabel);
                    Label timeLabel = PanelsUi.MakeLabel(when, 8f, false, Theme.SubText()); timeLabel.Tag = "sub";
                    timeLabel.TextAlign = ContentAlignment.MiddleRight; timeLabel.SetBounds(card.Width - 102, 6, 90, 20);
                    card.Controls.Add(timeLabel); Label bodyLabel = PanelsUi.MakeLabel(body, 9.5f, false, Theme.SubText());
                    bodyLabel.Tag = "sub"; bodyLabel.SetBounds(12, 30, card.Width - 24, 40);
                    card.Controls.Add(bodyLabel); y += 84;
                }
            }
            finally {
                _listPanel.ResumeLayout();
            }
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            try { Activate(); }
            catch { }
        }
    }
    // ==================================================================
    // 5) Mission Control
    // ==================================================================
    public class MissionControlForm : PanelForm {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd); private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080; private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int SW_RESTORE = 9; private const int SW_SHOW = 5;
        private class WindowInfo {
            public IntPtr Handle; public string Title;
        }
        private Panel _gridPanel; private List<WindowInfo> _windows;
        public MissionControlForm() {
            Text = "Mission Control"; CornerRadius = 0;
            TargetOpacity = 0.97; CloseOnDeactivate = false;
            BackColor = Color.FromArgb(28, 28, 34); ForeColor = Color.White;
            Rectangle bounds = Screen.PrimaryScreen.Bounds; SetBounds(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
            _windows = new List<WindowInfo>(); CollectWindows();
            BuildUi();
        }
        private void CollectWindows() {
            _windows.Clear();
            try {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam) {
                    try {
                        if (hWnd == Handle)
                            return true;
                        if (!IsWindowVisible(hWnd))
                            return true;
                        int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
                        if ((exStyle & WS_EX_TOOLWINDOW) != 0)
                            return true;
                        if ((exStyle & WS_EX_NOACTIVATE) != 0)
                            return true;
                        StringBuilder text = new StringBuilder(512); int length = GetWindowText(hWnd, text, text.Capacity);
                        if (length <= 0)
                            return true;
                        string title = text.ToString().Trim();
                        if (title.Length == 0)
                            return true;
                        if (string.Equals(title, "Program Manager", StringComparison.OrdinalIgnoreCase))
                            return true;
                        WindowInfo info = new WindowInfo(); info.Handle = hWnd;
                        info.Title = title; _windows.Add(info);
                    }
                    catch { }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
        }
        private Button AddActionButton(string text, int x, EventHandler handler) {
            Button button = PanelsUi.MakeButton(text, 10f, true); button.SetBounds(x, 92, 170, 42);
            button.Click += handler; Controls.Add(button);
            PanelsUi.ApplyRounded(button, 14); return button;
        }
        private void BuildUi() {
            Label heading = PanelsUi.MakeLabel("Mission Control", 20f, true, Color.White); heading.TextAlign = ContentAlignment.MiddleCenter;
            heading.SetBounds(0, 26, Width, 36); Controls.Add(heading);
            Label note = PanelsUi.MakeLabel(
                "Open windows on this desktop. Desktops below use real Windows virtual desktops.",
                10f, false, Color.FromArgb(198, 198, 208));
            note.Tag = "sub"; note.TextAlign = ContentAlignment.MiddleCenter;
            note.SetBounds(0, 62, Width, 24); Controls.Add(note);
            int totalWidth = 4 * 170 + 3 * 14; int startX = (Width - totalWidth) / 2;
            AddActionButton("New Desktop", startX, delegate(object sender, EventArgs e) {
                Hide();
                PanelsUi.SendCombo(0x11, 0x5B, 0x44); // Ctrl + Win + D
                Close();
            });
            AddActionButton("Switch Left", startX + 184, delegate(object sender, EventArgs e) {
                Hide();
                PanelsUi.SendCombo(0x11, 0x5B, 0x25); // Ctrl + Win + Left
                Close();
            });
            AddActionButton("Switch Right", startX + 368, delegate(object sender, EventArgs e) {
                Hide();
                PanelsUi.SendCombo(0x11, 0x5B, 0x27); // Ctrl + Win + Right
                Close();
            });
            AddActionButton("Task View", startX + 552, delegate(object sender, EventArgs e) {
                Hide();
                PanelsUi.SendCombo(0x5B, 0x09); // Win + Tab
                Close();
            });
            _gridPanel = new Panel(); _gridPanel.Tag = "keep";
            _gridPanel.BackColor = Color.Transparent; _gridPanel.SetBounds(60, 156, Width - 120, Height - 210);
            _gridPanel.AutoScroll = true; _gridPanel.Click += OnBackgroundClick;
            Controls.Add(_gridPanel); Click += OnBackgroundClick;
            RenderWindows();
        }
        private void OnBackgroundClick(object sender, EventArgs e) {
            Close();
        }
        private void RenderWindows() {
            while (_gridPanel.Controls.Count > 0) {
                Control old = _gridPanel.Controls[0]; _gridPanel.Controls.RemoveAt(0);
                old.Dispose();
            }
            if (_windows.Count == 0) {
                Label none = PanelsUi.MakeLabel("No open windows found", 13f, false, Color.White); none.TextAlign = ContentAlignment.MiddleCenter;
                none.SetBounds(0, 50, _gridPanel.Width, 36); _gridPanel.Controls.Add(none);
                return;
            }
            int columns = Math.Max(2, Math.Min(4, _gridPanel.Width / 320)); int cellW = _gridPanel.Width / columns;
            int cellH = 150; int i;
            for (i = 0; i < _windows.Count; i++) {
                int col = i % columns; int row = i / columns;
                Button card = BuildWindowCard(_windows[i]); card.SetBounds(col * cellW + 10, row * cellH + 10, cellW - 20, cellH - 20);
                PanelsUi.ApplyRounded(card, 16); _gridPanel.Controls.Add(card);
            }
        }
        private Button BuildWindowCard(WindowInfo info) {
            Button card = new Button(); card.Text = info.Title;
            card.Font = Theme.F(12f, false); card.ForeColor = Color.White;
            card.BackColor = Color.FromArgb(54, 54, 64); card.FlatStyle = FlatStyle.Flat;
            card.FlatAppearance.BorderSize = 0; card.FlatAppearance.MouseOverBackColor = Theme.Accent();
            card.FlatAppearance.MouseDownBackColor = Theme.Accent(); card.Cursor = Cursors.Hand;
            card.UseVisualStyleBackColor = false; card.TextAlign = ContentAlignment.MiddleCenter;
            IntPtr handle = info.Handle;
            card.Click += delegate(object sender, EventArgs e) {
                FocusWindow(handle);
            };
            return card;
        }
        private void FocusWindow(IntPtr handle) {
            try {
                Close();
                if (IsIconic(handle))
                    ShowWindow(handle, SW_RESTORE);
                else
                    ShowWindow(handle, SW_SHOW);
                SetForegroundWindow(handle);
            }
            catch { }
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            try { Activate(); }
            catch { }
        }
    }
}
