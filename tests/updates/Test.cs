using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LauncherNow;
using NowKit;

static class UpdatesTest
{
    static int bad, n; static string R; static int _port;
    static void Ck(string w, bool ok, object i = null) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + w + " " + i); } }

    // ── 가짜 서버: /이름 → 파일. 앞에 붙은 말대로 고장을 냄 ──
    static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(); static readonly Dictionary<string, string> Mode = new Dictionary<string, string>(); static readonly List<string> Asked = new List<string>();
    static void Serve()
    {
        var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); _port = ((IPEndPoint)l.LocalEndpoint).Port;
        new Thread(() => { while (true) { var c = l.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(_ => { try { Answer(c); } catch { } }); } }) { IsBackground = true }.Start();
    }
    static void Answer(TcpClient c)
    {
        var s = c.GetStream(); var sb = new StringBuilder(); while (!sb.ToString().EndsWith("\r\n\r\n")) { int b = s.ReadByte(); if (b < 0) return; sb.Append((char)b); }
        string name = sb.ToString().Split(' ')[1].Split('?')[0].TrimStart('/').Split('/').Last(), m; int times; lock (Asked) { Asked.Add(name); times = Asked.Count(x => x == name); } Mode.TryGetValue(name, out m);
        if (m == "404" || !Files.ContainsKey(name)) { var h4 = Encoding.ASCII.GetBytes("HTTP/1.1 404 No\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"); s.Write(h4, 0, h4.Length); c.Close(); return; }
        var f = Files[name]; var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: " + f.Length + "\r\nConnection: close\r\n\r\n"); s.Write(h, 0, h.Length);
        if (m == "stall" || m == "cutonce" && times == 1) { s.Write(f, 0, f.Length / 2); s.Flush(); if (m == "stall") Thread.Sleep(60000); c.Close(); return; }
        if (m == "wrong") { f = (byte[])f.Clone(); f[f.Length / 2] ^= 1; }
        s.Write(f, 0, f.Length); s.Flush(); c.Close();
    }
    sealed class Here : DelegatingHandler
    {
        public Here() : base(new HttpClientHandler { UseProxy = false }) { }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage q, CancellationToken ct) { q.RequestUri = new Uri("http://127.0.0.1:" + _port + q.RequestUri.PathAndQuery); return base.SendAsync(q, ct); }
    }
    static string Throws(Func<Task> f) { try { f().GetAwaiter().GetResult(); return null; } catch (OperationCanceledException) { return "cancelled"; } catch (Exception e) { return e.GetBaseException().Message; } }

    // ── 가짜 설치 파일: 불린 것을 적고, 이름에 따라 기다리거나 실패함 ──
    static byte[] Setup(int code, int wait)
    {
        string f = Path.Combine(R, "s" + code + "-" + wait + ".exe"); var p = new CompilerParameters { GenerateExecutable = true, OutputAssembly = f, CompilerOptions = "/target:winexe" };
        var r = new Microsoft.CSharp.CSharpCodeProvider().CompileAssemblyFromSource(p, "class P{static int Main(string[] a){System.IO.File.AppendAllText(System.Reflection.Assembly.GetEntryAssembly().Location+\".ran\",string.Join(\" \",a)+\"\\n\");System.Threading.Thread.Sleep(" + wait + ");return " + code + ";}}");
        if (r.Errors.HasErrors) throw new Exception(r.Errors[0].ToString()); return File.ReadAllBytes(f);
    }
    static object Rel(string tag, bool pre, params string[] files) => MiniJson.Parse("{\"tag_name\":\"" + tag + "\",\"prerelease\":" + (pre ? "true" : "false") + ",\"draft\":false,\"assets\":[" + string.Join(",", files.Select(f => "{\"name\":\"" + f + "\",\"size\":" + (Files.TryGetValue(f, out var b) ? b.Length : 5) + ",\"browser_download_url\":\"https://github.com/kgy9948/x/releases/download/" + tag + "/" + f + "\"" + (b == null ? "" : ",\"digest\":\"sha256:" + Protected.Sha(b) + "\"") + "}")) + "]}");
    static AppEntry App(string id, string have, params object[] rels)
    {
        var a = Catalog.ReadApps(MiniJson.Parse("{\"apps\":[{\"id\":\"" + id + "\",\"name\":\"" + id + "\",\"repo\":\"kgy9948/" + id + "\",\"flags\":[\"X\",\"X\",\"O\",\"O\",\"O\"],\"install\":{\"type\":\"setup\",\"asset\":\"^" + id + "-[\\\\d.]+-Setup\\\\.exe$\",\"args\":\"/S\"},\"key\":\"" + id + "\",\"exe\":\"" + id + ".exe\"}]}"))[0];
        if (have != null) { a.Installed = true; a.InstalledVersion = have; a.InstallDir = Path.Combine(R, "apps", id); }
        Man[id] = rels.ToList(); return a;
    }
    static readonly Dictionary<string, object> Man = new Dictionary<string, object>();
    static readonly FieldInfo RelCache = typeof(Catalog).GetField("_rel", BindingFlags.NonPublic | BindingFlags.Static);
    /// <summary>사이트의 목록을 받은 것처럼</summary>
    static void Look(params AppEntry[] l)
    {
        Catalog.Apps = l.ToList(); Catalog.Manifest = Man; var rel = (Dictionary<string, (DateTime, ReleaseInfo)>)RelCache.GetValue(null);
        foreach (var a in l) { rel[a.Repo] = (DateTime.UtcNow, Catalog.FromManifest(Man, a.Repo) ?? new ReleaseInfo { Error = Catalog.NoRelease }); Catalog.ApplyRelease(a); }
        typeof(Catalog).GetMethod("Mark", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
    }
    static List<BatchItem> Batch(string op, CancellationToken ct, params AppEntry[] l) => Task.Run(() => Ops.BatchAsync(l.ToList(), op, null, false, false, (p, m) => { }, ct)).GetAwaiter().GetResult();
    static bool Ran(string file) => Directory.GetFiles(Ops.DownDir, file + ".ran", SearchOption.AllDirectories).Length > 0;

    [STAThread] static int Main(string[] args)
    {
        R = Path.GetFullPath(args[0]); Directory.CreateDirectory(R); Environment.SetEnvironmentVariable("TEMP", Path.Combine(R, "tmp")); Environment.SetEnvironmentVariable("TMP", Path.Combine(R, "tmp")); Directory.CreateDirectory(Path.Combine(R, "tmp"));
        File.WriteAllText(Path.Combine(Kit.ExeDir, "portable.txt"), ""); Kit.Meta = new AppMeta { Name = "UpdatesTest", Repo = "x/y" }; I18n.Init("ko"); Serve(); Kit.Set("install.scope", "user");
        typeof(Updater).GetField("_http", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, new HttpClient(new Here()));
        try { Self(); Down(); Many(); Choose(); Space(); Dialog(); Window(); } catch (Exception e) { bad++; Console.WriteLine(e); }
        Console.WriteLine(n + " checks, bad " + bad); return bad;
    }

    /// <summary>자기 업데이트: 폴더를 직접 고른 모든 사용자용 설치도 그 범위 · 그 폴더 그대로</summary>
    static void Self()
    {
        string d = Path.Combine(R, "내 앱들", "App"), exe = Path.Combine(d, "App.exe"); Directory.CreateDirectory(d);
        Ck("no record, own folder: me", Updater.SetupArgs(exe, false) == "/S /me", Updater.SetupArgs(exe, false));
        File.WriteAllText(Path.Combine(d, "uninstall.dat"), "name=App\nscope=all\ntag=\n"); Ck("all users in a chosen folder", Updater.SetupArgs(exe, true) == "/S /allusers \"/D=" + d + "\" /run", Updater.SetupArgs(exe, true));
        File.WriteAllText(Path.Combine(d, "uninstall.dat"), "name=App\nscope=user\ntag=\n"); Ck("only me", Updater.SetupArgs(exe, false) == "/S /me \"/D=" + d + "\"");
        Ck("Program Files", Updater.ForAll(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Nope", "App.exe")) && !Updater.ForAll(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "2\\App.exe"));
    }

    /// <summary>받기: 바뀐 파일 · 끊김 · 멈춤 · 취소</summary>
    static void Down()
    {
        var data = new byte[300000]; new Random(1).NextBytes(data); foreach (var f in new[] { "good", "wrong", "cutonce", "stall", "missing" }) { Files[f] = data; Mode[f] = f == "missing" ? "404" : f; }
        string sha = Protected.Sha(data); string P(string f) => Path.Combine(R, "dl", f); Task D(string f, CancellationToken ct = default(CancellationToken)) => Task.Run(() => Updater.DownloadAsync("https://github.com/a/" + f, P(f), data.Length, null, ct, sha));
        Ck("good file", Throws(() => D("good")) == null && File.ReadAllBytes(P("good")).SequenceEqual(data)); string w = Throws(() => D("wrong")); Ck("changed file is refused and gone", w != null && w.Contains("릴리스의 것과 달라") && Directory.GetFiles(Path.Combine(R, "dl"), "wrong*").Length == 0, w);
        Ck("cut once: fetched again by itself", Throws(() => D("cutonce")) == null && Asked.Count(x => x == "cutonce") == 2);
        File.WriteAllBytes(P("good"), new byte[data.Length]); Ck("a leftover of the same size is not trusted", Throws(() => D("good")) == null && File.ReadAllBytes(P("good")).SequenceEqual(data));
        w = Throws(() => D("missing")); Ck("missing file says so, no retry", w.Contains("404") && Asked.Count(x => x == "missing") == 1, w);
        Updater.StallSeconds = 1; var sw = Stopwatch.StartNew(); w = Throws(() => D("stall")); Ck("a line that stops ends with a message", w != null && w.Contains("1초") && sw.Elapsed.TotalSeconds < 8, w + sw.Elapsed); Updater.StallSeconds = 30;
        var c = new CancellationTokenSource(400); sw.Restart(); w = Throws(() => D("stall", c.Token)); Ck("cancel works while waiting", w == "cancelled" && sw.ElapsedMilliseconds < 3000, w + sw.Elapsed); Ck("no half files", Directory.GetFiles(Path.Combine(R, "dl"), "*.part").Length == 0);
    }

    /// <summary>여러 앱 한꺼번에: 하나가 안 돼도 나머지는, 결과는 앱마다 사실대로</summary>
    static void Many()
    {
        var ok = Setup(0, 0); foreach (var i in new[] { "A", "B", "C", "W" }) Files[i + "-1.1.0-Setup.exe"] = ok; Files["F-1.1.0-Setup.exe"] = Setup(1, 0); Files["Q-1.1.0-Setup.exe"] = Setup(3010, 0); Files["S-1.1.0-Setup.exe"] = Setup(0, 1500); Mode["B-1.1.0-Setup.exe"] = "404"; Mode["W-1.1.0-Setup.exe"] = "wrong";
        var l = new[] { "A", "B", "C", "W", "F", "Q" }.Select(i => App(i, "1.0.0", Rel("v1.1.0", false, i + "-1.1.0-Setup.exe"))).ToArray(); Look(l); Ck("all offered", l.All(a => a.WantsUpdate && a.LatestAssetSha != null && a.LatestAssetSize > 0));
        var r = Batch("update", CancellationToken.None, l); string S(int i) => r[i].Result;
        Ck("others go on after a 404", r[0].Good && S(0) == "성공" && r[2].Good && Ran("A-1.1.0-Setup.exe") && Ran("C-1.1.0-Setup.exe"), S(0) + S(2)); Ck("the 404 is a failure with a reason", S(1).StartsWith("실패 · ") && S(1).Contains("404"), S(1));
        Ck("changed installer is never run", S(3).StartsWith("실패") && !Ran("W-1.1.0-Setup.exe"), S(3)); Ck("exit code 1 in words", S(4).Contains("마치지 못했습니다"), S(4)); Ck("3010 is a success that needs a restart", r[5].Good && r[5].Restart && r[5].Error == null, S(5));
        // 설치하는 중에 취소: 하던 것은 끝난 것으로, 나머지는 취소로
        var s = App("S", "1.0.0", Rel("v1.1.0", false, "S-1.1.0-Setup.exe")); Look(s, l[0], l[2]); foreach (var f in Directory.GetFiles(Ops.DownDir, "*.ran", SearchOption.AllDirectories)) File.Delete(f); var ct = new CancellationTokenSource(); Task.Run(() => { while (!Ran("S-1.1.0-Setup.exe")) Thread.Sleep(20); ct.Cancel(); });
        r = Batch("update", ct.Token, s, l[0], l[2]); Ck("cancel: the running one is finished", r[0].Good && S(0) == "성공", S(0)); Ck("cancel: the rest is 'cancelled', not failed, not done", r.Skip(1).All(x => x.Cancelled && x.Error == null && x.Result == "취소했습니다") && !Ran("A-1.1.0-Setup.exe"), S(1) + S(2));
        r = Batch("update", new CancellationToken(true), l[0]); Ck("cancel before anything", r[0].Cancelled && !r[0].Good);
    }

    /// <summary>어느 버전이 새것인가</summary>
    static void Choose()
    {
        Files["Z-1.8.0-Setup.exe"] = Files["Z-1.7.0-Setup.exe"] = Files["Z-1.8.1-Setup.exe"] = Files["A-1.1.0-Setup.exe"]; object S7 = Rel("v1.7.0", false, "Z-1.7.0-Setup.exe"), B8 = Rel("v1.8.0", true, "Z-1.8.0-Setup.exe"), S81 = Rel("v1.8.1", false, "Z-1.8.1-Setup.exe");
        var a = App("Z", "1.7.0", B8, S7); Look(a); Ck("a beta is not offered", !a.HasUpdate && a.Latest.VerText == "1.7.0" && !a.Beta);
        a = App("Z", "1.8.0", B8, S7); Look(a); Ck("beta user: no way back, and told so", !a.HasUpdate && a.Beta && a.BetaText.Contains("베타") && a.BetaText.Contains("1.7.0"), a.BetaText);
        var r = Batch("reinstall", CancellationToken.None, a); Ck("reinstall keeps the beta version", r[0].Good && r[0].Ver == "1.8.0" && Asked.Contains("Z-1.8.0-Setup.exe") && !Asked.Contains("Z-1.7.0-Setup.exe"), r[0].Result);
        a = App("Z", "1.8.0", S7); Look(a); r = Batch("reinstall", CancellationToken.None, a); Ck("reinstall of an unknown newer version refuses", !r[0].Good && r[0].Error.Contains("1.8.0") && !Asked.Contains("Z-1.7.0-Setup.exe"), r[0].Result);
        a = App("Z", "1.8.0", S81, B8, S7); Look(a); Ck("beta user gets the later stable one", a.HasUpdate && a.Latest.VerText == "1.8.1");
        Edition.Prerelease = true; a = App("Z", "1.7.0", S7, B8); Look(a); Ck("betas when asked for", a.HasUpdate && a.Latest.Pre && a.Latest.VerText == "1.8.0"); a = App("Z", "1.8.0", B8, S81); Look(a); Ck("stable above beta", a.Latest.VerText == "1.8.1" && !a.Latest.Pre); Edition.Prerelease = false;
        Ck("numbers, not letters", Catalog.Newer(new ReleaseInfo { Ver = new Version(0, 9, 10) }, "0.9.9") && !Catalog.Newer(new ReleaseInfo { Ver = new Version(0, 9, 9) }, "0.9.10") && !Catalog.Newer(new ReleaseInfo { Ver = new Version(1, 0, 0) }, "1.0"));
        Ck("1.1.0-beta.1 to 1.1.0", Catalog.Newer(new ReleaseInfo { Ver = new Version(1, 1, 0) }, "1.1.0-beta.1") && !Catalog.Newer(new ReleaseInfo { Ver = new Version(1, 1, 0), Pre = true }, "1.1.0-beta.1") && !Catalog.Newer(new ReleaseInfo { Ver = new Version(1, 1, 0) }, "1.1.0") && Catalog.ParseRelease(Rel("v2.0.0-beta", false), "a/b").Pre);
        a = App("Z", "1.6.0", S7, S81); Look(a); Ck("highest number, whatever the order", a.Latest.VerText == "1.8.1"); a = App("Z", "1.6.0", Rel("v1.9.0", false, "Z-1.9.0.apk"), S81); Look(a); Ck("newest without a Windows file: the one before", a.HasUpdate && a.Latest.VerText == "1.8.1", a.Latest.VerText);
        a = App("Z", null, S81); Look(a); Ck("install button", a.InstallText == "설치"); a = App("Z", null); Look(a); Ck("not out yet", a.InstallText == "출시 준비 중" && a.CheckError == null); a.Latest = null; Ck("still asking", a.InstallText == "확인 중…"); a.Latest = new ReleaseInfo { Error = "응답 시간 초과" }; Ck("could not check is not 'not out yet'", a.InstallText == "다시 확인" && a.CheckError != null);
        // 한 번 확인하지 못해도 알고 있던 새 버전은 남고, 확인하지 못했다고 알림
        a = App("Z", "1.6.0", S81); Look(a); int real = _port; _port = 1; Catalog.FetchReleasesAsync(true).GetAwaiter().GetResult(); _port = real; Ck("a failed check keeps what was known", a.HasUpdate && a.Latest.VerText == "1.8.1" && Catalog.CheckError != null, a.Latest.Error);
    }

    /// <summary>디스크 자리 · 쓸 수 없는 폴더</summary>
    static void Space()
    {
        string s = Path.Combine(R, "pack-Setup.exe"), dir = Path.Combine(R, "apps", "Big"); var ms = new MemoryStream(); using (var z = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true)) foreach (var (nm, len) in new[] { ("setup.ini", 10), ("app/Big.exe", 3 << 20), ("app/sub/x.dat", 5000) }) using (var o = z.CreateEntry(nm).Open()) o.Write(new byte[len], 0, len);
        var zip = ms.ToArray(); File.WriteAllBytes(s, new byte[777].Concat(zip).Concat(BitConverter.GetBytes((long)zip.Length)).Concat(Encoding.ASCII.GetBytes("RNSETUP1")).ToArray());
        var c = Ops.Contents(s); Ck("reads what an installer will write", c != null && c.Count == 2 && c.Sum(x => x.Value) == (3 << 20) + 5000 && c.Any(x => x.Key == "sub\\x.dat"), c?.Count); Ck("foreign installer: no opinion", Ops.Contents(Path.Combine(R, "s0-0.exe")) == null);
        var a = App("Big", "1.0.0"); var j = Ops.InstallJob(a, s); var real = Ops.FreeBytes; Ops.FreeBytes = d => 6 << 20; Ck("full disk is seen before anything is touched", Ops.Room(a, j)?.Contains("자리가 모자랍니다") == true, Ops.Room(a, j));
        Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, "Big.exe"), new byte[3 << 20]); Ck("files that get replaced count", Ops.Room(a, j) == null, Ops.Room(a, j)); Ops.FreeBytes = d => -1; Ck("unknown: go on", Ops.Room(a, j) == null); Ops.FreeBytes = real;
        string locked = Path.Combine("C:\\Windows".Substring(0, 3), "System Volume Information", "x"); Ck("folder without rights", InstallTo.Problem(locked, true) != null && InstallTo.Problem(Path.Combine("C:\\", "NowDockTest 없는 폴더", "x"), false) == null); Ck("nothing left behind by the check", Directory.GetFileSystemEntries(R, ".nowdock-*").Length == 0);
    }

    /// <summary>진행 창: 취소를 눌러도 하던 일이 멈춘 뒤에 닫힘</summary>
    static void Dialog()
    {
        Kit.ApplyTheme(); bool ended = false, early = false; var t = new System.Windows.Forms.Timer { Interval = 300 }; int k = 0;
        t.Tick += (s, e) => { var b = System.Windows.Forms.Application.OpenForms.Cast<System.Windows.Forms.Form>().LastOrDefault(); if (k++ == 0) b?.Close(); else if (b == null && !ended) early = true; }; t.Start();
        bool r = Dialogs.Progress(null, "시험", async (p, ct) => { while (!ct.IsCancellationRequested) await Task.Delay(20); await Task.Delay(1000); ended = true; }); t.Dispose(); Ck("the window waits for the work to stop", ended && !early && !r);
    }

    /// <summary>창 크기: 최대화 · 최소화에서 돌아와도 그대로, 다시 켜도 화면 안 (크기는 저장하지 않고 늘 처음 크기로 켜짐)</summary>
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    static void Window()
    {
        void Pump() { for (int i = 0; i < 12; i++) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(15); } }
        Kit.Set("boot.anim", false); Kit.Set("firstRun.done", true); Kit.Set("theme", "light"); Kit.ApplyTheme(); DevShot.On = true; System.Drawing.Size first = default(System.Drawing.Size);
        for (int run = 0; run < 2; run++)
            using (var f = new MainForm { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(40, 30) })
            {
                f.Show(); Pump(); var a = f.Bounds; if (run == 0) first = a.Size; else Ck("next start: the first size again", a.Size == first, a);
                for (int i = 0; i < 4; i++) { ShowWindow(f.Handle, 3); Pump(); ShowWindow(f.Handle, 9); Pump(); } Ck("maximise and back, four times", f.Bounds == a, a + " -> " + f.Bounds);
                for (int i = 0; i < 4; i++) { ShowWindow(f.Handle, 6); Pump(); ShowWindow(f.Handle, 9); Pump(); } Ck("minimise and back, four times", f.Bounds == a, a + " -> " + f.Bounds);
                ShowWindow(f.Handle, 3); Pump(); ShowWindow(f.Handle, 6); Pump(); ShowWindow(f.Handle, 9); Pump(); Ck("still maximised after minimising", f.WindowState == System.Windows.Forms.FormWindowState.Maximized); ShowWindow(f.Handle, 9); Pump(); Ck("and back to the same size", f.Bounds == a, a + " -> " + f.Bounds);
                Ck("inside the screen", System.Windows.Forms.Screen.FromControl(f).WorkingArea.Height >= f.Height, f.Bounds); f.MarkRebuilding(); f.Close(); Pump();
            }
    }
}
