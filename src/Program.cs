using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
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
                Name = "NowDock", OldNames = new[] { "LauncherNow" }, Repo = "kgy9948/NowDock", Brand = Color.FromArgb(0x14, 0x7A, 0x52), BrandDark = Color.FromArgb(0x1C, 0xAA, 0x72),
                DescKo = "Now 시리즈 런처 · 컴패니언", DescEn = "Now series launcher and companion",
                UpdateKo = "런처만 새 버전으로 바뀝니다. 설치해 둔 다른 Now 앱은 앱 목록에서 따로 업데이트하세요.",
                UpdateEn = "Only the launcher is updated. Update your other Now apps from the app list.",
                NeedsAdmin = false, ExtraThemes = true, Cli = true,
            };
            Edition.Setup();
            if (Updater.HandleApplyUpdate(args)) return 0;
            if (args.Length >= 3 && args[0] == "--worker") return Ops.Worker(args[1], args[2]);
            // 제거 프로그램(setup.ini cleanup.exec)이 부름: 실험실이 바꾼 시스템 값을 원래대로 (창 · 출력 없음)
            if (args.Length >= 1 && args[0] == "--labs-revert") { var errs = Tune.RevertAll(); foreach (var e in errs) Kit.Log("되돌리기 실패: " + e); return errs.Count == 0 ? 0 : 1; }
            if (args.Length >= 2 && args[0].EndsWith("-shot") && !Edition.Gate(true)) return 3;
            if (args.Length >= 2 && args[0] == "--shot") { DevShot.Run(args, () => { Catalog.LoadLocal(); return new MainForm(); }); return 0; }
            if (args.Length > 0 && (!args[0].StartsWith("--") || args[0] == "--help" || args[0] == "-h")) return CliMain(args);
            if (args.Length >= 2 && args[0] == "--wizard-shot") { FirstRun.Shot(args); return 0; }
            if (!Kit.SingleInstance()) return 0;
            if (args.Contains(Startup.MinArg)) MainForm.StartMinimized = true;
            if (!Edition.Gate(false)) return 0;
            FirstRun.Detect();   // 설정 파일이 없던 첫 실행이면 창을 띄운 뒤 설정 마법사
            Startup.Heal();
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
                if (cmd != "help" && cmd != "version" && !cmd.StartsWith("-") && cmd != "/?" && !Edition.Gate(true)) return 3;
                if (Edition.Command(cmd, a, cts.Token) is int code) return code;
                switch (cmd)
                {
                    case "list": case "ls": return ListCmd(a);
                    case "install": return DoCmd(a, "install", cts.Token);
                    case "folder": return FolderCmd(a);
                    case "update": case "upgrade": return DoCmd(a, "update", cts.Token);
                    case "uninstall": case "remove": return DoCmd(a, "uninstall", cts.Token);
                    case "export": return ExportCmd(a);
                    case "import": return ImportCmd(a, cts.Token);
                    case "labs": return LabsCmd(a);
                    case "scan": return ScanCmd(a, cts.Token);
                    case "dedupe": return DedupeCmd(a, cts.Token);
                    case "version": Cli.Out(Kit.Meta.Name + " " + Kit.Version); return 0;
                    case "help": case "-h": case "--help": case "/?": Help(); return 0;
                    default: Cli.Err(I18n.F("알 수 없는 명령: {0}", cmd)); Help(); return 2;
                }
            }
            catch (OperationCanceledException) { Cli.ProgressEnd(); Cli.Err(I18n.T("취소했습니다")); return 130; }
            catch (Exception ex) { Cli.ProgressEnd(); Cli.Err(I18n.T(ex.GetBaseException().Message)); return 1; }
        }

        static void Help()
        {
            Cli.Out("NowDock " + Kit.Version + " — " + I18n.T("Now 시리즈 런처 · 컴패니언"));
            Cli.Out("");
            Cli.Out(I18n.T("사용법: nowdock <명령> [옵션] [--json] [-y]"));
            Cli.Out("");
            foreach (var (u, d) in new[] {
                ("list [--offline]", "Now 시리즈 앱: 설치한 버전 · 최신 버전 · 업데이트 (--offline: 릴리스 확인 안 함)"),
                ("install <앱>...", "설치 (모든 사용자용은 관리자 권한 요청 한 번)"),
                ("folder [<폴더> | off]", "새로 설치할 폴더 보기 · 정하기 (그 아래에 앱마다 폴더, off: 기본 위치)"),
                ("update [<앱>... | --all] [--run | --no-run]", "업데이트 (--all 또는 앱을 안 주면 업데이트가 있는 것 모두). --run: 끝나면 앱 실행, --no-run: 실행 안 함 (기본: 설정대로)"),
                ("uninstall <앱>...", "제거 (설정은 남김)"),
                ("export [<파일>]", "설치한 앱 목록을 파일(JSON)로 저장 (파일을 안 주면 화면에)"),
                ("import <파일>", "목록 파일의 앱 중 설치 안 된 것을 목록에 적힌 위치로 설치"),
                ("scan [<폴더>...] [--all]", "모든 물리 디스크(또는 준 폴더)에서 Now 앱을 찾고 중복 검사 (--all: 개발 빌드 · 임시 사본도)"),
                ("scan [<폴더>...] --duplicates [--json]", "겹치는 앱마다 남길 것과 지울 만한 것"),
                ("dedupe --keep <폴더> --remove <폴더>...", "하나만 남기고 고른 사본 지우기 (설정은 그대로, 사본은 휴지통으로)"),
                ("labs [revert]", "실험실 기능 상태 (revert: 모두 끄고 실험실이 바꾼 시스템 값을 원래대로)") }.Concat(Edition.Help))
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
            if (n > 0) Cli.Out(I18n.F("업데이트 {0}개 — nowdock update --all", n));
            return 0;
        }

        static AppEntry Find(string id) => Catalog.Find(PcApps, id);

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

        /// <summary>launchernow scan [폴더…] [--all] [--json]. 중복이 있으면 종료 코드 4</summary>
        static int ScanCmd(List<string> a, CancellationToken ct)
        {
            bool all = Cli.Flag(a, "--all"), dups = Cli.Flag(a, "--duplicates"); Load(false); foreach (var d in a) if (!System.IO.Directory.Exists(d)) { Cli.Err(I18n.F("없는 폴더: {0}", d)); return 2; }
            long shown = -20000; var r = DiskScan.Run(a.Count > 0 ? a : null, (n, d, h) => { if (d.Length > 1 && n - shown > 20000) { shown = n; Cli.Progress(I18n.F("폴더 {0}개 확인 · {1}", n.ToString("N0"), d.Substring(0, 2))); } }, ct); Cli.ProgressEnd(); if (a.Count == 0) DiskScan.Remember(r);
            if (dups) return ShowDups(r);
            var show = r.Found.Where(f => all || f.Real).ToList();
            if (Cli.Json) { Cli.JsonOut(show.Select(f => (object)new Dictionary<string, object> { ["id"] = f.App.Id, ["version"] = f.Version, ["kind"] = f.Kind.ToString(), ["dir"] = f.Dir, ["registered"] = f.Registered, ["running"] = f.Running, ["logon"] = f.LogonRun, ["main"] = f.Main, ["duplicate"] = r.Duplicates.Any(g => g.Key == f.App && f.Real) }).ToList()); return r.Duplicates.Count > 0 ? 4 : 0; }
            foreach (var d in r.Disks) Cli.Out(d.Title); if (r.Disks.Count > 0) Cli.Out("");
            Cli.Table(new[] { I18n.T("앱"), I18n.T("버전"), I18n.T("종류"), I18n.T("위치"), I18n.T("상태") }, show.Select(f => (IList<string>)new[] { f.App.Name, f.Version, f.KindText, f.Dir, f.StateText }));
            foreach (var g in r.Duplicates) { Cli.Out(""); Cli.Out(I18n.F("중복: {0} — {1}곳", g.Key.Name, g.Count())); foreach (var f in g) Cli.Out((f.Main ? "  ★ " : "    ") + "v" + f.Version + "  " + f.Dir); foreach (var x in ScanResult.Advice(g)) Cli.Out("  ! " + x); }
            foreach (var s in r.Stale) Cli.Out(I18n.F("폴더가 없는 옛 설치 기록: {0} — {1}", s.name, s.dir));
            Cli.Out(""); Cli.Out(I18n.F("폴더 {0}개를 {1}초 동안 확인했습니다.", r.Folders.ToString("N0"), r.Time.TotalSeconds.ToString("0")) + " " + (r.Duplicates.Count == 0 ? I18n.T("중복은 없습니다.") : I18n.F("같은 앱이 여러 곳에 있는 것이 {0}개입니다.", r.Duplicates.Count)));
            return r.Stopped ? 130 : r.Duplicates.Count > 0 ? 4 : 0;
        }

        /// <summary>scan --duplicates: 겹치는 앱마다 남길 것(★)과 까닭, 지울 만한 것(x)</summary>
        static int ShowDups(ScanResult r)
        {
            var l = Dedupe.Groups(r); if (Cli.Json) { Cli.JsonOut(MiniJson.O("groups", l.Select(g => g.Json()).ToList())); return l.Any(g => g.Copies.Count > 0) ? 4 : 0; } if (l.Count == 0) { Cli.Out("겹치는 앱이 없습니다."); return 0; }
            foreach (var g in l)
            {
                Cli.Out(g.App.Name); foreach (var c in g.Copies) { Cli.Out((c == g.Keep ? "  ★ " : c.Tick ? "  x " : "    ") + "v" + c.F.Version + "  " + c.Dir + "  (" + c.How + ")"); if (c == g.Keep) Cli.Out("      " + I18n.T("남길 까닭: ") + g.KeepWhy); foreach (var n in c.Notes) Cli.Out("      ! " + n); }
                foreach (var d in g.Dead) Cli.Out("    " + I18n.F("폴더가 없는 옛 설치 기록: {0} — {1}", g.App.Name, d.Dir)); foreach (var f in g.Setups) Cli.Out("    " + I18n.T("받아 둔 설치 파일: ") + f);
            }
            return l.Any(g => g.Copies.Count > 0) ? 4 : 0;
        }
        /// <summary>launchernow dedupe --keep 폴더 --remove 폴더... [--dead 앱] [--yes] [--json]</summary>
        static int DedupeCmd(List<string> a, CancellationToken ct)
        {
            string Dir(string p) { p = p?.Trim('"'); if (string.IsNullOrEmpty(p)) return null; if (System.IO.File.Exists(p)) p = System.IO.Path.GetDirectoryName(p); return System.IO.Directory.Exists(p) ? System.IO.Path.GetFullPath(p).TrimEnd('\\') : null; }
            string keepArg = Cli.Opt(a, "--keep"), deadId = Cli.Opt(a, "--dead"); Cli.Flag(a, "--remove"); string keep = Dir(keepArg); Load(false);
            if (deadId == null && (keep == null || a.Count == 0)) { Cli.Err("dedupe --keep <폴더> --remove <폴더>... [--dead <앱>] [--yes]"); return 2; }
            var gone = new List<(DupGroup, DupCopy)>(); var dead = new List<(AppEntry, DupReg)>(); var dirs = new List<string>(); foreach (var x in a.Where(x => x != "--remove")) { var d = Dir(x); if (d == null) { Cli.Err(I18n.F("없는 폴더: {0}", x)); return 2; } dirs.Add(d); }
            if (keep != null)
            {
                var r = DiskScan.Run(new[] { keep }.Concat(dirs).Distinct(StringComparer.OrdinalIgnoreCase), null, ct); r.Setups.Clear(); r.Stale.Clear(); var g = Dedupe.Groups(r).FirstOrDefault(x => x.Copies.Any(c => Dedupe.Same(c.Dir, keep)));
                if (g == null) { Cli.Err("남길 폴더와 지울 폴더에서 같은 앱을 찾지 못했습니다. 개발 빌드와 임시 사본은 다루지 않습니다."); return 1; } Dedupe.SetKeep(g, g.Copies.First(c => Dedupe.Same(c.Dir, keep)));
                foreach (var d in dirs) { var c = g.Copies.FirstOrDefault(x => Dedupe.Same(x.Dir, d)); if (c == null || c == g.Keep) { Cli.Err(I18n.F("지울 수 있는 {0} 사본이 아닙니다: {1}", g.App.Name, d)); return 1; } gone.Add((g, c)); }
                Cli.Out(I18n.T("남김: ") + g.Keep.Dir + "  v" + g.Keep.F.Version); foreach (var (_, c) in gone) { Cli.Out(I18n.T("지움: ") + c.Dir + "  v" + c.F.Version + "  · " + c.Action); foreach (var n in c.Notes) Cli.Out("  ! " + n); }
            }
            if (deadId != null) { var x = Find(deadId); if (x == null) { Cli.Err(I18n.F("없는 앱: {0} (nowdock list)", deadId)); return 2; } foreach (var d in Dedupe.Regs(x).Where(d => !System.IO.Directory.Exists(d.Dir))) { dead.Add((x, d)); Cli.Out(I18n.F("폴더가 없는 옛 설치 기록: {0} — {1}", x.Name, d.Dir)); } if (dead.Count == 0 && gone.Count == 0) { Cli.Out("지울 옛 기록이 없습니다."); return 0; } }
            var run = Dedupe.Running(gone.Select(x => x.Item2)); if (run.Count > 0) Cli.Out(I18n.F("실행 중이라 먼저 끝냅니다: {0}", string.Join(", ", run.Select(p => p.ProcessName).Distinct())));
            if (!Cli.Confirm(I18n.T("이대로 정리할까요? 앱의 설정과 데이터는 지우지 않습니다."))) return 1; Dedupe.Close(run);
            var res = Dedupe.RemoveAsync(gone, dead, new List<string>(), (p, m) => { if (m != null) Cli.Progress(I18n.T(m)); }, ct).GetAwaiter().GetResult(); Cli.ProgressEnd(); if (Cli.Json) Cli.JsonOut(MiniJson.O("results", res.Select(x => x.Json()).ToList())); else foreach (var x in res) Cli.Out((x.Ok ? "  " : "! ") + x.App + "  " + x.What + ": " + x.Text + (x.Undo.Length > 0 ? "  " + x.Undo : ""));
            return res.All(x => x.Ok) ? 0 : 1;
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
            if (a.Count == 0) { Cli.Err(I18n.T("목록 파일을 주세요 (nowdock export 로 만든 것).")); return 2; }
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

        static int FolderCmd(List<string> a)
        {
            if (a.Count > 0)
            {
                bool off = a[0].Equals("off", StringComparison.OrdinalIgnoreCase); string d = off ? "" : InstallTo.Clean(a[0]), why = off ? null : InstallTo.Problem(d, !Ops.DefaultAllUsers);
                if (why != null) { Cli.Err("! " + I18n.T(why)); return 2; }
                InstallTo.Base = d;
            }
            Cli.Out(I18n.T("새로 설치할 폴더") + ": " + (InstallTo.On ? InstallTo.Base : I18n.T("기본 위치"))); return 0;
        }

        static int DoCmd(List<string> a, string op, CancellationToken ct)
        {
            bool all = Cli.Flag(a, "--all"), yes = op == "update" && Cli.Flag(a, "--run"), no = op == "update" && Cli.Flag(a, "--no-run"); if (yes && no) { Cli.Err("--run 과 --no-run 은 함께 쓸 수 없습니다."); return 2; }
            Load(op != "uninstall");
            var apps = new List<AppEntry>();
            foreach (var id in a)
            {
                var x = Find(id);
                if (x == null) { Cli.Err(I18n.F("없는 앱: {0} (nowdock list)", id)); return 2; }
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
            var was = op == "update" ? AfterUpdate.Look(apps) : null;
            Ops.RunJobsAsync(jobs.Select(j => j.j).ToList(), prog, ct).GetAwaiter().GetResult();
            Cli.ProgressEnd();
            foreach (var (x, j) in jobs) { string why = Ops.Explain(j.Code); if (why != null) errors.Add(x.Name + ": " + I18n.T(why) + (string.IsNullOrEmpty(j.Output) ? "" : " — " + I18n.T(j.Output))); }
            Catalog.RefreshInstalled();
            foreach (var (x, j) in jobs.Where(j => Ops.Explain(j.j.Code) == null))
                Cli.Out(x.Name + ": " + (op == "uninstall" ? I18n.T("제거함") : I18n.F("설치함 v{0}", x.InstalledVersion ?? "?")));
            if (was != null) { var res = AfterUpdate.RunAsync(jobs.Where(j => j.j.Code == 0).Select(j => j.a).ToList(), apps.Count, was, yes ? true : no ? false : (bool?)null).GetAwaiter().GetResult(); if (res.Text.Length > 0) Cli.Out(res.Text); }
            foreach (var e in errors) Cli.Err("! " + e);
            return errors.Count > 0 ? 1 : 0;
        }
    }
}
