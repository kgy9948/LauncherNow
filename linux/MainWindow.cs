// NowDock L 화면: 내 앱 · 둘러보기 · 기록 · 설정
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    /// <summary>앱 아이콘. 그림이 없으면 앱 색 타일 + 첫 글자</summary>
    sealed class AppIcon : Control
    {
        static readonly Dictionary<string, (int stamp, Bitmap b)> Cache = new(); readonly AppEntry _a; readonly Bitmap _b;
        public AppIcon(AppEntry a, double size) { _a = a; Width = Height = size; _b = Load(a); VerticalAlignment = VerticalAlignment.Center; RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality); }
        public static Bitmap Load(AppEntry a) { if (Cache.TryGetValue(a.Id, out var c) && (c.b != null || c.stamp == Catalog.IconStamp)) return c.b; Bitmap b = null; try { var p = Catalog.IconPng(a); if (p != null) b = new Bitmap(new MemoryStream(p)); } catch (Exception ex) { Kit.Log("아이콘 읽기 실패 " + a.Id + ": " + ex.Message); } Cache[a.Id] = (Catalog.IconStamp, b); return b; }
        public override void Render(DrawingContext c)
        {
            var r = new Rect(Bounds.Size); if (_b != null) { c.DrawImage(_b, new Rect(_b.Size), r); return; } var col = T.From(_a.Color); c.DrawRectangle(new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(T.Mix(col, Colors.White, .18), 0), new GradientStop(T.Mix(col, Colors.Black, .18), 1) } }, null, r, r.Width * .22, r.Width * .22);
            var t = new FormattedText(_a.Name.Substring(0, 1), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(NowApp.Font, FontStyle.Normal, FontWeight.Bold), r.Width * .42, Brushes.White); c.DrawText(t, new Point((r.Width - t.Width) / 2, (r.Height - t.Height) / 2));
        }
    }

    public sealed partial class MainWindow : KitWindow
    {
        // 판(에디션)마다 더하는 것 (일반 판은 없음)
        partial void EditionMenu(List<(string, string, Action)> m, AppEntry a); partial void EditionSettings(StackPanel f); partial void EditionReady(); partial void EditionPages(); partial void EditionNote(StackPanel f); partial void EditionStart(); partial void EditionRefresh();

        public MainWindow() : base(1080, 720)
        {
            AddPage("mine", "내 앱", "home", Mine); AddPage("browse", "둘러보기", "apps", Browse); EditionPages(); AddFillPage("history", "기록", "history", HistoryPage); ExtraSettings = Settings; Labs = LabsCard; AddSettingsPage();
            Catalog.Changed += () => Dispatcher.UIThread.Post(OnCatalog); Activated += async (s, e) => { if (Shot.On || !_started || DateTime.UtcNow - Catalog.LastFetch < TimeSpan.FromMinutes(10)) return; await Refresh_(false); };
            KeyDown += (s, e) => { if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control) { ShowPage("browse"); _find?.Focus(); e.Handled = true; } else if (e.Key == Key.F5) { _ = Refresh_(true); e.Handled = true; } }; if (NowApp.FirstRun && !Shot.On) _first = Task.Run(() => Program.Load(true)); EditionReady(); if (Shot.On) { if (Environment.GetEnvironmentVariable("NOW_SITE") != null) Task.Run(() => Program.Load(true)).Wait(); ShotScenes(); }
        }
        bool _started, _busy; string _key; Task _first;
        protected override async Task OnReady()
        {
            _started = true; if (Ops.SelfInstalled == false && Kit.GetBool("self.install", false)) { try { var to = Ops.InstallSelf(); Kit.Set("self.install", null); if (to != null) { Kit.RelaunchAfterExit(to); QuitForUpdate(); return; } } catch (Exception ex) { await Dialogs.Error(this, Kit.Why(ex)); } }
            if (_first != null) { await _first; await Task.Run(Catalog.RefreshInstalled); _key = null; OnCatalog(); } else await Refresh_(false); var ids = Kit.Get("wizard.install"); if (ids.Length > 0) { Kit.Set("wizard.install", null); var pick = ids.Split(',').Select(Program.Find).Where(a => a is { Installed: false, Released: true }).ToList(); if (pick.Count > 0) await Do(pick, "install"); }
            EditionStart(); if (await Task.Run(Ops.OlderSelf) is { } old) Banner(I18n.F("설치된 {0} 은(는) v{1} 입니다. 지금 켠 v{2} 로 바꿀까요?", Kit.Meta.Title, old, Kit.Version), ("바꾸고 다시 켜기", () => { try { var to = Ops.InstallSelf(); if (to != null) { Kit.RelaunchAfterExit(to); QuitForUpdate(); } } catch (Exception ex) { _ = Dialogs.Error(this, Kit.Why(ex)); } }, true), ("그대로", () => Banner(null), false));
            if (Kit.GetBool("apps.autoupdate", false)) { var ups = Wants.ToList(); if (ups.Count > 0) await Do(ups, "update"); }
        }
        /// <summary>업데이트할 앱 (이 런처가 설치했고 건너뛰지 않은 것)</summary>
        static IEnumerable<AppEntry> Wants => LinuxApps.All.Where(a => a.HasUpdate && !a.Skipped && LinuxApps.Of(a).Source == "now");
        async Task Refresh_(bool force) { if (_busy) return; _busy = true; if (force) EditionRefresh(); if (Page is "mine" or "browse") RefreshPage(); try { await Catalog.FetchRemoteAsync(); await Task.Run(() => Catalog.FetchReleasesAsync(force)); await Task.Run(Catalog.RefreshInstalled); } catch (Exception ex) { Kit.Log("새로 고침 실패: " + ex); } _busy = false; _key = null; OnCatalog(); }
        void OnCatalog()
        {
            int n = Wants.Count(); Badge("mine", n > 0 ? n.ToString() : null); string k = _busy + string.Join("|", Catalog.Apps.Select(a => a.Id + a.Installed + a.InstalledVersion + a.Latest?.VerText + a.Latest?.Error + a.LatestAssetUrl + a.Skipped)) + Catalog.IconStamp + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Catalog.Apps); if (k == _key) return; _key = k; if (Page == "mine" || Page == "browse" && !(_find?.IsFocused ?? false)) RefreshPage();
        }
        static bool Offline => Catalog.Apps.Count > 0 && LinuxApps.All.Any() && LinuxApps.All.All(LinuxApps.NotChecked);

        // ── 앱 카드 ──
        Control Card(AppEntry a)
        {
            var i = LinuxApps.Of(a); var c = new TCard(null, null, true) { Padding = new Thickness(16, 14) }; var beta = LinuxApps.OnlyBeta(a); string ver = beta != null ? I18n.F("베타 v{0} 만 있음", beta.VerText) : a.Installed ? "v" + (a.InstalledVersion ?? "?") + a.BetaText : a.Released ? I18n.F("최신 v{0}", a.Latest.VerText) + Size_(a) : a.Latest == null ? "" : I18n.T(LinuxApps.NotChecked(a) ? "확인하지 못함" : "리눅스 판 준비 중"); bool up = a.HasUpdate && !a.Skipped;
            var name = L.Bold(a.Name, 16); name.TextTrimming = TextTrimming.CharacterEllipsis; name.TextWrapping = TextWrapping.NoWrap; var st = new TextBlock { Text = up ? ver + "  →  v" + a.Latest.VerText : ver + (a.Skipped ? " · " + I18n.T("업데이트 건너뜀") : "") + (i.Source == "system" ? " · " + I18n.T("시스템 꾸러미") : ""), FontSize = 12.5, Foreground = up ? T.Warn : a.Installed ? T.Good : T.SubText, TextTrimming = TextTrimming.CharacterEllipsis }; var icon = new AppIcon(a, 46) { Margin = new Thickness(0, 0, 13, 0) }; DockPanel.SetDock(icon, Dock.Left);
            var desc = L.Text(a.DescText, true); desc.MaxLines = 2; desc.TextTrimming = TextTrimming.CharacterEllipsis; desc.MinHeight = 38; ToolTip.SetTip(desc, a.DescText); var btns = L.Row(); void B(string t, BtnKind k, string ic, Action act, string tip = null) => btns.Children.Add(new TButton(t, k, ic, act, tip));
            if (beta != null) B("베타 받기…", BtnKind.Normal, "download", () => _ = BetaDialog(a)); else if (!a.Installed) { var b = new TButton("설치", T.Notebook ? BtnKind.Normal : BtnKind.Primary, "download", () => _ = Do(new List<AppEntry> { a }, "install")) { IsEnabled = a.Released }; btns.Children.Add(b); }
            else { if (up && i.Source == "now") B("업데이트", T.Notebook ? BtnKind.Normal : BtnKind.Primary, "download", () => _ = Do(new List<AppEntry> { a }, "update")); B("열기", BtnKind.Normal, "play", () => Run(a)); TButton m = null; m = new TButton("", BtnKind.Normal, "more", () => Menus.Show(m, Menu_(a)), I18n.F("{0} 관리", a.Name)); btns.Children.Add(m); Menus.Context(c, () => Menu_(a)); }
            c.Full(new DockPanel { Children = { icon, new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { name, st } } } }, desc, btns); AutomationProperties.SetName(c, a.Name + " " + st.Text); return c;
        }
        async Task BetaDialog(AppEntry a) { if (!await Dialogs.Confirm(this, I18n.F("{0} 은(는) 아직 베타 버전만 있습니다. 베타 버전도 받을까요?", a.Name) + "\n\n" + I18n.T("다른 앱도 베타가 있으면 베타로 업데이트합니다. 설정에서 언제든 끌 수 있습니다."), "베타 받기")) return; LinuxApps.SetBeta(true); await Refresh_(true); if (a.Released && !a.Installed) await Do(new List<AppEntry> { a }, "install"); }
        static string Size_(AppEntry a) => a.LatestAssetName != null && a.Latest.Info.TryGetValue(a.LatestAssetName, out var i) && i.size > 0 ? "  ·  " + Kit.Size(i.size) : "";
        void Run(AppEntry a) { if (Ops.Open(a)) Toast(I18n.F("{0} 을(를) 여는 중…", a.Name)); else _ = Dialogs.Error(this, I18n.F("{0} 을(를) 열지 못했습니다. 다시 설치해 보세요.", a.Name)); }
        (string, string, Action)[] Menu_(AppEntry a)
        {
            var i = LinuxApps.Of(a); var one = new List<AppEntry> { a }; var m = new List<(string, string, Action)>(); if (i.Source == "now") { if (a.HasUpdate) { m.Add((I18n.F("업데이트 (v{0})", a.Latest.VerText), "download", () => _ = Do(one, "update"))); m.Add(a.Skipped ? ("건너뛴 업데이트 다시 알리기", "bell", () => Skip(a, false)) : (I18n.F("이 업데이트 건너뛰기 (v{0})", a.Latest.VerText), "minus", () => Skip(a, true))); } m.Add(("다시 설치", "refresh", a.Released ? () => _ = Do(one, "reinstall") : null)); m.Add(("버전 골라 설치…", "sort", () => _ = Versions(a))); }
            m.Add(("변경 내역", "history", a.Latest?.Error == null && a.Latest != null ? () => _ = NotesDialog(a) : null)); string auto = Path.Combine(Kit.ConfigHome, "autostart", i.Cmd + ".desktop"); if (i.Auto || File.Exists(auto)) m.Add((File.Exists(auto) ? "로그인할 때 자동 실행 끄기" : "로그인할 때 자동 실행", "power", () => Auto(a, auto))); m.Add(("설치 폴더 열기", "folder", () => Kit.Open(a.InstallDir))); EditionMenu(m, a); m.Add((null, null, null)); m.Add(("제거…", "trash", () => _ = RemoveDialog(a))); return m.ToArray();
        }
        void Skip(AppEntry a, bool on) { Kit.Set("skip." + a.Id, on ? a.Latest.VerText : null); _key = null; OnCatalog(); }
        void Auto(AppEntry a, string file) { try { if (File.Exists(file)) { File.Delete(file); Toast(I18n.F("{0} 자동 실행을 껐습니다", a.Name)); return; } var i = LinuxApps.Of(a); Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, new DesktopEntry { Id = i.Cmd, Name = a.Name, Exec = i.File, Args = i.Cli ? "--minimized" : "", ExtractAndRun = i.Source == "now" && !DesktopEntry.FuseOk }.Text() + "X-GNOME-Autostart-enabled=true\n"); Toast(I18n.F("로그인하면 {0} 을(를) 실행합니다", a.Name)); } catch (Exception ex) { _ = Dialogs.Error(this, ex.Message); } }

        // ── 페이지 ──
        void Mine(StackPanel f)
        {
            var l = LinuxApps.All.Where(a => a.Installed).OrderByDescending(a => a.HasUpdate && !a.Skipped).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList(); var ups = Wants.ToList(); string say = _busy ? "새 버전을 확인하는 중입니다." : l.Count == 0 ? "아직 설치한 앱이 없습니다." : Offline ? "인터넷에 연결되지 않아 새 버전을 확인하지 못했습니다. 설치한 앱은 그대로 열 수 있습니다." : ups.Count > 0 ? I18n.F("업데이트할 앱이 {0}개 있습니다.", ups.Count) : l.Any(LinuxApps.NotChecked) ? I18n.F("앱 {0}개의 새 버전을 확인하지 못했습니다. 잠시 뒤 새로 고쳐 보세요.", l.Count(LinuxApps.NotChecked)) : I18n.F("앱 {0}개가 모두 최신입니다.", l.Count);
            Header(f, "내 앱", say); var acts = new List<PageAction> { new("새로 고침", () => _ = Refresh_(true), false, "refresh", !_busy) }; if (ups.Count > 0) acts.Insert(0, new(ups.Count > 1 ? "모두 업데이트" : "업데이트", () => _ = Do(ups, "update"), true, "download")); if (l.Count == 0) acts.Insert(0, new("앱 둘러보기", () => ShowPage("browse"), true, "apps")); Actions(null, acts.ToArray()); EditionNote(f); if (l.Count > 0) f.Children.Add(new TGrid(300, l.Select(Card).ToArray()));
        }
        static string _query = ""; TInput _find;
        static bool Match(AppEntry a) => _query.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => new[] { a.Name, a.Desc, a.DescEn }.Any(x => x?.Contains(w, StringComparison.OrdinalIgnoreCase) == true));
        void Browse(StackPanel f)
        {
            var box = new StackPanel { Spacing = T.Gap }; _find = new TInput(230, "앱 찾기", _query); void Fill()
            {
                box.Children.Clear(); var l = LinuxApps.All.Where(Match).ToList(); foreach (var z in Zone.All) { var g = l.Where(a => Zone.Of(a) == z).OrderBy(a => a.Installed).ThenByDescending(a => a.Released).ToList(); if (g.Count > 0) { box.Children.Add(ZoneHead(z, g)); box.Children.Add(new TGrid(300, g.Select(Card).ToArray())); } }
                var rest = Catalog.Apps.Where(a => LinuxApps.Of(a).Kind is AppKind.Windows or AppKind.Android && !a.Replaced && Match(a)).OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList(); bool show = Kit.GetBool("apps.others", false);
                if (l.Count == 0 && (_query.Trim().Length > 0 || !_busy)) box.Children.Add(L.Text(_query.Trim().Length == 0 ? "지금 설치할 수 있는 리눅스 앱이 없습니다. 나오면 여기에 보입니다." : rest.Count > 0 && !show ? "리눅스판이 있는 앱에는 없습니다. 아래를 켜면 다른 기기용 앱에서도 찾습니다." : rest.Count > 0 ? "리눅스판이 있는 앱에는 없습니다." : "찾는 앱이 없습니다.", true));
                if (rest.Count > 0) { var ot = new TCheck(I18n.F("아직 리눅스판이 없는 앱도 보기 ({0}개)", rest.Count)) { Checked = show, Margin = new Thickness(0, 12, 0, 0) }; ot.CheckedChanged += (s, e) => { Kit.Set("apps.others", ot.Checked); Fill(); }; box.Children.Add(ot); if (show) box.Children.Add(new TGrid(300, rest.Select(a => (Control)Info_(a)).ToArray())); }
            }
            _find.TextChanged += (s, e) => { if (_query == (_find.Text ?? "")) return; _query = _find.Text ?? ""; Fill(); }; int n = LinuxApps.All.Count(a => !a.Installed && a.Released); Header(f, "둘러보기", _busy ? "앱 목록을 새로 받는 중입니다." : Offline ? "인터넷에 연결되면 설치할 수 있습니다." : n > 0 ? I18n.F("더 설치할 수 있는 앱이 {0}개 있습니다. 내 계정에만 설치하므로 암호를 묻지 않습니다.", n) : LinuxApps.All.Any() ? "설치할 수 있는 앱을 모두 설치했습니다." : null, _find); EditionNote(f); Fill(); f.Children.Add(box);
        }
        static Control ZoneHead(Zone z, List<AppEntry> g)
        {
            var col = Color.FromUInt32(0xFF000000 | (T.Dark ? z.Dark : z.Light)); var t = L.Bold(z.Name, 15.5); t.Foreground = T.Notebook ? T.Text : new SolidColorBrush(T.Dark ? T.Mix(col, Colors.White, .1) : col); t.FontFamily = T.HeadFont; var p = new WrapPanel { ItemSpacing = 12, Margin = new Thickness(2, 8, 0, 0), Children = { t } }; if (z.Tag.Length > 0) { var s = L.Text(z.Tag, true); s.VerticalAlignment = VerticalAlignment.Bottom; p.Children.Add(s); } return p;
        }
        /// <summary>아직 리눅스판이 없는 앱: 설치 단추 없이 소개만</summary>
        static TCard Info_(AppEntry a)
        {
            var c = new TCard(null, null, true) { Padding = new Thickness(14, 12) }; var icon = new AppIcon(a, 40) { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(icon, Dock.Left); var d = L.Text(a.DescText, true); d.MaxLines = 2; d.TextTrimming = TextTrimming.CharacterEllipsis; ToolTip.SetTip(d, a.DescText); var b = new TButton("", BtnKind.Ghost, "external", () => Kit.Open(a.Site ?? "https://kgy9948.github.io/" + a.Id + "/"), I18n.F("{0} 웹사이트", a.Name)) { VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(b, Dock.Right); return c.Full(new DockPanel { Children = { icon, b, L.Stack(L.Bold(a.Name, 15), L.Text("아직 리눅스판 없음", true), d) } });
        }
        Control HistoryPage()
        {
            var rows = Ops.ReadHistory().Select(c => new TRow(null, c[0], c[1], I18n.T(c[2]), c[3], I18n.T(c[4])) { Fore = c[4] == "성공" ? null : T.Danger }).ToList();
            var t = new TList { EmptyText = "아직 기록이 없습니다. 앱을 설치하면 여기에 남습니다." }.Col("시간", 150).Col("앱", 150).Col("작업", 110).Col("버전", 100).Col("결과", 260); t.SetRows(rows); return FillPage("기록", rows.Count == 0 ? null : I18n.F("이 런처로 한 설치 · 업데이트 · 제거 {0}건, 최근 것부터.", rows.Count), t);
        }

        // ── 설정 ──
        void Settings(StackPanel f)
        {
            EditionSettings(f); var c = new TCard("앱 설치 · 업데이트", "앱은 내 계정 폴더에만 설치합니다. 관리자 암호를 묻지 않습니다."); var au = new TCheck(I18n.F("{0} 를 켤 때 업데이트가 있는 앱을 바로 업데이트", Kit.Meta.Title)) { Checked = Kit.GetBool("apps.autoupdate", false) }; au.CheckedChanged += (s, e) => Kit.Set("apps.autoupdate", au.Checked); c.Full(au, Sub("건너뛴 버전은 빠집니다.")); if (Edition.BetaKey == "apps.beta") { var bt = new TCheck("앱의 베타 버전도 받기") { Checked = Edition.Prerelease }; bt.CheckedChanged += (s, e) => { LinuxApps.SetBeta(bt.Checked); _ = Refresh_(true); }; c.Full(bt, Sub("먼저 써 보는 판이라 멈추거나 설정이 바뀔 수 있습니다. 끄면 다음 정식 버전부터 받습니다.")); } c.Row("설치 폴더", L.Row(L.Mono(Tilde(LinuxApps.Root)), new TButton("열기", BtnKind.Normal, "folder", () => { Directory.CreateDirectory(LinuxApps.Root); Kit.Open(LinuxApps.Root); })));
            if (!(Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Contains(Kit.BinHome)) c.Full(L.Note(I18n.F("터미널에서 앱 명령을 쓰려면 PATH 에 {0} 이 있어야 합니다. 로그아웃했다가 다시 로그인하면 대부분 저절로 들어갑니다.", Tilde(Kit.BinHome))));
            if (!DesktopEntry.FuseOk) c.Full(L.Note("이 시스템에는 FUSE(fusermount)가 없어 앱을 풀어서 실행합니다. 켜는 데 조금 더 걸립니다. fuse3 꾸러미를 설치하고 앱을 다시 설치하면 빨라집니다.", true)); f.Children.Add(c);
            f.Children.Add(new TCard("앱 목록 옮기기", "설치한 앱 목록을 파일로 저장해 두면 다른 컴퓨터에서 한 번에 설치할 수 있습니다. 설정은 옮기지 않습니다. Windows 의 NowDock 과 같은 파일입니다.").Full(L.Row(new TButton("목록 내보내기…", BtnKind.Normal, "upload", () => _ = Export()), new TButton("목록 가져와서 설치…", BtnKind.Normal, "download", () => _ = Import()))));
            if (Edition.BetaKey == "apps.beta") f.Children.Add(new TCard("이 컴퓨터에서 지우기", "설치한 앱은 그대로 둡니다. 앱을 지우려면 '내 앱'에서 먼저 제거하세요.").Full(new TButton(I18n.F("{0} 지우기…", Kit.Meta.Title), BtnKind.Danger, "trash", () => _ = RemoveSelfDialog())));
        }
        async Task RemoveSelfDialog()
        {
            var data = new TCheck("설정과 기록도 지우기 (되돌릴 수 없음)"); if (await Dialogs.Custom(this, I18n.F("{0} 제거", Kit.Meta.Title), "프로그램 · 앱 메뉴 · 터미널 명령 · 자동 실행을 지웁니다.", new[] { "제거", "취소" }, b => b.Body.Children.Add(data), 480, true) != 0) return; bool all = data.Checked;
            var left = await Task.Run(() => Ops.RemoveSelf(all)); if (left.Count > 0) await Dialogs.Info(this, string.Join("\n\n", left)); QuitForUpdate();
        }
        void LabsCard(TCard c) { var p = new TCheck("🧪 여러 앱을 한꺼번에 받기 (3개까지)") { Checked = LauncherNow.Labs.On(LauncherNow.Labs.Parallel) }; p.CheckedChanged += (s, e) => LauncherNow.Labs.Set(LauncherNow.Labs.Parallel, p.Checked); c.Full(p, Sub("'모두 업데이트'가 빨라집니다. 느린 인터넷에서는 끄는 편이 낫습니다.")); }
        async Task Export() { if (!LinuxApps.All.Any(a => a.Installed)) { await Dialogs.Info(this, "설치한 앱이 없습니다."); return; } var f = await Files.Save(this, "목록 내보내기", "NowApps-" + DateTime.Now.ToString("yyyyMMdd") + ".json", null, ("NowDock 목록", new[] { "*.json" })); if (f == null) return; try { File.WriteAllText(f, AppList.Export()); Toast(I18n.F("저장했습니다: {0}", Path.GetFileName(f))); } catch (Exception ex) { await Dialogs.Error(this, Kit.Why(ex)); } }
        async Task Import()
        {
            var f = await Files.Open(this, "목록 가져오기", false, null, ("NowDock 목록", new[] { "*.json" }), ("모든 파일", new[] { "*" })); if (f == null || f.Length == 0) return; List<AppEntry> l; List<string> no; try { l = AppList.Read(File.ReadAllText(f[0]), out no).Select(x => x.a).ToList(); } catch (Exception ex) { await Dialogs.Error(this, I18n.T("읽지 못했습니다: ") + I18n.T(ex.Message)); return; }
            var want = l.Where(a => !a.Installed && a.Released).ToList(); string extra = (l.Any(a => a.Installed) ? "\n" + I18n.F("이미 설치됨: {0}", string.Join(", ", l.Where(a => a.Installed).Select(a => a.Name))) : "") + (no.Count > 0 ? "\n" + I18n.F("리눅스 판이 없음: {0}", string.Join(", ", no)) : ""); if (want.Count == 0) { await Dialogs.Info(this, I18n.T("새로 설치할 앱이 없습니다.") + extra); return; } var ck = new List<TCheck>(); if (await Dialogs.Custom(this, "목록 가져오기", I18n.T("고른 앱을 설치합니다.") + extra, new[] { "설치", "취소" }, b => { foreach (var a in want) { var c = new TCheck(a.Name + "  v" + a.Latest.VerText) { Checked = true }; ck.Add(c); b.Body.Children.Add(c); } }) == 0) await Do(want.Where((a, i) => ck[i].Checked).ToList(), "install");
        }

        // ── 일 ──
        async Task Do(List<AppEntry> apps, string op)
        {
            if (apps.Count == 0) return; var bad = new List<string>(); var done = new System.Collections.Concurrent.ConcurrentBag<AppEntry>(); var open = apps.Where(a => a.Installed && LinuxApps.Running(a).Count > 0).Select(a => a.Name).ToList(); string title = op == "install" ? "설치" : op == "update" ? "업데이트" : "다시 설치";
            Catalog.Working++; bool ok; try { ok = await Dialogs.Progress(this, title, async (p, ct) => await Task.Run(async () =>
            {
                var part = new double[apps.Count]; string msg = null; void Say(int k, double x, string m) { part[k] = x; if (m != null) msg = m; p(part.Sum() / apps.Count, apps.Count > 1 ? msg + "\n" + I18n.F("{0}개 중 {1}개 끝남", apps.Count, part.Count(q => q >= 1)) : msg); }
                async Task One(int k) { var a = apps[k]; string err = null; if (ct.IsCancellationRequested) err = "취소했습니다"; else try { await Ops.InstallAsync(a, (x, m) => Say(k, x, m), ct, op == "reinstall"); } catch (OperationCanceledException) { err = "취소했습니다"; } catch (Exception ex) { err = Kit.Why(ex); lock (bad) bad.Add(a.Name + ": " + I18n.T(err)); Kit.Log(title + " 실패 " + a.Name + ": " + ex); } Say(k, 1, null); Ops.History(title, a, err == null ? a.InstalledVersion : a.Latest?.VerText, err); if (err == null) done.Add(a); }
                if (apps.Count > 1 && LauncherNow.Labs.On(LauncherNow.Labs.Parallel)) { using var gate = new SemaphoreSlim(3); await Task.WhenAll(apps.Select(async (a, k) => { await gate.WaitAsync(); try { await One(k); } finally { gate.Release(); } })); } else for (int k = 0; k < apps.Count; k++) await One(k);
            }, CancellationToken.None)); } finally { Catalog.Working--; }
            await Task.Run(Catalog.RefreshInstalled); _key = null; OnCatalog(); if (bad.Count > 0) await Dialogs.Error(this, (done.IsEmpty ? "" : I18n.F("{0}개는 끝났고, 아래 앱은 하지 못했습니다.", done.Count) + "\n\n") + string.Join("\n", bad)); else if (ok) Toast(open.Count > 0 ? I18n.F("끝났습니다. 켜져 있던 {0} 은(는) 껐다가 다시 켜면 새 버전입니다.", string.Join(", ", open)) : op == "install" ? I18n.F("{0} 을(를) 설치했습니다. 앱 메뉴에서도 열 수 있습니다.", string.Join(", ", apps.Select(a => a.Name))) : I18n.F("{0} 을(를) 업데이트했습니다.", string.Join(", ", apps.Select(a => a.Name))));
        }
        async Task RemoveDialog(AppEntry a)
        {
            if (LinuxApps.Of(a).Source == "system") { await Dialogs.Command(this, I18n.F("{0} 은(는) 시스템 꾸러미로 설치되어 있습니다. 터미널에서 이 명령으로 지우세요.", a.Name), Ops.SystemRemove(LinuxApps.Of(a).Cmd), "제거"); return; } if (LinuxApps.Running(a).Count > 0) { await Dialogs.Info(this, I18n.F("{0} 이(가) 켜져 있습니다. 끄고 다시 해 주세요.", a.Name)); return; }
            var data = new TCheck("설정과 기록도 지우기 (되돌릴 수 없음)"); if (await Dialogs.Custom(this, I18n.F("{0} 제거", a.Name), "프로그램 · 앱 메뉴 · 터미널 명령 · 자동 실행을 지웁니다.", new[] { "제거", "취소" }, b => b.Body.Children.Add(data), 480, true) != 0) return; bool all = data.Checked; string v = a.InstalledVersion;
            var bad = await Task.Run(() => { Edition.BeforeChange(new List<AppEntry> { a }, all ? "purge" : "uninstall", (x, m) => { }); return Ops.Remove(a, all); }); Ops.History(all ? "완전 삭제" : "제거", a, v, bad.Count == 0 ? null : string.Join("; ", bad)); _key = null; OnCatalog(); if (bad.Count > 0) await Dialogs.Error(this, string.Join("\n", bad)); else Toast(I18n.F("{0} 을(를) 제거했습니다.", a.Name));
        }
        async Task Versions(AppEntry a)
        {
            List<ReleaseInfo> l = null; string bad = null; bool got = await Dialogs.Progress(this, "버전 고르기", async (p, ct) => { p(-1, "버전 목록을 받는 중…"); try { l = await Task.Run(() => LinuxApps.ChoicesAsync(a), ct); } catch (OperationCanceledException) { throw; } catch (Exception ex) { bad = Kit.Why(ex); } }); if (bad != null) { await Dialogs.Error(this, bad); return; } if (!got || l == null) return; if (l.Count == 0) { await Dialogs.Info(this, "설치할 수 있는 버전이 없습니다."); return; }
            int first = Math.Max(0, l.FindIndex(r => !r.Pre)); int i = await Dialogs.Pick(this, I18n.F("{0} 의 어느 버전을 설치할까요? (지금 v{1})", a.Name, a.InstalledVersion ?? "?"), l.Select(r => "v" + r.VerText + (r.Published > DateTime.MinValue ? "  ·  " + r.Published.ToLocalTime().ToString("yyyy-MM-dd") : "") + (r.Pre ? "  ·  " + I18n.T("베타") : "") + (r.Ver == a.InstalledVer ? "  ·  " + I18n.T("지금 버전") : "")).ToList(), first, "버전 고르기"); if (i < 0) return; var pick = l[i]; bool old = a.InstalledVer != null && pick.Ver < a.InstalledVer;
            if (old && !await Dialogs.Confirm(this, I18n.F("{0} 을(를) v{1} 로 되돌릴까요?", a.Name, pick.VerText) + "\n\n" + I18n.T("옛 버전은 새 버전이 만든 설정을 읽지 못할 수 있습니다."), "되돌리기", danger: true)) return; string err = null; Catalog.Working++; bool ok; try { ok = await Dialogs.Progress(this, "설치", async (p, ct) => { try { await Task.Run(() => Ops.InstallAsync(a, pick, pick.Match(a.AssetPattern), p, ct), ct); } catch (OperationCanceledException) { throw; } catch (Exception ex) { err = Kit.Why(ex); } }); } finally { Catalog.Working--; }
            Ops.History("버전 바꾸기", a, pick.VerText, err ?? (ok ? null : "취소했습니다")); _key = null; OnCatalog(); if (err != null) await Dialogs.Error(this, a.Name + ": " + I18n.T(err)); else if (ok) Toast(I18n.F("{0} v{1} 을(를) 설치했습니다.", a.Name, pick.VerText));
        }
        async Task NotesDialog(AppEntry a)
        {
            var l = Catalog.RecentReleases(a).Where(r => a.InstalledVer == null || r.Ver > a.InstalledVer).Take(a.Installed ? 20 : 1).ToList(); if (l.Count == 0 && a.Latest != null) l.Add(a.Latest); bool up = a.HasUpdate && LinuxApps.Of(a).Source == "now";
            int r_ = await Dialogs.Custom(this, I18n.F("{0} 변경 내역", a.Name), null, up ? new[] { "업데이트", "닫기" } : new[] { "닫기" }, b => { foreach (var r in l) { b.Body.Children.Add(L.Bold("v" + r.VerText + (r.Published > DateTime.MinValue ? "  ·  " + r.Published.ToLocalTime().ToString("yyyy-MM-dd") : ""))); b.Body.Children.Add(UpdateUi.Markdown(r.Notes)); } }, 620); if (up && r_ == 0) await Do(new List<AppEntry> { a }, "update");
        }

        // ── 처음 설정 ──
        bool _self = true;
        public override IEnumerable<WizardStep> WizardSteps()
        {
            yield return Wizard.Look(); if (!Ops.SelfInstalled) yield return new WizardStep(I18n.F("{0} 설치", Kit.Meta.Title), "받은 파일 하나로도 쓸 수 있지만, 설치해 두면 앱 메뉴에 나오고 스스로 업데이트하기 쉽습니다.", p => { var c = new TCheck(I18n.F("내 계정에 설치하고 앱 메뉴 · 터미널 명령({0})에 등록", Kit.Meta.Cmd)) { Checked = _self }; c.CheckedChanged += (s, e) => _self = c.Checked; p.Children.Add(new TCard().Full(c, Sub(I18n.F("자리: {0}. 처음 설정이 끝나면 설치한 것으로 다시 켭니다. 받은 파일은 지워도 됩니다.", Tilde(LinuxApps.Root))))); }, () => { Kit.Set("self.install", _self); return Task.FromResult<string>(null); });
            yield return new WizardStep("어떤 앱을 쓸까요", "고른 앱은 처음 설정이 끝나면 바로 설치합니다. 나중에 '둘러보기'에서 고를 수도 있습니다.", host =>
            {
              // 처음 켤 때는 목록을 받는 중일 수 있음: 받으면 다시 채움
              var p = new StackPanel(); host.Children.Add(p); void Again() => Dispatcher.UIThread.Post(Fill); p.AttachedToVisualTree += (s, e) => Catalog.Changed += Again; p.DetachedFromVisualTree += (s, e) => Catalog.Changed -= Again; _first?.ContinueWith(_ => Again()); Fill(); void Fill()
              {
                p.Children.Clear(); if (LinuxApps.All.Any(a => LinuxApps.OnlyBeta(a) != null) || Edition.Prerelease) { var bt = new TCheck("베타 버전만 있는 앱도 보기") { Checked = Edition.Prerelease, IsEnabled = !_busy, Margin = new Thickness(0, 0, 0, 10) }; bt.CheckedChanged += (s, e) => { LinuxApps.SetBeta(bt.Checked); _ = Refresh_(true); }; p.Children.Add(bt); } if (_first is { IsCompleted: false } && !LinuxApps.All.Any(a => a.Released)) { p.Children.Add(L.Text("앱 목록을 받는 중입니다…", true)); p.Children.Add(new TProgress(240) { Value = -1, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) }); return; }
                var l = LinuxApps.All.Where(a => !a.Installed && (a.Released || _first == null)).ToList(); if (l.Count == 0 && (Offline || !LinuxApps.All.Any(a => a.Installed))) { p.Children.Add(L.Text(Offline ? "인터넷에 연결되지 않아 앱 목록을 받지 못했습니다. 나중에 '둘러보기'에서 고를 수 있습니다." : "지금 설치할 수 있는 리눅스 앱이 없습니다. 나오면 '둘러보기'에 보입니다.", true)); return; } var sel = Kit.Get("wizard.install").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(); if (l.Count == 0) { p.Children.Add(L.Text("설치할 수 있는 앱을 모두 설치했습니다.", true)); return; }
                p.Children.Add(new TGrid(270, l.Select(a => { var c = new TCheck(a.Name) { Checked = sel.Contains(a.Id) }; c.CheckedChanged += (s, e) => { if (c.Checked) sel.Add(a.Id); else sel.Remove(a.Id); Kit.Set("wizard.install", string.Join(",", sel)); }; var ic = new AppIcon(a, 38) { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(ic, Dock.Left); return (Control)new TCard(null, null, true) { Padding = new Thickness(14, 10) }.Full(new DockPanel { Children = { ic, L.Stack(c, L.Text(a.DescText, true)) } }); }).ToArray()));
              }
            }) { When = () => _first is { IsCompleted: false } || LinuxApps.All.Any(a => !a.Installed) }; yield return Wizard.System_(Ops.SelfInstalled);
        }

        // ── 검수용 ──
        void ShotScenes()
        {
            Shot.Scenes["others"] = w => { Kit.Set("apps.others", true); ((MainWindow)w).ShowPage("browse"); Kit.Set("apps.others", null); return Task.CompletedTask; }; Shot.Scenes["versions"] = w => { _ = Versions(LinuxApps.All.First()); return Task.Delay(500); };
            Shot.Scenes["remove"] = w => { var a = LinuxApps.All.First(); ((MainWindow)w).ShowPage("mine"); _ = RemoveDialog(a); return Task.CompletedTask; }; Shot.Scenes["notes"] = w => { _ = NotesDialog(LinuxApps.All.First(a => a.Latest?.Notes.Length > 0)); return Task.CompletedTask; };
            Shot.Scenes["progress"] = w => { _ = Dialogs.Progress(this, "업데이트", async (p, ct) => { p(.42, I18n.F("{0} v{1} 받는 중… {2}%", "PackRat", "1.12.0", 42) + "\n" + I18n.F("{0}개 중 {1}개 끝남", 3, 1)); await Task.Delay(60000, ct); }); return Task.CompletedTask; };
        }
    }
}
