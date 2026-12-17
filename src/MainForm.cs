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
                Margin = new Padding(0, 0, T.Dpi(12), T.Dpi(12));
                Buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent, FlowDirection = FlowDirection.LeftToRight };
                Buttons.SizeChanged += (s, e) => PlaceButtons();
            }
            Controls.Add(Buttons);
        }
        void PlaceButtons()
        {
            if (Mode == "list") return;
            int pad = T.Dpi(14);
            Buttons.MaximumSize = new Size(Math.Max(T.Dpi(60), Width - pad * 2 + T.Dpi(6)), 0);
            int x = Mode == "grid" ? Math.Max(pad, (Width - Buttons.Width + T.Dpi(6)) / 2) : pad;
            Buttons.Location = new Point(x, Height - Buttons.Height - pad + T.Dpi(6));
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
            if (a.HasUpdate) ver += "  →  v" + a.Latest.VerText;
            else if (!a.Installed && a.Latest?.Ver != null) ver += " · 최신 v" + a.Latest.VerText;
            else if (a.Latest != null && a.Latest.Error != null && a.InstallType != "mobile") ver += " · " + (a.Latest.Error == "아직 릴리스가 없습니다" ? "출시 준비 중" : "확인 실패");
            if (a.Busy != null) ver = a.Busy;
            return ver;
        }
        static Color VerColor(AppEntry a) { var t = T.Cur; return a.Busy != null ? t.Accent : a.HasUpdate ? t.Warn : a.Installed ? t.Good : t.SubText; }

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
            Catalog.Changed += OnCatalog;
            FormClosed += (s, e) => Catalog.Changed -= OnCatalog;
            // 켜 둔 채로 다시 앞으로 가져오면: 10분이 지났으면 새 앱 · 새 버전을 다시 확인
            Activated += async (s, e) =>
            {
                if (!_startupDone || DateTime.UtcNow - Catalog.LastFetch < TimeSpan.FromMinutes(10)) return;
                await Catalog.FetchRemoteAsync();
                await Catalog.FetchReleasesAsync(false);
                OnCatalog();
            };
            Shown += async (s, e) =>
            {
                if (_startupDone) return;
                _startupDone = true;
                await Catalog.FetchRemoteAsync();
                await Catalog.FetchReleasesAsync(false);
                if (Kit.GetBool("apps.autoupdate", false) && !IsDisposed) { var ups = Catalog.Apps.Where(a => a.HasUpdate && a.CanUpdate).ToList(); if (ups.Count > 0) await Do(ups, "update"); }
            };
        }

        void OnCatalog()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(OnCatalog)); } catch { } return; }
            if (Page == "apps" || Page == "links") RefreshKeepScroll();
            int n = Catalog.Apps.Count(a => a.HasUpdate && a.CanUpdate);
            Nav.Items.First(i => i.Key == "apps").Text = n > 0 ? "앱 (" + n + ")" : "앱";
            Nav.Invalidate();
        }

        void RefreshKeepScroll()
        {
            var host = Content.Controls.Count > 0 ? Content.Controls[0] as Panel : null;
            var pos = host?.AutoScrollPosition ?? Point.Empty;
            RefreshPage();
            if (Content.Controls.Count > 0 && Content.Controls[0] is Panel h) h.AutoScrollPosition = new Point(-pos.X, -pos.Y);
        }

        // ── 앱 ──
        void BuildApps(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "Now 시리즈", "설치 · 업데이트 · 관리를 한곳에서. 앱마다 할 수 있는 일(실행 · 관리 · 업데이트)은 앱의 성격에 따라 다릅니다.");
            var ups = Catalog.Apps.Where(a => a.HasUpdate && a.CanUpdate).ToList();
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
            var bar = L.Row(all, re, view, sort, purge); bar.Margin = new Padding(0, 0, 0, T.Dpi(14));
            f.Controls.Add(bar);
            foreach (var grp in new[] { ("pc", "PC 프로그램"), ("mobile", "모바일") })
            {
                var apps = Sorted(Catalog.Apps.Where(a => a.Group == grp.Item1));
                if (apps.Count == 0) continue;
                f.Controls.Add(new Label { Text = grp.Item2, AutoSize = true, Font = t.Bold, ForeColor = t.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(6), 0, T.Dpi(8)) });
                if (View == "list") { foreach (var a in apps) f.Controls.Add(MakeRow(a)); continue; }
                // 타일 · 그리드: 폭에 맞춰 칸 수와 카드 폭을 정함
                var wrap = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(4)), Tag = "full" };
                foreach (var a in apps) wrap.Controls.Add(MakeRow(a));
                int min = View == "tile" ? T.Dpi(340) : T.Dpi(190), gap = T.Dpi(12);
                wrap.SizeChanged += (s, e) =>
                {
                    int w = wrap.MaximumSize.Width > 0 ? wrap.MaximumSize.Width : wrap.Width;
                    int cols = Math.Max(1, (w + gap) / (min + gap)), cw = (w - gap * cols) / cols;
                    foreach (Control c in wrap.Controls) if (c.Width != cw) c.Width = cw;
                };
                f.Controls.Add(wrap);
            }
        }

        static readonly string[] ViewIds = { "list", "tile", "grid" }, ViewNames = { "목록", "타일", "그리드" };
        static readonly string[] SortIds = { "installed", "notinstalled", "name", "released", "updates" };
        static readonly string[] SortNames = { "설치됨 먼저", "설치 안 됨 먼저", "이름 (가나다)", "최신 릴리스 순", "업데이트 있는 것 먼저" };
        static string View => Array.IndexOf(ViewIds, Kit.Get("view", "list")) >= 0 ? Kit.Get("view", "list") : "list";
        static string SortBy => Kit.Get("sort", "installed");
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
                if (a.HasUpdate && a.CanUpdate) B("업데이트", BtnKind.Primary, "", async () => await Do(new List<AppEntry> { a }, "update"));
                if (a.CanRun) B("실행", BtnKind.Normal, "", () => { Kit.Open(a.ExePath); return Task.CompletedTask; });
                if (a.CanManage)
                {
                    TButton mb = null;
                    mb = B("관리", BtnKind.Normal, "", () =>
                    {
                        var m = new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font };
                        m.Items.Add(I18n.T("재설치"), null, async (s, e) => await Do(new List<AppEntry> { a }, "reinstall")).Enabled = a.Released;
                        m.Items.Add(I18n.T("수정…"), null, (s, e) => ModifyDialog(a));
                        m.Items.Add(I18n.T("설치 폴더 열기"), null, (s, e) => Kit.Open(a.InstallDir));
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
        async Task Do(List<AppEntry> apps, string op)
        {
            if (apps.Count == 0) return;
            var errors = new List<string>();
            var jobs = new List<(AppEntry a, Job j)>();
            bool ok = Dialogs.Progress(this, op == "uninstall" ? "제거" : op == "install" ? "설치" : op == "reinstall" ? "재설치" : "업데이트", async (progress, ct) =>
            {
                foreach (var a in apps) a.Busy = I18n.T(op == "uninstall" ? "제거 중…" : "받는 중…");
                int i = 0;
                foreach (var a in apps)
                {
                    if (op == "uninstall") { var j = Ops.UninstallJob(a); if (j != null) jobs.Add((a, j)); else errors.Add(a.Name + ": 제거 방법을 찾지 못했습니다"); continue; }
                    int k = i++;
                    string file = await Ops.DownloadAsync(a, (p, m) => progress((k + p) / apps.Count * 0.8, m), ct);
                    jobs.Add((a, Ops.InstallJob(a, file, op == "install" && !a.Installed)));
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
                Dialogs.Progress(this, "완전 삭제", async (progress, ct) => errors.AddRange(await Ops.PurgeAsync(apps, progress, ct)), false);
                foreach (var a in apps) a.Busy = null;
                History("purge", apps, errors);
                OnCatalog();
            }
            if (me)
            {
                if (errors.Count > 0 && !Dialogs.Confirm(this, string.Join("\n", errors) + "\n\n그래도 LauncherNow 를 지울까요?", "지우기", "취소", true)) return;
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
                string o = op == "install" ? "설치" : op == "update" ? "업데이트" : op == "reinstall" ? "재설치" : op == "purge" ? "완전 삭제" : "제거";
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
            var c = new TCard("앱 설치 · 업데이트");
            var scope = new TSegment("모든 사용자 (Program Files)", "나만 (사용자 폴더)") { SelectedIndex = Ops.DefaultAllUsers ? 0 : 1 };
            scope.SelectedIndexChanged += (s, e) => Kit.Set("install.scope", scope.SelectedIndex == 0 ? "all" : "user");
            Row(c, "새로 설치할 위치", scope);
            Full(c, Sub("모든 사용자로 설치할 때만 관리자 권한(UAC)을 한 번 요청합니다. 여러 앱을 한꺼번에 업데이트해도 요청은 한 번입니다. 관리자 권한이 꼭 필요한 앱(StoraNow · MemNow · QSetNow · ServerNow)은 어느 쪽이든 실행할 때 권한을 요청합니다."));
            var au = new TCheck("LauncherNow 를 켤 때 업데이트가 있는 앱을 자동으로 업데이트") { Checked = Kit.GetBool("apps.autoupdate", false) };
            au.CheckedChanged += (s, e) => Kit.Set("apps.autoupdate", au.Checked);
            Full(c, au);
            f.Controls.Add(c);
        }
    }
}
