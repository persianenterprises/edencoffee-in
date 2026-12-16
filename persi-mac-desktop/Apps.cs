// Apps.cs - Finder, Settings and Desktop windows for Persi Mac Desktop.
// Native WinForms, C# 5 only (compiles with the .NET Framework csc).
// Uses only the Core.cs surface given in the task: Theme, SettingsStore,
// Shell and MacWindow. Settings keys match the shell: dark, dockPos,
// dockAutoHide, dockMagnify, clockSeconds and dnd are stored as "1"/"0"
// (dockPos as Bottom/Left/Right); desktop keys are defined here.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D;
using System.IO; using System.Windows.Forms; using Microsoft.Win32; namespace PersiMacDesktop {
    // ---------- shared helpers ----------
    internal static class AppsUi {
        public static bool GetFlag(string key, bool def) {
            string v = SettingsStore.Get(key, def ? "1" : "0"); if (v == null) return def;
            v = v.Trim().ToLowerInvariant(); return v == "1" || v == "true" || v == "yes";
        }
        public static void SetFlag(string key, bool val) {
            SettingsStore.Set(key, val ? "1" : "0"); SettingsStore.Save();
        }
        public static string FormatSize(long bytes) {
            if (bytes < 0) return "--"; if (bytes < 1024) return bytes.ToString() + " B";
            double kb = bytes / 1024.0; if (kb < 1024) return kb.ToString("0.#") + " KB"; double mb = kb / 1024.0;
            if (mb < 1024) return mb.ToString("0.#") + " MB"; return (mb / 1024.0).ToString("0.##") + " GB";
        }
        public static bool HasExt(string path, string[] exts) {
            string e = Path.GetExtension(path); if (string.IsNullOrEmpty(e)) return false; e = e.ToLowerInvariant();
            for (int i = 0; i < exts.Length; i++) if (e == exts[i]) return true; return false;
        }
        public static bool IsImage(string path) {
            return HasExt(path, new string[] { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico" });
        }
        public static bool IsText(string path) {
            return HasExt(path, new string[] { ".txt", ".md", ".log", ".ini", ".csv", ".json",
                ".xml", ".cs", ".js", ".html", ".htm", ".css", ".bat", ".ps1", ".yml", ".yaml" });
        }
        public static GraphicsPath RoundedPath(Rectangle r, int radius) {
            GraphicsPath p = new GraphicsPath(); int d = Math.Max(2, radius * 2); if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height; p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        public static void FillRounded(Graphics g, Brush brush, Rectangle r, int radius) {
            using (GraphicsPath p = RoundedPath(r, radius)) g.FillPath(brush, p);
        }
        public static void RoundControl(Control c, int radius) {
            try {
                if (c.Width < 4 || c.Height < 4) return; Region old = c.Region;
                using (GraphicsPath p = RoundedPath(new Rectangle(0, 0, c.Width, c.Height), radius))
                    c.Region = new Region(p); if (old != null) old.Dispose();
            } catch { }
        }
        public static void StyleButton(Button b, bool accent) {
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = accent ? 0 : 1;
            b.FlatAppearance.BorderColor = Theme.Dark
                ? Color.FromArgb(84, 84, 88) : Color.FromArgb(205, 205, 210);
            b.BackColor = accent ? Theme.Accent() : Theme.Panel();
            b.ForeColor = accent ? Color.White : Theme.TextCol(); b.Font = Theme.F(9.5f, accent);
            b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false;
        }
        public static void StyleInput(TextBox t) {
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = Theme.Dark ? Color.FromArgb(52, 52, 56) : Color.White; t.ForeColor = Theme.TextCol();
            t.Font = Theme.F(9.5f, false);
        }
        public static Label MakeLabel(string text, float size, bool bold, Color color) {
            Label l = new Label(); l.Text = text; l.Font = Theme.F(size, bold); l.ForeColor = color;
            l.BackColor = Color.Transparent; l.AutoSize = false; return l;
        }
        public static void DisposeChildren(Control parent) {
            while (parent.Controls.Count > 0) {
                Control c = parent.Controls[0]; parent.Controls.RemoveAt(0); c.Dispose();
            }
        }
        public static Bitmap FolderBitmap(int size) {
            Bitmap bmp = new Bitmap(size, size); using (Graphics g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = SmoothingMode.AntiAlias; int w = size, h = size;
                Rectangle tab = new Rectangle(w / 10, h / 5, w * 2 / 5, h / 5);
                Rectangle body = new Rectangle(w / 12, h / 3, w * 5 / 6, h * 3 / 5);
                using (SolidBrush back = new SolidBrush(Color.FromArgb(64, 156, 255))) {
                    FillRounded(g, back, tab, Math.Max(2, size / 12));
                    FillRounded(g, back, body, Math.Max(2, size / 10));
                }
                Rectangle front = new Rectangle(body.X, body.Y + h / 8, body.Width, body.Height - h / 8);
                using (LinearGradientBrush grad = new LinearGradientBrush(front,
                    Color.FromArgb(120, 205, 255), Color.FromArgb(72, 165, 255), 90f))
                    FillRounded(g, grad, front, Math.Max(2, size / 10));
            }
            return bmp;
        }
        public static Bitmap DriveBitmap(int size) {
            Bitmap bmp = new Bitmap(size, size); using (Graphics g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle body = new Rectangle(size / 10, size / 4, size * 4 / 5, size / 2);
                using (LinearGradientBrush grad = new LinearGradientBrush(body,
                    Color.FromArgb(225, 228, 232), Color.FromArgb(150, 156, 164), 90f))
                    FillRounded(g, grad, body, Math.Max(2, size / 9));
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(52, 199, 89)))
                    g.FillEllipse(dot, body.Right - size / 5, body.Bottom - size / 6, size / 9, size / 9);
            }
            return bmp;
        }
        public static Bitmap GenericFileBitmap(int size) {
            Bitmap bmp = new Bitmap(size, size); using (Graphics g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle page = new Rectangle(size / 4, size / 10, size / 2, size * 4 / 5);
                using (SolidBrush white = new SolidBrush(Color.FromArgb(248, 248, 250)))
                    FillRounded(g, white, page, Math.Max(2, size / 14));
                using (Pen pen = new Pen(Color.FromArgb(180, 185, 192))) {
                    using (GraphicsPath p = RoundedPath(page, Math.Max(2, size / 14))) g.DrawPath(pen, p);
                    for (int i = 0; i < 3; i++) {
                        int y = page.Y + size / 4 + i * size / 6;
                        g.DrawLine(pen, page.X + size / 10, y, page.Right - size / 10, y);
                    }
                }
            }
            return bmp;
        }
        // Real shell icon for files; drawn folder/drive glyphs otherwise.
        public static Bitmap IconBitmap(string path, bool isDir, bool isDrive, int size) {
            if (isDrive) return DriveBitmap(size); if (isDir) return FolderBitmap(size); try {
                using (Icon icon = Icon.ExtractAssociatedIcon(path)) {
                    if (icon != null) {
                        using (Bitmap raw = icon.ToBitmap())
                            return new Bitmap(raw, new Size(size, size));
                    }
                }
            } catch { }
            return GenericFileBitmap(size);
        }
        public static void StyleMenu(ContextMenuStrip menu) {
            menu.BackColor = Theme.Panel(); menu.ForeColor = Theme.TextCol(); menu.Font = Theme.F(9.5f, false);
            menu.ShowImageMargin = false;
        }
    }
    // Small modal text prompt (rename / new folder), themed like the shell.
    internal class AppsPromptDialog : Form {
        TextBox box; bool accepted; AppsPromptDialog(string title, string prompt, string initial) {
            Text = title; FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent; MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false; ClientSize = new Size(400, 158); BackColor = Theme.Panel();
            ForeColor = Theme.TextCol(); Font = Theme.F(9.5f, false);
            Label label = AppsUi.MakeLabel(prompt, 9.5f, false, Theme.TextCol());
            label.Bounds = new Rectangle(18, 16, 364, 34); Controls.Add(label); box = new TextBox();
            box.Bounds = new Rectangle(18, 54, 364, 26); box.Text = initial == null ? "" : initial;
            AppsUi.StyleInput(box); Controls.Add(box); Button cancel = new Button(); cancel.Text = "Cancel";
            cancel.Bounds = new Rectangle(206, 104, 84, 32); cancel.DialogResult = DialogResult.Cancel;
            AppsUi.StyleButton(cancel, false); Controls.Add(cancel); Button ok = new Button(); ok.Text = "OK";
            ok.Bounds = new Rectangle(298, 104, 84, 32); AppsUi.StyleButton(ok, true); ok.Click += delegate {
                accepted = true; DialogResult = DialogResult.OK; Close();
            }; Controls.Add(ok); AcceptButton = ok; CancelButton = cancel;
            Shown += delegate { box.Focus(); box.SelectAll(); };
        }
        public static string Ask(IWin32Window owner, string title, string prompt, string initial) {
            using (AppsPromptDialog d = new AppsPromptDialog(title, prompt, initial)) {
                if (d.ShowDialog(owner) != DialogResult.OK || !d.accepted) return null; return d.box.Text.Trim();
            }
        }
    }
    internal class FinderEntry {
        public string FullPath; public string Name; public bool IsDir; public bool IsDrive;
        public DateTime Modified; public long Size;      // -1 for folders/drives
        public string TypeText;
    }
    // ---------- Finder ----------
    public class FinderForm : MacWindow {
        const string ThisPcToken = "::ThisPC"; const string SearchHint = "Search";
        Panel toolbar, sidebar, preview, statusBar; Button backBtn, fwdBtn, viewBtn, sortBtn;
        Label pathLabel, statusLabel, previewTitle, previewMeta; TextBox searchBox, previewText;
        PictureBox previewPic; ListView list; ContextMenuStrip menu;
        ToolStripMenuItem miOpen, miCopy, miRename, miDelete, miNewFolder;
        string currentPath;                 // null means This PC
        bool isThisPc; List<string> history = new List<string>(); int historyIndex = -1;
        List<FinderEntry> allEntries = new List<FinderEntry>(); int visibleCount; bool gridView = true;
        bool sortByDate; bool searchIsHint = true; bool lastDark; public FinderForm() : this(null) { }
        public FinderForm(string path) : base("Finder", 980, 620) {
            MinimumSize = new Size(720, 460); BuildControls(); lastDark = Theme.Dark; Restyle(); LayoutFinder();
            string start = path; if (string.IsNullOrEmpty(start) || !Directory.Exists(start))
                start = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); NavigateTo(start, true);
            Activated += delegate {
                if (lastDark != Theme.Dark) Restyle();
            };
        }
        void BuildControls() {
            toolbar = new Panel(); sidebar = new Panel(); preview = new Panel(); statusBar = new Panel();
            Content.Controls.Add(toolbar); Content.Controls.Add(sidebar); Content.Controls.Add(preview);
            Content.Controls.Add(statusBar); backBtn = MakeToolButton("<", delegate { GoBack(); });
            fwdBtn = MakeToolButton(">", delegate { GoForward(); });
            viewBtn = MakeToolButton("List", delegate { gridView = !gridView; PopulateList(); });
            sortBtn = MakeToolButton("Sort: Name", delegate {
                sortByDate = !sortByDate; sortBtn.Text = sortByDate ? "Sort: Date" : "Sort: Name"; SortEntries();
                PopulateList();
            }); toolbar.Controls.Add(backBtn); toolbar.Controls.Add(fwdBtn); toolbar.Controls.Add(viewBtn);
            toolbar.Controls.Add(sortBtn); pathLabel = AppsUi.MakeLabel("", 11f, true, Theme.TextCol());
            pathLabel.TextAlign = ContentAlignment.MiddleLeft; toolbar.Controls.Add(pathLabel);
            searchBox = new TextBox(); searchBox.Text = SearchHint; searchBox.GotFocus += delegate {
                if (searchIsHint) { searchIsHint = false; searchBox.Text = ""; RestyleSearch(); }
            }; searchBox.LostFocus += delegate {
                if (searchBox.Text.Trim().Length == 0) {
                    searchIsHint = true; searchBox.Text = SearchHint; RestyleSearch(); PopulateList();
                }
            }; searchBox.TextChanged += delegate { if (!searchIsHint) PopulateList(); };
            toolbar.Controls.Add(searchBox); list = new ListView(); list.BorderStyle = BorderStyle.None;
            list.MultiSelect = false; list.HideSelection = false; list.FullRowSelect = true;
            list.LargeImageList = new ImageList(); list.LargeImageList.ImageSize = new Size(48, 48);
            list.LargeImageList.ColorDepth = ColorDepth.Depth32Bit; list.SmallImageList = new ImageList();
            list.SmallImageList.ImageSize = new Size(20, 20);
            list.SmallImageList.ColorDepth = ColorDepth.Depth32Bit; list.Columns.Add("Name", 300);
            list.Columns.Add("Date Modified", 150); list.Columns.Add("Size", 90); list.Columns.Add("Kind", 130);
            list.DoubleClick += delegate { OpenSelected(); };
            list.SelectedIndexChanged += delegate { UpdatePreview(); UpdateStatus(); };
            list.MouseDown += OnListMouseDown; list.KeyDown += OnListKeyDown; Content.Controls.Add(list);
            previewPic = new PictureBox(); previewPic.SizeMode = PictureBoxSizeMode.Zoom;
            preview.Controls.Add(previewPic); previewTitle = AppsUi.MakeLabel("", 11f, true, Theme.TextCol());
            preview.Controls.Add(previewTitle); previewMeta = AppsUi.MakeLabel("", 9f, false, Theme.SubText());
            preview.Controls.Add(previewMeta); previewText = new TextBox(); previewText.Multiline = true;
            previewText.ReadOnly = true; previewText.ScrollBars = ScrollBars.Vertical;
            previewText.BorderStyle = BorderStyle.FixedSingle; preview.Controls.Add(previewText);
            statusLabel = AppsUi.MakeLabel("", 8.5f, false, Theme.SubText());
            statusLabel.TextAlign = ContentAlignment.MiddleLeft; statusBar.Controls.Add(statusLabel);
            menu = new ContextMenuStrip();
            miOpen = new ToolStripMenuItem("Open", null, delegate { OpenSelected(); });
            miCopy = new ToolStripMenuItem("Copy Path", null, delegate { CopySelectedPath(); });
            miRename = new ToolStripMenuItem("Rename...", null, delegate { RenameSelected(); });
            miDelete = new ToolStripMenuItem("Delete", null, delegate { DeleteSelected(); });
            miNewFolder = new ToolStripMenuItem("New Folder", null, delegate { NewFolder(); });
            menu.Items.Add(miOpen); menu.Items.Add(miCopy); menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miRename); menu.Items.Add(miDelete); menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miNewFolder); menu.Opening += delegate {
                FinderEntry e = SelectedEntry(); miOpen.Enabled = e != null; miCopy.Enabled = e != null;
                miRename.Enabled = e != null && !e.IsDrive; miDelete.Enabled = e != null && !e.IsDrive;
                miNewFolder.Enabled = !isThisPc;
            }; list.ContextMenuStrip = menu; sidebar.Paint += delegate(object s, PaintEventArgs e) {
                using (Pen p = new Pen(Theme.Dark
                    ? Color.FromArgb(72, 72, 76) : Color.FromArgb(220, 220, 224)))
                    e.Graphics.DrawLine(p, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            }; preview.Paint += delegate(object s, PaintEventArgs e) {
                using (Pen p = new Pen(Theme.Dark
                    ? Color.FromArgb(72, 72, 76) : Color.FromArgb(220, 220, 224)))
                    e.Graphics.DrawLine(p, 0, 0, 0, preview.Height);
            }; Content.Resize += delegate { LayoutFinder(); };
        }
        Button MakeToolButton(string text, EventHandler onClick) {
            Button b = new Button(); b.Text = text; b.Click += onClick; return b;
        }
        void RestyleSearch() {
            AppsUi.StyleInput(searchBox); if (searchIsHint) searchBox.ForeColor = Theme.SubText();
        }
        void Restyle() {
            lastDark = Theme.Dark; Content.BackColor = Theme.Bg(); toolbar.BackColor = Theme.Panel();
            sidebar.BackColor = Theme.Panel(); preview.BackColor = Theme.Panel();
            statusBar.BackColor = Theme.Panel(); AppsUi.StyleButton(backBtn, false);
            AppsUi.StyleButton(fwdBtn, false); AppsUi.StyleButton(viewBtn, false);
            AppsUi.StyleButton(sortBtn, false); pathLabel.ForeColor = Theme.TextCol();
            statusLabel.ForeColor = Theme.SubText(); previewTitle.ForeColor = Theme.TextCol();
            previewMeta.ForeColor = Theme.SubText(); AppsUi.StyleInput(previewText); RestyleSearch();
            list.BackColor = Theme.Bg(); list.ForeColor = Theme.TextCol(); list.Font = Theme.F(9.5f, false);
            AppsUi.StyleMenu(menu); RebuildSidebar(); sidebar.Invalidate(); preview.Invalidate();
        }
        void LayoutFinder() {
            int w = Content.ClientSize.Width; int h = Content.ClientSize.Height; if (w < 100 || h < 100) return;
            bool showPreview = w >= 840; int previewW = showPreview ? 232 : 0; preview.Visible = showPreview;
            toolbar.Bounds = new Rectangle(0, 0, w, 46); statusBar.Bounds = new Rectangle(0, h - 26, w, 26);
            sidebar.Bounds = new Rectangle(0, 46, 192, h - 72);
            preview.Bounds = new Rectangle(w - previewW, 46, previewW, h - 72);
            list.Bounds = new Rectangle(192, 46, w - 192 - previewW, h - 72);
            backBtn.Bounds = new Rectangle(10, 9, 34, 28); fwdBtn.Bounds = new Rectangle(48, 9, 34, 28);
            sortBtn.Bounds = new Rectangle(w - 104, 9, 94, 28); viewBtn.Bounds = new Rectangle(w - 186, 9, 76, 28);
            searchBox.Bounds = new Rectangle(w - 366, 10, 172, 26);
            pathLabel.Bounds = new Rectangle(92, 9, Math.Max(60, w - 366 - 100), 28);
            statusLabel.Bounds = new Rectangle(12, 0, w - 24, 26); int pw = Math.Max(60, previewW - 32);
            previewPic.Bounds = new Rectangle(16, 16, pw, 140);
            previewTitle.Bounds = new Rectangle(16, 164, pw, 42);
            previewMeta.Bounds = new Rectangle(16, 208, pw, 92); int textH = Math.Max(40, preview.Height - 312);
            previewText.Bounds = new Rectangle(16, 304, pw, textH); RebuildSidebar();
        }
        // Sidebar entries: name -> path (null path means This PC).
        List<KeyValuePair<string, string>> SidebarItems() {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string recents = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            if (string.IsNullOrEmpty(recents) || !Directory.Exists(recents)) recents = home;
            List<KeyValuePair<string, string>> items = new List<KeyValuePair<string, string>>();
            items.Add(new KeyValuePair<string, string>("Recents", recents));
            items.Add(new KeyValuePair<string, string>("Desktop",
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
            items.Add(new KeyValuePair<string, string>("Documents",
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
            items.Add(new KeyValuePair<string, string>("Downloads", Path.Combine(home, "Downloads")));
            items.Add(new KeyValuePair<string, string>("Pictures",
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)));
            items.Add(new KeyValuePair<string, string>("Music",
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)));
            items.Add(new KeyValuePair<string, string>("Home", home));
            items.Add(new KeyValuePair<string, string>("This PC", null)); return items;
        }
        void RebuildSidebar() {
            if (sidebar == null) return; AppsUi.DisposeChildren(sidebar);
            Label fav = AppsUi.MakeLabel("Favourites", 8.5f, true, Theme.SubText());
            fav.Bounds = new Rectangle(16, 12, sidebar.Width - 24, 18); sidebar.Controls.Add(fav);
            List<KeyValuePair<string, string>> items = SidebarItems(); int y = 36;
            for (int i = 0; i < items.Count; i++) {
                if (items[i].Value == null) {
                    Label loc = AppsUi.MakeLabel("Locations", 8.5f, true, Theme.SubText());
                    loc.Bounds = new Rectangle(16, y + 8, sidebar.Width - 24, 18); sidebar.Controls.Add(loc);
                    y += 30;
                }
                string name = items[i].Key; string path = items[i].Value;
                bool selected = (path == null && isThisPc) ||
                    (path != null && !isThisPc && currentPath != null &&
                     string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase)); Button b = new Button();
                b.Text = "  " + name; b.TextAlign = ContentAlignment.MiddleLeft;
                b.Bounds = new Rectangle(8, y, Math.Max(60, sidebar.Width - 16), 32); b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0; b.BackColor = selected ? Theme.Accent() : Theme.Panel();
                b.ForeColor = selected ? Color.White : Theme.TextCol(); b.Font = Theme.F(9.5f, selected);
                b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false; string capturedPath = path;
                b.Click += delegate {
                    if (capturedPath == null) NavigateThisPc(true);
                    else NavigateTo(capturedPath, true);
                }; sidebar.Controls.Add(b); AppsUi.RoundControl(b, 7); y += 36;
            }
        }
        void PushHistory(string token) {
            if (historyIndex < history.Count - 1)
                history.RemoveRange(historyIndex + 1, history.Count - historyIndex - 1); history.Add(token);
            historyIndex = history.Count - 1; UpdateNavButtons();
        }
        void UpdateNavButtons() {
            backBtn.Enabled = historyIndex > 0;
            fwdBtn.Enabled = historyIndex >= 0 && historyIndex < history.Count - 1;
        }
        void GoBack() {
            if (historyIndex <= 0) return; historyIndex--; GoToHistoryToken();
        }
        void GoForward() {
            if (historyIndex >= history.Count - 1) return; historyIndex++; GoToHistoryToken();
        }
        void GoToHistoryToken() {
            string token = history[historyIndex]; UpdateNavButtons();
            if (token == ThisPcToken) NavigateThisPc(false);
            else NavigateTo(token, false);
        }
        void ResetSearch() {
            searchIsHint = true; searchBox.Text = SearchHint; RestyleSearch();
        }
        void NavigateTo(string path, bool addHistory) {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) {
                MessageBox.Show(this, "That folder could not be found:\r\n" + path,
                    "Finder", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
            }
            try { currentPath = Path.GetFullPath(path); }
            catch { currentPath = path; }
            isThisPc = false; if (addHistory) PushHistory(currentPath); else UpdateNavButtons();
            string name = new DirectoryInfo(currentPath).Name; if (name.Length == 0) name = currentPath;
            pathLabel.Text = name; SetWindowTitle("Finder - " + name); ResetSearch(); LoadEntries(); PopulateList();
            RebuildSidebar(); UpdatePreview(); UpdateStatus();
        }
        void NavigateThisPc(bool addHistory) {
            currentPath = null; isThisPc = true; if (addHistory) PushHistory(ThisPcToken); else UpdateNavButtons();
            pathLabel.Text = "This PC"; SetWindowTitle("Finder - This PC"); ResetSearch(); LoadEntries();
            PopulateList(); RebuildSidebar(); UpdatePreview(); UpdateStatus();
        }
        void LoadEntries() {
            allEntries.Clear(); try {
                if (isThisPc) {
                    DriveInfo[] drives = DriveInfo.GetDrives(); for (int i = 0; i < drives.Length; i++) {
                        try {
                            if (!drives[i].IsReady) continue; FinderEntry e = new FinderEntry();
                            e.FullPath = drives[i].RootDirectory.FullName; string label = drives[i].VolumeLabel;
                            e.Name = (string.IsNullOrEmpty(label) ? "Local Disk" : label) +
                                " (" + drives[i].Name.TrimEnd('\\') + ")"; e.IsDir = true; e.IsDrive = true;
                            e.Modified = drives[i].RootDirectory.LastWriteTime; e.Size = -1;
                            e.TypeText = "Drive - " + AppsUi.FormatSize(drives[i].AvailableFreeSpace) + " free";
                            allEntries.Add(e);
                        } catch { }
                    }
                } else {
                    string[] paths = Directory.GetFileSystemEntries(currentPath);
                    for (int i = 0; i < paths.Length; i++) {
                        try {
                            FinderEntry e = new FinderEntry(); e.FullPath = paths[i];
                            e.Name = Path.GetFileName(paths[i]); e.IsDir = Directory.Exists(paths[i]);
                            e.IsDrive = false; e.Modified = File.GetLastWriteTime(paths[i]); if (e.IsDir) {
                                e.Size = -1; e.TypeText = "Folder";
                            } else {
                                e.Size = new FileInfo(paths[i]).Length; string ext = Path.GetExtension(paths[i]);
                                e.TypeText = string.IsNullOrEmpty(ext)
                                    ? "File" : ext.TrimStart('.').ToUpperInvariant() + " file";
                            }
                            allEntries.Add(e);
                        } catch { }
                    }
                }
            } catch (Exception ex) {
                MessageBox.Show(this, "Could not read this folder.\r\n\r\n" + ex.Message,
                    "Finder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            SortEntries();
        }
        void SortEntries() {
            allEntries.Sort(delegate(FinderEntry a, FinderEntry b) {
                if (sortByDate) {
                    int byDate = b.Modified.CompareTo(a.Modified); if (byDate != 0) return byDate;
                } else if (a.IsDir != b.IsDir) {
                    return a.IsDir ? -1 : 1;
                }
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }
        void ClearImageList(ImageList images) {
            for (int i = 0; i < images.Images.Count; i++) {
                Image img = images.Images[i]; if (img != null) img.Dispose();
            }
            images.Images.Clear();
        }
        void PopulateList() {
            if (list == null) return; string query = searchIsHint ? "" : searchBox.Text.Trim().ToLowerInvariant();
            list.BeginUpdate(); try {
                list.Items.Clear(); ClearImageList(list.LargeImageList); ClearImageList(list.SmallImageList);
                Dictionary<string, int> largeCache = new Dictionary<string, int>();
                Dictionary<string, int> smallCache = new Dictionary<string, int>(); visibleCount = 0;
                for (int i = 0; i < allEntries.Count; i++) {
                    FinderEntry e = allEntries[i];
                    if (query.Length > 0 && e.Name.ToLowerInvariant().IndexOf(query) < 0) continue;
                    string cacheKey = e.IsDrive ? "<drive>" : e.IsDir ? "<folder>" :
                        (AppsUi.HasExt(e.FullPath, new string[] { ".exe", ".lnk", ".ico" })
                            ? e.FullPath : Path.GetExtension(e.FullPath).ToLowerInvariant());
                    int largeIdx, smallIdx; if (!largeCache.TryGetValue(cacheKey, out largeIdx)) {
                        largeIdx = list.LargeImageList.Images.Count; list.LargeImageList.Images.Add(
                            AppsUi.IconBitmap(e.FullPath, e.IsDir, e.IsDrive, 48)); largeCache[cacheKey] = largeIdx;
                    }
                    if (!smallCache.TryGetValue(cacheKey, out smallIdx)) {
                        smallIdx = list.SmallImageList.Images.Count; list.SmallImageList.Images.Add(
                            AppsUi.IconBitmap(e.FullPath, e.IsDir, e.IsDrive, 20)); smallCache[cacheKey] = smallIdx;
                    }
                    ListViewItem item = new ListViewItem(e.Name, largeIdx); item.Tag = e;
                    item.SubItems.Add(e.Modified.ToString("yyyy-MM-dd HH:mm"));
                    item.SubItems.Add(e.IsDir ? "--" : AppsUi.FormatSize(e.Size)); item.SubItems.Add(e.TypeText);
                    list.Items.Add(item); visibleCount++;
                }
                list.View = gridView ? View.LargeIcon : View.Details; viewBtn.Text = gridView ? "List" : "Grid";
            } finally { list.EndUpdate(); }
            UpdateStatus();
        }
        FinderEntry SelectedEntry() {
            if (list == null || list.SelectedItems.Count == 0) return null;
            return list.SelectedItems[0].Tag as FinderEntry;
        }
        void SelectByPath(string path) {
            for (int i = 0; i < list.Items.Count; i++) {
                FinderEntry e = list.Items[i].Tag as FinderEntry;
                if (e != null && string.Equals(e.FullPath, path, StringComparison.OrdinalIgnoreCase)) {
                    list.Items[i].Selected = true; list.Items[i].EnsureVisible(); list.Focus(); return;
                }
            }
        }
        void RefreshKeepingSelection() {
            FinderEntry sel = SelectedEntry(); string keep = sel == null ? null : sel.FullPath; LoadEntries();
            PopulateList(); if (keep != null) SelectByPath(keep); UpdatePreview(); UpdateStatus();
        }
        void UpdateStatus() {
            if (statusLabel == null) return; FinderEntry sel = SelectedEntry();
            string text = visibleCount.ToString() + (visibleCount == 1 ? " item" : " items");
            if (sel != null) text += "  -  " + sel.Name + " selected";
            text += "      " + (isThisPc ? "This PC" : currentPath); statusLabel.Text = text;
        }
        void SetPreviewImage(Image img) {
            Image old = previewPic.Image; previewPic.Image = img; if (old != null) old.Dispose();
        }
        void UpdatePreview() {
            if (previewTitle == null) return; FinderEntry e = SelectedEntry(); if (e == null) {
                previewTitle.Text = isThisPc ? "This PC" : pathLabel.Text;
                previewMeta.Text = visibleCount.ToString() + " items\r\n" +
                    (isThisPc ? "" : currentPath); previewText.Text = ""; SetPreviewImage(AppsUi.FolderBitmap(96));
                return;
            }
            previewTitle.Text = e.Name; string meta = e.TypeText + "\r\n";
            if (!e.IsDir) meta += "Size: " + AppsUi.FormatSize(e.Size) + "\r\n";
            meta += "Modified: " + e.Modified.ToString("yyyy-MM-dd HH:mm") + "\r\n"; meta += e.FullPath;
            previewMeta.Text = meta; previewText.Text = ""; try {
                if (!e.IsDir && AppsUi.IsImage(e.FullPath) && e.Size < 25 * 1024 * 1024) {
                    using (FileStream fs = new FileStream(e.FullPath, FileMode.Open,
                        FileAccess.Read, FileShare.ReadWrite))
                    using (Image loaded = Image.FromStream(fs))
                        SetPreviewImage(new Bitmap(loaded));
                } else {
                    SetPreviewImage(AppsUi.IconBitmap(e.FullPath, e.IsDir, e.IsDrive, 96)); if (e.IsDir) {
                        try {
                            int count = Directory.GetFileSystemEntries(e.FullPath).Length;
                            previewText.Text = count.ToString() +
                                (count == 1 ? " item inside." : " items inside.");
                        } catch { previewText.Text = "(contents cannot be read)"; }
                    } else if (AppsUi.IsText(e.FullPath) && e.Size < 2 * 1024 * 1024) {
                        using (StreamReader reader = new StreamReader(e.FullPath)) {
                            char[] buffer = new char[6000]; int read = reader.Read(buffer, 0, buffer.Length);
                            previewText.Text = new string(buffer, 0, read);
                        }
                    }
                }
            } catch {
                SetPreviewImage(AppsUi.GenericFileBitmap(96)); previewText.Text = "(preview unavailable)";
            }
        }
        void OpenSelected() {
            FinderEntry e = SelectedEntry(); if (e == null) return; if (e.IsDir) NavigateTo(e.FullPath, true);
            else {
                try { Shell.Launch(e.FullPath); }
                catch (Exception ex) {
                    MessageBox.Show(this, "Could not open this file.\r\n\r\n" + ex.Message,
                        "Finder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
        void CopySelectedPath() {
            FinderEntry e = SelectedEntry(); if (e == null) return; try { Clipboard.SetText(e.FullPath); }
            catch (Exception ex) {
                MessageBox.Show(this, "Could not copy the path.\r\n\r\n" + ex.Message,
                    "Finder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        bool IsValidName(string name) {
            if (string.IsNullOrEmpty(name)) return false; char[] bad = Path.GetInvalidFileNameChars();
            for (int i = 0; i < bad.Length; i++)
                if (name.IndexOf(bad[i]) >= 0) return false; return name != "." && name != "..";
        }
        void RenameSelected() {
            FinderEntry e = SelectedEntry(); if (e == null || e.IsDrive || isThisPc) return;
            string newName = AppsPromptDialog.Ask(this, "Rename",
                "New name for \"" + e.Name + "\":", e.Name); if (newName == null || newName == e.Name) return;
            if (!IsValidName(newName)) {
                MessageBox.Show(this, "That name contains characters Windows does not allow.",
                    "Rename", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
            }
            string dest = Path.Combine(currentPath, newName); if (File.Exists(dest) || Directory.Exists(dest)) {
                MessageBox.Show(this, "An item with that name already exists here.",
                    "Rename", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
            }
            try {
                if (e.IsDir) Directory.Move(e.FullPath, dest);
                else File.Move(e.FullPath, dest); RefreshKeepingSelection(); SelectByPath(dest);
            } catch (Exception ex) {
                MessageBox.Show(this, "Rename failed.\r\n\r\n" + ex.Message,
                    "Rename", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        void DeleteSelected() {
            FinderEntry e = SelectedEntry(); if (e == null || e.IsDrive) return;
            DialogResult answer = MessageBox.Show(this,
                "Delete \"" + e.Name + "\" permanently?\r\n" +
                "This does not use the Recycle Bin and cannot be undone.",
                "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning); if (answer != DialogResult.Yes) return;
            try {
                if (e.IsDir) Directory.Delete(e.FullPath, true);
                else File.Delete(e.FullPath); LoadEntries(); PopulateList(); UpdatePreview();
            } catch (Exception ex) {
                MessageBox.Show(this, "Delete failed.\r\n\r\n" + ex.Message,
                    "Delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        void NewFolder() {
            if (isThisPc || string.IsNullOrEmpty(currentPath)) return;
            string name = AppsPromptDialog.Ask(this, "New Folder",
                "Name for the new folder:", "Untitled Folder"); if (name == null) return; if (!IsValidName(name)) {
                MessageBox.Show(this, "That name contains characters Windows does not allow.",
                    "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
            }
            string dest = Path.Combine(currentPath, name); if (File.Exists(dest) || Directory.Exists(dest)) {
                MessageBox.Show(this, "An item with that name already exists here.",
                    "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
            }
            try {
                Directory.CreateDirectory(dest); RefreshKeepingSelection(); SelectByPath(dest);
            } catch (Exception ex) {
                MessageBox.Show(this, "Could not create the folder.\r\n\r\n" + ex.Message,
                    "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        void OnListMouseDown(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Right) return; ListViewHitTestInfo hit = list.HitTest(e.Location);
            if (hit.Item != null) {
                list.SelectedItems.Clear(); hit.Item.Selected = true;
            }
        }
        void OnListKeyDown(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) { OpenSelected(); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete) { DeleteSelected(); e.Handled = true; }
            else if (e.KeyCode == Keys.F5) { RefreshKeepingSelection(); e.Handled = true; }
            else if (e.KeyCode == Keys.Back) { GoBack(); e.Handled = true; }
            else if (e.KeyCode == Keys.F2) { RenameSelected(); e.Handled = true; }
        }
    }
    // ---------- Settings ----------
    public class SettingsForm : MacWindow {
        const string RunKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        const string RunValueName = "PersiMacDesktop"; Panel sidebar, page; string section = "Appearance";
        bool building; bool lastDark; string[] sections = new string[] { "Appearance", "Dock", "Menu Bar",
            "Notifications", "Startup", "About" }; public SettingsForm() : base("Settings", 880, 580) {
            MinimumSize = new Size(680, 440); sidebar = new Panel(); page = new Panel(); page.AutoScroll = true;
            Content.Controls.Add(sidebar); Content.Controls.Add(page);
            sidebar.Paint += delegate(object s, PaintEventArgs e) {
                using (Pen p = new Pen(Theme.Dark
                    ? Color.FromArgb(72, 72, 76) : Color.FromArgb(220, 220, 224)))
                    e.Graphics.DrawLine(p, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            }; Content.Resize += delegate { LayoutSettings(); }; lastDark = Theme.Dark; LayoutSettings();
            ShowSection(section); Activated += delegate {
                if (lastDark != Theme.Dark) Restyle();
            };
        }
        void LayoutSettings() {
            int w = Content.ClientSize.Width; int h = Content.ClientSize.Height; if (w < 100 || h < 100) return;
            sidebar.Bounds = new Rectangle(0, 0, 212, h); page.Bounds = new Rectangle(212, 0, w - 212, h);
            BuildSidebar();
        }
        void Restyle() {
            lastDark = Theme.Dark; Content.BackColor = Theme.Bg(); sidebar.BackColor = Theme.Panel();
            page.BackColor = Theme.Bg(); BuildSidebar(); ShowSection(section); sidebar.Invalidate();
        }
        void BuildSidebar() {
            if (sidebar == null) return; sidebar.BackColor = Theme.Panel(); AppsUi.DisposeChildren(sidebar);
            Label heading = AppsUi.MakeLabel("Settings", 13f, true, Theme.TextCol());
            heading.Bounds = new Rectangle(18, 16, sidebar.Width - 32, 26); sidebar.Controls.Add(heading);
            int y = 56; for (int i = 0; i < sections.Length; i++) {
                string name = sections[i]; bool selected = name == section; Button b = new Button();
                b.Text = "  " + name; b.TextAlign = ContentAlignment.MiddleLeft;
                b.Bounds = new Rectangle(10, y, Math.Max(60, sidebar.Width - 20), 36); b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0; b.BackColor = selected ? Theme.Accent() : Theme.Panel();
                b.ForeColor = selected ? Color.White : Theme.TextCol(); b.Font = Theme.F(10f, selected);
                b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false; string captured = name;
                b.Click += delegate { ShowSection(captured); }; sidebar.Controls.Add(b); AppsUi.RoundControl(b, 8);
                y += 42;
            }
        }
        int PageWidth() {
            return Math.Max(240, page.ClientSize.Width - 56);
        }
        int AddHeading(string text, int y) {
            Label l = AppsUi.MakeLabel(text, 16f, true, Theme.TextCol());
            l.Bounds = new Rectangle(28, y, PageWidth(), 32);
            l.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; page.Controls.Add(l);
            return y + 42;
        }
        int AddBody(string text, int y) {
            int charsPerLine = Math.Max(30, PageWidth() / 7); int lines = 1;
            string[] parts = text.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
                lines += Math.Max(0, (parts[i].Length - 1) / charsPerLine);
            Label l = AppsUi.MakeLabel(text, 9.5f, false, Theme.SubText());
            l.Bounds = new Rectangle(28, y, PageWidth(), lines * 19 + 8);
            l.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; page.Controls.Add(l);
            return y + lines * 19 + 16;
        }
        CheckBox AddCheck(string text, bool isChecked, int y) {
            CheckBox c = new CheckBox(); c.Text = text; c.Checked = isChecked;
            c.Bounds = new Rectangle(28, y, PageWidth(), 28);
            c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; c.ForeColor = Theme.TextCol();
            c.BackColor = Color.Transparent; c.Font = Theme.F(10f, false); c.Cursor = Cursors.Hand;
            page.Controls.Add(c); return c;
        }
        RadioButton AddRadio(string text, bool isChecked, int x, int y, int width) {
            RadioButton r = new RadioButton(); r.Text = text; r.Checked = isChecked;
            r.Bounds = new Rectangle(x, y, width, 30); r.ForeColor = Theme.TextCol();
            r.BackColor = Color.Transparent; r.Font = Theme.F(10f, false); r.Cursor = Cursors.Hand;
            page.Controls.Add(r); return r;
        }
        Button AddButton(string text, int x, int y, int width, bool accent, EventHandler onClick) {
            Button b = new Button(); b.Text = text; b.Bounds = new Rectangle(x, y, width, 34);
            AppsUi.StyleButton(b, accent); b.Click += onClick; page.Controls.Add(b); AppsUi.RoundControl(b, 8);
            return b;
        }
        void ShowSection(string name) {
            section = name; building = true; try {
                page.BackColor = Theme.Bg(); Content.BackColor = Theme.Bg(); AppsUi.DisposeChildren(page);
                BuildSidebar(); int y = 24; if (name == "Appearance") y = BuildAppearance(y);
                else if (name == "Dock") y = BuildDock(y);
                else if (name == "Menu Bar") y = BuildMenuBar(y);
                else if (name == "Notifications") y = BuildNotifications(y);
                else if (name == "Startup") y = BuildStartup(y);
                else y = BuildAbout(y); Label spacer = AppsUi.MakeLabel("", 9f, false, Theme.SubText());
                spacer.Bounds = new Rectangle(28, y + 12, 10, 10); page.Controls.Add(spacer);
            } finally { building = false; }
        }
        int BuildAppearance(int y) {
            y = AddHeading("Appearance", y);
            y = AddBody("Choose how Persi Mac Desktop looks. The change applies to the " +
                "menu bar, Dock and windows straight away.", y);
            RadioButton light = AddRadio("Light", !Theme.Dark, 28, y, 140);
            RadioButton dark = AddRadio("Dark", Theme.Dark, 180, y, 140); light.CheckedChanged += delegate {
                if (!building && light.Checked) ApplyAppearance(false);
            }; dark.CheckedChanged += delegate {
                if (!building && dark.Checked) ApplyAppearance(true);
            }; y += 44; y = AddBody("Current appearance: " + (Theme.Dark ? "Dark" : "Light") +
                ". This is saved and restored the next time the shell starts.", y); return y;
        }
        void ApplyAppearance(bool dark) {
            Theme.Dark = dark; SettingsStore.Set("dark", dark ? "1" : "0"); SettingsStore.Save();
            Shell.ApplyTheme();
            // Rebuild after this click finishes, not inside the radio event.
            BeginInvoke((MethodInvoker)delegate { Restyle(); });
        }
        int BuildDock(int y) {
            y = AddHeading("Dock", y); y = AddBody("Position on screen:", y);
            string pos = SettingsStore.Get("dockPos", "Bottom");
            string[] names = new string[] { "Bottom", "Left", "Right" }; for (int i = 0; i < names.Length; i++) {
                string captured = names[i]; RadioButton r = AddRadio(captured,
                    string.Equals(pos, captured, StringComparison.OrdinalIgnoreCase),
                    28 + i * 130, y, 122); r.CheckedChanged += delegate {
                    if (building || !r.Checked) return; SettingsStore.Set("dockPos", captured);
                    SettingsStore.Save(); Shell.ApplyTheme();   // shell re-lays-out the Dock
                };
            }
            y += 46; CheckBox autoHide = AddCheck("Automatically hide and show the Dock",
                AppsUi.GetFlag("dockAutoHide", false), y); autoHide.CheckedChanged += delegate {
                if (!building) AppsUi.SetFlag("dockAutoHide", autoHide.Checked);
            }; y += 38; CheckBox magnify = AddCheck("Magnification",
                AppsUi.GetFlag("dockMagnify", true), y); magnify.CheckedChanged += delegate {
                if (!building) AppsUi.SetFlag("dockMagnify", magnify.Checked);
            }; y += 46; y = AddBody("With auto-hide on, move the pointer to the Dock edge of the " +
                "screen to bring it back.", y); return y;
        }
        int BuildMenuBar(int y) {
            y = AddHeading("Menu Bar", y); CheckBox seconds = AddCheck("Show seconds in the clock",
                AppsUi.GetFlag("clockSeconds", false), y); seconds.CheckedChanged += delegate {
                if (building) return; AppsUi.SetFlag("clockSeconds", seconds.Checked);
                Shell.ApplyTheme();   // refreshes the menu bar
            }; y += 46; y = AddBody("The menu bar shows the active app name on the left and the " +
                "date and time on the right, like macOS.", y); return y;
        }
        int BuildNotifications(int y) {
            y = AddHeading("Notifications", y); CheckBox dnd = AddCheck("Do Not Disturb",
                AppsUi.GetFlag("dnd", false), y); dnd.CheckedChanged += delegate {
                if (!building) AppsUi.SetFlag("dnd", dnd.Checked);
            }; y += 46; y = AddBody("When Do Not Disturb is on, notification banners are kept " +
                "quiet. They are still listed in Notification Center.", y);
            AddButton("Send Test Notification", 28, y, 210, true, delegate {
                Shell.Notify("Persi Mac Desktop", "Notifications are working.");
            }); y += 48; if (AppsUi.GetFlag("dnd", false))
                y = AddBody("Do Not Disturb is on, so the test banner will not appear.", y); return y;
        }
        bool IsStartupEnabled() {
            try {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false)) {
                    if (key == null) return false; string value = key.GetValue(RunValueName) as string;
                    if (string.IsNullOrEmpty(value)) return false; return value.IndexOf(Application.ExecutablePath,
                        StringComparison.OrdinalIgnoreCase) >= 0;
                }
            } catch { return false; }
        }
        bool SetStartupEnabled(bool enable) {
            try {
                if (enable) {
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath)) {
                        if (key == null) return false;
                        key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
                    }
                } else {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true)) {
                        if (key != null) key.DeleteValue(RunValueName, false);
                    }
                }
                return true;
            } catch (Exception ex) {
                MessageBox.Show(this, "Could not update the startup setting.\r\n\r\n" + ex.Message,
                    "Startup", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false;
            }
        }
        int BuildStartup(int y) {
            y = AddHeading("Startup", y);
            CheckBox startup = AddCheck("Open Persi Mac Desktop when I sign in to Windows",
                IsStartupEnabled(), y); startup.CheckedChanged += delegate {
                if (building) return; bool wanted = startup.Checked; if (SetStartupEnabled(wanted)) {
                    AppsUi.SetFlag("startupEnabled", wanted);
                } else {
                    BeginInvoke((MethodInvoker)delegate { ShowSection("Startup"); });
                }
            }; y += 46; y = AddBody("This adds one entry under your own Windows account " +
                "(HKCU Run key). No administrator rights are needed, and turning it " +
                "off removes the entry again.", y); y = AddBody("Program: " + Application.ExecutablePath, y);
            return y;
        }
        int BuildAbout(int y) {
            y = AddHeading("About", y); y = AddBody("Persi Mac Desktop\r\nVersion " + Application.ProductVersion +
                "\r\nA macOS-inspired desktop shell for Windows, built with WinForms.", y);
            y = AddBody("Honest limits:\r\n" +
                "- This is not macOS and is not affiliated with Apple.\r\n" +
                "- Windows itself is still underneath: the taskbar, system tray, " +
                "sign-in screen and Windows settings stay Windows.\r\n" +
                "- Finder works on your real Windows files. Deleting in Finder is " +
                "permanent and does not use the Recycle Bin.\r\n" +
                "- Some shell behaviour depends on Windows permissions and on other " +
                "apps, so it cannot match macOS exactly.", y);
            AddButton("Open Finder", 28, y, 150, false, delegate {
                Shell.OpenFinder(Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile));
            }); AddButton("Show Launchpad", 190, y, 170, false, delegate {
                Shell.ShowLaunchpad();
            }); AddButton("Show Spotlight", 372, y, 170, false, delegate {
                Shell.ShowSpotlight();
            }); y += 48; return y;
        }
    }
    // ---------- Desktop ----------
    internal class DesktopIconItem {
        public string FullPath; public string Name; public bool IsDir; public Image IconImage; public int X;
        public int Y; public bool Selected; public Rectangle Bounds {
            get { return new Rectangle(X, Y, 96, 104); }
        }
    }
    // Painted wallpaper plus desktop icons. Icons are drawn, not child
    // controls, so the gradient shows through cleanly behind them.
    internal class DesktopCanvas : Panel {
        public List<DesktopIconItem> Icons = new List<DesktopIconItem>(); public int PaletteIndex;
        public const int PaletteCount = 5; public DesktopCanvas() {
            DoubleBuffered = true; ResizeRedraw = true; TabStop = true;
        }
        // Original abstract palettes in the spirit of recent macOS
        // wallpapers: top, bottom, then three translucent blob colours.
        static Color[] Palette(int index) {
            switch (((index % PaletteCount) + PaletteCount) % PaletteCount) {
                case 1:
                    return new Color[] { Color.FromArgb(24, 48, 96), Color.FromArgb(96, 44, 128),
                        Color.FromArgb(64, 170, 255), Color.FromArgb(190, 90, 220),
                        Color.FromArgb(255, 140, 170) };
                case 2:
                    return new Color[] { Color.FromArgb(10, 70, 64), Color.FromArgb(18, 110, 92),
                        Color.FromArgb(90, 220, 180), Color.FromArgb(30, 160, 190),
                        Color.FromArgb(210, 240, 170) };
                case 3:
                    return new Color[] { Color.FromArgb(96, 36, 54), Color.FromArgb(190, 84, 52),
                        Color.FromArgb(255, 170, 90), Color.FromArgb(230, 90, 110),
                        Color.FromArgb(255, 214, 150) };
                case 4:
                    return new Color[] { Color.FromArgb(28, 28, 38), Color.FromArgb(58, 58, 74),
                        Color.FromArgb(120, 130, 170), Color.FromArgb(84, 92, 120),
                        Color.FromArgb(190, 198, 220) };
                default:
                    return new Color[] { Color.FromArgb(38, 74, 150), Color.FromArgb(112, 62, 160),
                        Color.FromArgb(92, 190, 255), Color.FromArgb(255, 150, 190),
                        Color.FromArgb(150, 120, 255) };
            }
        }
        public DesktopIconItem HitTest(Point point) {
            for (int i = Icons.Count - 1; i >= 0; i--)
                if (Icons[i].Bounds.Contains(point)) return Icons[i]; return null;
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e); Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = ClientRectangle; if (rect.Width < 2 || rect.Height < 2) return;
            Color[] pal = Palette(PaletteIndex);
            using (LinearGradientBrush grad = new LinearGradientBrush(rect, pal[0], pal[1], 55f))
                g.FillRectangle(grad, rect);
            // Soft overlapping colour fields.
            DrawBlob(g, pal[2], 110, rect.Width * 62 / 100, -rect.Height / 4,
                rect.Width * 3 / 5, rect.Height * 4 / 5);
            DrawBlob(g, pal[3], 95, -rect.Width / 5, rect.Height * 38 / 100,
                rect.Width * 3 / 5, rect.Height * 4 / 5);
            DrawBlob(g, pal[4], 80, rect.Width * 30 / 100, rect.Height * 55 / 100,
                rect.Width / 2, rect.Height * 3 / 5);
            // A lighter sweeping band across the lower half.
            using (GraphicsPath wave = new GraphicsPath()) {
                wave.AddBezier(new Point(-40, rect.Height * 72 / 100),
                    new Point(rect.Width / 3, rect.Height * 52 / 100),
                    new Point(rect.Width * 2 / 3, rect.Height * 92 / 100),
                    new Point(rect.Width + 40, rect.Height * 66 / 100)); wave.AddLine(new Point(rect.Width + 40, rect.Height + 40), new Point(-40, rect.Height + 40));
                wave.CloseFigure();
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(42, 255, 255, 255)))
                    g.FillPath(brush, wave);
            }
            // Gentle darkening at the bottom for icon-label contrast.
            Rectangle shade = new Rectangle(0, rect.Height * 3 / 4, rect.Width, rect.Height / 4 + 1);
            using (LinearGradientBrush grad = new LinearGradientBrush(shade,
                Color.FromArgb(0, 0, 0, 0), Color.FromArgb(90, 0, 0, 0), 90f))
                g.FillRectangle(grad, shade); for (int i = 0; i < Icons.Count; i++) DrawIcon(g, Icons[i]);
        }
        void DrawBlob(Graphics g, Color color, int alpha, int x, int y, int w, int h) {
            using (GraphicsPath path = new GraphicsPath()) {
                path.AddEllipse(x, y, Math.Max(10, w), Math.Max(10, h));
                using (PathGradientBrush brush = new PathGradientBrush(path)) {
                    brush.CenterColor = Color.FromArgb(alpha, color);
                    brush.SurroundColors = new Color[] { Color.FromArgb(0, color) }; g.FillPath(brush, path);
                }
            }
        }
        void DrawIcon(Graphics g, DesktopIconItem item) {
            Rectangle bounds = item.Bounds; if (item.Selected) {
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                    AppsUi.FillRounded(g, fill, bounds, 10);
                using (Pen pen = new Pen(Color.FromArgb(140, 255, 255, 255)))
                using (GraphicsPath p = AppsUi.RoundedPath(bounds, 10))
                    g.DrawPath(pen, p);
            }
            if (item.IconImage != null)
                g.DrawImage(item.IconImage, bounds.X + 24, bounds.Y + 8, 48, 48);
            RectangleF textRect = new RectangleF(bounds.X + 2, bounds.Y + 60, bounds.Width - 4, 40);
            using (StringFormat format = new StringFormat()) {
                format.Alignment = StringAlignment.Center; format.LineAlignment = StringAlignment.Near;
                format.Trimming = StringTrimming.EllipsisCharacter; using (Font font = Theme.F(9f, false)) {
                    RectangleF shadow = textRect; shadow.Offset(0, 1);
                    using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                        g.DrawString(item.Name, font, shadowBrush, shadow, format);
                    using (SolidBrush textBrush = new SolidBrush(Color.White))
                        g.DrawString(item.Name, font, textBrush, textRect, format);
                }
            }
        }
    }
    public class DesktopForm : MacWindow {
        DesktopCanvas canvas; ContextMenuStrip menu; ToolStripMenuItem miOpen; DesktopIconItem dragItem;
        Point dragOffset; Point downPoint; bool dragMoved; bool menuOpen;
        public DesktopForm() : base("Desktop", 1120, 720) {
            MinimumSize = new Size(760, 480); canvas = new DesktopCanvas(); canvas.Dock = DockStyle.Fill;
            int palette; if (!int.TryParse(SettingsStore.Get("desktopWallpaper", "0"), out palette))
                palette = 0; canvas.PaletteIndex = palette; Content.Controls.Add(canvas);
            menu = new ContextMenuStrip();
            miOpen = new ToolStripMenuItem("Open", null, delegate { OpenSelected(); }); menu.Items.Add(miOpen);
            menu.Items.Add(new ToolStripSeparator()); menu.Items.Add(new ToolStripMenuItem("Refresh", null,
                delegate { RefreshIcons(); })); menu.Items.Add(new ToolStripMenuItem("Change Wallpaper", null,
                delegate { ChangeWallpaper(); })); menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("New Folder on Desktop", null,
                delegate { NewFolderOnDesktop(); })); menu.Items.Add(new ToolStripMenuItem("Open Settings", null,
                delegate { Shell.OpenSettings(); })); menu.Opening += delegate {
                menuOpen = true; AppsUi.StyleMenu(menu); miOpen.Enabled = SelectedItem() != null;
            }; menu.Closed += delegate { menuOpen = false; }; canvas.ContextMenuStrip = menu;
            canvas.MouseDown += OnCanvasMouseDown; canvas.MouseMove += OnCanvasMouseMove;
            canvas.MouseUp += OnCanvasMouseUp; canvas.MouseDoubleClick += OnCanvasDoubleClick;
            canvas.KeyDown += OnCanvasKeyDown; canvas.Resize += delegate { ClampIcons(); canvas.Invalidate(); };
            RefreshIcons(); Activated += delegate {
                // Pick up files added on the real Desktop while away,
                // but never rebuild under an open menu or a drag.
                if (!menuOpen && dragItem == null) RefreshIcons();
            };
        }
        string DesktopPath() {
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }
        DesktopIconItem SelectedItem() {
            for (int i = 0; i < canvas.Icons.Count; i++)
                if (canvas.Icons[i].Selected) return canvas.Icons[i]; return null;
        }
        // Stored as name=x,y entries joined by ';' (name URL-escaped so
        // separators inside a file name cannot break the format).
        Dictionary<string, Point> LoadPositions() {
            Dictionary<string, Point> map = new Dictionary<string, Point>();
            string raw = SettingsStore.Get("desktopIcons", ""); if (string.IsNullOrEmpty(raw)) return map;
            string[] parts = raw.Split(';'); for (int i = 0; i < parts.Length; i++) {
                int eq = parts[i].LastIndexOf('='); if (eq <= 0) continue; string name;
                try { name = Uri.UnescapeDataString(parts[i].Substring(0, eq)); }
                catch { continue; }
                string[] coords = parts[i].Substring(eq + 1).Split(','); int x, y;
                if (coords.Length == 2 && int.TryParse(coords[0], out x) &&
                    int.TryParse(coords[1], out y))
                    map[name] = new Point(x, y);
            }
            return map;
        }
        void SavePositions() {
            List<string> parts = new List<string>(); for (int i = 0; i < canvas.Icons.Count; i++) {
                DesktopIconItem item = canvas.Icons[i]; parts.Add(Uri.EscapeDataString(item.Name) + "=" +
                    item.X.ToString() + "," + item.Y.ToString());
            }
            SettingsStore.Set("desktopIcons", string.Join(";", parts.ToArray())); SettingsStore.Save();
        }
        Point DefaultPosition(int index) {
            int width = Math.Max(canvas.Width, 760); int height = Math.Max(canvas.Height, 440);
            int rows = Math.Max(1, (height - 32) / 112); int col = index / rows; int row = index % rows;
            int x = width - 112 - col * 104;   // macOS-style, from top right
            if (x < 8) x = 8 + (col * 104) % Math.Max(104, width - 112); return new Point(x, 16 + row * 112);
        }
        void ClampIcons() {
            if (canvas.Width < 120 || canvas.Height < 140) return; for (int i = 0; i < canvas.Icons.Count; i++) {
                DesktopIconItem item = canvas.Icons[i]; item.X = Math.Max(0, Math.Min(item.X, canvas.Width - 96));
                item.Y = Math.Max(0, Math.Min(item.Y, canvas.Height - 104));
            }
        }
        void RefreshIcons() {
            string selectedName = null; DesktopIconItem sel = SelectedItem();
            if (sel != null) selectedName = sel.Name; for (int i = 0; i < canvas.Icons.Count; i++)
                if (canvas.Icons[i].IconImage != null) canvas.Icons[i].IconImage.Dispose(); canvas.Icons.Clear();
            Dictionary<string, Point> positions = LoadPositions(); List<string> paths = new List<string>(); try {
                string desktop = DesktopPath(); if (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop))
                    paths.AddRange(Directory.GetFileSystemEntries(desktop));
            } catch (Exception ex) {
                MessageBox.Show(this, "Could not read the Desktop folder.\r\n\r\n" + ex.Message,
                    "Desktop", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            paths.Sort(delegate(string a, string b) {
                bool aDir = Directory.Exists(a); bool bDir = Directory.Exists(b);
                if (aDir != bDir) return aDir ? -1 : 1;
                return string.Compare(Path.GetFileName(a), Path.GetFileName(b),
                    StringComparison.OrdinalIgnoreCase);
            }); int defaultIndex = 0; for (int i = 0; i < paths.Count; i++) {
                DesktopIconItem item = new DesktopIconItem(); item.FullPath = paths[i];
                item.Name = Path.GetFileName(paths[i]); item.IsDir = Directory.Exists(paths[i]);
                item.IconImage = AppsUi.IconBitmap(paths[i], item.IsDir, false, 48); Point pos;
                if (positions.TryGetValue(item.Name, out pos)) {
                    item.X = pos.X; item.Y = pos.Y;
                } else {
                    Point def = DefaultPosition(defaultIndex);
                    defaultIndex++; item.X = def.X; item.Y = def.Y;
                }
                item.Selected = selectedName != null && item.Name == selectedName; canvas.Icons.Add(item);
            }
            ClampIcons(); canvas.Invalidate();
        }
        void SelectOnly(DesktopIconItem item) {
            for (int i = 0; i < canvas.Icons.Count; i++)
                canvas.Icons[i].Selected = canvas.Icons[i] == item; canvas.Invalidate();
        }
        void OpenItem(DesktopIconItem item) {
            if (item == null) return; try {
                if (item.IsDir) Shell.OpenFinder(item.FullPath);
                else Shell.Launch(item.FullPath);
            } catch (Exception ex) {
                MessageBox.Show(this, "Could not open \"" + item.Name + "\".\r\n\r\n" + ex.Message,
                    "Desktop", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        void OpenSelected() { OpenItem(SelectedItem()); }
        void ChangeWallpaper() {
            canvas.PaletteIndex = (canvas.PaletteIndex + 1) % DesktopCanvas.PaletteCount;
            SettingsStore.Set("desktopWallpaper", canvas.PaletteIndex.ToString()); SettingsStore.Save();
            canvas.Invalidate();
        }
        void NewFolderOnDesktop() {
            string name = AppsPromptDialog.Ask(this, "New Folder",
                "Name for the new folder on the Desktop:", "Untitled Folder"); if (name == null) return;
            char[] bad = Path.GetInvalidFileNameChars(); for (int i = 0; i < bad.Length; i++) {
                if (name.IndexOf(bad[i]) >= 0 || name == "." || name == "..") {
                    MessageBox.Show(this,
                        "That name contains characters Windows does not allow.",
                        "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
                }
            }
            string dest = Path.Combine(DesktopPath(), name); if (File.Exists(dest) || Directory.Exists(dest)) {
                MessageBox.Show(this, "An item with that name already exists on the Desktop.",
                    "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
            }
            try {
                Directory.CreateDirectory(dest); RefreshIcons(); for (int i = 0; i < canvas.Icons.Count; i++)
                    if (canvas.Icons[i].Name == name) SelectOnly(canvas.Icons[i]);
            } catch (Exception ex) {
                MessageBox.Show(this, "Could not create the folder.\r\n\r\n" + ex.Message,
                    "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        void OnCanvasMouseDown(object sender, MouseEventArgs e) {
            canvas.Focus(); DesktopIconItem hit = canvas.HitTest(e.Location); SelectOnly(hit);
            if (e.Button == MouseButtons.Left && hit != null) {
                dragItem = hit; dragOffset = new Point(e.X - hit.X, e.Y - hit.Y); downPoint = e.Location;
                dragMoved = false;
            }
        }
        void OnCanvasMouseMove(object sender, MouseEventArgs e) {
            if (dragItem == null || e.Button != MouseButtons.Left) return; if (!dragMoved &&
                Math.Abs(e.X - downPoint.X) + Math.Abs(e.Y - downPoint.Y) < 5) return; dragMoved = true;
            dragItem.X = Math.Max(0, Math.Min(e.X - dragOffset.X, canvas.Width - 96));
            dragItem.Y = Math.Max(0, Math.Min(e.Y - dragOffset.Y, canvas.Height - 104)); canvas.Invalidate();
        }
        void OnCanvasMouseUp(object sender, MouseEventArgs e) {
            if (dragItem != null && dragMoved) SavePositions(); dragItem = null; dragMoved = false;
        }
        void OnCanvasDoubleClick(object sender, MouseEventArgs e) {
            DesktopIconItem hit = canvas.HitTest(e.Location); if (hit != null) {
                SelectOnly(hit); OpenItem(hit);
            }
        }
        void OnCanvasKeyDown(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.F5) { RefreshIcons(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { OpenSelected(); e.Handled = true; }
        }
    }
}
