// 판(에디션)마다 다른 곳을 한데 모음. 이 저장소의 일반 판은 아무것도 더하지 않고, 다른 판은 partial 로 채운다.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    public static partial class Edition
    {
        static partial void OnSetup();
        static partial void OnGate(bool cli, ref bool ok);
        static partial void OnCommand(string cmd, List<string> args, CancellationToken ct, ref int? code);
        static partial void OnApps(List<AppEntry> list);
        static partial void OnBeforeChange(List<AppEntry> apps, string op, Action<double, string> progress);

        /// <summary>앱 이름 · 저장소 등 판의 기본값 (Main 맨 처음)</summary>
        public static void Setup() => OnSetup();
        /// <summary>쓰기 전에 거치는 확인 (일반 판은 없음)</summary>
        public static bool Gate(bool cli) { bool ok = true; OnGate(cli, ref ok); return ok; }
        /// <summary>판에만 있는 명령줄 명령 (없으면 null)</summary>
        public static int? Command(string cmd, List<string> args, CancellationToken ct) { int? c = null; OnCommand(cmd, args, ct, ref c); return c; }
        public static void AddApps(List<AppEntry> list) => OnApps(list);
        /// <summary>업데이트 · 재설치 직전 (작업 스레드)</summary>
        public static void BeforeChange(List<AppEntry> apps, string op, Action<double, string> progress) => OnBeforeChange(apps, op, progress);

        public static bool Prerelease;                                                          // 사전 릴리스도 최신으로 칠지
        public static Func<Task> Fetch;                                                         // 목록을 새로 받을 때 같이 할 일
        public static Func<string, Task<ReleaseInfo>> Release;                                  // 저장소의 최신 릴리스를 다르게 읽을 때 (null = 보통대로)
        public static Func<AppEntry, string, string, CancellationToken, Task<bool>> Download;   // 설치 파일을 다르게 받을 때 (false = 보통대로)
        public static Func<string, List<ReleaseInfo>> Recent;                                   // 이 판에서만 다루는 저장소의 아는 릴리스 (베타 포함)
        public static (string, string)[] Help = new (string, string)[0];
    }
}
