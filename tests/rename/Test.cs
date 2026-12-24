using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using LauncherNow;
using NowKit;

static class RenameTest
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegLoadAppKey(string f, out IntPtr k, int sam, int opt, int res);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegCreateKeyEx(IntPtr h, string s, int r, string c, int o, int sam, IntPtr sa, out IntPtr k, out int d);
    [DllImport("advapi32.dll")] static extern int RegOverridePredefKey(IntPtr h, IntPtr n);
    static int bad, n;
    static void Ck(string w, bool ok, object i = null) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + w + " " + i); } }
    const string Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
    static void Reg(string name, string dir, string ver, bool all = false)
    {
        Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, name + ".exe"), "x");
        using (var k = (all ? Registry.LocalMachine : Registry.CurrentUser).CreateSubKey(Un + name)) { k.SetValue("InstallLocation", dir); k.SetValue("DisplayName", name); k.SetValue("DisplayVersion", ver); }
    }
    static IntPtr _hive; static int _part;
    /// <summary>다음 부분은 따로 둔 하이브 안의 빈 새 자리에서 (아무것도 지우지 않음)</summary>
    static void Fresh()
    {
        _part++; RegCreateKeyEx(_hive, "CU" + _part, 0, null, 0, 0xF003F, IntPtr.Zero, out var cu, out _); RegCreateKeyEx(_hive, "LM" + _part, 0, null, 0, 0xF003F, IntPtr.Zero, out var lm, out _);
        if (cu == IntPtr.Zero || lm == IntPtr.Zero || RegOverridePredefKey(new IntPtr(unchecked((int)0x80000001)), cu) != 0 || RegOverridePredefKey(new IntPtr(unchecked((int)0x80000002)), lm) != 0) throw new Exception("private registry");
        Kit.Set("scan.dirs", null);
    }
    /// <summary>설치 기록(uninstall.dat)까지 있는 가짜 설치</summary>
    static void Inst(string name, string dir, string ver, bool reg = true)
    {
        Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, name + ".exe"), "x"); File.WriteAllText(Path.Combine(dir, "uninstall.exe"), "x"); File.WriteAllText(Path.Combine(dir, "uninstall.dat"), "name=" + name + "\nversion=" + ver + "\ntag=\nscope=me\n"); if (reg) Reg(name, dir, ver);
    }
    /// <summary>검사 · 중복 정리 · 등록 안 된 설치 · 명령줄 이름 · 목록 가져오기 · 띄어쓰기만 다른 이름 · 영어 칩</summary>
    static void More(string r)
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run"; DupSys.Open = (h, v) => { RegCreateKeyEx(_hive, (h == RegistryHive.CurrentUser ? "CU" : v == RegistryView.Registry32 ? "WOW" : "LM") + _part, 0, null, 0, 0xF003F, IntPtr.Zero, out var k, out _); return RegistryKey.FromHandle(new Microsoft.Win32.SafeHandles.SafeRegistryHandle(k, true)); }; DupSys.Real = false; DupSys.Folder = f => Path.Combine(r, "sys", f.ToString());
        var x = Catalog.Apps[0]; var none = System.Threading.CancellationToken.None;
        // 등록이 없는 옛 이름 설치: 로그온 값의 폴더에서 찾음
        Fresh(); Inst("FakeOld", r + @"\s1\FakeOld", "1.0.0", false); using (var k = Registry.CurrentUser.CreateSubKey(Run)) k.SetValue("FakeOld", "\"" + r + "\\s1\\FakeOld\\FakeOld.exe\" --tray"); Catalog.RefreshInstalled();
        Ck("unregistered old name is adopted", x.Installed && x.As != null && x.InstallDir == r + @"\s1\FakeOld" && x.QuietUninstall.Contains("uninstall.exe"), x.InstallDir); Ck("its login entry is seen", Ops.AutoRun(x));
        // 검사: 옛 이름 · 옛 이름의 폴더에 새 이름 (업데이트로 이어받은 뒤) · 옛 기록 · 설치 파일
        Fresh(); Inst("FakeOld", r + @"\s2\FakeOld", "1.0.0"); Inst("FakeNew", r + @"\s2\b\FakeOld", "2.0.0"); File.WriteAllText(r + @"\s2\FakeOld-1.0.0-Setup.exe", "x"); File.WriteAllText(r + @"\s2\FakeNew-2.0.0-Setup.exe", "x"); using (var k = Registry.LocalMachine.CreateSubKey(Un + "FakeOld")) { k.SetValue("InstallLocation", r + @"\gone"); k.SetValue("DisplayName", "FakeOld"); }
        var sc = DiskScan.Run(new[] { r + @"\s2" }, null, none); var mine = sc.Found.Where(f => f.App == x).ToList(); Ck("scan finds both names as one app", mine.Count == 2 && mine.All(f => f.Registered && f.Kind == FoundKind.Installed && File.Exists(f.Exe)) && sc.Duplicates.Count == 1, mine.Count + " " + string.Join(",", mine.Select(f => f.Exe + f.Kind + f.Registered)));
        if (r.IndexOf(@"\Temp\", StringComparison.OrdinalIgnoreCase) >= 0) Console.WriteLine("skipped: setup files (the scan ignores Temp)"); else Ck("setup files of both names", sc.Setups.Count(z => z.app == x) == 2, sc.Setups.Count);
        Ck("stale entry of the old name", sc.Stale.Count(z => z.dir == r + @"\gone") == 1 && sc.Stale.All(z => z.name == "FakeNew"), sc.Stale.Count);
        var g = Dedupe.Groups(sc).FirstOrDefault(q => q.App == x); Ck("one duplicate group, both registered and whole folders", g != null && g.Copies.Count == 2 && g.Copies.All(c => c.Reg != null && c.WholeDir), g?.Copies.Count); Ck("dead entry keeps its own key", g != null && g.Dead.Count > 0 && g.Dead.All(d => d.Key == "FakeOld" && d.All), g?.Dead.Count);
        // 이름으로 찾기: 다른 앱의 지금 이름이 옛 이름보다 먼저
        var l = Catalog.ReadApps(MiniJson.Parse("{\"apps\":[{\"id\":\"A\",\"name\":\"New1\",\"install\":{\"type\":\"setup\"},\"key\":\"New1\",\"exe\":\"New1.exe\",\"was\":[{\"name\":\"B\"}]},{\"id\":\"B\",\"name\":\"B\",\"install\":{\"type\":\"setup\"},\"key\":\"B\",\"exe\":\"B.exe\"}]}")); Ck("current names win", Catalog.Find(l, "b") == l[1] && Catalog.Find(l, "new1") == l[0] && Catalog.Find(l, "zzz") == null);
        var imp = AppList.Read("{\"type\":\"" + AppList.Type + "\",\"apps\":[{\"id\":\"FakeOld\"},{\"id\":\"FakeNew\"},{\"id\":\"nope\"}]}", out var unk); Ck("import list by either name, once", imp.Count == 1 && imp[0].a == x && unk.Count == 1);
        // 진짜 카탈로그: 보이는 이름이 두 단어이고 설치 등록은 한 단어인 앱
        Fresh(); Catalog.LoadLocal(); var ps = Catalog.Find(Catalog.Apps, "PlayNowStream"); Inst("PlayNowStream", r + @"\ps\PlayNowStream", "0.1.0"); Catalog.RefreshInstalled(); Ck("two-word name is installed", ps.Installed && ps.InstalledVersion == "0.1.0" && ps.As != null, ps.InstallDir); Ck("its links and login entry use the installer's name", ps.NameNow == "PlayNowStream" && Path.GetFileName(Ops.StartLink(ps, false)) == "PlayNowStream.lnk"); Ck("found by its two-word name too", Catalog.Find(Catalog.Apps, "CouchOn Stream") == ps);
        sc = DiskScan.Run(new[] { r + @"\ps" }, null, none); Ck("scan knows it", sc.Found.Count == 1 && sc.Found[0].App == ps && sc.Found[0].Registered, sc.Found.Count);
        // 영어 화면: 앱 성격 칩에 한글이 남지 않음
        I18n.Init("en"); var half = Catalog.Apps.SelectMany(q => Enumerable.Range(0, 9).Select(i => q.FlagNote(i))).Concat(Catalog.FlagNames).Where(q => q != null).Distinct().Where(q => I18n.T(q).Any(c => c >= '가' && c <= '힣')).ToList(); Ck("English chips", half.Count == 0, string.Join(",", half)); Ck("admin chip", I18n.T("선택 (관리자 모드)") == "optional (administrator mode)");
    }
    static int Main(string[] a)
    {
        string r = Path.GetFullPath(a[0]); Kit.Meta = new AppMeta { Name = "RenameTest", Repo = "x/y" }; File.WriteAllText(Path.Combine(Kit.ExeDir, "portable.txt"), "");
        Ck("hive", RegLoadAppKey(Path.Combine(r, "h.dat"), out var h, 0xF003F, 0, 0) == 0); RegCreateKeyEx(h, "CU", 0, null, 0, 0xF003F, IntPtr.Zero, out var cu, out _); RegCreateKeyEx(h, "LM", 0, null, 0, 0xF003F, IntPtr.Zero, out var lm, out _);
        Ck("private registry", RegOverridePredefKey(new IntPtr(unchecked((int)0x80000001)), cu) == 0 && RegOverridePredefKey(new IntPtr(unchecked((int)0x80000002)), lm) == 0); if (bad > 0) return 1;
        string json = "{\"version\":1,\"apps\":[{\"id\":\"FakeOld\",\"name\":\"FakeNew\",\"repo\":\"kgy9948/FakeNew\",\"flags\":[\"X\",\"X\",\"O\",\"O\",\"O\"],\"install\":{\"type\":\"setup\",\"asset\":\"^FakeNew-[\\\\d.]+-Setup\\\\.exe$\",\"args\":\"/S\"},\"key\":\"FakeNew\",\"exe\":\"FakeNew.exe\",\"cli\":\"FakeNew\",\"was\":[{\"name\":\"FakeOld\",\"cli\":\"FakeOld\"}]},{\"id\":\"Plain\",\"name\":\"Plain\",\"install\":{\"type\":\"setup\"},\"key\":\"Plain\",\"exe\":\"Plain.exe\"}]}";
        Catalog.Apps = Catalog.ReadApps(MiniJson.Parse(json)); var x = Catalog.Apps[0];
        Catalog.RefreshInstalled(); Ck("nothing installed", !x.Installed && x.ExePath == null);
        Reg("FakeOld", r + @"\old", "1.0.0"); Catalog.RefreshInstalled();
        Ck("old name counts as installed", x.Installed && x.InstalledVersion == "1.0.0" && x.ExePath == r + @"\old\FakeOld.exe" && x.CliPath == r + @"\old\FakeOld.com" && x.NameNow == "FakeOld", x.ExePath);
        x.Latest = new ReleaseInfo { Ver = new Version(2, 0, 0) }; x.LatestAssetUrl = "u"; Ck("offers the update", x.HasUpdate && x.WantsUpdate);
        Ck("both names work", x.Is("fakeold") && x.Is("FAKENEW") && !x.Is("Plain")); Ck("setup gets the old folder", Ops.SameDir(x) == " \"/D=" + r + "\\old\"", Ops.SameDir(x));
        Reg("FakeNew", r + @"\new", "2.0.0"); Catalog.RefreshInstalled(); Ck("new name first", x.As == null && x.InstalledVersion == "2.0.0" && x.ExePath == r + @"\new\FakeNew.exe" && !x.HasUpdate && x.NameNow == "FakeNew");
        Registry.CurrentUser.DeleteSubKeyTree(Un + "FakeNew"); Registry.CurrentUser.DeleteSubKeyTree(Un + "FakeOld"); Reg("FakeOld", r + @"\pf", "1.0.0", true); Catalog.RefreshInstalled(); Ck("all users", x.Installed && x.AllUsers && x.As != null);
        Reg("Plain", r + @"\p", "3.0"); Catalog.RefreshInstalled(); Ck("other apps as before", Catalog.Apps[1].Installed && Catalog.Apps[1].As == null && Catalog.Apps[1].ExePath == r + @"\p\Plain.exe");
        _hive = h; More(r); Console.WriteLine("catalog was: " + (n - bad) + "/" + n + " ok"); return bad;
    }
}
