using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using NowKit;

namespace LauncherNow
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Kit.Meta = new AppMeta
            {
                Name = "LauncherNow", Repo = "kgy9948/LauncherNow", Brand = Color.FromArgb(0x4F, 0x6B, 0xFF),
                DescKo = "Now 시리즈 런처 · 컴패니언", DescEn = "Now series launcher and companion",
                UpdateKo = "런처만 새 버전으로 바뀝니다. 설치해 둔 다른 Now 앱은 앱 목록에서 따로 업데이트하세요.",
                UpdateEn = "Only the launcher is updated. Update your other Now apps from the app list.",
                NeedsAdmin = false, ExtraThemes = true, Cli = true,
            };
            if (Updater.HandleApplyUpdate(args)) return 0;
            if (args.Length >= 3 && args[0] == "--worker") return Ops.Worker(args[1], args[2]);
            // 제거 프로그램(setup.ini cleanup.exec)이 부름: 실험실이 바꾼 시스템 값을 원래대로 (창 · 출력 없음)
            if (args.Length >= 1 && args[0] == "--labs-revert") { var errs = Tune.RevertAll(); foreach (var e in errs) Kit.Log("되돌리기 실패: " + e); return errs.Count == 0 ? 0 : 1; }
            if (args.Length >= 2 && args[0] == "--shot") { DevShot.Run(args, () => { Catalog.LoadLocal(); return new MainForm(); }); return 0; }
            if (args.Length > 0 && (!args[0].StartsWith("--") || args[0] == "--help" || args[0] == "-h")) return CliMain(args);
            if (args.Length >= 2 && args[0] == "--wizard-shot") { FirstRun.Shot(args); return 0; }
            if (!Kit.SingleInstance()) return 0;
            FirstRun.Detect();   // 설정 파일이 없던 첫 실행이면 창을 띄운 뒤 설정 마법사
            Startup.Heal();
            if (args.Contains(Startup.MinArg)) MainForm.StartMinimized = true;
            Catalog.LoadLocal();
            Kit.RunGui(() => new MainForm());
            return 0;
        }

        // ═══════════ CLI: 목록 · 설치 · 업데이트 · 제거 (스크립트로 Now 시리즈 관리) ═══════════
        static int CliMain(string[] argv)
        {
            Cli.Begin();
            var a = Cli.Parse(argv);
            string cmd = a.Count > 0 ? a[0].ToLowerInvariant() : "help"; if (a.Count > 0) a.RemoveAt(0);
            var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (s, e) => { e.Cancel = true; cts.Cancel(); };
            try
            {
                switch (cmd)
                {
                    case "list": case "ls": return ListCmd(a);
                    case "install": return DoCmd(a, "install", cts.Token);
                    case "update": case "upgrade": return DoCmd(a, "update", cts.Token);
                    case "uninstall": case "remove": return DoCmd(a, "uninstall", cts.Token);
                    case "purge": return PurgeCmd(a, cts.Token);
                    case "export": return ExportCmd(a);
                    case "import": return ImportCmd(a, cts.Token);
                    case "labs": return LabsCmd(a);
                    case "version": Cli.Out("LauncherNow " + Kit.Version); return 0;
                    case "help": case "-h": case "--help": case "/?": Help(); return 0;
                    default: Cli.Err(I18n.F("알 수 없는 명령: {0}", cmd)); Help(); return 2;
                }
            }
            catch (OperationCanceledException) { Cli.ProgressEnd(); Cli.Err(I18n.T("취소했습니다")); return 130; }
            catch (Exception ex) { Cli.ProgressEnd(); Cli.Err(I18n.T(ex.GetBaseException().Message)); return 1; }
        }

        static void Help()
        {
            Cli.Out("LauncherNow " + Kit.Version + " — " + I18n.T("Now 시리즈 런처 · 컴패니언"));
            Cli.Out("");
            Cli.Out(I18n.T("사용법: launchernow <명령> [옵션] [--json] [-y]"));
            Cli.Out("");
            foreach (var (u, d) in new[] {
                ("list [--offline]", "Now 시리즈 앱: 설치한 버전 · 최신 버전 · 업데이트 (--offline: 릴리스 확인 안 함)"),
                ("install <앱>...", "설치 (모든 사용자용은 관리자 권한 요청 한 번)"),
                ("update [<앱>... | --all]", "업데이트 (--all 또는 앱을 안 주면 업데이트가 있는 것 모두)"),
                ("uninstall <앱>...", "제거 (설정은 남김)"),
                ("export [<파일>]", "설치한 앱 목록을 파일(JSON)로 저장 (파일을 안 주면 화면에)"),
                ("import <파일>", "목록 파일의 앱 중 설치 안 된 것을 목록에 적힌 위치로 설치"),
                ("labs [revert]", "실험실 기능 상태 (revert: 모두 끄고 실험실이 바꾼 시스템 값을 원래대로)"),
                ("purge <앱>... | --all [--self]", "완전 삭제: 설정 · 기록 · 시작 프로그램 · 방화벽 · 드라이버 · 남은 폴더까지 (--all: 설치된 것과 흔적이 남은 것 모두, --self: LauncherNow 도 마지막에)") })
            { Cli.Out("  " + u); Cli.Out("      " + I18n.T(d)); }
        }

        static void Load(bool online)
        {
            Catalog.LoadLocal();
            if (!online) return;
            try { Catalog.FetchRemoteAsync().Wait(); } catch { }
            Catalog.RefreshInstalled();
            Catalog.FetchReleasesAsync(true).Wait();
        }
        static IEnumerable<AppEntry> PcApps => Catalog.Apps.Where(x => x.IsPc);

        static int ListCmd(List<string> a)
        {
            bool online = !Cli.Flag(a, "--offline");
            Load(online);
            var apps = PcApps.ToList();
            if (Cli.Json)
            {
                Cli.JsonOut(apps.Select(x => (object)new Dictionary<string, object> { ["id"] = x.Id, ["installed"] = x.Installed, ["version"] = x.InstalledVersion, ["latest"] = x.Latest?.Ver?.ToString(3), ["update"] = x.HasUpdate, ["skipped"] = x.Skipped, ["allUsers"] = x.AllUsers, ["dir"] = x.InstallDir }).ToList());
                return 0;
            }
            Cli.Table(new[] { I18n.T("앱"), I18n.T("설치한 버전"), I18n.T("최신"), "" }, apps.Select(x => (IList<string>)new[]
            {
                x.Name, x.Installed ? (x.InstalledVersion ?? "?") + (x.AllUsers ? "" : " (" + I18n.T("사용자") + ")") : "-",
                x.Latest == null ? (online ? "?" : "") : x.Latest.Error != null ? I18n.T("릴리스 없음") : x.Latest.VerText,
                x.HasUpdate ? I18n.T(x.Skipped ? "업데이트 있음 (건너뜀)" : "업데이트 있음") : ""
            }));
            int n = apps.Count(x => x.HasUpdate && !x.Skipped);
            if (n > 0) Cli.Out(I18n.F("업데이트 {0}개 — launchernow update --all", n));
            return 0;
        }

        static AppEntry Find(string id) => PcApps.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Name, id, StringComparison.OrdinalIgnoreCase));

        static int PurgeCmd(List<string> a, CancellationToken ct)
        {
            bool all = Cli.Flag(a, "--all"), self = Cli.Flag(a, "--self");
            Load(false);
            var apps = new List<AppEntry>();
            foreach (var id in a)
            {
                var x = Find(id);
                if (x == null) { Cli.Err(I18n.F("없는 앱: {0} (launchernow list)", id)); return 2; }
                apps.Add(x);
            }
            if (all) apps = PcApps.Where(x => x.Installed || Ops.HasLeftovers(x)).ToList();
            foreach (var x in apps.ToList()) if (!x.Installed && !Ops.HasLeftovers(x)) { Cli.Out(x.Name + ": " + I18n.T("지울 것이 없음")); apps.Remove(x); }
            if (apps.Count == 0 && !self) { Cli.Out(I18n.T(all ? "지울 Now 앱이 없습니다." : "앱 이름을 주세요 (또는 --all).")); return all ? 0 : 2; }
            foreach (var x in apps) Cli.Out("  " + x.Name + "  " + (x.Installed ? "v" + (x.InstalledVersion ?? "?") : I18n.T("설정 · 기록만 남음")));
            if (self) Cli.Out("  LauncherNow");
            if (!Cli.Confirm(I18n.T("위 앱을 설정 · 기록까지 완전히 지울까요? 되돌릴 수 없습니다."))) return 1;
            var errors = Ops.PurgeAsync(apps, (p, m) => { if (m != null) Cli.Progress(I18n.T(m)); }, ct).GetAwaiter().GetResult();
            Cli.ProgressEnd();
            foreach (var x in apps.Where(x => !x.Installed && !errors.Any(e => e.StartsWith(x.Name + ":")))) Cli.Out(x.Name + ": " + I18n.T("완전히 지움"));
            foreach (var e in errors) Cli.Err("! " + e);
            if (self && errors.Count == 0) foreach (var e in Tune.RevertAll()) Cli.Err("! " + e);
            if (self && errors.Count == 0) Cli.Out("LauncherNow: " + I18n.T(Ops.PurgeSelf() ? "제거 프로그램을 시작했습니다" : "설정 · 기록을 지웁니다 (포터블이면 프로그램 폴더는 직접 지워 주세요)"));
            return errors.Count > 0 ? 1 : 0;
        }

        /// <summary>launchernow labs [revert]</summary>
        static int LabsCmd(List<string> a)
        {
            if (a.Count > 0 && a[0].ToLowerInvariant() == "revert")
            {
                var errs = Tune.RevertAll();
                foreach (var e in errs) Cli.Err("! " + e);
                Cli.Out(I18n.T(errs.Count == 0 ? "실험 기능을 모두 끄고 시스템 값을 원래대로 되돌렸습니다." : "일부 값을 되돌리지 못했습니다."));
                return errs.Count == 0 ? 0 : 1;
            }
            foreach (var it in Labs.All) Cli.Out((Labs.On(it.Id) ? "[on]  " : "[off] ") + I18n.T(it.Name));
            foreach (var t in Tune.All) Cli.Out((Labs.On(t.Id) ? "[on]  " : "[off] ") + I18n.T(t.Name) + (t.HasBackup ? "  · " + I18n.T("원래 값 백업 있음") : ""));
            return 0;
        }

        static int ExportCmd(List<string> a)
        {
            Load(false);
            string json = AppList.Export();
            if (a.Count == 0) { Cli.Out(json); return 0; }
            System.IO.File.WriteAllText(a[0], json, new System.Text.UTF8Encoding(false));
            Cli.Out(I18n.F("앱 {0}개를 저장했습니다: {1}", PcApps.Count(x => x.Installed), a[0]));
            return 0;
        }

        static int ImportCmd(List<string> a, CancellationToken ct)
        {
            if (a.Count == 0) { Cli.Err(I18n.T("목록 파일을 주세요 (launchernow export 로 만든 것).")); return 2; }
            Load(true);
            var list = AppList.Read(System.IO.File.ReadAllText(a[0]), out var unknown);
            foreach (var u in unknown) Cli.Out(u + ": " + I18n.T("모르는 앱 (건너뜀)"));
            foreach (var x in list.Where(x => x.a.Installed)) Cli.Out(x.a.Name + ": " + I18n.T("이미 설치됨"));
            foreach (var x in list.Where(x => !x.a.Installed && !x.a.Released)) Cli.Out(x.a.Name + ": " + I18n.T("받을 수 있는 릴리스가 없음"));
            var want = list.Where(x => !x.a.Installed && x.a.Released).ToList();
            if (want.Count == 0) { Cli.Out(I18n.T("새로 설치할 앱이 없습니다.")); return 0; }
            foreach (var x in want) Cli.Out("  " + x.a.Name + "  " + I18n.T(x.allUsers ? "모든 사용자" : "나만"));
            if (!Cli.Confirm(I18n.F("위 {0}개를 설치할까요?", want.Count))) return 1;
            var jobs = new List<(AppEntry a, Job j)>();
            Action<double, string> prog = (p, m) => { if (m != null) Cli.Progress(I18n.T(m)); };
            foreach (var x in want) jobs.Add((x.a, Ops.InstallJob(x.a, Ops.DownloadAsync(x.a, prog, ct).GetAwaiter().GetResult(), false, x.allUsers)));
            Ops.RunJobsAsync(jobs.Select(j => j.j).ToList(), prog, ct).GetAwaiter().GetResult();
            Cli.ProgressEnd();
            Catalog.RefreshInstalled();
            int bad = 0;
            foreach (var (x, j) in jobs)
            {
                string why = Ops.Explain(j.Code);
                if (why == null) Cli.Out(x.Name + ": " + I18n.F("설치함 v{0}", x.InstalledVersion ?? "?"));
                else { bad++; Cli.Err("! " + x.Name + ": " + I18n.T(why)); }
            }
            return bad > 0 ? 1 : 0;
        }

        static int DoCmd(List<string> a, string op, CancellationToken ct)
        {
            bool all = Cli.Flag(a, "--all");
            Load(op != "uninstall");
            var apps = new List<AppEntry>();
            foreach (var id in a)
            {
                var x = Find(id);
                if (x == null) { Cli.Err(I18n.F("없는 앱: {0} (launchernow list)", id)); return 2; }
                apps.Add(x);
            }
            if (op == "update" && (all || apps.Count == 0)) apps = PcApps.Where(x => x.HasUpdate && !x.Skipped).ToList();   // 건너뛴 버전은 이름을 주면 업데이트
            if (apps.Count == 0) { Cli.Out(op == "update" ? I18n.T("모두 최신입니다.") : I18n.T("앱 이름을 주세요.")); return op == "update" ? 0 : 2; }
            foreach (var x in apps.ToList())
            {
                string why = op == "install" && x.Installed ? I18n.T("이미 설치됨 (업데이트는 update)") : op != "install" && !x.Installed ? I18n.T("설치되어 있지 않음") : op != "uninstall" && !x.Released ? I18n.T("받을 수 있는 릴리스가 없음") : op == "update" && !x.HasUpdate ? I18n.T("이미 최신") : null;
                if (why != null) { Cli.Out(x.Name + ": " + why); apps.Remove(x); }
            }
            if (apps.Count == 0) return 0;
            if (op == "uninstall" && !Cli.Confirm(I18n.F("{0} 을(를) 제거할까요?", string.Join(", ", apps.Select(x => x.Name))))) return 1;
            var jobs = new List<(AppEntry a, Job j)>();
            var errors = new List<string>();
            Action<double, string> prog = (p, m) => { if (m != null) Cli.Progress(I18n.T(m)); };
            for (int i = 0; i < apps.Count; i++)
            {
                var x = apps[i];
                if (op == "uninstall") { var j = Ops.UninstallJob(x); if (j != null) jobs.Add((x, j)); else errors.Add(x.Name + ": " + I18n.T("제거 방법을 찾지 못했습니다")); continue; }
                string file = Ops.DownloadAsync(x, prog, ct).GetAwaiter().GetResult();
                jobs.Add((x, Ops.InstallJob(x, file)));
            }
            Ops.RunJobsAsync(jobs.Select(j => j.j).ToList(), prog, ct).GetAwaiter().GetResult();
            Cli.ProgressEnd();
            foreach (var (x, j) in jobs) { string why = Ops.Explain(j.Code); if (why != null) errors.Add(x.Name + ": " + I18n.T(why) + (string.IsNullOrEmpty(j.Output) ? "" : " — " + I18n.T(j.Output))); }
            Catalog.RefreshInstalled();
            foreach (var (x, j) in jobs.Where(j => Ops.Explain(j.j.Code) == null))
                Cli.Out(x.Name + ": " + (op == "uninstall" ? I18n.T("제거함") : I18n.F("설치함 v{0}", x.InstalledVersion ?? "?")));
            foreach (var e in errors) Cli.Err("! " + e);
            return errors.Count > 0 ? 1 : 0;
        }
    }
}
