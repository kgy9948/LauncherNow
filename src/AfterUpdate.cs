// 업데이트한 뒤 앱 실행: 업데이트 전에 앱이 어떻게 켜져 있었는지 보아 두었다가, 끝나면 같은 모습(창 · 최소화 · 알림 영역)으로 다시 켠다.
// 하나만 업데이트했으면 늘 켜고, 여럿이면 켜져 있던 것만 (설정에서 '모두 실행'). 실패 · 취소 · 다시 시작 대기 · 창 없는 구성 요소는 켜지 않는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    /// <summary>켠 것 · 이미 켜져 있던 것 · 지금은 켜지 않아 버튼으로 권할 것</summary>
    public sealed class AfterResult
    {
        public List<AppEntry> Started = new List<AppEntry>(), Already = new List<AppEntry>(), Offer = new List<AppEntry>(); public List<string> Failed = new List<string>(); public bool Game, Admin;
        /// <summary>결과 한 줄 (없으면 "")</summary>
        public string Text
        {
            get
            {
                string N(List<AppEntry> l) => string.Join(", ", l.Select(a => a.Name)); var s = new List<string>();
                if (Started.Count > 0) s.Add(I18n.F("실행함: {0}", N(Started))); if (Already.Count > 0) s.Add(I18n.F("이미 켜져 있음: {0}", N(Already))); if (Failed.Count > 0) s.Add(I18n.F("켜지 못함: {0}", string.Join(", ", Failed)));
                if (Offer.Count > 0) s.Add(I18n.F(Game ? "전체 화면을 쓰는 중이라 켜지 않음: {0}" : "관리자 확인이 필요해 켜지 않음: {0}", N(Offer))); return string.Join(" · ", s);
            }
        }
    }

    public static class AfterUpdate
    {
        public static bool On { get => Kit.GetBool("apps.run", true); set => Kit.Set("apps.run", value); }
        /// <summary>여러 앱을 함께 업데이트했을 때: false = 켜져 있던 앱만, true = 모두</summary>
        public static bool All { get => Kit.Get("apps.runwhich", "open") == "all"; set => Kit.Set("apps.runwhich", value ? "all" : "open"); }
        /// <summary>전체 화면 게임 · 영상 · 발표 중인가 (시험에서 바꿈)</summary>
        public static Func<bool> FullScreen = IsFullScreen;

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int l, t, r, b; }
        [StructLayout(LayoutKind.Sequential)] struct MI { public int cb; public RECT mon, work; public int flags; }
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int f);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MI i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool LockSetForegroundWindow(int code);
        static bool IsFullScreen()
        {
            try
            {
                if (SHQueryUserNotificationState(out int q) == 0 && (q == 3 || q == 4)) return true;   // 3: Direct3D 전체 화면, 4: 발표
                var h = GetForegroundWindow(); if (h == IntPtr.Zero || h == GetShellWindow() || (GetWindowLong(h, -16) & 0xC00000) == 0xC00000) return false;   // 제목 줄이 있는 창
                var c = new System.Text.StringBuilder(64); GetClassName(h, c, 64); if (c.ToString() == "WorkerW" || c.ToString() == "Progman") return false;
                var m = new MI { cb = Marshal.SizeOf(typeof(MI)) }; return GetWindowRect(h, out var r) && GetMonitorInfo(MonitorFromWindow(h, 2), ref m) && r.l <= m.mon.l && r.t <= m.mon.t && r.r >= m.mon.r && r.b >= m.mon.b;
            }
            catch { return false; }
        }

        /// <summary>업데이트 전에: 앱마다 지금 모습</summary>
        public static Dictionary<string, RunState> Look(IEnumerable<AppEntry> apps) => apps.Where(a => a.Installed && a.ExePath != null).GroupBy(a => a.Id).ToDictionary(g => g.Key, g => RunState.Of(g.First().ExePath));

        static bool NeedsAdmin(AppEntry a) => (a.Flags[0] ?? "").StartsWith("O") && !(a.Flags[0] ?? "").StartsWith("O:선택");
        /// <summary>알림 영역으로 켤 인자: 켜져 있던 그대로, 없으면 목록에 적힌 것</summary>
        static string TrayArgs(AppEntry a, RunState s) => s.Args.Length > 0 ? s.Args : a.Raw != null ? MiniJson.Str(a.Raw, "autorunArgs") ?? "" : "";

        /// <summary>업데이트가 끝난 뒤. done = 성공한 앱만, asked = 함께 업데이트한 수, run = 이번만 켜기/끄기 (null = 설정대로)</summary>
        public static async Task<AfterResult> RunAsync(List<AppEntry> done, int asked, Dictionary<string, RunState> was, bool? run = null)
        {
            var res = new AfterResult(); if (!(run ?? On) || !Environment.UserInteractive) return res;
            bool many = asked > 1; var list = done.Where(a => a.CanRun && a.ExePath != null && File.Exists(a.ExePath) && (!many || All || was.TryGetValue(a.Id, out var s) && s.Running)).ToList(); if (list.Count == 0) return res; var small = new List<Task>();
            // 자기 설치 프로그램이 앱을 직접 켜는 것이 있음 → 조금 기다려 보고, 켜졌으면 또 켜지 않음
            await Task.Delay(list.Any(a => a.InstallType == "exe") ? 2500 : 600); res.Game = FullScreen(); if (many) LockSetForegroundWindow(1);
            try
            {
                foreach (var a in list)
                {
                    if (RunState.Of(a.ExePath).Running) { res.Already.Add(a); continue; }
                    if (res.Game) { res.Offer.Add(a); continue; }
                    if (many && NeedsAdmin(a) && !Kit.IsAdmin) { res.Offer.Add(a); res.Admin = true; continue; }   // 확인 창이 잇달아 뜨지 않게
                    was.TryGetValue(a.Id, out var s); if (Start(a, s ?? new RunState(), many, small)) res.Started.Add(a); else res.Failed.Add(a.Name);
                }
                if (many && res.Started.Count > 0) await Task.Delay(1500);   // 켜진 앱들이 창을 띄울 때까지 앞 창을 지킴
            }
            finally { if (many) LockSetForegroundWindow(2); }
            await Task.WhenAll(small);
            Kit.Log("업데이트 뒤 실행: " + (res.Text.Length > 0 ? res.Text : "-")); return res;
        }
        static bool Start(AppEntry a, RunState s, bool quiet, List<Task> small)
        {
            string args = s.Hidden ? TrayArgs(a, s) : ""; bool min = s.Min || s.Hidden && args.Length == 0;   // 알림 영역으로 켜는 법을 모르면 작업 표시줄로 내려 둠
            var r = RunState.Launch(a.ExePath, args, quiet || s.Hidden, min); if (min && r == RunState.Result.Ok) small?.Add(RunState.MinimizeAsync(a.ExePath)); if (r != RunState.Result.NeedsAdmin) return r == RunState.Result.Ok;
            try { using (Process.Start(new ProcessStartInfo(a.ExePath, args) { UseShellExecute = true, WorkingDirectory = a.InstallDir })) return true; } catch (Exception ex) { Kit.Log("켜기 실패 " + a.Name + ": " + ex.Message); return false; }   // 관리자 확인 창
        }
        /// <summary>결과 줄의 '열기' 버튼</summary>
        public static void Open(AfterResult r, Dictionary<string, RunState> was) { foreach (var a in r.Offer) if (!RunState.Of(a.ExePath).Running) { was.TryGetValue(a.Id, out var s); Start(a, s ?? new RunState(), r.Offer.Count > 1, new List<Task>()); } }
    }
}
