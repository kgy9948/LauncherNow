// 모든 물리 디스크에서 Now 앱 찾기 · 중복 검사. 읽기만 한다 (아무것도 지우거나 바꾸지 않음)
//  디스크: 볼륨마다 어느 물리 디스크 위에 있는지 Windows 에 물어봄 → 네트워크 · 클라우드 가상 드라이브 · subst · VHD 는 빠지고, USB 외장 디스크는 들어감
//  찾기: 폴더를 훑어 앱 exe 이름을 찾고, 설치 기록(uninstall.dat) · portable.txt · 파일 정보로 무엇인지 가림
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using NowKit;

namespace LauncherNow
{
    /// <summary>찾은 것의 종류. 앞의 셋만 '쓰는 앱'이라 중복을 따짐</summary>
    public enum FoundKind { Installed, Portable, Copy, Service, Test, Build, Temp }

    public sealed class ScanDisk
    {
        public int Number; public string Model = "", Bus = ""; public long Size;
        public List<string> Roots = new List<string>();
        /// <summary>드라이브 문자가 없거나 잠겨 있어 검사하지 못한 볼륨 수 (복구 · 부팅 파티션 등)</summary>
        public int Hidden;
        public string Title => I18n.F("디스크 {0}", Number) + (Model.Length > 0 ? " · " + Model : "") + (Bus.Length > 0 ? " (" + Bus + ")" : "") + (Roots.Count > 0 ? "  " + string.Join(" ", Roots.Select(r => r.TrimEnd('\\'))) : "");
    }

    public sealed class FoundApp
    {
        public AppEntry App; public string Dir, Version = ""; public FoundKind Kind; public bool AllUsers, Registered, Running, LogonRun, HasHost; public DateTime Time;
        /// <summary>폴더 안의 exe (옛 이름의 것일 수 있음)</summary>
        public string Exe => _exe ?? (_exe = Path.Combine(Dir, App.ExeIn(Dir) ?? App.Exe)); string _exe;
        public bool Real => Kind <= FoundKind.Copy;
        /// <summary>중복일 때 남겨 쓸 만한 것 (Windows 등록 → 실행 중 → 새 버전 순)</summary>
        public bool Main;
        public string KindText => I18n.T(Kind == FoundKind.Installed ? "설치됨" : Kind == FoundKind.Portable ? "포터블" : Kind == FoundKind.Copy ? "복사본" : Kind == FoundKind.Service ? "서비스용 사본" : Kind == FoundKind.Test ? "시험 설치" : Kind == FoundKind.Build ? "개발 빌드" : "임시 폴더 사본");
        public string StateText { get { var l = new List<string>(); if (Registered) l.Add("Windows 에 등록됨"); else if (Kind == FoundKind.Installed && App.InstallType == "setup") l.Add("등록 안 됨"); if (Running) l.Add("실행 중"); if (LogonRun) l.Add("로그인하면 켜짐"); if (HasHost) l.Add("PlayNow Host 가 여기서 돎"); return string.Join(" · ", l.Select(I18n.T)); } }
    }

    public sealed class ScanResult
    {
        public List<ScanDisk> Disks = new List<ScanDisk>(); public List<FoundApp> Found = new List<FoundApp>();
        /// <summary>폴더가 이미 없는 설치 기록: (앱, 기록된 폴더, 모든 사용자)</summary>
        public List<(string name, string dir, bool all)> Stale = new List<(string, string, bool)>();
        /// <summary>받아 둔 설치 파일 · 포터블 압축 파일</summary>
        public List<(AppEntry app, string file)> Setups = new List<(AppEntry, string)>();
        public long Folders, Denied; public TimeSpan Time; public bool Stopped;
        public List<IGrouping<AppEntry, FoundApp>> Duplicates => Found.Where(f => f.Real).GroupBy(f => f.App).Where(g => g.Count() > 1).ToList();

        /// <summary>중복된 앱에서 알아 둘 것</summary>
        public static List<string> Advice(IEnumerable<FoundApp> group)
        {
            var l = group.ToList(); var main = l.First(x => x.Main); var o = new List<string>();
            foreach (var x in l.Where(x => x != main))
            {
                if (x.LogonRun) o.Add(I18n.F("로그인할 때 켜지는 것은 {0} 의 v{1} 입니다.", x.Dir, x.Version));
                else if (x.Running) o.Add(I18n.F("지금 실행 중인 것은 {0} 의 v{1} 입니다.", x.Dir, x.Version));
                if (x.HasHost) o.Add(I18n.F("PlayNow Host 와 짝지은 기기 정보가 {0} 에 있습니다. 이 폴더를 지우면 폰을 다시 짝지어야 합니다.", x.Dir));
            }
            return o;
        }
    }

    public static class DiskScan
    {
        // ── 물리 디스크 ──
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string n, uint access, int share, IntPtr sec, int disp, int flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] i, int ni, byte[] o, int no, out int ret, IntPtr ov);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstVolume(StringBuilder n, int c);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextVolume(IntPtr h, StringBuilder n, int c);
        [DllImport("kernel32.dll")] static extern bool FindVolumeClose(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetVolumePathNamesForVolumeName(string v, char[] names, int c, out int need);

        static byte[] Query(string dev, uint code, byte[] input, int size)
        {
            using (var h = CreateFile(dev, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))   // 권한 0: 관리자가 아니어도 속성은 물을 수 있음
            {
                if (h.IsInvalid) return null; var o = new byte[size];
                return DeviceIoControl(h, code, input, input?.Length ?? 0, o, size, out int n, IntPtr.Zero) && n > 0 ? o : null;
            }
        }
        static string Ascii(byte[] b, int at) { if (at <= 0 || at >= b.Length) return ""; int e = Array.IndexOf(b, (byte)0, at); return Encoding.ASCII.GetString(b, at, (e < 0 ? b.Length : e) - at).Trim(); }

        static readonly Dictionary<int, string> BusNames = new Dictionary<int, string> { [1] = "SCSI", [3] = "ATA", [7] = "USB", [8] = "RAID", [10] = "SAS", [11] = "SATA", [12] = "SD", [13] = "MMC", [16] = "Storage Spaces", [17] = "NVMe" };

        public static List<ScanDisk> Disks()
        {
            var disks = new Dictionary<int, ScanDisk>(); var skip = new HashSet<int>();
            ScanDisk Disk(int n)
            {
                if (skip.Contains(n)) return null; if (disks.TryGetValue(n, out var d)) return d;
                d = new ScanDisk { Number = n }; string dev = @"\\.\PhysicalDrive" + n;
                var p = Query(dev, 0x2D1400, new byte[12], 1024);   // IOCTL_STORAGE_QUERY_PROPERTY
                if (p != null)
                {
                    int bus = BitConverter.ToInt32(p, 28); if (bus == 14 || bus == 15) { skip.Add(n); return null; }   // 가상 디스크(VHD): 실제 디스크 위의 파일일 뿐
                    d.Bus = BusNames.TryGetValue(bus, out var bn) ? bn : ""; d.Model = (Ascii(p, BitConverter.ToInt32(p, 12)) + " " + Ascii(p, BitConverter.ToInt32(p, 16))).Trim();
                }
                var g = Query(dev, 0x700A0, null, 256); if (g != null) d.Size = BitConverter.ToInt64(g, 24);   // IOCTL_DISK_GET_DRIVE_GEOMETRY_EX
                return disks[n] = d;
            }
            var sb = new StringBuilder(260); var f = FindFirstVolume(sb, sb.Capacity); if (f == new IntPtr(-1)) return new List<ScanDisk>();
            try
            {
                do
                {
                    string vol = sb.ToString(); var ex = Query(vol.TrimEnd('\\'), 0x560000, null, 8 + 24 * 32);   // IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS
                    if (ex != null && BitConverter.ToInt32(ex, 0) > 0)
                    {
                        var d = Disk(BitConverter.ToInt32(ex, 8)); if (d == null) continue;   // 여러 디스크에 걸친 볼륨은 첫 디스크에 적음
                        var names = new char[2048]; string root = null;
                        if (GetVolumePathNamesForVolumeName(vol, names, names.Length, out _)) root = new string(names).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries).OrderBy(x => x.Length).FirstOrDefault();
                        bool ready = false; try { ready = root != null && Directory.Exists(root); } catch { }
                        if (ready) d.Roots.Add(root); else d.Hidden++;
                    }
                    sb.Clear(); sb.EnsureCapacity(260);
                } while (FindNextVolume(f, sb, sb.Capacity));
            }
            finally { FindVolumeClose(f); }
            foreach (var d in disks.Values) d.Roots.Sort(StringComparer.OrdinalIgnoreCase);
            return disks.Values.OrderBy(d => d.Number).ToList();
        }

        // ── 폴더 훑기 ──
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        struct WFD { public uint attr; public long c, a, w; public uint sh, sl, tag, r1; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string alt; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileEx(string p, int level, out WFD d, int op, IntPtr f, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextFile(IntPtr h, out WFD d);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);

        static readonly HashSet<string> SkipNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "$Recycle.Bin", "System Volume Information", "node_modules", ".git", "WinSxS", "$WinREAgent", "$SysReset" };

        /// <summary>검사. roots 를 주면 그 폴더만 (시험 · 명령줄). progress(폴더 수, 지금 폴더, 찾은 수)</summary>
        public static ScanResult Run(IEnumerable<string> roots, Action<long, string, int> progress, CancellationToken ct)
        {
            var res = new ScanResult(); var sw = Stopwatch.StartNew(); var apps = Catalog.Apps.Where(a => a.IsPc && !string.IsNullOrEmpty(a.Exe)).ToList();
            var byExe = apps.Select(a => (a.Exe, a)).Concat(apps.SelectMany(a => a.Was.Select(w => (w.Exe, a)))).GroupBy(x => x.Item1, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().a, StringComparer.OrdinalIgnoreCase);
            var setupRe = new Regex("^(" + string.Join("|", apps.SelectMany(a => a.Names).Select(n => Regex.Escape(n.Name.Replace(" ", ""))).Distinct()) + @")-\d+(?:\.\d+)+-(?:Setup\.exe|Portable\.zip)$", RegexOptions.IgnoreCase); var setups = new ConcurrentBag<(AppEntry, string)>();
            var groups = new List<List<string>>();
            if (roots != null) groups.Add(roots.Select(Path.GetFullPath).ToList()); else { res.Disks = Disks(); groups = res.Disks.Where(d => d.Roots.Count > 0).Select(d => d.Roots).ToList(); }
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\'); long folders = 0, denied = 0; var hits = new ConcurrentDictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase); string now = "";
            var threads = new List<Thread>();
            foreach (var g in groups)   // 디스크끼리는 동시에, 한 디스크 안에서는 셋이 나눠서 (낮은 우선순위)
            {
                var stack = new ConcurrentStack<string>(g.Select(r => r.TrimEnd('\\'))); int pending = stack.Count;
                for (int i = 0; i < 3; i++)
                {
                    var th = new Thread(() =>
                    {
                        while (Volatile.Read(ref pending) > 0 && !ct.IsCancellationRequested)
                        {
                            if (!stack.TryPop(out var dir)) { Thread.Sleep(1); continue; }
                            try
                            {
                                var h = FindFirstFileEx((dir.StartsWith(@"\\") ? "" : @"\\?\") + dir + @"\*", 1, out var d, 0, IntPtr.Zero, 2);
                                if (h == new IntPtr(-1)) { if (Marshal.GetLastWin32Error() == 5) Interlocked.Increment(ref denied); continue; }
                                try
                                {
                                    long n = Interlocked.Increment(ref folders); if ((n & 255) == 0) now = dir;
                                    do
                                    {
                                        if ((d.attr & 16) != 0)
                                        {
                                            if (d.name == "." || d.name == ".." || SkipNames.Contains(d.name)) continue;
                                            if ((d.attr & 0x400) != 0 && (d.tag == 0xA000000C || d.tag == 0xA0000003)) continue;   // 링크 · 연결 지점: 같은 폴더를 두 번 세거나 끝없이 돌지 않게
                                            string sub = dir + "\\" + d.name; if (string.Equals(sub, win, StringComparison.OrdinalIgnoreCase)) continue;
                                            Interlocked.Increment(ref pending); stack.Push(sub);
                                        }
                                        else if (d.name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && byExe.TryGetValue(d.name, out var a)) hits[dir + (dir.EndsWith(":") ? "\\" : "")] = a;
                                        else if ((d.name.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase) || d.name.EndsWith("-Portable.zip", StringComparison.OrdinalIgnoreCase)) && setupRe.Match(d.name) is var sm && sm.Success) setups.Add(((apps.FirstOrDefault(x => x.Names.First().Same(sm.Groups[1].Value)) ?? apps.First(x => x.Names.Any(n => n.Same(sm.Groups[1].Value)))), dir + "\\" + d.name));
                                    } while (FindNextFile(h, out d));
                                }
                                finally { FindClose(h); }
                            }
                            catch { }
                            finally { Interlocked.Decrement(ref pending); }
                        }
                    }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "disk scan" };
                    threads.Add(th); th.Start();
                }
            }
            while (threads.Any(t => t.IsAlive)) { progress?.Invoke(Interlocked.Read(ref folders), now, hits.Count); Thread.Sleep(120); }
            res.Folders = folders; res.Denied = denied; res.Stopped = ct.IsCancellationRequested;
            foreach (var s in setups.Where(s => !Regex.IsMatch(s.Item2, @"\\(Temp|tmp)\\", RegexOptions.IgnoreCase) && !IsBuild(Path.GetDirectoryName(s.Item2)))) res.Setups.Add(s); res.Setups.Sort((x, y) => string.Compare(x.file, y.file, StringComparison.OrdinalIgnoreCase));
            Judge(res, hits, apps); res.Time = sw.Elapsed; progress?.Invoke(folders, "", res.Found.Count); return res;
        }

        // ── 무엇인지 가리기 ──
        const string Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
        static bool Same(string a, string b) { try { return a != null && b != null && string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); } catch { return false; } }
        static bool In(string p, string dir) => !string.IsNullOrEmpty(dir) && (p.TrimEnd('\\') + "\\").StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        static void Judge(ScanResult res, IEnumerable<KeyValuePair<string, AppEntry>> hits, List<AppEntry> apps)
        {
            var regs = new List<(string name, string dir, bool all)>();
            foreach (var (hive, view, all) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64, true), (RegistryHive.LocalMachine, RegistryView.Registry32, true), (RegistryHive.CurrentUser, RegistryView.Default, false) })
                foreach (var (a, n) in apps.Where(a => a.Key != null).SelectMany(a => a.Names.Select(n => (a, n))))
                    try { using (var b = DupSys.Open(hive, view)) using (var k = b.OpenSubKey(Un + n.Key)) if (k?.GetValue("InstallLocation") is string d && d.Trim('"', ' ').Length > 3 && n.Shown(k.GetValue("DisplayName") as string ?? n.Name) && !regs.Any(r => r.name == a.Name && Same(r.dir, d))) regs.Add((a.Name, d.Trim('"', ' ').TrimEnd('\\'), all)); } catch { }
            foreach (var r in regs) { var a = apps.First(x => x.Name == r.name); if (a.ExeIn(r.dir) == null) res.Stale.Add(r); }
            var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var names = new HashSet<string>(apps.SelectMany(a => a.Names).Select(n => Path.GetFileNameWithoutExtension(n.Exe)), StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) using (p) try { if (names.Contains(p.ProcessName) && Catalog.ProcessPath(p.Id) is string x) running.Add(x); } catch { }
            string host = HostDir(), temp = Path.GetTempPath().TrimEnd('\\'), pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            // 자리로 먼저 가림: 큰 exe 를 열 때마다 백신이 검사해 느리므로, 개발 빌드 · 임시 사본은 열어 보지 않음. 나머지는 넷씩 동시에
            Parallel.ForEach(hits, new ParallelOptions { MaxDegreeOfParallelism = 4 }, kv =>
            {
                var a = kv.Value; string dir = kv.Key;
                try
                {
                    var f = new FoundApp { App = a, Dir = dir }; if (!File.Exists(f.Exe)) return; bool rec = File.Exists(Path.Combine(dir, "uninstall.dat"));
                    if (!rec && !regs.Any(r => r.name == a.Name && Same(r.dir, dir)))
                    {
                        bool tmp = In(dir, temp) || Regex.IsMatch(dir, @"\\(Temp|tmp)(\\|$)", RegexOptions.IgnoreCase);
                        if (tmp || !In(dir, pd) && IsBuild(dir)) { f.Kind = tmp ? FoundKind.Temp : FoundKind.Build; f.Time = File.GetLastWriteTime(f.Exe); f.Running = running.Contains(f.Exe); lock (res.Found) res.Found.Add(f); return; }
                    }
                    var vi = FileVersionInfo.GetVersionInfo(f.Exe); f.Time = File.GetLastWriteTime(f.Exe);
                    f.Version = Regex.Match(vi.ProductVersion ?? vi.FileVersion ?? "", @"^\d+(\.\d+){1,3}").Value; if (f.Version.Split('.').Length == 4) f.Version = f.Version.Substring(0, f.Version.LastIndexOf('.'));
                    var dat = Dat(dir); bool mine = dat != null && a.Names.Any(n => n.Same(dat("name"))) && File.Exists(Path.Combine(dir, "uninstall.exe"));
                    // 이름만 같은 다른 회사 프로그램은 뺌: 설치 기록이 없으면 파일 정보에 앱 이름이나 만든 곳이 있어야 함
                    if (!mine && !new[] { vi.ProductName, vi.FileDescription, vi.CompanyName, vi.InternalName }.Any(s => s != null && (s.IndexOf("NAMU.LABS", StringComparison.OrdinalIgnoreCase) >= 0 || a.Names.Any(n => n.Same(Path.GetFileNameWithoutExtension(s.Trim())))))) return;
                    f.Registered = regs.Any(r => r.name == a.Name && Same(r.dir, dir)); f.AllUsers = mine && dat("scope") == "all";
                    f.Kind = mine ? (dat("tag").Length > 0 ? FoundKind.Test : FoundKind.Installed)
                        : f.Registered || a.InstallType == "exe" && In(dir, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs")) ? FoundKind.Installed
                        : In(dir, temp) || Regex.IsMatch(dir, @"\\(Temp|tmp)(\\|$)", RegexOptions.IgnoreCase) ? FoundKind.Temp
                        : In(dir, pd) ? FoundKind.Service
                        : IsBuild(dir) ? FoundKind.Build
                        : File.Exists(Path.Combine(dir, "portable.txt")) ? FoundKind.Portable : FoundKind.Copy;
                    f.Running = running.Contains(f.Exe); f.HasHost = a.Id == "PlayNow" && host != null && In(host, dir);
                    try { using (var b = DupSys.Open(RegistryHive.CurrentUser, RegistryView.Default)) using (var k = b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) foreach (var n in a.Names) if (k?.GetValue(n.Key) is string run) { Ops.SplitCommand(run, out string e, out _); f.LogonRun |= Same(e.Trim(), f.Exe); } } catch { }
                    lock (res.Found) res.Found.Add(f);
                }
                catch { }
            });
            Version V(FoundApp f) => Updater.Parse(f.Version) ?? new Version(0, 0);
            foreach (var g in res.Found.Where(f => f.Real).GroupBy(f => f.App)) g.OrderByDescending(f => f.Registered).ThenBy(f => f.Kind).ThenByDescending(f => f.Running || f.LogonRun).ThenByDescending(V).First().Main = true;
            res.Found = res.Found.OrderBy(f => f.App.Name, StringComparer.OrdinalIgnoreCase).ThenByDescending(f => f.Main).ThenBy(f => f.Kind).ThenBy(f => f.Dir, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>프로그램을 만드는 폴더인지: 빌드 산출 폴더 이름, 또는 위쪽 폴더에 소스(.git · .csproj)가 있음</summary>
        static bool IsBuild(string dir)
        {
            if (Regex.IsMatch(dir, @"\\(bin|obj|publish|dist|release|_release|artifacts|stage)(\\|$)", RegexOptions.IgnoreCase)) return true;
            var d = new DirectoryInfo(dir);
            for (int i = 0; d != null && d.Parent != null && i < 8; i++, d = d.Parent) try { if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git")) || d.EnumerateFiles("*.csproj").Any()) return true; } catch { }
            return false;
        }

        static Func<string, string> Dat(string dir)
        {
            try { string f = Path.Combine(dir, "uninstall.dat"); if (!File.Exists(f)) return null; var l = File.ReadAllLines(f, Encoding.UTF8); return k => l.FirstOrDefault(x => x.StartsWith(k + "=", StringComparison.Ordinal))?.Substring(k.Length + 1).Trim() ?? ""; }
            catch { return null; }
        }
        static string HostDir()
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PlayNowHostService")) { var m = Regex.Match(k?.GetValue("ImagePath") as string ?? "", @"^""?([A-Za-z]:\\[^""]+?)\\tools\\", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null; } }
            catch { return null; }
        }

        // ── 결과 기억: 등록이 없거나 낡은 설치본도 런처가 알아보게 (다시 켜도) ──
        public static void Remember(ScanResult r)
        {
            if (r.Stopped) return;
            Kit.Set("scan.dirs", string.Join("|", r.Found.Where(f => f.Main && f.Kind == FoundKind.Installed && !f.Registered).Select(f => f.App.Id + "=" + f.Dir)));
            Kit.Set("scan.time", DateTime.Now.ToString("yyyy-MM-dd HH:mm")); Kit.Log("디스크 검사: 폴더 " + r.Folders + " · " + r.Time.TotalSeconds.ToString("0") + "초 · 앱 " + r.Found.Count(f => f.Real) + " · 중복 " + r.Duplicates.Count);
        }
        /// <summary>지난 검사에서 찾은 이 앱의 exe (없으면 null)</summary>
        public static string Known(AppEntry a)
        {
            foreach (var p in Kit.Get("scan.dirs", "").Split('|')) { int i = p.IndexOf('='); if (i > 0 && p.Substring(0, i) == a.Id) { string d = p.Substring(i + 1); return Path.Combine(d, a.ExeIn(d) ?? a.Exe); } }
            return null;
        }
    }
}
