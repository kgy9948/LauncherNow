using System;
using System.IO;
using System.Linq;
using LauncherNow;
using NowKit;

static class InstallToTest
{
    static int bad, n;
    static void Ck(string w, bool ok, object i = null) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + w + " " + i); } }
    static int Main(string[] a)
    {
        string r = Path.GetFullPath(a[0]); Directory.CreateDirectory(r); if (!Kit.Portable) { Console.WriteLine("portable.txt needed"); return 3; }
        string b = @"G:\Apps"; // 이름만
        Ck("clean", InstallTo.Clean(" \"G:/Apps/\" ") == b && InstallTo.Clean("G:") == @"G:\" && InstallTo.Clean(null) == "");
        foreach (var x in new[] { "", "Apps", @"\\server\share", @"C:\Windows\x", Environment.GetFolderPath(Environment.SpecialFolder.Windows), Path.GetTempPath() + "x", @"C:\a\..\b", "C:\\a\"b", @"C:\a:b", @"C:\" + new string('x', 160), "B:\\x" }) Ck("bad " + x, InstallTo.Problem(x, false) != null);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Ck("pf me", InstallTo.Problem(pf, true) != null); Ck("pf all", InstallTo.Problem(pf, false) == null); Ck("root", InstallTo.Problem(@"C:\", false) == null); Ck("korean", InstallTo.Problem(@"C:\앱 모음", true) == null);
        // 폴더 고르기: 비었거나 우리 설치면 그대로, 다른 것이 있으면 옆에
        string d = Path.Combine(r, "base"); Directory.CreateDirectory(d); Ck("new", InstallTo.For(d, "Rewynd") == Path.Combine(d, "Rewynd"));
        Directory.CreateDirectory(Path.Combine(d, "Rewynd")); Ck("empty", InstallTo.For(d, "Rewynd") == Path.Combine(d, "Rewynd"));
        File.WriteAllText(Path.Combine(d, "Rewynd", "my.txt"), "x"); Ck("taken", InstallTo.For(d, "Rewynd") == Path.Combine(d, "Rewynd (NAMU.LABS)"), InstallTo.For(d, "Rewynd"));
        File.WriteAllText(Path.Combine(d, "Rewynd", "uninstall.dat"), "x"); Ck("ours", InstallTo.For(d, "Rewynd") == Path.Combine(d, "Rewynd")); Ck("name", InstallTo.For(d, "a:b?.") == Path.Combine(d, "ab"));
        Ck("guess", InstallTo.Guess(new[] { @"C:\X\A", @"C:\x\B\", pf + @"\C", pf + @"\D", pf + @"\E", @"C:\Y\F", null, "" }) == @"C:\X", InstallTo.Guess(new[] { @"C:\X\A", @"C:\x\B\" })); Ck("guess none", InstallTo.Guess(new[] { @"C:\X\A" }) == null);
        // 설치 작업
        string f = Path.Combine(r, "s.exe"); File.WriteAllText(f, "x"); Catalog.LoadLocal(); var app = Catalog.Apps.First(x => x.InstallType == "setup"); var exe = Catalog.Apps.First(x => x.InstallType == "exe"); app.Installed = exe.Installed = false;
        Kit.Set("install.scope", "user"); InstallTo.Base = ""; var j = Ops.InstallJob(app, f, true); Ck("default asks", j.Interactive && !j.Args.Contains("/D="), j.Args); Ck("default silent", !Ops.InstallJob(app, f).Args.Contains("/D="));
        InstallTo.Base = d; string want = "\"/D=" + Path.Combine(d, app.NameNow) + "\""; j = Ops.InstallJob(app, f, true); Ck("no window", !j.Interactive && j.Args.Contains("/S") && j.Args.Contains("/me") && j.Args.Contains(want) && j.Args.Contains("/desktop"), j.Args);
        InstallTo.Desktop = false; Ck("no desktop", !Ops.InstallJob(app, f, true).Args.Contains("/desktop")); InstallTo.Ask = true; j = Ops.InstallJob(app, f, true); Ck("window, filled in", j.Interactive && j.Args.Contains(want) && !j.Args.Contains("/S "), j.Args); Ck("several: never a window", !Ops.InstallJob(app, f).Interactive); InstallTo.Ask = false;
        Kit.Set("install.scope", "all"); Ck("all users", Ops.InstallJob(app, f, true).Args.Contains("/allusers")); Ck("list wins", Ops.InstallJob(app, f, false, false).Args.Contains("/me"));
        app.Installed = true; app.InstallDir = @"C:\Old\App"; j = Ops.InstallJob(app, f); Ck("update stays", j.Args.Contains("/D=C:\\Old\\App") && !j.Args.Contains(d), j.Args); app.Installed = false; app.InstallDir = null;
        Ck("exe kind", !Ops.InstallJob(exe, f, true).Args.Contains("/D="));
        Kit.Set("install.dir", @"B:\gone"); j = Ops.InstallJob(app, f, true); Ck("drive gone: window", j.Interactive && !j.Args.Contains("/D=")); bool threw = false; try { Ops.InstallJob(app, f); } catch (InvalidOperationException) { threw = true; } Ck("drive gone: says so", threw);
        Console.WriteLine(n + " checks, bad " + bad); return bad;
    }
}
