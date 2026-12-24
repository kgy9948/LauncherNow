using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LauncherNow;
using Microsoft.CSharp;
using NowKit;

static class AfterTest
{
    static int _bad; static string R;
    static void Is(bool ok, string what) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) _bad++; }
    static string Build(string path, string code)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)); var p = new CompilerParameters { GenerateExecutable = true, OutputAssembly = path, CompilerOptions = "/target:winexe" }; p.ReferencedAssemblies.AddRange(new[] { "System.dll", "System.Core.dll", "System.Windows.Forms.dll", "System.Drawing.dll" });
        var r = new CSharpCodeProvider().CompileAssemblyFromSource(p, code); if (r.Errors.HasErrors) throw new Exception(r.Errors[0].ToString()); return path;
    }
    // 가짜 앱: 받은 인자를 적고, --tray 면 창 없이 기다림
    const string AppCode = "using System;using System.IO;using System.Windows.Forms;class P{[STAThread]static void Main(string[] a){File.AppendAllText(Application.ExecutablePath+\".log\",\"[\"+string.Join(\" \",a)+\"]\\n\");if(Array.IndexOf(a,\"--tray\")>=0){Application.Run();return;}Application.Run(new Form{Text=\"fake\"});}}";
    // 가짜 설치 프로그램: 폴더의 앱을 끝내고 종료 코드 code 로 끝남. start 면 앱을 직접 켬
    static string SetupCode(string exe, int code, bool start) => "using System;using System.Diagnostics;using System.IO;class P{static int Main(string[] a){File.AppendAllText(System.Reflection.Assembly.GetEntryAssembly().Location+\".log\",string.Join(\" \",a)+\"\\n\");string e=@\"" + exe + "\";foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(e))){p.Kill();p.WaitForExit();}" + (start ? "Process.Start(e);" : "") + "return " + code + ";}}";

    static AppEntry App(string id, string flag0 = "X", string run = "O", string tray = null)
    {
        string dir = Path.Combine(R, id); if (!Directory.Exists(dir)) Build(Path.Combine(dir, id + ".exe"), AppCode);
        var a = new AppEntry { Id = id, Name = id, Exe = id + ".exe", InstallDir = dir, Installed = true, InstalledVersion = "1.0.0", InstallType = "setup", InstallArgs = "/S", Raw = new Dictionary<string, object>() }; a.Flags[0] = flag0; a.Flags[2] = run; if (tray != null) a.Raw["autorunArgs"] = tray; return a;
    }
    static string Log(AppEntry a) { var f = a.ExePath + ".log"; string s = File.Exists(f) ? File.ReadAllText(f).Trim().Replace("\n", "") : ""; File.Delete(f); return s; }
    static void Kill(params AppEntry[] l) { foreach (var a in l) foreach (var p in Process.GetProcessesByName(a.Id)) using (p) { try { p.Kill(); p.WaitForExit(); } catch { } } }
    static void Open(AppEntry a, string args = "", ProcessWindowStyle st = ProcessWindowStyle.Normal) { Process.Start(new ProcessStartInfo(a.ExePath, args) { UseShellExecute = false, WindowStyle = st }).Dispose(); Wait(a, args.Contains("--tray") ? (Func<RunState, bool>)(s => s.Running) : s => s.Window); }
    static RunState Wait(AppEntry a, Func<RunState, bool> ok) { RunState s = null; for (int i = 0; i < 60; i++) { s = RunState.Of(a.ExePath); if (ok(s)) break; Thread.Sleep(100); } Thread.Sleep(200); return s; }
    static int _n;
    static async Task<(AfterResult r, Dictionary<string, RunState> was)> Update(bool? run, int code, bool start, params AppEntry[] l)
    {
        var jobs = l.Select(a => { var s = Build(Path.Combine(R, "setup" + ++_n + ".exe"), SetupCode(a.ExePath, code, start)); return (a, j: Ops.InstallJob(a, s, false, false)); }).ToList();
        var was = AfterUpdate.Look(l); foreach (var a in l) Log(a); foreach (var x in jobs) x.j.Elevate = false; await Ops.RunJobsAsync(jobs.Select(x => x.j).ToList(), (p, m) => { }, CancellationToken.None);
        return (await AfterUpdate.RunAsync(jobs.Where(x => x.j.Code == 0).Select(x => x.a).ToList(), l.Length, was, run), was);
    }

    [STAThread] static int Main(string[] a)
    {
        Console.OutputEncoding = new System.Text.UTF8Encoding(false); R = Path.GetFullPath(a[0]); Directory.CreateDirectory(R); File.WriteAllText(Path.Combine(Kit.ExeDir, "portable.txt"), "test"); Kit.Meta = new AppMeta { Name = "AfterTest", Repo = "x/y" }; I18n.Init("ko");
        if (a.Length > 1 && a[1] == "--shot") { Shots(a[0]); return 0; }
        try { Task.Run(Run).GetAwaiter().GetResult(); } catch (Exception ex) { Console.WriteLine(ex); _bad++; }
        foreach (var d in new[] { "FakeA", "FakeB", "FakeC", "FakeD" }) foreach (var p in Process.GetProcessesByName(d)) p.Kill();
        Console.WriteLine(_bad == 0 ? "ALL OK" : _bad + " FAILED"); return _bad;
    }
    /// <summary>화면 확인용: 결과 띠 (앱 하나 켬 · 게임 중이라 권함)</summary>
    static void Shots(string dir)
    {
        System.Windows.Forms.Application.EnableVisualStyles(); Kit.Meta.Name = "LauncherNow"; Kit.Meta.Brand = System.Drawing.Color.FromArgb(0x4F, 0x6B, 0xFF); Kit.Meta.ExtraThemes = true; Kit.Set("boot.anim", false);
        foreach (var th in new[] { "light", "dark" })
        {
            I18n.Init(th == "light" ? "ko" : "en"); Kit.Set("theme", th); Kit.ApplyTheme(); Catalog.LoadLocal(); DevShot.On = true; var f = new MainForm(); f.Show(); void Pump() { for (int i = 0; i < 40; i++) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(15); } } Pump();
            var l = new[] { "ZipNow", "MapNow", "ReNow" }.Select(i => Catalog.Apps.First(x => x.Id == i)).ToList(); var r = new AfterResult { Started = l.Take(2).ToList() }; if (th == "dark") r = new AfterResult { Offer = l, Game = true };
            typeof(MainForm).GetMethod("ShowUpdated", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(f, new object[] { l, r, new Dictionary<string, RunState>() }); Pump(); File.WriteAllText(Path.Combine(dir, "ready-" + th), ""); for (int i = 0; i < 20; i++) Pump(); f.Dispose();
        }
    }
    static async Task Run()
    {
        Is(RunState.KeepArgs("\"C:\\a b\\x.exe\" --tray \"C:\\내 파일.zip\" --after 12 --token abc") == "--tray", "시작 인자만 남김"); Is(RunState.KeepArgs("x.exe --autostart admin-quiet --delay 30 --window") == "--autostart admin-quiet --window", "--autostart 값"); Is(RunState.KeepArgs("x.exe") == "", "인자 없음");
        AfterUpdate.FullScreen = () => false; var A = App("FakeA", tray: "--tray"); var B = App("FakeB"); var C = App("FakeC", run: "X"); var D = App("FakeD", "O:필수");
        Is(AfterUpdate.On && !AfterUpdate.All, "기본값: 켜짐 · 켜져 있던 앱만");
        var (r, was) = await Update(null, 0, false, A); var s = Wait(A, x => x.Window); Is(r.Started.Count == 1 && s.Window && Log(A) == "[]", "하나: 꺼져 있던 앱도 창으로 켬 — " + r.Text);
        Kill(A); Open(A, "\"C:\\some file.txt\""); await Update(null, 0, false, A); s = Wait(A, x => x.Window); Is(s.Window && !s.Min && Log(A) == "[]", "창이 있던 앱: 연 파일 인자는 다시 주지 않음");
        Kill(A); Open(A, "--tray"); await Update(null, 0, false, A); s = Wait(A, x => x.Running); Is(s.Hidden && Log(A) == "[--tray]", "알림 영역에 있던 앱: --tray 로");
        Kill(A); Open(A); await RunState.MinimizeAsync(A.ExePath); Thread.Sleep(500); await Update(null, 0, false, A); s = Wait(A, x => x.Window); Is(s.Min, "최소화해 둔 앱: 최소화한 채");
        Kill(A, B); Open(A); (r, _) = await Update(null, 0, false, A, B); Wait(A, x => x.Window); Is(r.Started.SequenceEqual(new[] { A }) && !RunState.Of(B.ExePath).Running, "여럿: 켜져 있던 앱만 — " + r.Text); Log(B);
        AfterUpdate.All = true; (r, _) = await Update(null, 0, false, A, B); Is(r.Started.Count == 2 && Wait(B, x => x.Window).Window, "여럿 · 모두 실행"); AfterUpdate.All = false;
        Kill(A, B); AfterUpdate.On = false; (r, _) = await Update(null, 0, false, A); Is(r.Text == "" && Log(A) == "", "끄면 켜지 않음"); (r, _) = await Update(true, 0, false, A); Is(r.Started.Count == 1, "--run 은 설정보다 앞섬"); AfterUpdate.On = true; Kill(A); Wait(A, x => !x.Running); Log(A); (r, _) = await Update(false, 0, false, A); Is(r.Text == "" && Log(A) == "", "--no-run");
        (r, _) = await Update(null, 0, true, A); Thread.Sleep(800); Is(r.Already.Count == 1 && Log(A) == "[]", "설치 프로그램이 직접 켠 앱은 두 번 켜지 않음 — " + r.Text);
        Kill(A); foreach (int code in new[] { 1, 3010 }) { (r, _) = await Update(null, code, false, A); Is(r.Text == "" && Log(A) == "", "종료 코드 " + code + ": 켜지 않음"); }
        (r, _) = await Update(null, 0, false, C); Is(r.Text == "" && Log(C) == "", "창 없는 구성 요소는 켜지 않음");
        AfterUpdate.FullScreen = () => true; (r, was) = await Update(null, 0, false, A); Is(r.Offer.Count == 1 && Log(A) == "", "전체 화면 중: 권하기만 — " + r.Text); AfterUpdate.Open(r, was); Is(Wait(A, x => x.Window).Window, "'열기'를 누르면 켬"); AfterUpdate.FullScreen = () => false;
        Kill(A); Open(A); Open(D); (r, _) = await Update(null, 0, false, A, D); Is(Kit.IsAdmin || r.Offer.SequenceEqual(new[] { D }) && r.Started.Count == 1, "여럿 가운데 관리자 앱은 버튼으로 — " + r.Text);
        // 앱 자신의 업데이트 (NowKit): 설정에 따라 /run
        string set = Build(Path.Combine(R, "self.exe"), SetupCode(Path.Combine(R, "none.exe"), 0, false)); Updater.Pending = new ReleaseInfo { Ver = new Version(9, 0, 0) }; Updater.PendingFile = set; Kit.Set("update.relaunch", null);
        async Task<string> Self() { File.Delete(set + ".log"); string e = await Updater.InstallAsync(() => { }); for (int i = 0; i < 50 && !File.Exists(set + ".log"); i++) Thread.Sleep(100); Thread.Sleep(200); return e ?? File.ReadAllText(set + ".log").Trim(); }
        string on = await Self(); Is(on == "/S /me /run" && Kit.Get("update.resume").Length > 0, "앱 자신: 기본은 다시 켬 — " + on); Kit.Set("update.relaunch", false); string off = await Self(); Is(off == "/S /me" && Kit.Get("update.resume") == "", "앱 자신: 끄면 /run 없음 — " + off);
    }
}
