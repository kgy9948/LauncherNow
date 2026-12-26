// NowDock L (NowDock 의 리눅스 판): 창 또는 명령줄 (nowdock list | install | update | remove | open | export | import)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    static partial class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Kit.Meta = new AppMeta
            {
                Name = "NowDock", Title = "NowDock L", OldNames = new[] { "LauncherNow" }, Repo = "kgy9948/NowDock", Brand = Color.FromArgb(0x14, 0x7A, 0x52), BrandDark = Color.FromArgb(0x1C, 0xAA, 0x72), DescKo = "Now 시리즈 앱을 설치 · 업데이트 · 실행하는 런처", DescEn = "Install, update and open the Now apps", CanAutostart = true,
                UpdateKo = "런처만 새 버전으로 바뀝니다. 설치해 둔 Now 앱은 '내 앱'에서 따로 업데이트하세요.", UpdateEn = "Only the launcher is updated. Update your Now apps from 'My apps'.",
                Boot = () => (BootScene.Light, BootScene.Dark, BootScene.Ms, BootScene.Parts),
            };
            Edition.Release = LinuxApps.LatestAsync; Edition.Setup(); Edition.Prerelease = Kit.GetBool(Edition.BetaKey, false); return NowApp.Run(args, Kit.Meta, () => { Catalog.LoadLocal(); return new MainWindow(); }, CliMain, Help);
        }

        static void Help()
        {
            Cli.Out(Kit.Meta.Title + " " + Kit.Version + " — " + (I18n.En ? Kit.Meta.DescEn : Kit.Meta.DescKo)); Cli.Out(""); Cli.Out(I18n.F("사용법: {0} <명령> [옵션] [--json] [-y]", Kit.Meta.Cmd)); Cli.Out("");
            foreach (var (u, d) in new[] {
                ("list [--offline] [--all]", "리눅스에서 쓰는 Now 앱: 설치한 버전 · 최신 버전 (--all: 다른 기기의 앱도)"), ("install <앱>...", "설치 (내 계정에만, 관리자 권한 없음)"), ("update [<앱>... | --all]", "업데이트 (앱을 안 주면 업데이트가 있는 것 모두)"),
                ("remove <앱>... [--data]", "제거 (--data: 설정 · 기록까지)"), ("versions <앱>", "고를 수 있는 버전 (베타 포함)"), ("switch <앱> <버전>", "그 버전으로 설치 · 바꾸기"), ("notes <앱>", "달라진 점"), ("history", "이 런처로 한 설치 · 업데이트 · 제거"), ("open <앱> [인자...]", "실행"), ("export [<파일>]", "설치한 앱 목록을 저장 (파일을 안 주면 화면에)"), ("beta [on|off]", "베타 버전도 받을지 (list · install · update 에 --beta 를 붙이면 그때만)"), ("import <파일>", "목록 파일의 앱 중 없는 것을 설치 (Windows 에서 만든 목록도 됨)"), ("remove-self [--data]", "런처 자신을 지우기 (설치한 앱은 그대로, --data: 설정 · 기록까지)") }.Concat(Edition.Help)) { Cli.Out("  " + u); Cli.Out("      " + I18n.T(d)); }
        }

        internal static async Task Load(bool online)
        {
            Catalog.LoadLocal(); if (!online) return; await Catalog.FetchRemoteAsync().ConfigureAwait(false); await Catalog.FetchReleasesAsync(true).ConfigureAwait(false);
        }
        internal static AppEntry Find(string id) => Catalog.Find(LinuxApps.All, id) ?? LinuxApps.All.FirstOrDefault(x => string.Equals(LinuxApps.Of(x).Cmd, id, StringComparison.OrdinalIgnoreCase));

        static int? CliMain(string cmd, List<string> a)
        {
            using var cts = new CancellationTokenSource(); Console.CancelKeyPress += (s, e) => { e.Cancel = true; cts.Cancel(); }; if (cmd is "version" or "--version" or "self-update" or "autostart" or "menu") { if (cmd == "self-update" && !Edition.Gate(true)) return 3; if (Edition.Command(cmd, a, cts.Token) is int c0) return c0; return null; }
            if (cmd is not ("list" or "ls" or "install" or "update" or "upgrade" or "remove" or "uninstall" or "open" or "export" or "import" or "beta" or "versions" or "switch" or "notes" or "history" or "remove-self") && !Edition.Help.Any(h => h.Item1.Split(' ')[0] == cmd)) return null; if (!Edition.Gate(true)) return 3; if (Edition.Command(cmd, a, cts.Token) is int code) return code;
            if (cmd is "list" or "ls" or "install" or "update" or "upgrade" && Cli.Flag(a, "--beta")) Edition.Prerelease = true;
            switch (cmd)
            {
                case "beta": if (a.Count > 0) { if (a[0] is not ("on" or "off")) { Cli.Err("beta on 또는 beta off"); return 2; } LinuxApps.SetBeta(a[0] == "on"); } if (Cli.Json) Cli.JsonOut(MiniJson.O("beta", Edition.Prerelease)); else Cli.Out(Edition.Prerelease ? "베타 버전도 받습니다." : "정식 버전만 받습니다."); return 0;
                case "list": case "ls": return List(a); case "install": return Do(a, "install", cts.Token); case "update": case "upgrade": return Do(a, "update", cts.Token); case "remove": case "uninstall": return Remove(a);
                case "open":
                    if (a.Count == 0) { Cli.Err("앱 이름을 주세요."); return 2; } Load(false).Wait(); var o = Find(a[0]); if (o == null) { Cli.Err(I18n.F("없는 앱: {0} ({1} list)", a[0], Kit.Meta.Cmd)); return 2; } if (!o.Installed) { Cli.Err(I18n.F("{0}: 설치되어 있지 않음", o.Name)); return 1; }
                    bool ok = Ops.Open(o, a.Skip(1).ToArray()); if (Cli.Json) Cli.JsonOut(MiniJson.O("id", o.Id, "opened", ok)); return ok ? 0 : 1;
                case "versions": case "switch":
                    if (a.Count < (cmd == "switch" ? 2 : 1)) { Cli.Err(cmd == "switch" ? "앱 이름과 버전을 주세요." : "앱 이름을 주세요."); return 2; } Load(true).Wait(); var va = Find(a[0]); if (va == null) { Cli.Err(I18n.F("없는 앱: {0} ({1} list)", a[0], Kit.Meta.Cmd)); return 2; } var vl = LinuxApps.ChoicesAsync(va).GetAwaiter().GetResult();
                    if (cmd == "versions") { if (Cli.Json) Cli.JsonOut(vl.Select(r => (object)MiniJson.O("version", r.VerText, "beta", r.Pre, "date", r.Published.ToString("yyyy-MM-dd"), "file", r.Match(va.AssetPattern), "installed", r.Ver == va.InstalledVer)).ToList()); else if (vl.Count == 0) Cli.Out("설치할 수 있는 버전이 없습니다."); else Cli.Table(new[] { "버전", "날짜", "" }, vl.Select(r => (IList<string>)new[] { r.VerText, r.Published.ToString("yyyy-MM-dd"), (r.Pre ? I18n.T("베타") + " " : "") + (r.Ver == va.InstalledVer ? I18n.T("지금 버전") : "") })); return 0; }
                    var vw = vl.FirstOrDefault(r => r.Ver == Updater.Parse(a[1])); if (vw == null) { Cli.Err(I18n.F("{0} 에 v{1} 이(가) 없습니다.", va.Name, a[1])); return 2; } if (LinuxApps.Of(va).Source is "system" or "tar") { Cli.Err("다른 방법으로 설치한 앱이라 앱에서 직접 업데이트하세요"); return 1; }
                    string ve = null; try { Ops.InstallAsync(va, vw, vw.Match(va.AssetPattern), (p, m) => Cli.Progress(m), cts.Token).GetAwaiter().GetResult(); } catch (OperationCanceledException) { throw; } catch (Exception ex) { ve = Kit.Why(ex); } Cli.ProgressEnd(); Ops.History("버전 바꾸기", va, vw.VerText, ve); if (Cli.Json) Cli.JsonOut(MiniJson.O("id", va.Id, "ok", ve == null, "reason", ve, "version", va.InstalledVersion)); else if (ve == null) Cli.Out(va.Name + ": " + I18n.F("v{0} 을 설치했습니다", va.InstalledVersion)); else Cli.Err("! " + va.Name + ": " + I18n.T(ve)); return ve == null ? 0 : 1;
                case "notes": if (a.Count == 0) { Cli.Err("앱 이름을 주세요."); return 2; } Load(true).Wait(); var na = Find(a[0]); if (na == null) { Cli.Err(I18n.F("없는 앱: {0} ({1} list)", a[0], Kit.Meta.Cmd)); return 2; } string nt = Notes.For(na)?.Replace("\r", ""); if (Cli.Json) Cli.JsonOut(MiniJson.O("id", na.Id, "latest", na.Latest?.VerText, "notes", nt)); else Cli.Out(nt ?? "변경 내역이 없습니다."); return 0;
                case "history": var hl = Ops.ReadHistory(); if (Cli.Json) Cli.JsonOut(hl.Select(h => (object)MiniJson.O("time", h[0], "app", h[1], "op", h[2], "version", h[3], "result", h[4])).ToList()); else if (hl.Count == 0) Cli.Out("아직 기록이 없습니다."); else Cli.Table(new[] { "시간", "앱", "작업", "버전", "결과" }, hl.Take(100).Select(h => (IList<string>)new[] { h[0], h[1], I18n.T(h[2]), h[3], I18n.T(h[4]) })); return 0;
                case "remove-self":
                    bool sd = Cli.Flag(a, "--data"); if (!Cli.Confirm(I18n.F(sd ? "{0} 을(를) 설정 · 기록까지 지울까요? 되돌릴 수 없습니다." : "{0} 을(를) 제거할까요? (설정은 남김)", Kit.Meta.Title))) return 1; var left = Ops.RemoveSelf(sd); foreach (var m in left) Cli.Err(m); if (left.Count == 0) Cli.Out(Kit.Meta.Title + ": " + I18n.T("제거했습니다")); return left.Count == 0 ? 0 : 1;
                case "export": Load(false).Wait(); string json = AppList.Export(); if (a.Count == 0) { Console.WriteLine(json); return 0; } File.WriteAllText(a[0], json); Cli.Out(I18n.F("앱 {0}개를 저장했습니다: {1}", LinuxApps.All.Count(x => x.Installed), a[0])); return 0;
                case "import":
                    if (a.Count == 0) { Cli.Err("목록 파일을 주세요 (nowdock export 로 만든 것)."); return 2; } Load(true).Wait(); var l = AppList.Read(File.ReadAllText(a[0]), out var unknown); foreach (var u in unknown) Cli.Out(u + ": " + I18n.T("리눅스 판이 없음 (건너뜀)")); var want = l.Select(x => x.a).Where(x => !x.Installed && x.Released).ToList(); if (want.Count == 0) { Cli.Out("새로 설치할 앱이 없습니다."); return 0; }
                    foreach (var x in want) Cli.Out("  " + x.Name); return Cli.Confirm(I18n.F("위 {0}개를 설치할까요?", want.Count)) ? Do(want.Select(x => x.Id).ToList(), "install", cts.Token, false) : 1;
            }
            return null;
        }

        static object Row(AppEntry x) => MiniJson.O("id", x.Id, "platform", LinuxApps.Of(x).Kind.ToString().ToLowerInvariant(), "installed", x.Installed, "version", x.InstalledVersion, "latest", x.Latest?.Ver?.ToString(3), "available", x.Released, "beta", x.Beta, "error", x.CheckError, "update", x.HasUpdate, "skipped", x.Skipped, "source", LinuxApps.Of(x).Source, "cmd", LinuxApps.Of(x).Cmd, "path", LinuxApps.Of(x).File);
        static int List(List<string> a)
        {
            bool online = !Cli.Flag(a, "--offline"), all = Cli.Flag(a, "--all"); Load(online).Wait(); var apps = LinuxApps.All.ToList(); if (Cli.Json) { Cli.JsonOut((all ? Catalog.Apps : apps).Select(Row).ToList()); return 0; }
            if (apps.Count == 0) Cli.Out("지금 설치할 수 있는 리눅스 앱이 없습니다. 나오면 여기에 보입니다."); else Cli.Table(new[] { "앱", "설치한 버전", "최신", "" }, apps.Select(x => (IList<string>)new[] { x.Name, x.Installed ? (x.InstalledVersion ?? "?") + x.BetaText + (LinuxApps.Of(x).Source == "now" ? "" : " (" + I18n.T(LinuxApps.Of(x).Source == "system" ? "시스템 꾸러미" : "직접 설치") + ")") : "-", x.Released ? x.Latest.VerText : !online || x.Installed && !LinuxApps.NotChecked(x) ? "" : I18n.T(LinuxApps.NotChecked(x) ? "확인하지 못함" : "준비 중"), x.HasUpdate ? I18n.T(x.Skipped ? "업데이트 있음 (건너뜀)" : "업데이트 있음") : LinuxApps.OnlyBeta(x) is { } b ? I18n.F("베타 v{0} 있음 (--beta)", b.VerText) : "" }));
            if (all) foreach (var k in new[] { AppKind.Windows, AppKind.Android, AppKind.Minecraft }) { var l = Catalog.Apps.Where(x => LinuxApps.Of(x).Kind == k).ToList(); if (l.Count > 0) { Cli.Out(""); Cli.Out(I18n.T(k == AppKind.Windows ? "Windows 앱" : k == AppKind.Android ? "Android 앱" : "마인크래프트 팩") + ": " + string.Join(", ", l.Select(x => x.Name))); } }
            int n = apps.Count(x => x.HasUpdate && !x.Skipped); if (n > 0) { Cli.Out(""); Cli.Out(I18n.F("업데이트 {0}개 — {1} update", n, Kit.Meta.Cmd)); } return 0;
        }
        static List<AppEntry> Pick(List<string> ids, out int bad) { var l = new List<AppEntry>(); bad = 0; foreach (var id in ids) { var x = Find(id); if (x == null) { var w = Catalog.Find(Catalog.Apps, id); Cli.Err(w != null ? I18n.F("{0}: 리눅스 판이 없음", w.Name) : I18n.F("없는 앱: {0} ({1} list)", id, Kit.Meta.Cmd)); bad = 2; } else if (!l.Contains(x)) l.Add(x); } return l; }
        static int Do(List<string> ids, string op, CancellationToken ct, bool load = true)
        {
            bool all = Cli.Flag(ids, "--all"); if (load) Load(true).Wait(); var apps = Pick(ids, out int bad); if (bad != 0) return bad; bool every = op == "update" && (all || ids.Count == 0); if (every) apps = LinuxApps.All.Where(x => x.HasUpdate && !x.Skipped && LinuxApps.Of(x).Source == "now").ToList();
            // 설치한 앱 가운데 새 버전을 알아보지 못한 것: 모두 최신이라고 하지 않고, 끝낼 때 실패로 알림
            var blind = every ? LinuxApps.All.Where(x => x.Installed && LinuxApps.Of(x).Source == "now" && LinuxApps.NotChecked(x)).ToList() : new List<AppEntry>(); string blindText = I18n.T("새 버전을 확인하지 못했습니다") + ": " + string.Join(", ", blind.Select(x => x.Name)) + (blind.FirstOrDefault()?.CheckError is { } ce ? " — " + I18n.T(ce) : "");
            if (apps.Count == 0) { if (Cli.Json) Cli.JsonOut(blind.Select(x => (object)MiniJson.O("id", x.Id, "ok", false, "reason", x.CheckError, "version", x.InstalledVersion)).ToList()); else if (every && blind.Count > 0) Cli.Err(blindText); else Cli.Out(every ? "모두 최신입니다." : "앱 이름을 주세요."); return every ? blind.Count > 0 ? 1 : 0 : 2; } var res = new List<object>(); int fail = 0;
            foreach (var x in apps)
            {
                string src = LinuxApps.Of(x).Source, why = op == "install" && x.Installed ? "이미 설치됨 (업데이트는 update)" : op == "update" && !x.Installed ? "설치되어 있지 않음" : !x.Released ? LinuxApps.NotChecked(x) ? I18n.T("확인하지 못함") + " — " + I18n.T(x.Latest?.Error ?? "") : LinuxApps.OnlyBeta(x) is { } beta ? I18n.F("베타 v{0} 만 있음 (--beta 를 붙이면 설치)", beta.VerText) : "받을 수 있는 리눅스 릴리스가 없음" : op == "update" && !x.HasUpdate ? "이미 최신" : src is "system" or "tar" ? "다른 방법으로 설치한 앱이라 앱에서 직접 업데이트하세요" : null;
                if (why != null) { bool fine = why == "이미 최신" || op == "install" && x.Installed; if (fine) Cli.Out(x.Name + ": " + I18n.T(why)); else { Cli.Err("! " + x.Name + ": " + I18n.T(why)); fail++; } res.Add(MiniJson.O("id", x.Id, "ok", fine, "reason", I18n.T(why), "version", x.InstalledVersion)); continue; }
                string err = null; try { Ops.InstallAsync(x, (p, m) => Cli.Progress(m), ct).GetAwaiter().GetResult(); } catch (OperationCanceledException) { Cli.ProgressEnd(); Ops.History(op == "install" ? "설치" : "업데이트", x, x.Latest?.VerText, "취소했습니다"); throw; } catch (Exception ex) { err = Kit.Why(ex); Kit.Log("설치 실패 " + x.Name + ": " + ex); fail++; }
                Cli.ProgressEnd(); Ops.History(op == "install" ? "설치" : "업데이트", x, x.Latest?.VerText, err); if (err == null) Cli.Out(x.Name + ": " + I18n.F(op == "install" ? "v{0} 을 설치했습니다" : "v{0} 로 업데이트했습니다", x.InstalledVersion)); else Cli.Err("! " + x.Name + ": " + I18n.T(err)); res.Add(MiniJson.O("id", x.Id, "ok", err == null, "reason", err, "version", x.InstalledVersion));
            }
            if (blind.Count > 0) { fail++; Cli.Err(blindText); foreach (var x in blind) res.Add(MiniJson.O("id", x.Id, "ok", false, "reason", x.CheckError, "version", x.InstalledVersion)); }
            if (Cli.Json) Cli.JsonOut(res); else if (op == "install" && fail == 0 && !(Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Contains(Kit.BinHome)) Cli.Out(I18n.F("터미널 명령으로 쓰려면 PATH 에 {0} 을 넣으세요.", Kit.BinHome)); return fail > 0 ? 1 : 0;
        }
        static int Remove(List<string> ids)
        {
            bool data = Cli.Flag(ids, "--data"); Load(false).Wait(); var apps = Pick(ids, out int bad); if (bad != 0) return bad; if (apps.Count == 0) { Cli.Err("앱 이름을 주세요."); return 2; } foreach (var x in apps.Where(x => !x.Installed && !data).ToList()) { Cli.Out(x.Name + ": " + I18n.T("설치되어 있지 않음")); apps.Remove(x); }
            if (apps.Count == 0) { if (Cli.Json) Cli.JsonOut(new List<object>()); return 0; } if (!Cli.Confirm(I18n.F(data ? "{0} 을(를) 설정 · 기록까지 지울까요? 되돌릴 수 없습니다." : "{0} 을(를) 제거할까요? (설정은 남김)", string.Join(", ", apps.Select(x => x.Name))))) return 1; var res = new List<object>(); int fail = 0;
            foreach (var x in apps) { string v = x.InstalledVersion; Edition.BeforeChange(new List<AppEntry> { x }, data ? "purge" : "uninstall", (p, m) => { }); var e = Ops.Remove(x, data); Ops.History(data ? "완전 삭제" : "제거", x, v, e.Count == 0 ? null : string.Join("; ", e)); if (e.Count > 0) { fail++; foreach (var m in e) Cli.Err("! " + m); } else Cli.Out(x.Name + ": " + I18n.T("제거했습니다")); res.Add(MiniJson.O("id", x.Id, "ok", e.Count == 0, "reason", e.Count == 0 ? null : string.Join("; ", e))); }
            if (Cli.Json) Cli.JsonOut(res); return fail > 0 ? 1 : 0;
        }
    }
}
