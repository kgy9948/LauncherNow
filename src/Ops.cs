// 설치 · 업데이트 · 재설치 · 제거 · 수정 · 실행.
// 관리자 권한이 필요한 일(모든 사용자용 설치 · 제거 · 시스템 PATH · 서버 자동 실행)은 모아서 '작업자'(LauncherNow --worker)
// 한 번만 UAC 로 띄워 처리한다 → 여러 앱을 한꺼번에 업데이트해도 권한 요청은 한 번.
// 작업 파일의 SHA-256 은 명령줄로 넘기고, 실행할 파일도 해시를 확인한 뒤 쓰기 잠금을 건 채 실행한다 (바꿔치기 방지).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    public sealed class Job
    {
        public string Exe, Args, Hash, Label;
        public bool Elevate, Interactive;
        public int Timeout = 600000;
        public int Code = int.MinValue;
        public string Output;
    }

    public static class Ops
    {
        public static string DownDir => Path.Combine(Path.GetTempPath(), "NAMU.LABS", "LauncherNow");
        /// <summary>새로 설치할 때 위치: 모든 사용자(Program Files) 기본</summary>
        public static bool DefaultAllUsers => Kit.Get("install.scope", "all") == "all";

        public static string Sha256(string path)
        {
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "");
        }

        /// <summary>최신 설치 파일 받기</summary>
        public static async Task<string> DownloadAsync(AppEntry a, Action<double, string> progress, CancellationToken ct)
        {
            if (a.LatestAssetUrl == null) throw new InvalidOperationException(a.Name + " 은(는) 아직 받을 수 있는 릴리스가 없습니다.");
            return await DownloadAsync(a, a.LatestAssetUrl, a.LatestAssetName, a.Latest.VerText, a.LatestAssetSize, progress, ct);
        }

        /// <summary>정해진 릴리스의 설치 파일 받기 (실험실 '이전 버전' 등)</summary>
        public static async Task<string> DownloadAsync(AppEntry a, string url, string name, string ver, long size, Action<double, string> progress, CancellationToken ct)
        {
            string path = Path.Combine(DownDir, ver, name ?? Path.GetFileName(new Uri(url).LocalPath));
            progress(0, a.Name + " v" + ver + " 받는 중…");
            await Updater.DownloadAsync(url, path, size, new Progress<double>(p => progress(p * 0.8, null)), ct);
            return path;
        }

        /// <summary>설치 또는 업데이트 작업 만들기 (받은 파일로)</summary>
        public static Job InstallJob(AppEntry a, string file, bool interactive = false, bool? allUsers = null)
        {
            // 새로 설치 (창에서): 설치 프로그램의 창을 그대로 — 나만/모든 사용자 · 설치 위치 · 바탕 화면 · 자동 실행을 사용자가 고름 (UAC 는 설치 프로그램이 직접)
            if (interactive && a.InstallType == "setup")
                return new Job { Exe = file, Args = "/lang=" + (I18n.En ? "en" : "ko"), Hash = Sha256(file), Label = a.Name + " 설치", Elevate = false, Interactive = true, Timeout = 3 * 3600 * 1000 };
            if (a.InstallType == "exe")
                return new Job { Exe = file, Args = a.InstallArgs, Hash = Sha256(file), Label = a.Name + " 설치", Elevate = false };
            bool all = a.Installed ? a.AllUsers : allUsers ?? DefaultAllUsers;   // allUsers: 가져온 앱 목록에 적힌 위치
            return new Job { Exe = file, Args = a.InstallArgs + (all ? " /allusers" : " /me"), Hash = Sha256(file), Label = a.Name + " 설치", Elevate = all && !Kit.IsAdmin };
        }

        public static Job UninstallJob(AppEntry a)
        {
            if (!a.Installed) return null;
            if (a.InstallType == "exe" && a.UninstallArgs != null && File.Exists(a.ExePath))
                return new Job { Exe = a.ExePath, Args = a.UninstallArgs, Label = a.Name + " 제거" };
            string cmd = a.QuietUninstall ?? (a.Uninstall != null ? a.Uninstall + " /S" : null);
            if (cmd == null) return null;
            SplitCommand(cmd, out string exe, out string args);
            return new Job { Exe = exe, Args = args, Label = a.Name + " 제거", Elevate = a.AllUsers && !Kit.IsAdmin };
        }

        // ── 완전 삭제: 앱의 제거 프로그램을 /purge 로 (설정 · 기록 · 시작 프로그램 · 방화벽 · 드라이버까지), 그다음 남은 흔적 ──
        public static Job PurgeJob(AppEntry a)
        {
            var j = UninstallJob(a);
            if (j == null) return null;
            if (a.InstallType != "exe" && j.Args.IndexOf("/purge", StringComparison.OrdinalIgnoreCase) < 0) j.Args = (j.Args + " /purge").Trim();   // exe 형(ClaNotiNow)은 uninstall 이 설정까지 지움
            j.Label = a.Name + " 완전 삭제";
            return j;
        }

        /// <summary>제거한 뒤에도 남을 수 있는 폴더 (설정 · 기록 · 임시 파일). 설치되어 있으면 설치 폴더는 빼고 본다</summary>
        public static List<string> LeftoverDirs(AppEntry a)
        {
            var l = new List<string>();
            foreach (var sf in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData })
            {
                string b = Environment.GetFolderPath(sf);
                if (string.IsNullOrEmpty(b)) continue;
                l.Add(Path.Combine(b, "NAMU.LABS", a.Name));
                l.Add(Path.Combine(b, a.Name));   // 예: ClaNotiNow → %APPDATA%\ClaNotiNow
            }
            l.Add(Path.Combine(Path.GetTempPath(), "NAMU.LABS", a.Name));
            if (!a.Installed) l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", a.Name));
            return l.Where(d => Directory.Exists(d) && (a.InstallDir == null || !string.Equals(Path.GetFullPath(d).TrimEnd('\\'), Path.GetFullPath(a.InstallDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        const string NamuKey = @"Software\NAMU.LABS";
        /// <summary>남은 레지스트리: 로그온 자동 실행 값 · HKCU\Software\NAMU.LABS\앱</summary>
        public static List<string> LeftoverRegs(AppEntry a)
        {
            var l = new List<string>();
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) if (k?.GetValue(a.Name) != null) l.Add(@"HKCU\" + RunKey + " · " + a.Name); } catch { }
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(NamuKey + "\\" + a.Name)) if (k != null) l.Add(@"HKCU\" + NamuKey + "\\" + a.Name); } catch { }
            return l;
        }

        /// <summary>설치는 지웠는데 흔적이 남은 앱</summary>
        public static bool HasLeftovers(AppEntry a) => !a.Installed && (LeftoverDirs(a).Count > 0 || LeftoverRegs(a).Count > 0);

        static bool DeleteDir(string d)
        {
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)) try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                    Directory.Delete(d, true);
                    return true;
                }
                catch { if (!Directory.Exists(d)) return true; Thread.Sleep(400); }
            }
            return !Directory.Exists(d);
        }

        /// <summary>제거된 앱의 남은 폴더 · 레지스트리 지우기. 지우지 못한 것을 돌려준다</summary>
        public static List<string> SweepLeftovers(AppEntry a)
        {
            var left = new List<string>();
            if (a.Installed) return left;   // 제거가 안 됐으면 설정은 그대로 둔다
            foreach (var d in LeftoverDirs(a)) if (!DeleteDir(d)) left.Add(d);
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true)) k?.DeleteValue(a.Name, false); } catch { }
            try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(NamuKey + "\\" + a.Name, false); } catch { }
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(NamuKey)) if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(NamuKey, false); } catch { }
            foreach (var r in LeftoverRegs(a)) left.Add(r);
            return left;
        }

        /// <summary>완전 삭제 (여러 앱, 관리자 권한은 한 번): 설치된 것은 /purge 제거, 그다음 모두의 흔적 정리. 오류 · 남은 것 목록을 돌려준다</summary>
        public static async Task<List<string>> PurgeAsync(List<AppEntry> apps, Action<double, string> progress, CancellationToken ct)
        {
            var errors = new List<string>();
            var jobs = new List<(AppEntry a, Job j)>();
            foreach (var a in apps.Where(x => x.Installed))
            {
                var j = PurgeJob(a);
                if (j != null) jobs.Add((a, j)); else errors.Add(a.Name + ": 제거 방법을 찾지 못했습니다");
            }
            if (jobs.Count > 0) await RunJobsAsync(jobs.Select(x => x.j).ToList(), progress, ct);
            foreach (var (a, j) in jobs) { string why = Explain(j.Code); if (why != null) errors.Add(a.Name + ": " + why + (string.IsNullOrEmpty(j.Output) ? "" : " — " + j.Output)); }
            Catalog.RefreshInstalled();
            progress(0.97, "남은 설정 · 기록 지우는 중…");
            await Task.Run(() =>
            {
                foreach (var a in apps)
                {
                    if (a.Installed) continue;
                    foreach (var l in SweepLeftovers(a)) errors.Add(a.Name + ": 지우지 못함 — " + l);
                }
            });
            foreach (var a in apps) Kit.Log("완전 삭제 " + a.Name + " → " + (a.Installed ? "남음" : "지움"));
            return errors;
        }

        /// <summary>LauncherNow 자신 완전 삭제: 등록된 제거 프로그램을 /purge 로 띄움 (끝나기를 기다리지 않음 — 제거 프로그램이 LauncherNow 를 닫음).
        /// 설치 등록이 없으면(포터블 · 개발 실행) 설정 폴더만 잠시 뒤 지움. 돌려주는 값: 제거 프로그램을 띄웠는지</summary>
        public static bool PurgeSelf()
        {
            foreach (var hive in new[] { Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryHive.CurrentUser })
                try
                {
                    using (var b = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, Microsoft.Win32.RegistryView.Registry64))
                    using (var k = b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LauncherNow"))
                    {
                        string cmd = (k?.GetValue("QuietUninstallString") as string) ?? ((k?.GetValue("UninstallString") as string) is string u ? u + " /S" : null);
                        if (cmd == null) continue;
                        SplitCommand(cmd, out string exe, out string args);
                        if (!File.Exists(exe)) continue;
                        Process.Start(new ProcessStartInfo(exe, (args + " /purge").Trim()) { UseShellExecute = true, WorkingDirectory = Path.GetTempPath() });
                        return true;
                    }
                }
                catch (System.ComponentModel.Win32Exception) { return false; }   // UAC 취소
                catch { }
            try
            {
                string d = Kit.DataDir, t = Path.Combine(Path.GetTempPath(), "NAMU.LABS", "LauncherNow");
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + d + "\" & rmdir /s /q \"" + t + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            }
            catch { }
            return false;
        }

        // ── 로그온할 때 자동 실행 (HKCU Run, 앱 이름 — 설치 프로그램 · 제거와 같은 값) ──
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool AutoRun(AppEntry a)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                return k?.GetValue(a.Name) is string s && a.ExePath != null && s.Trim('"').StartsWith(a.ExePath, StringComparison.OrdinalIgnoreCase);
        }
        public static void SetAutoRun(AppEntry a, bool on)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue(a.Name, ("\"" + a.ExePath + "\" " + (a.Raw != null ? MiniJson.Str(a.Raw, "autorunArgs") ?? "" : "")).Trim());   // 예: --tray (창 없이 트레이로 시작)
                else k.DeleteValue(a.Name, false);
        }

        public static void SplitCommand(string cmd, out string exe, out string args)
        {
            cmd = cmd.Trim();
            if (cmd.StartsWith("\"")) { int e = cmd.IndexOf('"', 1); exe = cmd.Substring(1, e - 1); args = cmd.Substring(e + 1).Trim(); }
            else { int sp = cmd.IndexOf(".exe ", StringComparison.OrdinalIgnoreCase); if (sp < 0) { exe = cmd; args = ""; } else { exe = cmd.Substring(0, sp + 4); args = cmd.Substring(sp + 5); } }
        }

        /// <summary>작업들 실행: 권한이 필요 없는 것은 바로, 필요한 것은 작업자 하나로 모아서</summary>
        public static async Task RunJobsAsync(List<Job> jobs, Action<double, string> progress, CancellationToken ct)
        {
            var plain = jobs.Where(j => !j.Elevate).ToList();
            var elev = jobs.Where(j => j.Elevate).ToList();
            int i = 0;
            foreach (var j in plain)
            {
                ct.ThrowIfCancellationRequested();
                progress(0.8 + 0.2 * i++ / jobs.Count, j.Label + " 중…");
                await Task.Run(() => RunOne(j));
            }
            if (elev.Count > 0)
            {
                progress(0.85, "관리자 권한 요청 중 (UAC)…");
                await Task.Run(() => RunElevated(elev));
            }
            foreach (var j in jobs) Kit.Log(j.Label + ": " + j.Exe + " " + j.Args + " → " + j.Code);
        }

        static void RunOne(Job j)
        {
            try
            {
                FileStream guard = null;
                if (j.Hash != null)
                {
                    guard = new FileStream(j.Exe, FileMode.Open, FileAccess.Read, FileShare.Read);
                    using (var h = SHA256.Create()) if (BitConverter.ToString(h.ComputeHash(guard)).Replace("-", "") != j.Hash) { guard.Dispose(); j.Code = -10; j.Output = "파일 해시가 맞지 않습니다"; return; }
                }
                try
                {
                    var psi = new ProcessStartInfo(j.Exe, j.Args ?? "") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(j.Exe) };
                    using (var p = Process.Start(psi))
                    {
                        if (!p.WaitForExit(j.Timeout)) { try { p.Kill(); } catch { } j.Code = -1; j.Output = "시간 초과"; return; }
                        j.Code = p.ExitCode;
                    }
                }
                finally { guard?.Dispose(); }
            }
            catch (Exception ex) { j.Code = -2; j.Output = ex.Message; }
        }

        /// <summary>작업자(관리자)로 실행. 사용자가 UAC 를 거절하면 모든 작업 코드 = -1223</summary>
        static void RunElevated(List<Job> jobs)
        {
            Directory.CreateDirectory(DownDir);
            string jobFile = Path.Combine(DownDir, "job-" + Guid.NewGuid().ToString("N") + ".json");
            var arr = jobs.Select(j => (object)MiniJson.O("exe", j.Exe, "args", j.Args ?? "", "hash", j.Hash ?? "", "timeout", (double)j.Timeout)).ToList();
            File.WriteAllText(jobFile, MiniJson.Write(arr), new UTF8Encoding(false));
            string hash = Sha256(jobFile), result = jobFile + ".result";
            try
            {
                var p = Process.Start(new ProcessStartInfo(Kit.ExePath, "--worker " + Kit.Quote(jobFile) + " " + hash) { UseShellExecute = true, Verb = "runas" });
                p.WaitForExit();
                var res = File.Exists(result) ? MiniJson.Arr(MiniJson.Parse(File.ReadAllText(result, Encoding.UTF8))) : null;
                for (int i = 0; i < jobs.Count; i++) { jobs[i].Code = res != null && i < res.Count ? (int)MiniJson.Num(res[i], -3, "code") : -3; jobs[i].Output = res != null && i < res.Count ? MiniJson.Str(res[i], "out") : "작업자 결과 없음"; }
            }
            catch (System.ComponentModel.Win32Exception) { foreach (var j in jobs) { j.Code = -1223; j.Output = "관리자 권한 요청이 취소되었습니다"; } }
            finally { try { File.Delete(jobFile); File.Delete(result); } catch { } }
        }

        /// <summary>작업자 모드 (관리자): 작업 파일 해시 확인 → 각 작업 실행 → 결과 파일</summary>
        public static int Worker(string jobFile, string hash)
        {
            var results = new List<object>();
            try
            {
                if (!Kit.IsAdmin || Sha256(jobFile) != hash) return 5;
                var jobs = MiniJson.Arr(MiniJson.Parse(File.ReadAllText(jobFile, Encoding.UTF8)));
                foreach (var o in jobs)
                {
                    var j = new Job { Exe = MiniJson.Str(o, "exe"), Args = MiniJson.Str(o, "args"), Hash = MiniJson.Str(o, "hash"), Timeout = (int)MiniJson.Num(o, 600000, "timeout") };
                    if (string.IsNullOrEmpty(j.Hash)) j.Hash = null;
                    // 해시 없는 실행은 관리자만 쓸 수 있는 폴더(Program Files · Windows)의 파일만
                    if (j.Exe.StartsWith("internal:")) { j.Code = Internal(j.Exe.Substring(9), j.Args); }
                    else if (j.Hash == null && !UnderProtected(j.Exe) && !RegisteredApp(j.Exe)) { j.Code = -11; j.Output = "보호된 폴더 밖의 파일은 해시 없이 실행하지 않습니다"; }
                    else RunOne(j);
                    results.Add(MiniJson.O("code", (double)j.Code, "out", j.Output ?? ""));
                }
            }
            catch (Exception ex) { results.Add(MiniJson.O("code", -4.0, "out", ex.Message)); }
            try { File.WriteAllText(jobFile + ".result", MiniJson.Write(results), new UTF8Encoding(false)); } catch { }
            return 0;
        }

        /// <summary>
        /// 모든 사용자용(HKLM) '설치된 앱' 항목이 가리키는 제거 프로그램인가. 그 레지스트리는 관리자만 쓸 수 있고,
        /// Windows 설정의 '제거' 도 같은 파일을 관리자 권한으로 실행한다 (설치 위치를 Program Files 밖으로 고른 경우)
        /// </summary>
        static bool RegisteredApp(string path)
        {
            try
            {
                string f = Path.GetFullPath(path);
                foreach (var view in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
                using (var hk = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, view))
                using (var root = hk.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (root == null) continue;
                    foreach (var n in root.GetSubKeyNames())
                        try
                        {
                            using (var k = root.OpenSubKey(n))
                            {
                                if (k == null) continue;
                                foreach (var v in new[] { "QuietUninstallString", "UninstallString" })
                                    if (k.GetValue(v) is string cmd && cmd.Length > 0)
                                    {
                                        SplitCommand(cmd, out string exe, out _);
                                        if (string.Equals(Path.GetFullPath(exe), f, StringComparison.OrdinalIgnoreCase)) return true;
                                    }
                                // 같은 항목의 설치 폴더 안 실행 파일 (LauncherNow '수정' 의 관리자 명령: 예 ServerNow autostart)
                                if (k.GetValue("InstallLocation") is string loc && loc.Trim('"').Length > 3
                                    && f.StartsWith(Path.GetFullPath(loc.Trim('"')).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
                            }
                        }
                        catch { }
                }
            }
            catch { }
            return false;
        }

        static bool UnderProtected(string path)
        {
            try
            {
                string f = Path.GetFullPath(path);
                return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows }
                    .Select(Environment.GetFolderPath).Where(d => !string.IsNullOrEmpty(d)).Any(d => f.StartsWith(d.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
            }
            catch { return false; }
        }

        /// <summary>작업자 안에서 하는 일: path-add / path-remove (시스템 PATH)</summary>
        static int Internal(string what, string arg)
        {
            if (what == "path-add" || what == "path-remove") return PathEdit(true, arg, what == "path-add") ? 0 : 1;
            return -12;
        }

        // ── PATH ──
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, string l, int flags, int timeout, out IntPtr result);
        public static bool PathHas(bool machine, string dir) => PathRead(machine).Split(';').Any(x => string.Equals(x.TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
        static string PathRead(bool machine)
        {
            try
            {
                using (var k = machine ? Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment") : Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Environment"))
                    return (k?.GetValue("Path", "", Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames) as string) ?? "";
            }
            catch { return ""; }
        }
        public static bool PathEdit(bool machine, string dir, bool add)
        {
            try
            {
                using (var k = machine ? Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", true) : Microsoft.Win32.Registry.CurrentUser.CreateSubKey("Environment"))
                {
                    string cur = (k.GetValue("Path", "", Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames) as string) ?? "";
                    var parts = cur.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(x => !string.Equals(x.TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).ToList();
                    if (add) parts.Add(dir);
                    k.SetValue("Path", string.Join(";", parts), Microsoft.Win32.RegistryValueKind.ExpandString);
                }
                SendMessageTimeout((IntPtr)0xFFFF, 0x001A, IntPtr.Zero, "Environment", 2, 3000, out _);
                return true;
            }
            catch (Exception ex) { Kit.Log("PATH 수정 실패: " + ex.Message); return false; }
        }

        // ── 바로 가기 ──
        public static string DesktopLink(AppEntry a, bool all) => Path.Combine(Environment.GetFolderPath(all ? Environment.SpecialFolder.CommonDesktopDirectory : Environment.SpecialFolder.DesktopDirectory), a.Name + ".lnk");
        public static string StartLink(AppEntry a, bool all) => Path.Combine(Environment.GetFolderPath(all ? Environment.SpecialFolder.CommonPrograms : Environment.SpecialFolder.Programs), a.Name + ".lnk");
        public static void MakeShortcut(string lnk, string target, string desc) => ShellLink.Create(lnk, target, "", desc);

        /// <summary>수정 항목 상태 (앱 CLI: 종료 코드 0 = 켜짐)</summary>
        public static bool? ModifyState(AppEntry a, ModifyItem m)
        {
            if (!File.Exists(a.ExePath) || m.Status == null) return null;
            int code = Kit.Run(a.ExePath, m.Status, out _, 15000);
            return code == 0 ? true : code == 1 ? false : (bool?)null;
        }
        public static Job ModifyJob(AppEntry a, ModifyItem m, bool on) => new Job { Exe = a.ExePath, Args = on ? m.On : m.Off, Label = a.Name + " · " + m.Label, Elevate = m.Admin && !Kit.IsAdmin, Timeout = 60000 };

        /// <summary>설치 창에서 사용자가 취소 (설치 프로그램 종료 코드 2)</summary>
        public static bool Cancelled(Job j) => j.Interactive && j.Code == 2;

        public static string Explain(int code)
        {
            switch (code)
            {
                case 0: return null;
                case -1223: return "관리자 권한 요청이 취소되었습니다";
                case -1: return "시간 안에 끝나지 않았습니다";
                case -10: return "받은 파일이 바뀌었습니다 (해시 불일치)";
                case 1223: return "사용자가 취소했습니다";
                default: return "종료 코드 " + code;
            }
        }
    }
}
