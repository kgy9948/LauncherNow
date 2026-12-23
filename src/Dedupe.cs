// 겹치는 앱 정리: 같은 Now 앱이 여러 곳에 있을 때 하나만 남기고 고른 것을 지움.
//  등록된 설치본 → 그 앱의 제거 프로그램(설정은 남김) · 등록 안 된 사본 → 휴지통 · 폴더 없는 옛 기록 → 백업 파일로 내보낸 뒤 그 항목만
//  지운 자리를 가리키던 시작 메뉴 · 바탕 화면 · 시작 프로그램 · PATH 는 남긴 것을 가리키게 고침. 앱의 설정 · 데이터 폴더는 건드리지 않음
using System;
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
using NowKit;

namespace LauncherNow
{
    /// <summary>바깥(레지스트리 · 특별한 폴더 · 휴지통 · 관리자 작업)으로 나가는 문. 시험은 여기를 가짜로 바꿔 끼움</summary>
    public static class DupSys
    {
        public static Func<RegistryHive, RegistryView, RegistryKey> Open = RegistryKey.OpenBaseKey;
        public static Func<Environment.SpecialFolder, string> Folder = Environment.GetFolderPath;
        public static Func<string, string> Recycle = ToBin;
        public static Func<List<Job>, Action<double, string>, CancellationToken, Task> Run = Ops.RunJobsAsync;
        public static bool Real = true;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileOp { public IntPtr hwnd; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr map; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref FileOp f);
        /// <summary>휴지통으로 (성공 = null). 휴지통이 없는 드라이브에서는 완전히 지워지므로 하지 않음</summary>
        static string ToBin(string path)
        {
            try { if (path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed) return I18n.T("이 드라이브에는 휴지통이 없어 지우지 않았습니다. 폴더를 열어 직접 지워 주세요."); } catch (Exception ex) { return ex.Message; }
            var op = new FileOp { func = 3, from = path + "\0", flags = 0x40 | 0x10 | 0x4 | 0x400 | 0x4000 }; int r = SHFileOperation(ref op);   // 0x4000: 휴지통에 못 넣을 만큼 크면 Windows 가 물어봄
            return r == 0 && !op.aborted && !File.Exists(path) && !Directory.Exists(path) ? null : r == 5 || r == 0x78 ? I18n.T("권한이 없거나 사용 중이라 휴지통으로 보내지 못했습니다.") : I18n.F("휴지통으로 보내지 못했습니다 (코드 {0}).", r);
        }
    }

    /// <summary>같은 앱의 사본 하나</summary>
    public sealed class DupCopy
    {
        public FoundApp F; public DupReg Reg; public long Size; public DateTime Used; public bool HasData, Tick; public List<string> Notes = new List<string>();
        /// <summary>폴더 전체가 이 앱의 것 (아니면 실행 파일만 지움)</summary>
        public bool WholeDir; public string Dir => F.Dir;
        public string How => I18n.T(Reg != null ? Reg.All ? "설치됨 · 모든 사용자" : "설치됨 · 나만" : F.Kind == FoundKind.Portable ? "포터블" : F.Kind == FoundKind.Installed ? "등록 안 된 설치본" : "복사본");
        public string Action => I18n.T(Reg?.Quiet != null ? "제거 프로그램으로 지움 (설정은 남음)" : WholeDir ? "폴더를 휴지통으로" : "실행 파일만 휴지통으로");
        public object Json() => MiniJson.O("dir", Dir, "version", F.Version, "size", (double)Size, "lastUsed", Used == default ? "" : Used.ToString("s"), "how", Reg != null ? Reg.All ? "all" : "me" : F.Kind.ToString().ToLowerInvariant(), "running", F.Running, "logon", F.LogonRun, "data", HasData, "suggested", Tick, "notes", Notes.Cast<object>().ToList());
    }
    /// <summary>'설치된 앱' 항목</summary>
    public sealed class DupReg { public RegistryHive Hive; public RegistryView View; public string Key, Dir, Quiet, Version = ""; public bool All => Hive == RegistryHive.LocalMachine; public string Where => (All ? "HKLM" : "HKCU") + (View == RegistryView.Registry32 ? "32" : ""); }
    public sealed class DupGroup
    {
        public AppEntry App; public List<DupCopy> Copies = new List<DupCopy>(); public DupCopy Keep; public string KeepWhy = "";
        /// <summary>폴더가 이미 없는 옛 기록</summary>
        public List<DupReg> Dead = new List<DupReg>(); public List<string> Setups = new List<string>();
        public object Json() => MiniJson.O("id", App.Id, "keep", Keep?.Dir ?? "", "reason", KeepWhy, "copies", Copies.Select(c => c.Json()).ToList(), "dead", Dead.Select(d => (object)MiniJson.O("dir", d.Dir, "where", d.Where)).ToList(), "setups", Setups.Cast<object>().ToList());
    }
    public sealed class DupResult { public string App, What, Text, Undo = ""; public bool Ok; public object Json() => MiniJson.O("app", App, "target", What, "ok", Ok, "result", Text, "undo", Undo); }

    public static class Dedupe
    {
        const string Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", EnvMachine = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
        public static bool Same(string a, string b) { try { return a != null && b != null && string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); } catch { return false; } }
        /// <summary>p 가 dir 이거나 그 안</summary>
        public static bool In(string p, string dir) { try { return !string.IsNullOrEmpty(p) && !string.IsNullOrEmpty(dir) && (Path.GetFullPath(p).TrimEnd('\\') + "\\").StartsWith(Path.GetFullPath(dir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); } catch { return false; } }
        static Version V(DupCopy c) => Updater.Parse(c.F.Version) ?? new Version(0, 0);

        // ── 살피기 ──
        public static List<DupReg> Regs(AppEntry a)
        {
            var l = new List<DupReg>(); if (a.Key == null) return l;
            foreach (var (h, v) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
                try { using (var b = DupSys.Open(h, v)) using (var k = b?.OpenSubKey(Un + a.Key)) if (k?.GetValue("InstallLocation") is string d && d.Trim('"', ' ').Length > 3) l.Add(new DupReg { Hive = h, View = v, Key = a.Key, Dir = d.Trim('"', ' ').TrimEnd('\\'), Quiet = k.GetValue("QuietUninstallString") as string ?? (k.GetValue("UninstallString") is string u ? u + " /S" : null), Version = k.GetValue("DisplayVersion") as string ?? "" }); } catch { }
            return l;
        }
        /// <summary>검사 결과 → 겹치는 앱마다 남길 것과 지울 만한 것</summary>
        public static List<DupGroup> Groups(ScanResult r, bool measure = true)
        {
            var used = UserAssist(); var home = DupSys.Folder(Environment.SpecialFolder.UserProfile); var users = Path.GetDirectoryName(home.TrimEnd('\\')); var res = new List<DupGroup>();
            foreach (var a in r.Found.Select(f => f.App).Concat(r.Stale.Select(s => Catalog.Apps.FirstOrDefault(x => x.Name == s.name))).Concat(r.Setups.Select(s => s.app)).Where(a => a != null).Distinct())
            {
                var regs = Regs(a); var g = new DupGroup { App = a, Setups = r.Setups.Where(s => s.app == a).Select(s => s.file).ToList() };
                // 다른 사람의 사용자 폴더에 있는 것은 보여 주지도 지우지도 않음
                foreach (var f in r.Found.Where(f => f.Real && f.App == a && (!In(f.Dir, users) || In(f.Dir, home) || In(f.Dir, Path.Combine(users, "Public")))))
                    g.Copies.Add(new DupCopy { F = f, Reg = regs.FirstOrDefault(x => Same(x.Dir, f.Dir)), HasData = Data(f.Dir), Used = used.TryGetValue(f.Exe, out var t) ? t : default, WholeDir = Whole(f, r) });
                foreach (var d in regs.Where(x => !Directory.Exists(x.Dir) || !File.Exists(Path.Combine(x.Dir, a.Exe)) && !File.Exists(Path.Combine(x.Dir, "uninstall.exe")))) g.Dead.Add(d);
                if (g.Copies.Count < 2) { if (g.Copies.Count == 1) g.Keep = g.Copies[0]; if (g.Dead.Count == 0 && g.Setups.Count == 0) continue; g.Copies.Clear(); res.Add(g); continue; }
                if (measure) foreach (var c in g.Copies) c.Size = c.WholeDir ? Size(c.Dir) : new FileInfo(c.F.Exe).Length;
                SetKeep(g, g.Copies.OrderByDescending(c => c.Reg != null).ThenByDescending(c => c.F.Running || c.F.LogonRun).ThenByDescending(V).ThenBy(c => c.F.Kind).ThenByDescending(c => c.Used).First()); res.Add(g);
            }
            return res.OrderBy(g => g.Copies.Count == 0).ThenBy(g => g.App.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
        /// <summary>남길 것을 정하고 나머지의 체크와 주의를 다시 매김. 조금이라도 애매하면 체크하지 않음</summary>
        public static void SetKeep(DupGroup g, DupCopy keep)
        {
            g.Keep = keep; var why = new List<string>(); if (keep.Reg != null) why.Add(I18n.T("Windows 에 설치된 앱으로 등록됨")); if (g.Copies.All(c => V(c) <= V(keep))) why.Add(I18n.T(g.Copies.Any(c => V(c) < V(keep)) ? "가장 새 버전" : "버전은 모두 같음")); if (keep.F.Running) why.Add(I18n.T("지금 실행 중")); if (keep.F.LogonRun) why.Add(I18n.T("로그인할 때 켜짐")); if (why.Count == 0) why.Add(I18n.T("직접 고름")); g.KeepWhy = string.Join(" · ", why);
            foreach (var c in g.Copies)
            {
                c.Notes.Clear(); c.Tick = false; if (c == keep) continue;
                if (V(c) > V(keep)) c.Notes.Add(I18n.T("남길 것보다 새 버전입니다")); if (c.HasData) c.Notes.Add(I18n.T("이 폴더에 설정과 기록(data)이 함께 있습니다. 지우면 휴지통에서만 되살릴 수 있습니다")); if (c.F.Running) c.Notes.Add(I18n.T("지금 실행 중입니다")); if (c.F.LogonRun) c.Notes.Add(I18n.T("로그인할 때 이것이 켜집니다"));
                if (c.F.HasHost) c.Notes.Add(I18n.T("짝지은 기기 정보가 이 폴더에 있습니다")); if (c.Used > keep.Used && c.Used != default && !c.F.Running) c.Notes.Add(I18n.T("남길 것보다 나중에 썼습니다")); if (In(keep.Dir, c.Dir)) c.Notes.Add(I18n.T("남길 것이 이 폴더 안에 있어 지울 수 없습니다")); c.Tick = c.Notes.Count == 0;
            }
        }
        static bool Data(string dir) { try { return File.Exists(Path.Combine(dir, "portable.txt")) && Directory.Exists(Path.Combine(dir, "data")) && Directory.EnumerateFileSystemEntries(Path.Combine(dir, "data")).Any(); } catch { return true; } }
        /// <summary>폴더째 지워도 되는지: 특별한 폴더가 아니고, 이름이 앱 이름으로 시작하고, 다른 앱이 섞여 있지 않음</summary>
        static bool Whole(FoundApp f, ScanResult r)
        {
            string d = f.Dir.TrimEnd('\\'), n = Path.GetFileName(d) ?? ""; if (d.Length < 4 || !n.StartsWith(f.App.Name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase) && !n.StartsWith(f.App.Name, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (Environment.SpecialFolder s in Enum.GetValues(typeof(Environment.SpecialFolder))) { string p = DupSys.Folder(s); if (!string.IsNullOrEmpty(p) && In(p, d)) return false; }
            return !r.Found.Any(o => o != f && In(o.Dir, d) && !(o.App == f.App && Same(o.Dir, d)));
        }
        static long Size(string dir) { long n = 0; try { foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories)) n += f.Length; } catch { } return n; }
        /// <summary>Windows 가 적어 둔 마지막 실행 시각 (exe 경로 → 시각)</summary>
        static Dictionary<string, DateTime> UserAssist()
        {
            var d = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var b = DupSys.Open(RegistryHive.CurrentUser, RegistryView.Default)) using (var k = b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}\Count"))
                    if (k != null) foreach (var n in k.GetValueNames()) if (k.GetValue(n) is byte[] v && v.Length >= 68)
                    {
                        long t = BitConverter.ToInt64(v, 60); if (t <= 0) continue; var p = new string(n.Select(c => c >= 'a' && c <= 'z' ? (char)((c - 'a' + 13) % 26 + 'a') : c >= 'A' && c <= 'Z' ? (char)((c - 'A' + 13) % 26 + 'A') : c).ToArray());
                        foreach (var (id, dir) in new[] { ("{6D809377-6AF0-444B-8957-A3773F02200E}", Environment.SpecialFolder.ProgramFiles), ("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", Environment.SpecialFolder.ProgramFilesX86) }) if (p.StartsWith(id)) p = DupSys.Folder(dir) + p.Substring(id.Length);
                        d[p] = DateTime.FromFileTime(t);
                    }
            }
            catch { }
            return d;
        }

        // ── 지우기 ──
        /// <summary>지운 자리를 가리키던 것 (바로 가기 · 시작 프로그램 · PATH) 과 새로 가리킬 곳</summary>
        sealed class Ref { public string Kind, At, Name, New; public bool Machine; }
        static List<Ref> Refs(DupCopy gone, DupCopy keep, AppEntry a)
        {
            var l = new List<Ref>(); string Move(string p) { var t = Path.Combine(keep.Dir, Path.GetFullPath(p).Substring(Math.Min(Path.GetFullPath(p).Length, Path.GetFullPath(gone.Dir).TrimEnd('\\').Length)).TrimStart('\\')); return File.Exists(t) ? t : keep.F.Exe; }
            foreach (var (f, m) in new[] { (Environment.SpecialFolder.Programs, false), (Environment.SpecialFolder.DesktopDirectory, false), (Environment.SpecialFolder.CommonPrograms, true), (Environment.SpecialFolder.CommonDesktopDirectory, true) })
                try { foreach (var x in Directory.EnumerateFiles(DupSys.Folder(f), "*.lnk", f == Environment.SpecialFolder.Programs || m && f == Environment.SpecialFolder.CommonPrograms ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)) { var t = ShellLink.Target(x); if (!string.IsNullOrEmpty(t) && In(t, gone.Dir) && !In(t, keep.Dir) && !Path.GetFileName(t).Equals("uninstall.exe", StringComparison.OrdinalIgnoreCase)) l.Add(new Ref { Kind = "link", At = x, New = Move(t), Machine = m }); } } catch { }
            foreach (var h in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                bool m = h == RegistryHive.LocalMachine; var v = m ? RegistryView.Registry64 : RegistryView.Default;
                try { using (var b = DupSys.Open(h, v)) using (var k = b.OpenSubKey(RunKey)) if (k != null) foreach (var n in k.GetValueNames()) if (k.GetValue(n) is string cmd) { Ops.SplitCommand(cmd, out var exe, out var args); if (In(exe, gone.Dir) && !In(exe, keep.Dir)) l.Add(new Ref { Kind = "run", At = n, New = ("\"" + Move(exe) + "\" " + args).Trim(), Machine = m }); } } catch { }
                try { if (PathRead(m).Split(';').Any(p => Same(Environment.ExpandEnvironmentVariables(p.Trim('"')), gone.Dir))) l.Add(new Ref { Kind = "path", At = gone.Dir, New = keep.Dir, Machine = m }); } catch { }
            }
            return l;
        }
        static RegistryKey EnvKey(bool machine, bool write) { using (var b = DupSys.Open(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, machine ? RegistryView.Registry64 : RegistryView.Default)) return b.OpenSubKey(machine ? EnvMachine : "Environment", write); }
        static string PathRead(bool machine) { using (var k = EnvKey(machine, false)) return k?.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? ""; }

        /// <summary>가리키는 곳 하나를 고침 (관리자 작업자에서도 부름)</summary>
        static void Apply(string kind, string at, string to, bool machine)
        {
            if (kind == "link") { LinkFix.Retarget(at, to); return; }
            if (kind == "run") { using (var b = DupSys.Open(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, machine ? RegistryView.Registry64 : RegistryView.Default)) using (var k = b.CreateSubKey(RunKey)) k.SetValue(at, to); return; }
            using (var k = EnvKey(machine, true)) { var l = new List<string>(); foreach (var p in PathRead(machine).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { bool old = Same(Environment.ExpandEnvironmentVariables(p.Trim('"')), at); if (old && l.Any(x => Same(Environment.ExpandEnvironmentVariables(x), to))) continue; l.Add(old ? to : p); } if (!l.Any(x => Same(Environment.ExpandEnvironmentVariables(x), to))) l.Add(to); k.SetValue("Path", string.Join(";", l), RegistryValueKind.ExpandString); }
            if (DupSys.Real) Ops.PathChanged();
        }
        static void DeleteReg(bool machine, RegistryView view, string key) { using (var b = DupSys.Open(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, view)) using (var k = b.OpenSubKey(Un.TrimEnd('\\'), true)) k?.DeleteSubKeyTree(key, false); }

        /// <summary>작업자(관리자) 안에서: recycle 폴더 · regdel 보기|키 · fix 종류|자리|새 값. 0 = 됨</summary>
        internal static int Admin(string what, string arg)
        {
            try
            {
                var p = arg.Split('\t');
                switch (what)
                {
                    case "dup-recycle": return DupSys.Recycle(p[0]) == null ? 0 : 1;
                    case "dup-regdel": if (!Regex.IsMatch(p[1], @"^[\w .-]+$")) return 2; DeleteReg(true, p[0] == "32" ? RegistryView.Registry32 : RegistryView.Registry64, p[1]); return 0;
                    case "dup-fix": Apply(p[0], p[1], p[2], true); return 0;
                }
                return -12;
            }
            catch (Exception ex) { Kit.Log("정리 실패: " + ex.Message); return 1; }
        }
        static bool CanWrite(string dir) { try { using (File.Create(Path.Combine(dir, ".ln-" + Guid.NewGuid().ToString("N")), 1, FileOptions.DeleteOnClose)) { } var up = Path.GetDirectoryName(dir.TrimEnd('\\')); using (File.Create(Path.Combine(up, ".ln-" + Guid.NewGuid().ToString("N")), 1, FileOptions.DeleteOnClose)) return true; } catch { return false; } }

        static string BackupDir => Path.Combine(Kit.DataDir, "dedupe-backup");
        /// <summary>등록 항목을 .reg 파일로 (두 번 누르면 되돌아옴)</summary>
        public static string Export(DupReg r)
        {
            var sb = new StringBuilder("Windows Registry Editor Version 5.00\r\n"); string root = r.All ? r.View == RegistryView.Registry32 ? @"HKEY_LOCAL_MACHINE\Software\WOW6432Node" : @"HKEY_LOCAL_MACHINE\Software" : @"HKEY_CURRENT_USER\Software";
            using (var b = DupSys.Open(r.Hive, r.View)) using (var k = b.OpenSubKey(Un + r.Key)) Dump(k, root + Un.Substring("Software".Length) + r.Key, sb);
            Directory.CreateDirectory(BackupDir); string f = Path.Combine(BackupDir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + r.Key + "-" + r.Where + ".reg"); File.WriteAllText(f, sb.ToString(), Encoding.Unicode); return f;
        }
        static void Dump(RegistryKey k, string path, StringBuilder sb)
        {
            string Q(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\""); string Hex(byte[] b) => string.Join(",", b.Select(x => x.ToString("x2"))); sb.Append("\r\n[" + path + "]\r\n");
            foreach (var n in k.GetValueNames())
            {
                var v = k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames); string name = n.Length == 0 ? "@" : "\"" + Q(n) + "\"";
                switch (k.GetValueKind(n))
                {
                    case RegistryValueKind.String: sb.Append(name + "=\"" + Q((string)v) + "\"\r\n"); break; case RegistryValueKind.DWord: sb.Append(name + "=dword:" + ((int)v).ToString("x8") + "\r\n"); break; case RegistryValueKind.QWord: sb.Append(name + "=hex(b):" + Hex(BitConverter.GetBytes((long)v)) + "\r\n"); break;
                    case RegistryValueKind.ExpandString: sb.Append(name + "=hex(2):" + Hex(Encoding.Unicode.GetBytes((string)v + "\0")) + "\r\n"); break; case RegistryValueKind.MultiString: sb.Append(name + "=hex(7):" + Hex(Encoding.Unicode.GetBytes(string.Concat(((string[])v).Select(x => x + "\0")) + "\0")) + "\r\n"); break; case RegistryValueKind.Binary: sb.Append(name + "=hex:" + Hex((byte[])v) + "\r\n"); break;
                }
            }
            foreach (var s in k.GetSubKeyNames()) using (var c = k.OpenSubKey(s)) Dump(c, path + "\\" + s, sb);
        }

        /// <summary>지울 사본에서 실행 중인 프로세스</summary>
        public static List<Process> Running(IEnumerable<DupCopy> gone) { var dirs = gone.Select(c => c.Dir).ToList(); return Process.GetProcesses().Where(p => { try { return Catalog.ProcessPath(p.Id) is string x && dirs.Any(d => In(x, d)); } catch { return false; } }).ToList(); }
        /// <summary>창을 닫아 보고, 8초 안에 안 끝나면 끝냄 (사용자가 동의한 뒤에만)</summary>
        public static void Close(List<Process> l) { foreach (var p in l) try { p.CloseMainWindow(); } catch { } var end = DateTime.Now.AddSeconds(8); foreach (var p in l) try { int ms = (int)Math.Max(1, (end - DateTime.Now).TotalMilliseconds); if (!p.WaitForExit(ms)) { p.Kill(); p.WaitForExit(3000); } } catch { } }

        /// <summary>고른 것을 지움. gone: (묶음, 사본) · dead: (앱, 옛 기록) · setups: 받아 둔 설치 파일</summary>
        public static async Task<List<DupResult>> RemoveAsync(List<(DupGroup g, DupCopy c)> gone, List<(AppEntry a, DupReg r)> dead, List<string> setups, Action<double, string> progress, CancellationToken ct)
        {
            var res = new List<DupResult>(); var admin = new List<Job>(); var after = new List<Action>(); var fixes = new List<(AppEntry a, Ref r)>(); var plain = new List<Job>(); string bin = I18n.T("휴지통에서 '복원'을 누르면 돌아옵니다.");
            Job Adm(string what, string arg, string label) { var j = new Job { Exe = "internal:" + what, Args = arg, Label = label, Elevate = true }; admin.Add(j); return j; }
            DupResult R(AppEntry a, string what) { var x = new DupResult { App = a?.Name ?? "", What = what }; res.Add(x); return x; }
            void Done(DupResult x, bool ok, string text, string undo = "") { x.Ok = ok; x.Text = text; if (ok) x.Undo = undo; }
            progress(0.05, "지울 것을 확인하는 중…");
            foreach (var (g, c) in gone)
            {
                var x = R(g.App, c.Dir); if (c == g.Keep || g.Keep == null || !File.Exists(g.Keep.F.Exe) || In(g.Keep.Dir, c.Dir) && c.WholeDir || Same(g.Keep.Dir, c.Dir)) { Done(x, false, I18n.T("남길 것이 없거나 이 폴더 안에 있어 지우지 않았습니다.")); continue; }
                if (!File.Exists(c.F.Exe)) { Done(x, false, I18n.T("이미 없습니다.")); continue; }
                var refs = await Task.Run(() => Refs(c, g.Keep, g.App)); bool un = false;
                if (c.Reg?.Quiet != null)
                {
                    Ops.SplitCommand(c.Reg.Quiet, out var exe, out var args);
                    if (File.Exists(exe)) { un = true; var j = new Job { Exe = exe, Args = args, Label = g.App.Name + " 제거", Elevate = c.Reg.All && !Kit.IsAdmin }; (j.Elevate ? admin : plain).Add(j); after.Add(() => { bool ok = j.Code == 0 && !File.Exists(c.F.Exe); Done(x, ok, ok ? I18n.T("제거했습니다. 설정은 그대로 있습니다.") : I18n.T("제거하지 못했습니다: ") + (Ops.Explain(j.Code) ?? j.Output ?? ""), I18n.T("런처에서 다시 설치하면 설정까지 돌아옵니다.")); }); }
                }
                if (!un)
                {
                    var files = c.WholeDir ? new List<string> { c.Dir } : new[] { c.F.Exe, c.F.Exe + ".config", Path.ChangeExtension(c.F.Exe, ".com") }.Where(File.Exists).ToList(); if (c.Reg != null) dead.Add((g.App, c.Reg));
                    if (CanWrite(c.Dir)) { string e = await Task.Run(() => files.Select(DupSys.Recycle).FirstOrDefault(s => s != null)); Done(x, e == null, e ?? I18n.T("휴지통으로 보냈습니다."), bin); if (e != null) continue; }
                    else { var js = files.Select(f => Adm("dup-recycle", f, g.App.Name + " 지우기")).ToList(); after.Add(() => { var b = js.FirstOrDefault(j => j.Code != 0); Done(x, b == null, b == null ? I18n.T("휴지통으로 보냈습니다.") : Ops.Explain(b.Code) ?? b.Output ?? "", bin); }); }
                }
                fixes.AddRange(refs.Select(r => (g.App, r)));
            }
            foreach (var (a, r) in dead)
            {
                var x = R(a, r.Dir + "  (" + r.Where + ")"); string f; try { f = Export(r); } catch (Exception ex) { Done(x, false, I18n.T("백업 파일을 만들지 못해 그대로 두었습니다: ") + ex.Message); continue; }
                string undo = I18n.F("되돌리려면 이 파일을 두 번 누르세요: {0}", f); if (!r.All || Kit.IsAdmin || !DupSys.Real) try { DeleteReg(r.All, r.View, r.Key); Done(x, true, I18n.T("옛 설치 기록을 지웠습니다."), undo); } catch (Exception ex) { Done(x, false, ex.Message); }
                else { var j = Adm("dup-regdel", (r.View == RegistryView.Registry32 ? "32" : "64") + "\t" + r.Key, a.Name + " 옛 기록"); after.Add(() => Done(x, j.Code == 0, j.Code == 0 ? I18n.T("옛 설치 기록을 지웠습니다.") : Ops.Explain(j.Code) ?? "", undo)); }
            }
            foreach (var f in setups) { var x = R(null, f); string e = await Task.Run(() => DupSys.Recycle(f)); Done(x, e == null, e ?? I18n.T("휴지통으로 보냈습니다."), bin); }
            // 관리자 일은 한 번에: 제거 → 휴지통 → 옛 기록 → 가리키는 곳 고치기
            foreach (var (a, r) in fixes.Where(x => x.r.Machine)) Adm("dup-fix", r.Kind + "\t" + r.At + "\t" + r.New, a.Name + " 고치기"); if (admin.Count > 0 || plain.Count > 0) await DupSys.Run(plain.Concat(admin).ToList(), progress, ct); foreach (var x in after) x();
            progress(0.95, "바로 가기와 시작 프로그램을 고치는 중…");
            foreach (var (a, r) in fixes.Where(x => !x.r.Machine)) try { Apply(r.Kind, r.At, r.New, false); } catch (Exception ex) { var x = R(a, r.At); Done(x, false, I18n.T("가리키는 곳을 고치지 못했습니다: ") + ex.Message); }
            foreach (var t in fixes.GroupBy(x => x.a)) { var x = R(t.Key, string.Join(", ", t.Select(y => y.r.Kind == "link" ? Path.GetFileName(y.r.At) : I18n.T(y.r.Kind == "run" ? "시작 프로그램" : "PATH")).Distinct())); Done(x, true, I18n.T("남긴 앱을 가리키게 고쳤습니다.")); }
            foreach (var x in res) Kit.Log("정리: " + x.App + " " + x.What + " → " + (x.Ok ? "됨" : x.Text)); return res;
        }
    }

    /// <summary>바로 가기의 대상만 바꿈 (인수 · 설명 · 단축키는 그대로). 제거 프로그램이 이미 지웠으면 새로 만듦</summary>
    static class LinkFix
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface ILink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr d, int fl); void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short h); void SetHotkey(short h); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, int r); void Resolve(IntPtr w, int f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
        interface IFile { void GetClassID(out Guid c); [PreserveSig] int IsDirty(); void Load([MarshalAs(UnmanagedType.LPWStr)] string f, int m); void Save([MarshalAs(UnmanagedType.LPWStr)] string f, bool r); void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string f); void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string f); }
        public static void Retarget(string lnk, string target)
        {
            if (!File.Exists(lnk)) { ShellLink.Create(lnk, target, "", Path.GetFileNameWithoutExtension(lnk)); return; }
            var l = (ILink)new CLink(); try { ((IFile)l).Load(lnk, 2); l.SetPath(target); l.SetWorkingDirectory(Path.GetDirectoryName(target)); l.SetIconLocation(target, 0); ((IFile)l).Save(lnk, true); } finally { Marshal.FinalReleaseComObject(l); }
        }
    }
}
