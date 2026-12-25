// 새 화면: '내 앱'(실행판 · 업데이트) 과 '둘러보기'(네 구역). 앱 한 줄 · 카드(AppRow)와 검색 · 정렬은 MainForm.cs 것을 그대로 씀.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    /// <summary>앱 구역 (사이트와 같은 이름 · 색). 카탈로그에 zone 이 있으면 그것, 없으면 아래 표</summary>
    public sealed class Zone
    {
        public string Id, Name, Tag; public Color Dark, Light; public Color Color => T.Cur.Dark ? Dark : Light;
        static Zone Z(string id, string name, string tag, int dark, int light) => new Zone { Id = id, Name = name, Tag = tag, Dark = Color.FromArgb(255, Color.FromArgb(dark)), Light = Color.FromArgb(255, Color.FromArgb(light)) };
        public static List<Zone> All = new List<Zone>
        {
            Z("rec", "Recording LABS", "당신의 모든 순간을 담아내고 편집하는 곳", 0xFF5A4A, 0xC3271B), Z("arcade", "ARCADE ZONE", "심심한 당신을 채워줄 오락실", 0xFFD60A, 0xD6196F),
            Z("fix", "PC FIX BUILDING", "컴퓨터를 고치고, 만들어내다", 0xFF9F43, 0xB84C00), Z("mix", "Connect mix", "무한한 연결성을 섞은 앱", 0x5FF0C0, 0x0A7466), Z("", "그 밖의 앱", "", 0x9AA0AA, 0x5A606B),
        };
        static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            ["ReNow"] = "rec", ["DeckNow"] = "rec", ["RealCam"] = "rec", ["EditNow"] = "rec", ["PlayNow"] = "arcade", ["PlayNowAndroid"] = "arcade", ["ControlNow"] = "arcade", ["NoVRC"] = "arcade", ["PinbNow"] = "arcade",
            ["StoraNow"] = "fix", ["MemNow"] = "fix", ["NetNow"] = "fix", ["MapNow"] = "fix", ["QSetNow"] = "fix", ["TaskNow"] = "fix", ["GOptiNow"] = "fix", ["ZipNow"] = "fix",
            ["SNCNow"] = "mix", ["ShareNow"] = "mix", ["RemoteNow"] = "mix", ["ClaNotiNow"] = "mix", ["AlarmNow"] = "mix",
        };
        public static Zone Of(AppEntry a) { string id = a.Own ? "own" : (a.Raw != null ? MiniJson.Str(a.Raw, "zone") : null) ?? (Map.TryGetValue(a.Id, out var m) ? m : ""); return All.FirstOrDefault(z => z.Id == id) ?? All.Last(); }
    }

    /// <summary>구역 머리: 구역 색을 옅게 깐 띠 + 이름 · 한 줄 소개 · 설치한 수</summary>
    sealed class ZoneHead : Control
    {
        readonly Zone _z; readonly string _count;
        public ZoneHead(Zone z, int installed, int total) { _z = z; _count = installed + " / " + total; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Height = T.Fh(54); Margin = new Padding(0, T.Dpi(8), 0, T.Dpi(10)); Tag = "full"; BackColor = T.Cur.Window; AccessibleRole = AccessibleRole.StaticText; AccessibleName = z.Name + " " + _count; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(t.Window); var r = new Rectangle(0, 0, Width - 1, Height - 1); using (var p = Theme.RoundRect(r, T.Dpi(12))) using (var b = new SolidBrush(Kit.Mix(t.Window, _z.Color, t.Dark ? .16 : .11))) g.FillPath(b, p);
            var f = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis; int x = T.Dpi(18), cw = TextRenderer.MeasureText(_count, t.Bold).Width; var nm = I18n.T(_z.Name); int nw = TextRenderer.MeasureText(g, nm, t.CardTitle, Size.Empty, TextFormatFlags.NoPadding).Width; var ink = t.Dark ? Kit.Mix(_z.Color, Color.White, .15) : _z.Color;
            TextRenderer.DrawText(g, nm, t.CardTitle, new Rectangle(x, 0, nw + 4, Height), ink, f); if (_z.Tag.Length > 0) TextRenderer.DrawText(g, I18n.T(_z.Tag), t.Font, new Rectangle(x + nw + T.Dpi(14), 0, Math.Max(0, Width - x - nw - cw - T.Dpi(50)), Height), t.SubText, f); TextRenderer.DrawText(g, _count, t.Bold, new Rectangle(Width - cw - T.Dpi(18), 0, cw, Height), ink, f | TextFormatFlags.Right);
        }
    }

    /// <summary>실행판의 앱 하나: 누르면 실행, 오른쪽 위 ⋯ (또는 오른쪽 버튼 · 메뉴 키)로 관리</summary>
    sealed class AppTile : Control
    {
        readonly AppEntry _a; readonly Image _icon; bool _hover, _down, _more; readonly Action _run; readonly Action<Control, Point> _menu;
        public AppTile(AppEntry a, Action run, Action<Control, Point> menu)
        {
            _a = a; _run = run; _menu = menu; _icon = Catalog.Icon(a); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true); Size = new Size(T.Dpi(138), T.Fh(146)); Margin = new Padding(0, 0, T.Dpi(10), T.Dpi(10)); TabStop = true; Cursor = Cursors.Hand; BackColor = T.Cur.Window;
            AccessibleRole = AccessibleRole.PushButton; AccessibleName = a.Name + " " + I18n.T(a.CanRun ? "실행" : "관리") + (a.WantsUpdate ? " · " + I18n.T("업데이트 있음") : "");
        }
        protected override void Dispose(bool d) { if (d) _icon?.Dispose(); base.Dispose(d); }
        Rectangle More => new Rectangle(Width - T.Dpi(34), T.Dpi(6), T.Dpi(28), T.Dpi(24));
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); bool m = More.Contains(e.Location); if (!_hover || m != _more) { _hover = true; _more = m; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = _more = _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); _down = e.Button == MouseButtons.Left; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); bool d = _down; _down = false; Invalidate(); if (_a.Busy != null || !ClientRectangle.Contains(e.Location)) return; if (e.Button == MouseButtons.Right || More.Contains(e.Location)) _menu(this, e.Location); else if (d) { if (_a.CanRun) _run(); else _menu(this, e.Location); } }
        protected override bool IsInputKey(Keys k) => k == Keys.Enter || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; if (_a.Busy != null) return; if (_a.CanRun) _run(); else _menu(this, new Point(T.Dpi(20), Height / 2)); } else if (e.KeyCode == Keys.Apps || e.KeyCode == Keys.F10 && e.Shift) { e.Handled = true; _menu(this, new Point(T.Dpi(20), Height / 2)); } }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); } protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.Clear(t.Window); var r = new Rectangle(1, 1, Width - 3, Height - 3); bool on = _hover || Focused;
            using (var p = Theme.RoundRect(r, T.Dpi(14))) { using (var b = new SolidBrush(_down ? t.Pressed : on ? Kit.Mix(t.Surface, _a.Color, t.Dark ? .16 : .08) : t.Surface)) g.FillPath(b, p); using (var pen = new Pen(Focused ? t.Accent : on ? Kit.Mix(t.Border, _a.Color, .5) : t.Border, Focused ? 2 : 1)) g.DrawPath(pen, p); }
            int s = T.Dpi(56), y = T.Dpi(20); g.DrawImage(_icon, (Width - s) / 2, y, s, s); var f = TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, _a.Name, t.Bold, new Rectangle(T.Dpi(6), y + s + T.Dpi(10), Width - T.Dpi(12), T.Fh(20)), t.Text, f); TextRenderer.DrawText(g, _a.Busy ?? (_a.WantsUpdate ? "v" + _a.Latest.VerText + " " + I18n.T("업데이트") : "v" + _a.InstalledVersion + (_a.Beta ? " · " + I18n.T("베타") : "")), t.Small, new Rectangle(T.Dpi(6), y + s + T.Dpi(10) + T.Fh(21), Width - T.Dpi(12), T.Fh(18)), _a.Busy != null ? t.Accent : _a.WantsUpdate ? t.Warn : t.SubText, f);
            if (on) { var m = More; if (_more) using (var p = Theme.RoundRect(m, T.Dpi(7))) using (var b = new SolidBrush(t.Hover)) g.FillPath(b, p); using (var b = new SolidBrush(t.SubText)) for (int i = -1; i < 2; i++) g.FillEllipse(b, m.X + m.Width / 2f + i * T.Dpi(6) - T.Dpi(2), m.Y + m.Height / 2f - T.Dpi(2), T.Dpi(4), T.Dpi(4)); }
        }
    }

    public sealed partial class MainForm
    {
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
        /// <summary>어두운 테마에서 스크롤바도 어둡게</summary>
        static void DarkBars(Control c) { void Set() => SetWindowTheme(c.Handle, T.Cur.Dark ? "DarkMode_Explorer" : "Explorer", null); if (c.IsHandleCreated) Set(); c.HandleCreated += (s, e) => Set(); }

        // ── 내 앱 ──
        void BuildMine(FlowLayoutPanel f)
        {
            var t = T.Cur; var mine = Catalog.Apps.Where(a => a.Listed && a.Installed).OrderBy(a => a.Name, Ko).ToList(); var ups = mine.Where(a => a.WantsUpdate).ToList();
            Header(f, ups.Count > 0 ? I18n.F("업데이트할 앱이 {0}개 있어요", ups.Count) : mine.Count > 0 ? (mine.Any(a => a.Repo != null && a.Latest == null) ? "내 앱" : mine.Any(a => a.CheckError != null) ? "새 버전을 확인하지 못했어요" : "모두 최신이에요") : "아직 설치한 앱이 없어요", mine.Count > 0 ? "아이콘을 누르면 실행하고, ⋯ 을 누르면 관리합니다." : "둘러보기에서 필요한 앱을 골라 설치하세요.");
            var re = new TButton("새로 고침", BtnKind.Normal, "\uE72C"); re.Click += async (s, e) => { re.Enabled = false; await CheckAgain(); if (!re.IsDisposed) re.Enabled = true; }; var go = new TButton("둘러보기", mine.Count == 0 ? BtnKind.Primary : BtnKind.Normal, "\uE719"); go.Click += (s, e) => ShowPage("browse"); var bar = new List<Control>();
            if (ups.Count > 0) { var all = new TButton(I18n.F("모두 업데이트 ({0})", ups.Count), BtnKind.Primary, "\uE896"); all.Click += async (s, e) => await Do(ups, "update"); bar.Add(all); } bar.Add(re); bar.Add(go); var row = L.Row(bar.ToArray()); row.Margin = new Padding(0, 0, 0, T.Dpi(18)); f.Controls.Add(row);
            foreach (var a in ups) f.Controls.Add(MakeRow(a, "list")); if (mine.Count == 0) return; if (ups.Count > 0) f.Controls.Add(new Label { Text = "실행", AutoSize = true, Font = t.CardTitle, ForeColor = t.Text, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(12), 0, T.Dpi(10)) });
            var wrap = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = Padding.Empty, Tag = "full" }; foreach (var a in mine) wrap.Controls.Add(new AppTile(a, () => Run(a), (c, p) => ManageMenu(a).Show(c, p))); f.Controls.Add(wrap);
            wrap.SizeChanged += (s, e) => { int w = wrap.MaximumSize.Width > 0 ? wrap.MaximumSize.Width : wrap.Width, gap = T.Dpi(10), cols = Math.Max(2, (w + gap) / (T.Dpi(138) + gap)), cw = Math.Min(T.Dpi(170), (w - gap * cols) / cols); foreach (Control c in wrap.Controls) if (c.Width != cw) { c.Width = cw; c.Invalidate(); } };
        }
        void Run(AppEntry a) { if (a.IsMc) { string err = McPack.Play(a); if (err != null) { Dialogs.Error(this, err); return; } } else Launcher.Run(a); if (Labs.On(Labs.MinAfterRun)) WindowState = FormWindowState.Minimized; }

        // ── 둘러보기 ──
        void BuildBrowse(FlowLayoutPanel f)
        {
            Header(f, "둘러보기", "Now 앱을 네 구역으로 모았습니다. 필요한 것을 골라 설치하세요.");
            _search = new TInput(300) { Margin = new Padding(0, 0, T.Dpi(8), 0) }; _search.Box.Text = _query; _search.Box.HandleCreated += (s, e) => SendMessage(_search.Box.Handle, 0x1501, (IntPtr)1, I18n.T("앱 검색 (이름 · 설명)  ·  Ctrl+F")); _search.Box.TextChanged += (s, e) => { _query = _search.Box.Text; ApplyFilter(); }; _search.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && _search.Box.Text.Length > 0) { _search.Box.Text = ""; e.SuppressKeyPress = true; } };
            var view = new TSegment(ViewNames.Select(I18n.T).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(ViewIds, View)), Margin = new Padding(0, 0, T.Dpi(8), 0) }; view.SelectedIndexChanged += (s, e) => { if (view.SelectedIndex >= 0) { Kit.Set("view", ViewIds[view.SelectedIndex]); RefreshPage(); } };
            var sort = new TCombo(T.Dpi(190), SortNames.Select(x => (object)I18n.T(x)).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(SortIds, SortBy)) }; sort.SelectedIndexChanged += (s, e) => { Kit.Set("sort", SortIds[sort.SelectedIndex]); RefreshPage(); }; var bar = L.Row(_search, view, sort); bar.Margin = new Padding(0, 0, 0, T.Dpi(8)); f.Controls.Add(bar); _groups.Clear();
            foreach (var z in Zone.All)
            {
                var apps = Sorted(Catalog.Apps.Where(a => Zone.Of(a) == z)); if (apps.Count == 0) continue; var head = new ZoneHead(z, apps.Count(a => a.Installed), apps.Count); f.Controls.Add(head); var rows = new List<(AppEntry, AppRow)>();
                if (View == "list") { foreach (var a in apps) { var r = MakeRow(a, View); rows.Add((a, r)); f.Controls.Add(r); } _groups.Add((head, null, rows)); continue; }
                var wrap = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(4)), Tag = "full" }; foreach (var a in apps) { var r = MakeRow(a, View); rows.Add((a, r)); wrap.Controls.Add(r); } _groups.Add((head, wrap, rows)); int min = View == "tile" ? T.Dpi(340) : T.Dpi(190), gap = T.Dpi(12);
                wrap.SizeChanged += (s, e) => { int w = wrap.MaximumSize.Width > 0 ? wrap.MaximumSize.Width : wrap.Width, cols = Math.Max(1, (w + gap) / (min + gap)), cw = (w - gap * cols) / cols; foreach (Control c in wrap.Controls) if (c.Width != cw) c.Width = cw; }; f.Controls.Add(wrap);
            }
            _noMatch = L.Text("찾는 앱이 없습니다.", true, 600); f.Controls.Add(_noMatch); ApplyFilter();
        }
    }
}
