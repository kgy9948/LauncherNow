using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using LauncherNow;
using Microsoft.CSharp;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using NowKit;

static class DedupeTest
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegLoadAppKey(string file, out SafeRegistryHandle h, int sam, int opt, int res);
    static int _bad; static void Is(bool ok, string what) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) _bad++; }
    static string R; static RegistryKey _root;
    static void Exe(string dir, string app, string ver, string code = "class P{static void Main(){}}")
    {
        Directory.CreateDirectory(dir); var p = new CompilerParameters { GenerateExecutable = true, OutputAssembly = Path.Combine(dir, app + ".exe"), CompilerOptions = "/target:winexe" }; string asm = "[assembly:System.Reflection.AssemblyProduct(\"" + app + "\")][assembly:System.Reflection.AssemblyVersion(\"" + ver + ".0\")][assembly:System.Reflection.AssemblyInformationalVersion(\"" + ver + "\")]";
        var r = new CSharpCodeProvider().CompileAssemblyFromSource(p, asm + code); if (r.Errors.HasErrors) throw new Exception(r.Errors[0].ToString());
    }
    static void Installed(string dir, string app, string ver, string hive, bool regs = true)
    {
        Exe(dir, app, ver); var tmp = Path.Combine(R, "un"); Exe(tmp, "uninstall", "1.0.0", "class P{static void Main(){var d=System.AppDomain.CurrentDomain.BaseDirectory;System.IO.File.Delete(d+\"" + app + ".exe\");System.IO.File.Delete(@\"" + Path.Combine(R, "start", app + ".lnk") + "\");}}"); File.Copy(Path.Combine(tmp, "uninstall.exe"), Path.Combine(dir, "uninstall.exe"), true);
        File.WriteAllText(Path.Combine(dir, "uninstall.dat"), "name=" + app + "\ntag=\nscope=" + (hive == "HKCU" ? "me" : "all") + "\n"); if (!regs) return; Reg(hive, app, dir, ver);
    }
    static void Reg(string hive, string app, string dir, string ver) { using (var k = _root.CreateSubKey(hive + @"\Software\Microsoft\Windows\CurrentVersion\Uninstall\" + app)) { k.SetValue("InstallLocation", dir); k.SetValue("DisplayVersion", ver); k.SetValue("QuietUninstallString", "\"" + dir + "\\uninstall.exe\" /S"); k.SetValue("EstimatedSize", 12, RegistryValueKind.DWord); } }
    [STAThread] static int Main(string[] a)
    {
        Kit.Meta = new AppMeta { Name = "DedupeTest", Repo = "x/y" }; File.WriteAllText(Path.Combine(Kit.ExeDir, "portable.txt"), ""); R = Path.GetFullPath(a[0]); _shot = a.Length > 1 ? a[1] : null; if (Directory.Exists(R)) { Console.WriteLine("폴더가 이미 있음: " + R); return 2; } Directory.CreateDirectory(R);
        try { Run(); } catch (Exception ex) { Console.WriteLine(ex); _bad++; } finally { _root?.Dispose(); GC.Collect(); GC.WaitForPendingFinalizers(); for (int i = 0; i < 10; i++) try { Directory.Delete(R, true); break; } catch { Thread.Sleep(300); } }
        Console.WriteLine(_bad == 0 ? "ALL OK" : _bad + " FAILED"); return _bad;
    }
    static void Run()
    {
        if (RegLoadAppKey(Path.Combine(R, "fake.hiv"), out var h, 0xF003F, 0, 0) != 0) throw new Exception("hive"); _root = RegistryKey.FromHandle(h);
        DupSys.Real = false; DupSys.Open = (hv, v) => _root.CreateSubKey(hv == RegistryHive.CurrentUser ? "HKCU" : v == RegistryView.Registry32 ? "HKLM32" : "HKLM64");
        DupSys.Folder = f => { string d = Path.Combine(R, f == Environment.SpecialFolder.Programs ? "start" : f == Environment.SpecialFolder.DesktopDirectory ? "desk" : f == Environment.SpecialFolder.CommonPrograms ? "cstart" : f == Environment.SpecialFolder.CommonDesktopDirectory ? "cdesk" : f == Environment.SpecialFolder.UserProfile ? @"users\me" : @"other\" + f); Directory.CreateDirectory(d); return d; };
        var bin = new List<string>(); DupSys.Recycle = p => { string to = Path.Combine(R, "bin", bin.Count.ToString()); Directory.CreateDirectory(Path.GetDirectoryName(to)); if (Directory.Exists(p)) Directory.Move(p, to); else File.Move(p, to); bin.Add(p); return null; };
        DupSys.Run = async (js, p, ct) => { foreach (var j in js) { if (j.Exe.StartsWith("internal:")) j.Code = Dedupe.Admin(j.Exe.Substring(9), j.Args); else { j.Elevate = false; await Ops.RunJobsAsync(new List<Job> { j }, p, ct); } } };
        Catalog.LoadLocal(); string pf = Path.Combine(R, "pf"), z1 = Path.Combine(pf, "ZipNow"), z2 = Path.Combine(R, @"users\me\ZipNow"), z3 = Path.Combine(R, @"users\me\Downloads\ZipNow-9.0.0-Portable"), dl = Path.Combine(R, @"users\me\Downloads"), o = Path.Combine(R, @"users\someone\ZipNow");
        // ZipNow: 등록된 새 판(남김) · 나만 설치된 옛 판 · 기록이 든 포터블 · 남의 폴더 · 여러 파일이 섞인 다운로드 폴더의 exe
        Installed(z1, "ZipNow", "9.0.0", "HKLM64"); Installed(z2, "ZipNow", "8.0.0", "HKCU"); Exe(z3, "ZipNow", "9.0.0"); File.WriteAllText(Path.Combine(z3, "portable.txt"), ""); Directory.CreateDirectory(Path.Combine(z3, "data")); File.WriteAllText(Path.Combine(z3, @"data\settings.json"), "{}"); Exe(o, "ZipNow", "7.0.0"); Exe(dl, "ZipNow", "8.5.0"); File.WriteAllText(Path.Combine(dl, "photo.jpg"), "x"); File.WriteAllText(Path.Combine(dl, "ZipNow-9.0.0-Setup.exe"), "x");
        // MapNow: 등록 안 된 사본이 더 새 판 · 개발 폴더(.git) · 폴더 없는 옛 기록
        string m1 = Path.Combine(pf, "MapNow"), m2 = Path.Combine(R, @"tools\MapNow"), m3 = Path.Combine(R, @"dev\MapNow\app"); Installed(m1, "MapNow", "3.0.0", "HKLM64"); Installed(m2, "MapNow", "4.0.0", "HKCU", false); Exe(m3, "MapNow", "4.0.0"); Directory.CreateDirectory(Path.Combine(R, @"dev\MapNow\.git")); Reg("HKLM32", "MapNow", Path.Combine(R, "gone"), "1.0.0");
        ShellLink.Create(Path.Combine(R, @"start\ZipNow.lnk"), Path.Combine(z2, "ZipNow.exe"), "--x 1", "d"); ShellLink.Create(Path.Combine(R, @"cdesk\ZipNow.lnk"), Path.Combine(z2, "ZipNow.exe")); ShellLink.Create(Path.Combine(R, @"desk\Mine.lnk"), Path.Combine(z1, "ZipNow.exe"));
        using (var k = _root.CreateSubKey(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run")) k.SetValue("Zip tray", "\"" + Path.Combine(dl, "ZipNow.exe") + "\" --tray"); using (var k = _root.CreateSubKey(@"HKCU\Environment")) k.SetValue("Path", @"C:\x;" + z2 + @";C:\y", RegistryValueKind.ExpandString);
        DiskScanResult(out var r); var gs = Dedupe.Groups(r); var z = gs.First(g => g.App.Id == "ZipNow"); var m = gs.First(g => g.App.Id == "MapNow"); DupCopy C(DupGroup g, string d) => g.Copies.FirstOrDefault(c => Dedupe.Same(c.Dir, d)); if (_shot != null) { Shoot(gs); return; }
        Is(z.Keep == C(z, z1) && z.KeepWhy.Length > 0, "keeps the registered newest: " + z.KeepWhy); Is(z.Copies.Count == 4 && C(z, o) == null, "someone else's profile is not listed"); Is(C(z, z2).Tick && C(z, z2).Reg != null, "old per-user install is suggested"); Is(!C(z, z3).Tick && C(z, z3).HasData, "portable with data is not ticked"); Is(!C(z, dl).WholeDir && C(z, z3).WholeDir, "mixed folder: only the exe"); Is(z.Setups.Count == 1, "setup file in its own group");
        Is(C(m, m3) == null, "development folder is never offered"); Is(m.Keep == C(m, m1) && !C(m, m2).Tick, "newer unregistered copy is not ticked: " + string.Join(",", C(m, m2).Notes)); Is(m.Dead.Count == 1, "dead registration found");
        var res = Dedupe.RemoveAsync(new List<(DupGroup, DupCopy)> { (z, C(z, z2)), (z, C(z, dl)), (m, C(m, m2)), (z, z.Keep) }, m.Dead.Select(d => (m.App, d)).ToList(), z.Setups, (p, s) => { }, CancellationToken.None).GetAwaiter().GetResult(); foreach (var x in res) Console.WriteLine("     " + x.App + " | " + x.What + " | " + x.Ok + " | " + x.Text + " | " + x.Undo);
        Is(!File.Exists(Path.Combine(z2, "ZipNow.exe")) && !bin.Contains(z2), "registered copy went through its uninstaller"); Is(bin.Contains(m2) && bin.Contains(Path.Combine(dl, "ZipNow.exe")) && !bin.Contains(dl) && File.Exists(Path.Combine(dl, "photo.jpg")), "unregistered copies went to the bin, other files stay"); Is(File.Exists(Path.Combine(z1, "ZipNow.exe")) && res.Any(x => !x.Ok && x.What == z1), "the kept copy can't be removed"); Is(File.Exists(Path.Combine(z3, @"data\settings.json")), "data untouched"); Is(!File.Exists(Path.Combine(dl, "ZipNow-9.0.0-Setup.exe")), "setup file to the bin");
        Is(Dedupe.Same(ShellLink.Target(Path.Combine(R, @"start\ZipNow.lnk")), Path.Combine(z1, "ZipNow.exe")) && Dedupe.Same(ShellLink.Target(Path.Combine(R, @"cdesk\ZipNow.lnk")), Path.Combine(z1, "ZipNow.exe")), "shortcuts point to the kept copy (also one the uninstaller deleted)");
        using (var k = _root.OpenSubKey(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run")) Is((string)k.GetValue("Zip tray") == "\"" + Path.Combine(z1, "ZipNow.exe") + "\" --tray", "login entry repaired"); using (var k = _root.OpenSubKey(@"HKCU\Environment")) Is((string)k.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) == @"C:\x;" + z1 + @";C:\y", "PATH repaired in place");
        using (var k = _root.OpenSubKey(@"HKLM32\Software\Microsoft\Windows\CurrentVersion\Uninstall\MapNow")) Is(k == null, "dead entry removed"); using (var k = _root.OpenSubKey(@"HKLM64\Software\Microsoft\Windows\CurrentVersion\Uninstall\MapNow")) Is(k != null, "live entry kept"); var reg = Directory.GetFiles(Path.Combine(Kit.DataDir, "dedupe-backup"), "*.reg").Select(File.ReadAllText).FirstOrDefault() ?? ""; Is(reg.Contains(@"[HKEY_LOCAL_MACHINE\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\MapNow]") && reg.Contains("dword:0000000c"), "backup .reg is complete");
    }
    static string _shot;
    /// <summary>화면 확인용: 시험 폴더 다음에 그림 폴더를 주면 창을 찍기만 함 (보이지 않는 데스크톱에서 부를 것)</summary>
    static void Shoot(List<DupGroup> gs)
    {
        Kit.Meta = new AppMeta { Name = "LauncherNow", Brand = System.Drawing.Color.FromArgb(0x4F, 0x6B, 0xFF) }; System.Windows.Forms.Application.EnableVisualStyles(); foreach (var (th, lang) in new[] { ("light", "ko"), ("dark", "en"), ("claude-light", "ko") }) { I18n.Init(lang); Kit.Set("theme", th); Kit.ApplyTheme(); foreach (var g in gs.Where(x => x.Copies.Count > 0)) Dedupe.SetKeep(g, g.Keep); using (var f = new DedupeForm(gs)) { f.StartPosition = System.Windows.Forms.FormStartPosition.Manual; f.Show(); for (int i = 0; i < 20; i++) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(40); } typeof(DevShot).GetMethod("Shot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { f, Path.Combine(_shot, "dedupe-" + th + ".png") }); } }
    }
    static void DiskScanResult(out ScanResult r) => r = DiskScan.Run(new[] { R }, null, CancellationToken.None);
}
