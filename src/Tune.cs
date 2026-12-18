// 1.2.0 실험실 2차: 앱을 더 빨리 · 매끄럽게 띄우는 실험 기능
//  · 시스템 튜닝(Tweak): 켜기 전에 바꿀 레지스트리 값을 그대로 백업(lab.sys.<이름>.<n>) → 끄기 · '모두 되돌리기' · 제거(--labs-revert) 때 정확히 복원.
//    모두 HKCU(이 사용자) 값만 바꾸므로 관리자 권한이 필요 없고, 보안 설정은 건드리지 않는다.
//  · 앱 미리 읽기 · 실행 직후 우선순위 올리기 · 실행하면 최소화: 시스템 값을 바꾸지 않음
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using NowKit;

namespace LauncherNow
{
    /// <summary>레지스트리 값 하나의 스냅숏 (문자열로 저장): "K-" 키 없음 · "V-" 키는 있고 값 없음 · "V+종류:값"</summary>
    public static class RegSnap
    {
        public static string Take(RegistryKey root, string path, string name)
        {
            using (var k = root.OpenSubKey(path))
            {
                if (k == null) return "K-";
                object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v == null) return "V-";
                var kind = k.GetValueKind(name);
                string data;
                switch (kind)
                {
                    case RegistryValueKind.DWord: data = ((int)v).ToString(CultureInfo.InvariantCulture); break;
                    case RegistryValueKind.QWord: data = ((long)v).ToString(CultureInfo.InvariantCulture); break;
                    case RegistryValueKind.String: case RegistryValueKind.ExpandString: data = (string)v; break;
                    case RegistryValueKind.Binary: data = Convert.ToBase64String((byte[])v); break;
                    case RegistryValueKind.MultiString: data = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(string.Join("\0", (string[])v))); break;
                    default: throw new NotSupportedException(path + "\\" + name + ": " + kind);
                }
                return "V+" + (int)kind + ":" + data;
            }
        }

        /// <summary>스냅숏대로 되돌림: 값이 있었으면 같은 종류 · 같은 값으로, 없었으면 값을 지우고, 키도 없었으면 (비어 있을 때) 키까지 지움</summary>
        public static void Restore(RegistryKey root, string path, string name, string snap)
        {
            if (string.IsNullOrEmpty(snap)) return;
            if (snap.StartsWith("V+"))
            {
                int c = snap.IndexOf(':');
                var kind = (RegistryValueKind)int.Parse(snap.Substring(2, c - 2), CultureInfo.InvariantCulture);
                string d = snap.Substring(c + 1);
                object v;
                switch (kind)
                {
                    case RegistryValueKind.DWord: v = int.Parse(d, CultureInfo.InvariantCulture); break;
                    case RegistryValueKind.QWord: v = long.Parse(d, CultureInfo.InvariantCulture); break;
                    case RegistryValueKind.Binary: v = Convert.FromBase64String(d); break;
                    case RegistryValueKind.MultiString: v = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(d)).Split('\0'); break;
                    default: v = d; break;
                }
                using (var k = root.CreateSubKey(path)) k.SetValue(name, v, kind);
                return;
            }
            using (var k = root.OpenSubKey(path, true)) { if (k == null) return; k.DeleteValue(name, false); }
            if (snap == "K-")
            {
                bool empty;
                using (var k = root.OpenSubKey(path)) empty = k != null && k.ValueCount == 0 && k.SubKeyCount == 0;
                if (empty) root.DeleteSubKey(path, false);
            }
        }

        /// <summary>사람이 읽는 값 (경고 창의 '지금 값')</summary>
        public static string Show(string snap) =>
            snap == "K-" || snap == "V-" ? I18n.T("(없음 · Windows 기본값)") : snap.StartsWith("V+") ? snap.Substring(snap.IndexOf(':') + 1) : snap;
    }

    /// <summary>시스템 튜닝 하나: 바꾸는 레지스트리 값들 + 바꾸기 · 되돌린 뒤 바로 적용</summary>
    public sealed class Tweak
    {
        public string Id, Name, Desc, What, Risk, Undo;
        public (RegistryKey Root, string Path, string Name)[] Values;
        public Action Apply;          // 백업 뒤 값 바꾸기
        public Action AfterRestore;   // 레지스트리를 되돌린 뒤 지금 세션에도 적용 (없으면 다음 로그인부터)
        public string Key(int i) => "lab.sys." + Id + "." + i;
        public bool HasBackup => Enumerable.Range(0, Values.Length).Any(i => Kit.Get(Key(i), "").Length > 0);
        public string Current => string.Join("\n", Values.Select(v => v.Path.Split('\\').Last() + "\\" + v.Name + " = " + RegSnap.Show(RegSnap.Take(v.Root, v.Path, v.Name))));
    }

    public static class Tune
    {
        const string Serialize = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize";
        const string WinMetrics = @"Control Panel\Desktop\WindowMetrics";
        public const string StartupDelay = "sysStartupDelay", NoAnim = "sysNoWindowAnim";

        public static readonly Tweak[] All =
        {
            new Tweak
            {
                Id = StartupDelay, Name = "🧪 ⚠ 시작 프로그램 지연 없애기 (시스템)",
                Desc = "Windows 는 로그인 뒤 시작 프로그램을 몇 초 늦게 띄웁니다. 이 지연을 없애 자동 실행으로 등록한 Now 앱이 로그인하자마자 뜹니다 (다음 로그인부터).",
                What = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize" + "\n  StartupDelayInMSec = 0 (DWORD)\n  WaitForIdleState = 0 (DWORD)",
                Risk = "로그인 직후 시작 프로그램이 한꺼번에 떠서 처음 몇 초 동안 PC 가 더 바쁠 수 있습니다 (시작 프로그램이 많을수록).",
                Undo = "끄면 바꾸기 전 값(없었으면 값 · 키 삭제)으로 되돌립니다. 직접 되돌리려면 레지스트리 편집기에서 위 두 값을 지우세요 (Windows 기본값).",
                Values = new[] { (Registry.CurrentUser, Serialize, "StartupDelayInMSec"), (Registry.CurrentUser, Serialize, "WaitForIdleState") },
                Apply = () =>
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(Serialize))
                    { k.SetValue("StartupDelayInMSec", 0, RegistryValueKind.DWord); k.SetValue("WaitForIdleState", 0, RegistryValueKind.DWord); }
                },
            },
            new Tweak
            {
                Id = NoAnim, Name = "🧪 ⚠ 창 열기 · 최소화 애니메이션 끄기 (시스템)",
                Desc = "창이 열리고 · 닫히고 · 최소화될 때의 애니메이션을 꺼서 실행한 앱이 바로 보입니다 (바로 적용).",
                What = @"HKCU\Control Panel\Desktop\WindowMetrics" + "\n  MinAnimate = 0  (SystemParametersInfo SPI_SETANIMATION)",
                Risk = "모든 앱의 창 애니메이션이 사라져 화면 전환이 딱딱하게 보일 수 있습니다. 다른 기능에는 영향이 없습니다.",
                Undo = "끄면 바꾸기 전 값으로 되돌리고 바로 적용합니다. 직접 되돌리려면 '고급 시스템 설정 › 성능 › 최소화 및 최대화 시 창에 애니메이션 효과 주기'를 켜세요.",
                Values = new[] { (Registry.CurrentUser, WinMetrics, "MinAnimate") },
                Apply = () => SetMinAnimate(false, true),
                AfterRestore = () =>
                {
                    // 레지스트리는 이미 정확히 되돌렸으므로 지금 세션에만 알림 (UPDATEINIFILE 없이)
                    using (var k = Registry.CurrentUser.OpenSubKey(WinMetrics))
                        SetMinAnimate(!(k?.GetValue("MinAnimate") is string s && s.Trim() == "0"), false);
                },
            },
        };

        public static Tweak Find(string id) => All.FirstOrDefault(t => t.Id == id);

        /// <summary>켜기: 원래 값 백업(이미 백업이 있으면 그대로 둠 — 처음 값이 진짜 원래 값) → 바꾸기. 실패하면 되돌리고 오류 문구</summary>
        public static string Enable(Tweak t)
        {
            try
            {
                if (!t.HasBackup)
                    for (int i = 0; i < t.Values.Length; i++) Kit.Set(t.Key(i), RegSnap.Take(t.Values[i].Root, t.Values[i].Path, t.Values[i].Name));
                t.Apply();
                Labs.Set(t.Id, true);
                Kit.Log("실험실 시스템 튜닝 켬: " + t.Id);
                return null;
            }
            catch (Exception ex)
            {
                Kit.Log("실험실 시스템 튜닝 켜기 실패 " + t.Id + ": " + ex.Message);
                Disable(t);
                return ex.Message;
            }
        }

        /// <summary>끄기: 백업해 둔 값으로 정확히 되돌리고 백업을 지움. 오류 문구 또는 null</summary>
        public static string Disable(Tweak t)
        {
            string err = null;
            for (int i = 0; i < t.Values.Length; i++)
            {
                string snap = Kit.Get(t.Key(i), "");
                if (snap.Length == 0) continue;
                try { RegSnap.Restore(t.Values[i].Root, t.Values[i].Path, t.Values[i].Name, snap); Kit.Set(t.Key(i), null); }
                catch (Exception ex) { err = ex.Message; Kit.Log("실험실 되돌리기 실패 " + t.Id + "." + t.Values[i].Name + ": " + ex.Message); }
            }
            try { t.AfterRestore?.Invoke(); } catch (Exception ex) { Kit.Log("실험실 되돌린 값 적용 실패 " + t.Id + ": " + ex.Message); }
            if (err == null) { Labs.Set(t.Id, false); Kit.Log("실험실 시스템 튜닝 끔 (원래 값으로 복원): " + t.Id); }
            return err;
        }

        /// <summary>실험실 › 모두 되돌리기 · 제거(--labs-revert): 시스템 값 복원 + 실험 기능 모두 끔. 실패한 것들의 문구</summary>
        public static List<string> RevertAll()
        {
            var errs = new List<string>();
            foreach (var t in All)
                if (Labs.On(t.Id) || t.HasBackup) { string e = Disable(t); if (e != null) errs.Add(I18n.T(t.Name) + ": " + e); }
            foreach (var it in Labs.All) Labs.Set(it.Id, false);
            return errs;
        }

        // ── 창 애니메이션 (SPI_GETANIMATION / SPI_SETANIMATION) ──
        [StructLayout(LayoutKind.Sequential)] struct ANIMATIONINFO { public uint cbSize; public int iMinAnimate; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, ref ANIMATIONINFO info, uint winIni);
        const uint SPI_GETANIMATION = 0x0048, SPI_SETANIMATION = 0x0049, SPIF_UPDATEINIFILE = 1, SPIF_SENDCHANGE = 2;
        public static bool MinAnimate
        {
            get { var a = new ANIMATIONINFO { cbSize = (uint)Marshal.SizeOf<ANIMATIONINFO>() }; return SystemParametersInfo(SPI_GETANIMATION, a.cbSize, ref a, 0) && a.iMinAnimate != 0; }
        }
        static void SetMinAnimate(bool on, bool save)
        {
            var a = new ANIMATIONINFO { cbSize = (uint)Marshal.SizeOf<ANIMATIONINFO>(), iMinAnimate = on ? 1 : 0 };
            if (!SystemParametersInfo(SPI_SETANIMATION, a.cbSize, ref a, (save ? SPIF_UPDATEINIFILE : 0) | SPIF_SENDCHANGE))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    /// <summary>Now 앱 실행 (🧪 실행 직후 우선순위 올리기)</summary>
    public static class Launcher
    {
        public static void Run(AppEntry a)
        {
            if (!Labs.On(Labs.Boost)) { Kit.Open(a.ExePath); return; }
            try
            {
                var p = Process.Start(new ProcessStartInfo(a.ExePath) { UseShellExecute = true, WorkingDirectory = a.InstallDir });
                if (p == null) return;
                try { p.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { p.Dispose(); return; }   // 관리자 앱 등 손댈 수 없으면 그대로
                Task.Delay(15000).ContinueWith(_ =>
                {
                    try { p.Refresh(); if (!p.HasExited && p.PriorityClass == ProcessPriorityClass.AboveNormal) p.PriorityClass = ProcessPriorityClass.Normal; }
                    catch { }
                    finally { p.Dispose(); }
                });
            }
            catch (Exception ex) { Kit.Log("실행 실패 " + a.ExePath + ": " + ex.Message); }
        }
    }

    /// <summary>🧪 앱 미리 읽기: 설치된 Now 앱의 exe · dll 을 낮은 I/O 우선순위로 한 번 읽어 Windows 파일 캐시에 올려 둠 → 첫 실행이 빨라짐</summary>
    public static class Prewarm
    {
        static int _running;
        const long Cap = 400L * 1024 * 1024;
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr h, int p);
        const int THREAD_MODE_BACKGROUND_BEGIN = 0x00010000, THREAD_MODE_BACKGROUND_END = 0x00020000;

        public static void Start()
        {
            if (!Labs.On(Labs.Prewarm) || Interlocked.Exchange(ref _running, 1) == 1) return;
            var dirs = Catalog.Apps.Where(a => a.IsPc && a.Installed && a.InstallDir != null && Directory.Exists(a.InstallDir)).Select(a => a.InstallDir).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var th = new Thread(() =>
            {
                bool bg = SetThreadPriority(GetCurrentThread(), THREAD_MODE_BACKGROUND_BEGIN);
                long total = 0; int n = 0; var sw = Stopwatch.StartNew();
                var buf = new byte[1 << 20];
                try
                {
                    foreach (var d in dirs)
                        foreach (var f in Directory.EnumerateFiles(d, "*.*", SearchOption.TopDirectoryOnly)
                                     .Where(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                        {
                            if (total >= Cap || !Labs.On(Labs.Prewarm)) return;
                            try
                            {
                                using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan))
                                { int r; while ((r = s.Read(buf, 0, buf.Length)) > 0) total += r; }
                                n++;
                            }
                            catch { }
                        }
                }
                catch (Exception ex) { Kit.Log("앱 미리 읽기 오류: " + ex.Message); }
                finally
                {
                    if (bg) SetThreadPriority(GetCurrentThread(), THREAD_MODE_BACKGROUND_END);
                    Kit.Log("🧪 앱 미리 읽기: 파일 " + n + "개 · " + Kit.Size(total) + " · " + sw.ElapsedMilliseconds + "ms");
                    Interlocked.Exchange(ref _running, 0);
                }
            }) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "Prewarm" };
            th.Start();
        }
    }
}
