using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    /// <summary>앱 한 줄 (아이콘 · 이름 · 버전 · 설명 · 성격 칩 + 오른쪽 버튼)</summary>
    sealed class AppRow : Panel
    {
        readonly AppEntry _a;
        readonly Image _icon;
        public readonly FlowLayoutPanel Buttons;
        public readonly string Mode;   // list · tile · grid
        public AppRow(AppEntry a, string mode = "list")
        {
            _a = a; _icon = Catalog.Icon(a); Mode = mode;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            var t = T.Cur;
            BackColor = t.Surface;
            if (mode == "list")
            {
                Height = T.Fh(104); MinimumSize = new Size(0, Height);
                Margin = new Padding(0, 0, 0, T.Dpi(10));
                Padding = new Padding(0, T.Dpi(30), T.Dpi(16), T.Dpi(30));
                Buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = Color.Transparent, FlowDirection = FlowDirection.LeftToRight };
                Tag = "full";
            }
            else
            {
                Size = mode == "tile" ? new Size(T.Dpi(380), T.Fh(158)) : new Size(T.Dpi(200), T.Fh(262));
                _baseH = Height;
                Margin = new Padding(0, 0, T.Dpi(12), T.Dpi(12));
                Buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent, FlowDirection = FlowDirection.LeftToRight };
                Buttons.SizeChanged += (s, e) => PlaceButtons();
            }
            Controls.Add(Buttons);
        }
        readonly int _baseH;
        /// <summary>설명 글을 가리지 않고 버튼을 다 놓으려면 필요한 높이 (버튼이 두 줄로 넘어가면 커짐)</summary>
        public int Needed { get; private set; }
        void PlaceButtons()
        {
            if (Mode == "list") return;
            int pad = T.Dpi(14);
            Buttons.MaximumSize = new Size(Math.Max(T.Dpi(60), Width - pad * 2 + T.Dpi(6)), 0);
            // 설명 글 아래 끝 (PaintCard 와 같은 계산) → 버튼은 그 아래부터. 예전엔 높이가 고정이라 버튼이 두 줄이면 설명을 덮었다
            var t = T.Cur;
            int textBottom = Mode == "tile" ? T.Dpi(16) + T.Dpi(48) + T.Dpi(10) + t.Small.Height * 2
                                            : T.Dpi(18) + T.Dpi(64) + T.Dpi(14) + T.Fh(46) + t.Small.Height * 2;
            Needed = Math.Max(_baseH, textBottom + T.Dpi(10) + Buttons.Height + pad - T.Dpi(6));
            // 같은 줄(같은 묶음)의 카드는 높이를 맞춘다
            int h = Needed;
            if (Parent != null) foreach (Control c in Parent.Controls) if (c is AppRow r && r.Mode == Mode) h = Math.Max(h, r.Needed);
            if (Height != h) { Height = h; return; }   // OnSizeChanged 에서 다시 놓음
            int x = Mode == "grid" ? Math.Max(pad, (Width - Buttons.Width + T.Dpi(6)) / 2) : pad;
            Buttons.Location = new Point(x, Height - Buttons.Height - pad + T.Dpi(6));
            if (Parent != null) foreach (Control c in Parent.Controls) if (c is AppRow r && r != this && r.Mode == Mode && r.Height != h) r.Height = h;
        }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (Buttons != null) PlaceButtons(); }
        protected override void Dispose(bool d) { if (d) _icon?.Dispose(); base.Dispose(d); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var t = T.Cur; var g = e.Graphics;
            Theme.HQ(g);
            using (var b = new SolidBrush(T.BackOf(Parent))) g.FillRectangle(b, ClientRectangle);
            using (var p = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), t.CardRadius))
            { using (var b = new SolidBrush(t.Surface)) g.FillPath(b, p); using (var pen = new Pen(t.Border)) g.DrawPath(pen, p); }
            if (Mode != "list") { PaintCard(g); return; }
            int s = T.Dpi(56), x = T.Dpi(18), y = (Height - s) / 2;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(_icon, x, y, s, s);
            int tx = x + s + T.Dpi(16), right = Buttons.Left - T.Dpi(12);
            var a = _a;
            string ver = VerText(a);
            int ty = T.Dpi(14);
            TextRenderer.DrawText(g, a.Name, t.CardTitle, new Point(tx, ty), t.Text, TextFormatFlags.NoPadding);
            int nw = TextRenderer.MeasureText(g, a.Name, t.CardTitle, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, I18n.T(ver), t.Small, new Point(tx + nw + T.Dpi(10), ty + T.Dpi(4)), VerColor(a), TextFormatFlags.NoPadding);
            PaintRest(g, tx, ty, right);
        }

        static string VerText(AppEntry a)
        {
            string ver = a.Installed ? "v" + a.InstalledVersion : a.InstallType == "mobile" ? "Android 앱" : "설치 안 됨";
            if (a.HasUpdate) ver += "  →  v" + a.Latest.VerText + (a.Skipped ? " · 건너뜀" : "");
            else if (!a.Installed && a.Latest?.Ver != null) ver += " · 최신 v" + a.Latest.VerText;
            else if (a.Latest != null && a.Latest.Error != null && a.InstallType != "mobile") ver += " · " + (a.Latest.Error == "아직 릴리스가 없습니다" ? "출시 준비 중" : "확인 실패");
            if (a.Busy != null) ver = a.Busy;
            return ver;
        }
        static Color VerColor(AppEntry a) { var t = T.Cur; return a.Busy != null ? t.Accent : a.HasUpdate && !a.Skipped ? t.Warn : a.Installed ? t.Good : t.SubText; }

        /// <summary>타일 · 그리드 카드</summary>
        void PaintCard(Graphics g)
        {
            var t = T.Cur; var a = _a; int pad = T.Dpi(16);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            string ver = I18n.T(VerText(a));
            if (Mode == "tile")
            {
                int s = T.Dpi(48);
                g.DrawImage(_icon, pad, pad, s, s);
                int tx = pad + s + T.Dpi(14);
                TextRenderer.DrawText(g, a.Name, t.CardTitle, new Rectangle(tx, pad, Width - tx - pad, T.Fh(24)), t.Text, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, ver, t.Small, new Rectangle(tx, pad + T.Fh(26), Width - tx - pad, T.Fh(18)), VerColor(a), TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, I18n.T(a.DescText), t.Small, new Rectangle(pad, pad + s + T.Dpi(10), Width - pad * 2, t.Small.Height * 2), t.SubText, TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.TextBoxControl);
            }
            else
            {
                int s = T.Dpi(64), cy = T.Dpi(18);
                g.DrawImage(_icon, (Width - s) / 2, cy, s, s);
                var f = TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, a.Name, t.CardTitle, new Rectangle(T.Dpi(8), cy + s + T.Dpi(10), Width - T.Dpi(16), T.Fh(24)), t.Text, f);
                TextRenderer.DrawText(g, ver, t.Small, new Rectangle(T.Dpi(8), cy + s + T.Dpi(10) + T.Fh(26), Width - T.Dpi(16), T.Fh(18)), VerColor(a), f);
                TextRenderer.DrawText(g, I18n.T(a.DescText), t.Small, new Rectangle(pad, cy + s + T.Dpi(14) + T.Fh(46), Width - pad * 2, t.Small.Height * 2), t.SubText, f | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            }
        }

        void PaintRest(Graphics g, int tx, int ty, int right)
        {
            var t = T.Cur; var a = _a;
            TextRenderer.DrawText(g, I18n.T(a.DescText), t.Font, new Rectangle(tx, ty + T.Fh(26), Math.Max(10, right - tx), T.Fh(20)), t.SubText, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            // 성격 칩: 관리자 · 자동 실행 · 추가 테마 · CLI (켜진 것만)
            int cx = tx, cy = ty + T.Fh(52);
            foreach (int i in new[] { 0, 1, 6, 8, 2 })
            {
                if (!a.Flag(i)) continue;
                string label = (i == 2 ? "런처 실행" : Catalog.FlagNames[i]) + (a.FlagNote(i) != null ? " · " + a.FlagNote(i) : "");
                label = I18n.T(label);
                var sz = TextRenderer.MeasureText(g, label, t.Small, Size.Empty, TextFormatFlags.NoPadding);
                var r = new Rectangle(cx, cy, sz.Width + T.Dpi(14), T.Fh(20));
                if (r.Right > right) break;
                using (var p = Theme.RoundRect(r, r.Height / 2)) using (var b = new SolidBrush(Kit.Mix(t.Surface, a.Color, t.Dark ? 0.22 : 0.12))) g.FillPath(b, p);
                TextRenderer.DrawText(g, label, t.Small, r, t.Dark ? Kit.Mix(a.Color, Color.White, 0.45) : Kit.Mix(a.Color, Color.Black, 0.25), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                cx = r.Right + T.Dpi(6);
            }
        }
    }

    public sealed class MainForm : KitForm
    {
        static bool _startupDone;

        public MainForm() : base(1080, 720)
        {
            AddPage("apps", "앱", "", BuildApps);
            AddPage("links", "연결", "", BuildLinks);
            AddFillPage("updates", "업데이트 기록", "", BuildHistory);
            ExtraSettings = BuildLauncherSettings;
            AddSettingsPage();
            Catalog.Changed += CatalogSoon;
            FormClosed += (s, e) => { Catalog.Changed -= CatalogSoon; _catSoon?.Dispose(); };
            // 켜 둔 채로 다시 앞으로 가져오면: 10분이 지났으면 새 앱 · 새 버전을 다시 확인
            Activated += async (s, e) =>
            {
                if (!_startupDone || DateTime.UtcNow - Catalog.LastFetch < TimeSpan.FromMinutes(10)) return;
                await Catalog.FetchRemoteAsync();
                await Catalog.FetchReleasesAsync(false);
                OnCatalog();
            };
            if (StartMinimized) { StartMinimized = false; WindowState = FormWindowState.Minimized; }   // 로그인 때 '작업 표시줄로 내려 둔 채 시작'
            Shown += async (s, e) =>
            {
                // 첫 실행: 설정 마법사 (테마 · 언어를 바꿨으면 창을 다시 만들고, 새 창이 아래 시작 작업을 이어 함)
                if (FirstRun.Pending)
                {
                    FirstRun.Pending = false;
                    if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                    if (FirstRun.Run(this)) { Kit.RequestRebuild(); return; }
                }
                if (_startupDone) { if (FirstRun.HasWork) await AfterWizard(); return; }
                _startupDone = true;
                Prewarm.Start();   // 🧪 앱 미리 읽기 (꺼져 있으면 아무것도 안 함)
                await Catalog.FetchRemoteAsync();
                await Catalog.FetchReleasesAsync(false);
                if (Kit.GetBool("apps.autoupdate", false) && !IsDisposed) { var ups = Catalog.Apps.Where(a => a.WantsUpdate).ToList(); if (ups.Count > 0) await Do(ups, "update"); }
                if (FirstRun.HasWork && !IsDisposed) await AfterWizard();
            };
        }

        public static bool StartMinimized;

        /// <summary>마법사에서 고른 앱 설치 · 목록 파일로 설치 (한 번만)</summary>
        async Task AfterWizard()
        {
            var ids = FirstRun.InstallIds.ToList(); bool imp = FirstRun.WantImport;
            FirstRun.InstallIds.Clear(); FirstRun.WantImport = false;
            if (ids.Count > 0)
            {
                if (Catalog.Apps.Any(a => ids.Contains(a.Id) && a.Latest == null)) await Catalog.FetchReleasesAsync(false);
                if (IsDisposed) return;
                var pick = Catalog.Apps.Where(a => ids.Contains(a.Id) && !a.Installed && a.Released).ToList();
                var skipped = Catalog.Apps.Where(a => ids.Contains(a.Id) && !a.Installed && !a.Released).Select(a => a.Name).ToList();
                if (pick.Count > 0) await Do(pick, "install");
                if (skipped.Count > 0 && !IsDisposed) Dialogs.Info(this, I18n.F("받을 수 있는 릴리스가 없어 건너뛰었습니다: {0}", string.Join(", ", skipped)));
            }
            if (imp && !IsDisposed) await ImportList();
        }

        /// <summary>설정 › '처음 설정 다시…'</summary>
        async Task ReopenWizard()
        {
            bool beta = Labs.On(Labs.Beta), pre = Labs.On(Labs.Prewarm);
            if (FirstRun.Run(this)) { Kit.RequestRebuild(); return; }   // 새 창의 Shown 이 고른 앱 설치를 이어 함
            if (Labs.On(Labs.Prewarm) && !pre) Prewarm.Start();
            if (Labs.On(Labs.Beta) != beta) await Catalog.FetchReleasesAsync(true);
            OnCatalog();
            if (Page == "settings") RefreshKeepScroll();
            if (FirstRun.HasWork) await AfterWizard();
        }

        System.Windows.Forms.Timer _catSoon; string _catKey;
        /// <summary>목록 · 아이콘 · 새 버전 정보가 잇달아 들어올 때 (처음 켰을 때 등): 모아서 한 번만, 보이는 것이 달라졌을 때만 다시 그림</summary>
        void CatalogSoon()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(CatalogSoon)); } catch { } return; }
            if (_catSoon == null)
            {
                _catSoon = new System.Windows.Forms.Timer { Interval = 400 };
                _catSoon.Tick += (s, e) => { _catSoon.Stop(); if (!IsDisposed && CatalogKey() != _catKey) OnCatalog(); };
            }
            _catSoon.Stop(); _catSoon.Start();
        }
        static string CatalogKey()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var a in Catalog.Apps)
                sb.Append(a.Id).Append('|').Append(a.Name).Append('|').Append(a.DescText).Append('|').Append(a.Group).Append('|').Append(a.Site).Append('|').Append(a.Installed).Append('|').Append(a.InstalledVersion)
                  .Append('|').Append(a.Latest?.VerText).Append('|').Append(a.Latest?.Error).Append('|').Append(a.LatestAssetUrl).Append('|').Append(a.LatestAssetSize).Append('|').Append(a.Busy).Append('|').Append(a.WantsUpdate).Append('\n');
            return sb.Append(Catalog.IconStamp).Append('|').Append(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Catalog.Apps)).ToString();   // 목록이 새 객체면 단추가 옛 항목을 붙들지 않게 다시 그림
        }

        void OnCatalog()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(OnCatalog)); } catch { } return; }
            _catKey = CatalogKey();
            if (Page == "apps" || Page == "links") RefreshKeepScroll();
            int n = Catalog.Apps.Count(a => a.WantsUpdate);
            Nav.Items.First(i => i.Key == "apps").Text = n > 0 ? "앱 (" + n + ")" : "앱";
            Nav.Invalidate();
        }

        void RefreshKeepScroll()
        {
            var host = Content.Controls.Count > 0 ? Content.Controls[0] as Panel : null;
            var pos = host?.AutoScrollPosition ?? Point.Empty;
            bool typing = _search != null && !_search.IsDisposed && _search.Box.Focused;
            RefreshPage();
            if (Content.Controls.Count > 0 && Content.Controls[0] is Panel h) h.AutoScrollPosition = new Point(-pos.X, -pos.Y);
            if (typing && Page == "apps" && _search != null && !_search.IsDisposed) { _search.Box.Focus(); _search.Box.SelectionStart = _search.Box.TextLength; }
        }

        // ── 앱 ──
        void BuildApps(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "Now 시리즈", "설치 · 업데이트 · 관리를 한곳에서. 앱마다 할 수 있는 일(실행 · 관리 · 업데이트)은 앱의 성격에 따라 다릅니다.");
            var ups = Catalog.Apps.Where(a => a.WantsUpdate).ToList();
            var all = new TButton(ups.Count > 0 ? "모두 업데이트 (" + ups.Count + ")" : "모두 최신", ups.Count > 0 ? BtnKind.Primary : BtnKind.Normal, "") { Enabled = ups.Count > 0 };
            all.Click += async (s, e) => await Do(ups, "update");
            var re = new TButton("새로 고침", BtnKind.Normal, "");
            re.Click += async (s, e) => { re.Enabled = false; Catalog.RefreshInstalled(); await Catalog.FetchReleasesAsync(true); };
            var view = new TSegment(ViewNames.Select(I18n.T).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(ViewIds, View)), Margin = new Padding(T.Dpi(18), 0, T.Dpi(8), 0) };
            view.SelectedIndexChanged += (s, e) => { if (view.SelectedIndex >= 0) { Kit.Set("view", ViewIds[view.SelectedIndex]); RefreshPage(); } };
            var sort = new TCombo(T.Dpi(190), SortNames.Select(x => (object)I18n.T(x)).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(SortIds, SortBy)) };
            sort.SelectedIndexChanged += (s, e) => { Kit.Set("sort", SortIds[sort.SelectedIndex]); RefreshPage(); };
            var purge = new TButton("완전 삭제…", BtnKind.Ghost, "");
            purge.Click += async (s, e) => await PurgeDialog(null);
            var bar = L.Row(all, re, view, sort, purge); bar.Margin = new Padding(0, 0, 0, T.Dpi(10));
            f.Controls.Add(bar);
            // 검색 (이름 · 설명 · 아이디). 줄을 숨기기만 해서 입력 중에 화면이 다시 만들어지지 않음 · Ctrl+F · Esc 로 지움
            _search = new TInput(360) { Margin = new Padding(0, 0, 0, T.Dpi(12)) };
            _search.Box.Text = _query;
            _search.Box.HandleCreated += (s, e) => SendMessage(_search.Box.Handle, 0x1501, (IntPtr)1, I18n.T("앱 검색 (이름 · 설명)  ·  Ctrl+F"));
            _search.Box.TextChanged += (s, e) => { _query = _search.Box.Text; ApplyFilter(); };
            _search.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && _search.Box.Text.Length > 0) { _search.Box.Text = ""; e.SuppressKeyPress = true; } };
            f.Controls.Add(_search);
            _groups.Clear();
            foreach (var grp in new[] { ("pc", "PC 프로그램"), ("mobile", "모바일") })
            {
                var apps = Sorted(Catalog.Apps.Where(a => a.Group == grp.Item1));
                if (apps.Count == 0) continue;
                var gl = new Label { Text = grp.Item2, AutoSize = true, Font = t.Bold, ForeColor = t.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(6), 0, T.Dpi(8)) };
                f.Controls.Add(gl);
                var members = new List<(AppEntry, AppRow)>();
                if (View == "list") { foreach (var a in apps) { var r = MakeRow(a); members.Add((a, r)); f.Controls.Add(r); } _groups.Add((gl, null, members)); continue; }
                // 타일 · 그리드: 폭에 맞춰 칸 수와 카드 폭을 정함
                var wrap = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(4)), Tag = "full" };
                foreach (var a in apps) { var r = MakeRow(a); members.Add((a, r)); wrap.Controls.Add(r); }
                _groups.Add((gl, wrap, members));
                int min = View == "tile" ? T.Dpi(340) : T.Dpi(190), gap = T.Dpi(12);
                wrap.SizeChanged += (s, e) =>
                {
                    int w = wrap.MaximumSize.Width > 0 ? wrap.MaximumSize.Width : wrap.Width;
                    int cols = Math.Max(1, (w + gap) / (min + gap)), cw = (w - gap * cols) / cols;
                    foreach (Control c in wrap.Controls) if (c.Width != cw) c.Width = cw;
                };
                f.Controls.Add(wrap);
            }
            _noMatch = L.Text("찾는 앱이 없습니다.", true, 600);
            f.Controls.Add(_noMatch);
            ApplyFilter();
        }

        // ── 검색 ──
        static string _query = "";
        TInput _search;
        Label _noMatch;
        readonly List<(Label label, Control wrap, List<(AppEntry a, AppRow row)> rows)> _groups = new List<(Label, Control, List<(AppEntry, AppRow)>)>();
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        static bool Match(AppEntry a, string q)
        {
            foreach (var w in q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!new[] { a.Name, a.Id, a.Desc, a.DescEn }.Any(x => x != null && x.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) return false;
            return true;
        }

        void ApplyFilter()
        {
            if (_noMatch == null || _noMatch.IsDisposed) return;
            string q = (_query ?? "").Trim();
            bool any = false;
            var host = _noMatch.Parent;
            host?.SuspendLayout();
            foreach (var (label, wrap, rows) in _groups)
            {
                bool g = false;
                foreach (var (a, r) in rows) { bool m = Match(a, q); if (r.Visible != m) r.Visible = m; g |= m; }
                if (label.Visible != g) label.Visible = g;
                if (wrap != null && wrap.Visible != g) wrap.Visible = g;
                any |= g;
            }
            _noMatch.Visible = !any;
            host?.ResumeLayout(true);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F) && Page == "apps" && _search != null && !_search.IsDisposed) { _search.Box.Focus(); _search.Box.SelectAll(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        internal static readonly string[] ViewIds = { "list", "tile", "grid" }, ViewNames = { "목록", "타일", "그리드" };
        internal static readonly string[] SortIds = { "installed", "notinstalled", "name", "released", "updates" };
        internal static readonly string[] SortNames = { "설치됨 먼저", "설치 안 됨 먼저", "이름 (가나다)", "최신 릴리스 순", "업데이트 있는 것 먼저" };
        internal static string View => Array.IndexOf(ViewIds, Kit.Get("view", "list")) >= 0 ? Kit.Get("view", "list") : "list";
        internal static string SortBy => Kit.Get("sort", "installed");
        static readonly StringComparer Ko = StringComparer.Create(new System.Globalization.CultureInfo("ko-KR"), true);
        /// <summary>정렬 (같으면 카탈로그 순서)</summary>
        static List<AppEntry> Sorted(IEnumerable<AppEntry> src)
        {
            var l = src.Select((a, i) => (a, i)).ToList();
            IEnumerable<(AppEntry a, int i)> q;
            switch (SortBy)
            {
                case "notinstalled": q = l.OrderBy(x => x.a.Installed).ThenBy(x => x.i); break;
                case "name": q = l.OrderBy(x => x.a.Name, Ko); break;
                case "released": q = l.OrderByDescending(x => x.a.Latest?.Published ?? DateTime.MinValue).ThenBy(x => x.i); break;
                case "updates": q = l.OrderByDescending(x => x.a.HasUpdate).ThenByDescending(x => x.a.Installed).ThenBy(x => x.i); break;
                default: q = l.OrderByDescending(x => x.a.Installed).ThenBy(x => x.i); break;
            }
            return q.Select(x => x.a).ToList();
        }

        AppRow MakeRow(AppEntry a)
        {
            var row = new AppRow(a, View);
            TButton B(string text, BtnKind k, string icon, Func<Task> act)
            {
                var b = new TButton(text, k, icon) { Margin = View == "list" ? new Padding(T.Dpi(6), 0, 0, 0) : new Padding(0, 0, T.Dpi(6), T.Dpi(6)), Enabled = a.Busy == null };
                b.Click += async (s, e) => await act();
                row.Buttons.Controls.Add(b);
                return b;
            }
            if (a.InstallType == "mobile")
            {
                B("웹사이트", BtnKind.Normal, "", () => { Kit.Open(a.Site ?? "https://kgy9948.github.io/" + a.Id + "/"); return Task.CompletedTask; });
                return row;
            }
            if (!a.Installed)
            {
                var ib = B(a.Released ? "설치" : "출시 준비 중", BtnKind.Primary, "", async () => await Do(new List<AppEntry> { a }, "install"));
                ib.Enabled = a.Released && a.Busy == null;
            }
            else
            {
                if (a.HasUpdate && a.CanUpdate)
                {
                    B("변경 내역", BtnKind.Ghost, "", () => { NotesDialog(a); return Task.CompletedTask; });
                    B("업데이트", a.Skipped ? BtnKind.Normal : BtnKind.Primary, "", async () => await Do(new List<AppEntry> { a }, "update"));
                }
                if (a.CanRun) B("실행", BtnKind.Normal, "", () =>
                {
                    Launcher.Run(a);
                    if (Labs.On(Labs.MinAfterRun)) WindowState = FormWindowState.Minimized;
                    return Task.CompletedTask;
                });
                if (a.CanManage)
                {
                    TButton mb = null;
                    mb = B("관리", BtnKind.Normal, "", () =>
                    {
                        var m = new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font };
                        m.Items.Add(I18n.T("재설치"), null, async (s, e) => await Do(new List<AppEntry> { a }, "reinstall")).Enabled = a.Released;
                        m.Items.Add(I18n.T("수정…"), null, (s, e) => ModifyDialog(a));
                        m.Items.Add(I18n.T("설치 폴더 열기"), null, (s, e) => Kit.Open(a.InstallDir));
                        m.Items.Add(I18n.T("변경 내역 보기…"), null, (s, e) => NotesDialog(a)).Enabled = a.Latest != null && a.Latest.Error == null;
                        if (a.HasUpdate && !a.Skipped) m.Items.Add(I18n.F("이 업데이트 건너뛰기 (v{0})", a.Latest.VerText), null, (s, e) => { Kit.Set("skip." + a.Id, a.Latest.VerText); OnCatalog(); });
                        if (a.Skipped) m.Items.Add(I18n.T("건너뛴 업데이트 다시 알리기"), null, (s, e) => { Kit.Set("skip." + a.Id, null); OnCatalog(); });
                        if (Labs.On(Labs.Rollback)) m.Items.Add(I18n.T("🧪 이전 버전 설치…"), null, async (s, e) => await RollbackDialog(a)).Enabled = a.Released;
                        if (Labs.On(Labs.Backup))
                        {
                            m.Items.Add(I18n.T("🧪 지금 설정 백업"), null, (s, e) => BackupNow(a)).Enabled = SettingsBackup.CanBackup(a);
                            m.Items.Add(I18n.T("🧪 설정 백업에서 복원…"), null, (s, e) => RestoreDialog(a)).Enabled = SettingsBackup.List(a).Count > 0;
                        }
                        m.Items.Add(new ToolStripSeparator());
                        m.Items.Add(I18n.T("제거"), null, async (s, e) => { if (Dialogs.Confirm(this, a.Name + " 을(를) 제거할까요?\n\n설정 파일은 남겨 둡니다 (다시 설치하면 그대로 이어집니다).", "제거", "취소", true)) await Do(new List<AppEntry> { a }, "uninstall"); });
                        m.Items.Add(I18n.T("완전 삭제 (설정 · 기록까지)…"), null, async (s, e) => await PurgeDialog(a));
                        m.Show(mb, new Point(0, mb.Height));
                        return Task.CompletedTask;
                    });
                }
                if (!a.CanRun && !a.CanManage && !a.HasUpdate) { var info = B("최신", BtnKind.Ghost, "", () => Task.CompletedTask); info.Enabled = false; }
            }
            return row;
        }

        /// <summary>설치 · 업데이트 · 재설치 · 제거 (여러 앱 한꺼번에, 관리자 권한은 한 번)</summary>
        /// <param name="scopes">op "import": 앱 아이디 → 모든 사용자로 설치할지 (가져온 목록 그대로, 설치 창 없이)</param>
        async Task Do(List<AppEntry> apps, string op, Dictionary<string, bool> scopes = null)
        {
            if (apps.Count == 0) return;
            var errors = new List<string>();
            var jobs = new List<(AppEntry a, Job j)>();
            bool ok = Dialogs.Progress(this, op == "uninstall" ? "제거" : op == "install" || op == "import" ? "설치" : op == "reinstall" ? "재설치" : "업데이트", async (progress, ct) =>
            {
                foreach (var a in apps) a.Busy = I18n.T(op == "uninstall" ? "제거 중…" : "받는 중…");
                // 🧪 업데이트 · 재설치 전에 설정 백업
                if ((op == "update" || op == "reinstall") && Labs.On(Labs.Backup))
                {
                    progress(0, "설정 백업 중…");
                    await Task.Run(() => { foreach (var a in apps.Where(x => x.Installed)) try { SettingsBackup.Make(a, "update"); } catch (Exception ex) { Kit.Log("설정 백업 실패 " + a.Name + ": " + ex.Message); } });
                }
                if (op == "uninstall")
                    foreach (var a in apps) { var j = Ops.UninstallJob(a); if (j != null) jobs.Add((a, j)); else errors.Add(a.Name + ": 제거 방법을 찾지 못했습니다"); }
                else
                {
                    var files = new string[apps.Count];
                    if (Labs.On(Labs.Parallel) && apps.Count > 1)
                    {
                        // 🧪 동시에 받기 (3개까지)
                        var part = new double[apps.Count];
                        using (var gate = new SemaphoreSlim(3))
                            await Task.WhenAll(apps.Select(async (a, k) =>
                            {
                                await gate.WaitAsync(ct);
                                try { files[k] = await Ops.DownloadAsync(a, (p, m) => { part[k] = p; progress(part.Sum() / apps.Count, m != null ? I18n.F("동시에 받는 중 ({0}개)…", apps.Count) : null); }, ct); }
                                finally { gate.Release(); }
                            }));
                    }
                    else
                        for (int k = 0; k < apps.Count; k++) { int kk = k; files[k] = await Ops.DownloadAsync(apps[k], (p, m) => progress((kk + p) / apps.Count * 0.8, m), ct); }
                    for (int k = 0; k < apps.Count; k++)
                    {
                        var a = apps[k];
                        bool? scope = scopes != null && scopes.TryGetValue(a.Id, out var sc) ? sc : (bool?)null;
                        jobs.Add((a, Ops.InstallJob(a, files[k], op == "install" && !a.Installed, scope)));
                    }
                }
                await Ops.RunJobsAsync(jobs.Select(x => x.j).ToList(), progress, ct);
            });
            foreach (var a in apps) a.Busy = null;
            var cancelled = jobs.Where(x => Ops.Cancelled(x.j)).Select(x => x.a).ToList();
            foreach (var (a, j) in jobs.Where(x => !Ops.Cancelled(x.j))) { string why = Ops.Explain(j.Code); if (why != null) errors.Add(a.Name + ": " + why + (string.IsNullOrEmpty(j.Output) ? "" : " — " + j.Output)); }
            History(op, apps, errors);
            Catalog.RefreshInstalled();
            OnCatalog();
            if (errors.Count > 0) Dialogs.Error(this, string.Join("\n", errors));
            else if (ok && cancelled.Count == apps.Count) Banner(null);
            else if (ok) Banner(I18n.T(string.Join(", ", apps.Except(cancelled).Select(a => a.Name)) + (op == "uninstall" ? " 제거를 마쳤습니다." : " 설치를 마쳤습니다.")), ("닫기", () => Banner(null), false));
        }

        /// <summary>완전 삭제: 고른 Now 앱(설치된 것 + 흔적만 남은 것)을 설정 · 기록 · 시작 프로그램 · 방화벽 · 드라이버 · 남은 폴더까지 지움.
        /// one 이 있으면 그 앱만, 없으면 목록에서 고름 (LauncherNow 자신도 마지막에 지울 수 있음)</summary>
        async Task PurgeDialog(AppEntry one)
        {
            var t = T.Cur;
            var cands = one != null ? new List<AppEntry> { one } : Catalog.Apps.Where(a => a.IsPc && (a.Installed || Ops.HasLeftovers(a))).ToList();
            var checks = new List<TCheck>();
            TCheck self = null;
            using (var dlg = new ThemedForm())
            {
                T.DpiScale = T.FormScale(dlg);
                dlg.Text = one != null ? one.Name + " 완전 삭제" : "Now 앱 완전 삭제"; dlg.ShowMinMax = false; dlg.StartPosition = FormStartPosition.CenterParent; dlg.ShowInTaskbar = false;
                int rows = Math.Min(Math.Max(cands.Count, 1), 9);
                dlg.ClientSize = new Size(T.Dpi(540), T.Dpi(232) + T.Fh(34) * (rows + (one == null ? 1 : 0)) + T.Dpi(T.Cur.TitleHeight));
                var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = t.Window, Padding = new Padding(T.Dpi(22), T.Dpi(14), T.Dpi(22), 0) };
                f.Controls.Add(L.Text("찌꺼기 없이 지웁니다: 프로그램 · 바로 가기 · 설정 · 기록 · Windows 시작 시 실행 · 방화벽 규칙 · 드라이버(DeckNow 가상 모니터) · 남은 폴더. 되돌릴 수 없습니다.", true, 490));
                var list = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = t.Window, Size = new Size(T.Dpi(490), T.Fh(34) * rows), Margin = new Padding(0, T.Dpi(10), 0, 0) };
                if (cands.Count == 0) list.Controls.Add(L.Text("지울 Now 앱이 없습니다 (설치된 앱 · 남은 설정 없음).", true, 470));
                foreach (var a in cands)
                {
                    string what = a.Installed ? "설치됨 v" + (a.InstalledVersion ?? "?") + (a.AllUsers ? " · 모든 사용자" : "") : "설정 · 기록만 남음";
                    var c = new TCheck(a.Name + "  —  " + what) { Checked = true, Margin = new Padding(0, T.Dpi(4), 0, T.Dpi(4)) };
                    checks.Add(c); list.Controls.Add(c);
                }
                f.Controls.Add(list);
                if (one == null)
                {
                    self = new TCheck("LauncherNow 도 지우기 (맨 마지막에 · 이 창이 닫힙니다)") { Checked = false, Margin = new Padding(0, T.Dpi(10), 0, T.Dpi(4)) };
                    f.Controls.Add(self);
                }
                var okb = new TButton("완전 삭제", BtnKind.Danger); var cancel = new TButton("취소");
                okb.Click += (s, e) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
                cancel.Click += (s, e) => dlg.Close();
                var bar = L.Row(okb, cancel); bar.Margin = new Padding(0, T.Dpi(14), 0, 0);
                f.Controls.Add(bar);
                dlg.Controls.Add(f);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            var apps = cands.Where((a, i) => checks[i].Checked).ToList();
            bool me = self?.Checked == true;
            if (apps.Count == 0 && !me) return;
            string names = string.Join(", ", apps.Select(a => a.Name).Concat(me ? new[] { "LauncherNow" } : new string[0]));
            if (!Dialogs.Confirm(this, names + " 을(를) 완전히 지울까요?\n\n설정 · 기록도 함께 지워져 되돌릴 수 없습니다.", "완전 삭제", "취소", true)) return;

            var errors = new List<string>();
            if (apps.Count > 0)
            {
                foreach (var a in apps) a.Busy = I18n.T("지우는 중…");
                Dialogs.Progress(this, "완전 삭제", async (progress, ct) =>
                {
                    // 🧪 완전 삭제 전에 설정 백업 (LauncherNow 데이터 폴더에 남음 → 다시 설치한 뒤 '설정 백업에서 복원')
                    if (Labs.On(Labs.Backup)) { progress(0, "설정 백업 중…"); await Task.Run(() => { foreach (var a in apps) try { SettingsBackup.Make(a, "purge"); } catch (Exception ex) { Kit.Log("설정 백업 실패 " + a.Name + ": " + ex.Message); } }); }
                    errors.AddRange(await Ops.PurgeAsync(apps, progress, ct));
                }, false);
                foreach (var a in apps) a.Busy = null;
                History("purge", apps, errors);
                OnCatalog();
            }
            if (me)
            {
                if (errors.Count > 0 && !Dialogs.Confirm(this, string.Join("\n", errors) + "\n\n그래도 LauncherNow 를 지울까요?", "지우기", "취소", true)) return;
                // 실험실이 바꾼 시스템 값부터 원래대로 (설치본은 제거 프로그램도 --labs-revert 를 부르지만 포터블은 여기서만)
                foreach (var e in Tune.RevertAll()) Kit.Log("되돌리기 실패: " + e);
                bool started = Ops.PurgeSelf();
                if (!started) Dialogs.Info(this, "LauncherNow 의 설정 · 기록을 지웁니다. 설치 등록이 없는 실행(포터블)이라 프로그램 폴더는 직접 지워 주세요:\n" + Kit.ExeDir);
                Application.Exit();
                return;
            }
            if (errors.Count > 0) Dialogs.Error(this, string.Join("\n", errors));
            else if (apps.Count > 0) Banner(I18n.T(string.Join(", ", apps.Select(a => a.Name)) + " 을(를) 완전히 지웠습니다."), ("닫기", () => Banner(null), false));
        }

        void ModifyDialog(AppEntry a)
        {
            var t = T.Cur;
            var items = new List<(string label, Func<bool?> get, Func<bool, Job> job, Action<bool> direct)>();
            bool all = a.AllUsers;
            items.Add(("바탕 화면 바로 가기", () => File.Exists(Ops.DesktopLink(a, false)) || File.Exists(Ops.DesktopLink(a, true)), null, on =>
            {
                string l = Ops.DesktopLink(a, false);
                if (on) Ops.MakeShortcut(l, a.ExePath, a.DescText); else { if (File.Exists(l)) File.Delete(l); }
            }));
            items.Add(("시작 메뉴 바로 가기", () => File.Exists(Ops.StartLink(a, all)) || File.Exists(Ops.StartLink(a, false)), null, on =>
            {
                string l = Ops.StartLink(a, false);
                if (on) Ops.MakeShortcut(l, a.ExePath, a.DescText); else foreach (var x in new[] { Ops.StartLink(a, false), Ops.StartLink(a, true) }) if (File.Exists(x)) { try { File.Delete(x); } catch { } }
            }));
            if (!a.Flag(1) && a.InstallType == "setup" && File.Exists(a.ExePath))
                items.Add(("Windows 에 로그인하면 자동 실행", () => Ops.AutoRun(a), null, on => Ops.SetAutoRun(a, on)));
            if (a.Flag(8) && a.Cli != null && File.Exists(a.CliPath))
                items.Add(("명령줄에서 쓰기 (PATH 등록: " + a.Cli + ")", () => Ops.PathHas(a.AllUsers, a.InstallDir), on => new Job { Exe = "internal:" + (on ? "path-add" : "path-remove"), Args = a.InstallDir, Label = "PATH", Elevate = a.AllUsers && !Kit.IsAdmin }, a.AllUsers ? (Action<bool>)null : on => Ops.PathEdit(false, a.InstallDir, on)));
            foreach (var m in a.Modify) { var mm = m; items.Add((m.Label, () => Ops.ModifyState(a, mm), on => Ops.ModifyJob(a, mm, on), null)); }

            var states = items.Select(x => { try { return x.get(); } catch { return null; } }).ToList();
            var checks = new List<TCheck>();
            using (var dlg = new ThemedForm())
            {
                T.DpiScale = T.FormScale(dlg);
                dlg.Text = a.Name + " 수정"; dlg.ShowMinMax = false; dlg.StartPosition = FormStartPosition.CenterParent; dlg.ShowInTaskbar = false;
                dlg.ClientSize = new Size(T.Dpi(480), T.Dpi(140) + T.Fh(34) * items.Count + T.Dpi(T.Cur.TitleHeight));
                var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, BackColor = t.Window, Padding = new Padding(T.Dpi(22), T.Dpi(14), T.Dpi(22), 0) };
                f.Controls.Add(L.Text("설치된 " + a.Name + " 의 연동 · 바로 가기를 바꿉니다.", true, 420));
                for (int i = 0; i < items.Count; i++)
                {
                    var c = new TCheck(items[i].label) { Checked = states[i] == true, Enabled = states[i] != null, Margin = new Padding(0, T.Dpi(4), 0, T.Dpi(4)) };
                    checks.Add(c); f.Controls.Add(c);
                }
                var okb = new TButton("적용", BtnKind.Primary); var cancel = new TButton("취소");
                okb.Click += (s, e) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
                cancel.Click += (s, e) => dlg.Close();
                var bar = L.Row(okb, cancel); bar.Margin = new Padding(0, T.Dpi(12), 0, 0);
                f.Controls.Add(bar);
                dlg.Controls.Add(f);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            var jobs = new List<Job>(); var errs = new List<string>();
            for (int i = 0; i < items.Count; i++)
            {
                bool want = checks[i].Checked;
                if (states[i] == null || states[i] == want) continue;
                try
                {
                    if (items[i].direct != null) items[i].direct(want);
                    else jobs.Add(items[i].job(want));
                }
                catch (Exception ex) { errs.Add(items[i].label + ": " + ex.Message); }
            }
            if (jobs.Count > 0)
            {
                Dialogs.Progress(this, a.Name + " 수정", async (p, ct) => await Ops.RunJobsAsync(jobs, p, ct), false);
                foreach (var j in jobs) { string why = Ops.Explain(j.Code); if (why != null) errs.Add(j.Label + ": " + why); }
            }
            if (errs.Count > 0) Dialogs.Error(this, string.Join("\n", errs));
        }

        // ── 기록 ──
        static string HistPath => Path.Combine(Kit.DataDir, "history.txt");
        void History(string op, List<AppEntry> apps, List<string> errors)
        {
            try
            {
                string o = op == "install" || op == "import" ? "설치" : op == "update" ? "업데이트" : op == "reinstall" ? "재설치" : op == "purge" ? "완전 삭제" : op == "rollback" ? "이전 버전" : "제거";
                foreach (var a in apps)
                {
                    string err = errors.FirstOrDefault(e => e.StartsWith(a.Name + ":"));
                    File.AppendAllText(HistPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\t" + a.Name + "\t" + o + "\t" + (op == "uninstall" || op == "purge" ? a.InstalledVersion : a.Latest?.VerText) + "\t" + (err == null ? "성공" : "실패 · " + err.Substring(a.Name.Length + 1).Trim()) + Environment.NewLine);
                }
            }
            catch { }
        }

        Control BuildHistory()
        {
            var t = T.Cur;
            var p = new Panel { BackColor = t.Window, Padding = new Padding(T.Dpi(28), T.Dpi(20), T.Dpi(20), T.Dpi(16)) };
            var list = new TList { Dock = DockStyle.Fill };
            list.Col("시간", 140).Col("앱", 120).Col("작업", 90).Col("버전", 90).Col("결과", 360);
            list.SetRowHeight(30);
            var rows = new List<TRow>();
            try { if (File.Exists(HistPath)) foreach (var l in File.ReadAllLines(HistPath).Reverse().Take(2000)) { var c = l.Split('\t'); if (c.Length >= 5) rows.Add(new TRow(null, c) { Fore = c[4].StartsWith("실패") ? t.Danger : (Color?)null }); } } catch { }
            list.SetRows(rows);
            var head = new Panel { Dock = DockStyle.Top, Height = T.Fh(64), BackColor = t.Window };
            var hf = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, BackColor = t.Window };
            Header(hf, "업데이트 기록", rows.Count == 0 ? "아직 기록이 없습니다." : "LauncherNow 로 한 설치 · 업데이트 · 제거 (최근 순)");
            head.Controls.Add(hf);
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = t.Border, Padding = new Padding(1) };
            frame.Controls.Add(list);
            p.Controls.Add(frame); p.Controls.Add(head);
            return p;
        }

        // ── 연결 ──
        void BuildLinks(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "앱 연결", "서로 연결되는 앱끼리 필요한 설정을 대신 해 줍니다.");
            foreach (var lk in Links.All())
            {
                var c = new TCard(lk.Title);
                (bool ok, string text) st;
                try { st = lk.Status(); } catch (Exception ex) { st = (false, ex.Message); }
                Full(c, L.Text(lk.Desc, true, 900));
                var stl = L.Color_((st.ok ? "● " : "○ ") + st.text, st.ok ? t.Good : t.SubText, true);
                Full(c, stl);
                var row = L.Row();
                foreach (var act in lk.Actions)
                {
                    var b = new TButton(act.Text, act.Primary ? BtnKind.Primary : BtnKind.Normal) { Margin = new Padding(0, T.Dpi(4), T.Dpi(6), 0) };
                    bool needInstalled = lk.Apps.All(id => Catalog.Apps.FirstOrDefault(x => x.Id == id)?.Installed == true);
                    b.Enabled = needInstalled;
                    var a2 = act;
                    b.Click += async (s, e) =>
                    {
                        b.Enabled = false;
                        string err = null;
                        try { err = await a2.Run(); } catch (Exception ex) { err = ex.Message; }
                        if (IsDisposed) return;
                        if (err != null && a2.Text.Contains("확인")) Dialogs.Info(this, err);
                        else if (err != null) Dialogs.Error(this, err);
                        RefreshKeepScroll();
                    };
                    row.Controls.Add(b);
                }
                Full(c, row);
                f.Controls.Add(c);
            }
        }

        // ── 런처 설정 ──
        void BuildLauncherSettings(FlowLayoutPanel f)
        {
            // 시작 · 처음 설정
            var st = new TCard("시작");
            bool on = Startup.On;
            var run = new TCheck("Windows 에 로그인하면 LauncherNow 실행") { Checked = on };
            var min = new TCheck("작업 표시줄로 내려 둔 채 시작") { Checked = Startup.Minimized, Enabled = on };
            run.CheckedChanged += (s, e) =>
            {
                try { Startup.Set(run.Checked, run.Checked && min.Checked); } catch (Exception ex) { Dialogs.Error(this, ex.Message); }
                min.Enabled = run.Checked = Startup.On;
            };
            min.CheckedChanged += (s, e) => { if (Startup.On) try { Startup.Set(true, min.Checked); } catch (Exception ex) { Dialogs.Error(this, ex.Message); } };
            Full(st, run); Full(st, min);
            Full(st, Sub("이 사용자만 · 관리자 권한 필요 없음 (설치 프로그램의 '로그인하면 자동 실행'과 같은 설정)." + (Kit.Portable ? " " + I18n.T("포터블: 이 폴더의 exe 를 등록하므로 폴더를 옮기면 다시 켜 주세요.") : "")));
            var wiz = new TButton("처음 설정 다시…", BtnKind.Normal);
            wiz.Click += async (s, e) => await ReopenWizard();
            Full(st, L.Row(wiz, L.Text("테마 · 언어 · 시작 · 설치 위치 · 앱 고르기 · 실험실을 단계별로 다시 고릅니다.", true, 600)));
            f.Controls.Add(st);

            var c = new TCard("앱 설치 · 업데이트");
            var scope = new TSegment("모든 사용자 (Program Files)", "나만 (사용자 폴더)") { SelectedIndex = Ops.DefaultAllUsers ? 0 : 1 };
            scope.SelectedIndexChanged += (s, e) => Kit.Set("install.scope", scope.SelectedIndex == 0 ? "all" : "user");
            Row(c, "새로 설치할 위치", scope);
            Full(c, Sub("모든 사용자로 설치할 때만 관리자 권한(UAC)을 한 번 요청합니다. 여러 앱을 한꺼번에 업데이트해도 요청은 한 번입니다. 관리자 권한이 꼭 필요한 앱(StoraNow · MemNow · QSetNow · ServerNow)은 어느 쪽이든 실행할 때 권한을 요청합니다."));
            var au = new TCheck("LauncherNow 를 켤 때 업데이트가 있는 앱을 자동으로 업데이트") { Checked = Kit.GetBool("apps.autoupdate", false) };
            au.CheckedChanged += (s, e) => Kit.Set("apps.autoupdate", au.Checked);
            Full(c, au);
            Full(c, Sub("'이 업데이트 건너뛰기'를 고른 버전은 자동 업데이트 · 모두 업데이트에서 빠집니다 (앱의 '관리' 메뉴에서 다시 알리기)."));
            f.Controls.Add(c);

            // 앱 목록 옮기기 (새 PC · 다시 설치)
            var mv = new TCard("앱 목록 옮기기");
            Full(mv, Sub("설치한 Now 앱 목록을 파일로 저장해 두었다가, 새 PC 나 Windows 를 다시 설치한 뒤 한 번에 다시 설치합니다 (설정은 옮기지 않습니다). 명령줄: launchernow export · import"));
            var ex = new TButton("목록 내보내기…", BtnKind.Normal);
            ex.Click += (s, e) => ExportList();
            var im = new TButton("목록 가져와서 설치…", BtnKind.Normal) { Margin = new Padding(T.Dpi(6), 0, 0, 0) };
            im.Click += async (s, e) => await ImportList();
            Full(mv, L.Row(ex, im));
            f.Controls.Add(mv);

            // 실험실
            var t = T.Cur;
            var lab = new TCard("실험실");
            var warn = L.Text(Labs.Warning, false, 860); warn.ForeColor = t.Warn;
            Full(lab, warn);
            var checks = new List<TCheck>();
            foreach (var it in Labs.All)
            {
                var item = it;
                var cb = new TCheck(item.Name) { Checked = Labs.On(item.Id) };
                checks.Add(cb);
                cb.CheckedChanged += async (s, e) =>
                {
                    if (cb.Checked == Labs.On(item.Id)) return;
                    if (cb.Checked && item.Risk != null && !Dialogs.Confirm(this, I18n.T(item.Risk) + "\n\n" + I18n.T(Labs.Warning), "켜기", "취소", true, I18n.T(item.Name))) { cb.Checked = false; return; }
                    Labs.Set(item.Id, cb.Checked);
                    if (item.Id == Labs.Beta) { await Catalog.FetchReleasesAsync(true); OnCatalog(); }
                    if (item.Id == Labs.Prewarm && cb.Checked) Prewarm.Start();
                };
                Full(lab, L.Stack(cb, L.Text(item.Desc, true, 860)));
            }
            // 시스템 튜닝: 켤 때 경고(바꾸는 값 · 문제 · 되돌리는 법) → 원래 값 백업 → 바꾸기. 끄면 정확히 복원
            foreach (var tw in Tune.All)
            {
                var tweak = tw;
                var cb = new TCheck(tweak.Name) { Checked = Labs.On(tweak.Id) };
                checks.Add(cb);
                cb.CheckedChanged += (s, e) =>
                {
                    if (cb.Checked == Labs.On(tweak.Id)) return;
                    string err;
                    if (cb.Checked)
                    {
                        if (!TweakWarning(this, tweak)) { cb.Checked = false; return; }
                        err = Tune.Enable(tweak);
                    }
                    else err = Tune.Disable(tweak);
                    if (err != null) Dialogs.Error(this, I18n.T(tweak.Name) + "\n\n" + err);
                    cb.Checked = Labs.On(tweak.Id);
                };
                Full(lab, L.Stack(cb, L.Text(tweak.Desc, true, 860)));
            }
            var bf = new TButton("설정 백업 폴더 열기", BtnKind.Ghost);
            bf.Click += (s, e) => { Directory.CreateDirectory(SettingsBackup.Root); Kit.Open(SettingsBackup.Root); };
            var rv = new TButton("모두 되돌리기", BtnKind.Normal) { Margin = new Padding(T.Dpi(6), 0, 0, 0) };
            rv.Click += async (s, e) =>
            {
                if (!Dialogs.Confirm(this, I18n.T("모든 실험 기능을 끄고, 실험실이 바꾼 시스템 값을 바꾸기 전 값으로 되돌립니다. 계속할까요?"), "모두 되돌리기", "취소", true, I18n.T("실험실"))) return;
                bool beta = Labs.On(Labs.Beta);
                var errs = Tune.RevertAll();
                foreach (var c in checks) c.Checked = false;
                if (errs.Count > 0) Dialogs.Error(this, string.Join("\n", errs));
                else Banner(I18n.T("실험 기능을 모두 끄고 시스템 값을 원래대로 되돌렸습니다."), ("닫기", () => Banner(null), false));
                if (beta) { await Catalog.FetchReleasesAsync(true); OnCatalog(); }   // 사전 릴리스 빼고 다시
            };
            Full(lab, L.Row(bf, rv));
            Full(lab, Sub("⚠ 표시는 Windows 설정(이 사용자의 레지스트리)을 바꾸는 기능입니다. 켜기 전 값을 저장해 두었다가 끄거나 '모두 되돌리기' · LauncherNow 제거 때 정확히 되돌립니다. 명령줄: launchernow labs revert"));
            f.Controls.Add(lab);
        }

        /// <summary>시스템 튜닝 경고: 바꾸는 값 · 지금 값 · 생길 수 있는 문제 · 되돌리는 법 → '이해했고 켭니다'</summary>
        internal static bool TweakWarning(IWin32Window owner, Tweak tw)
        {
            string now; try { now = tw.Current; } catch (Exception ex) { now = ex.Message; }
            string text = I18n.T("이 기능은 Windows 설정을 바꿉니다.") + "\n\n"
                + I18n.T("바꾸는 값:") + "\n" + I18n.T(tw.What) + "\n\n"
                + I18n.T("지금 값 (켜기 전에 이 값을 저장해 둡니다):") + "\n" + now + "\n\n"
                + I18n.T("생길 수 있는 문제:") + "\n" + I18n.T(tw.Risk) + "\n\n"
                + I18n.T("되돌리는 법:") + "\n" + I18n.T(tw.Undo) + "\n" + I18n.T("설정 › 실험실 › '모두 되돌리기', LauncherNow 제거 때도 자동으로 되돌립니다 (포터블은 지우기 전에 '모두 되돌리기').");
            return Dialogs.Confirm(owner, text, "이해했고 켭니다", "취소", true, I18n.T(tw.Name));
        }

        // ── 변경 내역 ──
        void NotesDialog(AppEntry a)
        {
            string text = Notes.For(a);
            if (text == null) { Dialogs.Info(this, I18n.T("변경 내역을 아직 받지 못했습니다. '새로 고침' 뒤에 다시 보세요.")); return; }
            string head = a.HasUpdate ? I18n.F("{0}: v{1} → v{2}", a.Name, a.InstalledVersion, a.Latest.VerText) : a.Name + (a.Latest != null ? " v" + a.Latest.VerText : "");
            var t = T.Cur;
            string[] btns = a.HasUpdate && a.CanUpdate ? new[] { "업데이트", "닫기" } : new[] { "닫기" };
            int r = Dialogs.Custom(this, I18n.F("{0} 변경 내역", a.Name), head, btns, b =>
            {
                var tb = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, BorderStyle = BorderStyle.None,
                    BackColor = t.Input, ForeColor = t.InputText, Font = t.Font, Text = text,
                    Size = new Size(T.Dpi(600), T.Dpi(340)), Margin = new Padding(0, T.Dpi(4), 0, 0),
                };
                b.Body.Controls.Add(tb);
                b.Shown += (s, e) => { tb.SelectionStart = 0; tb.SelectionLength = 0; b.ActiveControl = null; };
            }, 660);
            if (r == 0 && btns.Length == 2) BeginInvoke(new Action(async () => await Do(new List<AppEntry> { a }, "update")));
        }

        // ── 앱 목록 내보내기 · 가져오기 ──
        void ExportList()
        {
            if (!Catalog.Apps.Any(a => a.IsPc && a.Installed)) { Dialogs.Info(this, I18n.T("설치한 Now 앱이 없습니다.")); return; }
            using (var d = new SaveFileDialog { Filter = "LauncherNow (*.json)|*.json", FileName = "NowApps-" + Environment.MachineName + "-" + DateTime.Now.ToString("yyyyMMdd") + ".json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, AppList.Export(), new System.Text.UTF8Encoding(false)); Banner(I18n.F("앱 목록을 저장했습니다: {0}", Path.GetFileName(d.FileName)), ("닫기", () => Banner(null), false)); }
                catch (Exception ex) { Dialogs.Error(this, ex.Message); }
            }
        }

        async Task ImportList()
        {
            List<(AppEntry a, bool allUsers)> list; List<string> unknown;
            using (var d = new OpenFileDialog { Filter = "LauncherNow (*.json)|*.json|*.*|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { list = AppList.Read(File.ReadAllText(d.FileName), out unknown); }
                catch (Exception ex) { Dialogs.Error(this, I18n.T("읽지 못했습니다: ") + ex.Message); return; }
            }
            var want = list.Where(x => !x.a.Installed && x.a.Released).ToList();
            string extra = (list.Count(x => x.a.Installed) > 0 ? "\n" + I18n.F("이미 설치됨: {0}", string.Join(", ", list.Where(x => x.a.Installed).Select(x => x.a.Name))) : "")
                         + (list.Count(x => !x.a.Installed && !x.a.Released) > 0 ? "\n" + I18n.F("받을 수 없음: {0}", string.Join(", ", list.Where(x => !x.a.Installed && !x.a.Released).Select(x => x.a.Name))) : "")
                         + (unknown.Count > 0 ? "\n" + I18n.F("모르는 앱: {0}", string.Join(", ", unknown)) : "");
            if (want.Count == 0) { Dialogs.Info(this, I18n.T("새로 설치할 앱이 없습니다.") + extra); return; }
            var checks = new List<TCheck>();
            int r = Dialogs.Custom(this, I18n.T("앱 목록 가져오기"), I18n.T("고른 앱을 목록에 적힌 위치(모든 사용자 · 나만)로 설치합니다. 모든 사용자용이 있으면 관리자 권한을 한 번 묻습니다.") + extra, new[] { "설치", "취소" }, b =>
            {
                foreach (var (a, all) in want)
                {
                    var c = new TCheck(a.Name + "  —  " + I18n.T(all ? "모든 사용자" : "나만") + (a.Latest != null ? " · v" + a.Latest.VerText : "")) { Checked = true, Margin = new Padding(0, T.Dpi(3), 0, T.Dpi(3)) };
                    checks.Add(c); b.Body.Controls.Add(c);
                }
            });
            if (r != 0) return;
            var pick = want.Where((x, i) => checks[i].Checked).ToList();
            if (pick.Count == 0) return;
            await Do(pick.Select(x => x.a).ToList(), "import", pick.ToDictionary(x => x.a.Id, x => x.allUsers));
        }

        // ── 🧪 이전 버전 ──
        async Task RollbackDialog(AppEntry a)
        {
            var older = Catalog.RecentReleases(a).Where(r => a.InstalledVer == null || r.Ver != a.InstalledVer)
                .Select(r => (r, asset: Catalog.AssetFor(a, r))).Where(x => x.asset != null).ToList();
            if (older.Count == 0) { Dialogs.Info(this, I18n.T("설치할 수 있는 다른 버전을 찾지 못했습니다 (사이트의 최근 릴리스 목록 기준). '새로 고침' 뒤에 다시 해 보세요.")); return; }
            int i = Dialogs.Pick(this, I18n.F("{0} 의 어느 버전을 설치할까요? (지금 v{1})", a.Name, a.InstalledVersion ?? "?"),
                older.Select(x => "v" + x.r.VerText + (x.r.Published > DateTime.MinValue ? "  ·  " + x.r.Published.ToLocalTime().ToString("yyyy-MM-dd") : "") + (a.InstalledVer != null && x.r.Ver < a.InstalledVer ? "  ·  " + I18n.T("이전 버전") : "")).ToList(), 0, I18n.T("🧪 이전 버전 설치"));
            if (i < 0) return;
            var (rel, asset) = older[i];
            if (!Dialogs.Confirm(this, I18n.F("{0} 을(를) v{1} 로 바꿔 설치할까요?", a.Name, rel.VerText) + "\n\n" + I18n.T("옛 버전은 새 버전이 만든 설정을 읽지 못할 수 있습니다. 새 버전 알림이 다시 보이면 '이 업데이트 건너뛰기'로 끌 수 있습니다."), "설치", "취소", true)) return;
            var errors = new List<string>();
            Job job = null;
            a.Busy = I18n.T("받는 중…");
            bool ok = Dialogs.Progress(this, I18n.T("이전 버전 설치"), async (progress, ct) =>
            {
                if (Labs.On(Labs.Backup)) { progress(0, "설정 백업 중…"); await Task.Run(() => { try { SettingsBackup.Make(a, "rollback"); } catch { } }); }
                string file = await Ops.DownloadAsync(a, asset.Value.Value, asset.Value.Key, rel.VerText, 0, progress, ct);
                job = Ops.InstallJob(a, file);
                await Ops.RunJobsAsync(new List<Job> { job }, progress, ct);
            });
            a.Busy = null;
            if (job != null) { string why = Ops.Explain(job.Code); if (why != null) errors.Add(a.Name + ": " + why + (string.IsNullOrEmpty(job.Output) ? "" : " — " + job.Output)); }
            try { File.AppendAllText(HistPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\t" + a.Name + "\t이전 버전\t" + rel.VerText + "\t" + (errors.Count == 0 && ok ? "성공" : "실패 · " + string.Join(" ", errors)) + Environment.NewLine); } catch { }
            Catalog.RefreshInstalled();
            OnCatalog();
            if (errors.Count > 0) Dialogs.Error(this, string.Join("\n", errors));
            else if (ok) Banner(I18n.F("{0} v{1} 을(를) 설치했습니다.", a.Name, rel.VerText), ("닫기", () => Banner(null), false));
        }

        // ── 🧪 설정 백업 · 복원 ──
        void BackupNow(AppEntry a)
        {
            try
            {
                string f = SettingsBackup.Make(a, "manual");
                if (f == null) Dialogs.Info(this, I18n.F("{0} 의 설정 폴더가 없어 백업할 것이 없습니다.", a.Name));
                else Banner(I18n.F("{0} 설정을 백업했습니다.", a.Name), ("폴더 열기", () => Kit.Reveal(f), false), ("닫기", () => Banner(null), false));
            }
            catch (Exception ex) { Dialogs.Error(this, ex.Message); }
        }

        void RestoreDialog(AppEntry a)
        {
            var list = SettingsBackup.List(a);
            if (list.Count == 0) return;
            int i = Dialogs.Pick(this, I18n.F("{0} 설정을 어느 백업으로 되돌릴까요? 지금 설정은 먼저 백업해 둡니다.", a.Name), list.Select(SettingsBackup.Label).ToList(), 0, I18n.T("🧪 설정 백업에서 복원"));
            if (i < 0) return;
            string err = SettingsBackup.Restore(a, list[i]);
            if (err != null) Dialogs.Error(this, err);
            else Banner(I18n.F("{0} 설정을 되돌렸습니다. 앱을 다시 켜면 적용됩니다.", a.Name), ("닫기", () => Banner(null), false));
        }
    }
}
