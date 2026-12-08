// 서로 연결되는 앱끼리 자동 설정:
//   Claude Code ↔ ClaNotiNow        : Claude Code 후크를 설치된 ClaNotiNow 에 연결
//   ServerNow ↔ ClientNow           : 이 PC 의 ServerNow(NowLink) 접속 정보를 ClientNow 사이트로 등록
//   ReNow ↔ DeckNow ↔ ClaNotiNow    : 두 앱 테마 맞추기 · DeckNow 클립 탭(ReNow API) 확인 · ClaNotiNow 알림을 DeckNow 로
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    public sealed class LinkAction { public string Text; public Func<Task<string>> Run; public bool Primary; }

    public sealed class Link
    {
        public string Title, Desc;
        public string[] Apps;
        public Func<(bool ok, string text)> Status;
        public List<LinkAction> Actions = new List<LinkAction>();
    }

    public static class Links
    {
        static AppEntry A(string id) => Catalog.Apps.FirstOrDefault(a => a.Id == id);
        static string ClaudeDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
        static string ClaudeSettings => Path.Combine(ClaudeDir, "settings.json");
        static bool ClaudeHas(string marker) { try { return File.Exists(ClaudeSettings) && File.ReadAllText(ClaudeSettings).IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0; } catch { return false; } }

        static async Task<string> RunApp(AppEntry a, string args, bool viaCli = false)
        {
            string exe = viaCli && File.Exists(a.CliPath) ? a.CliPath : a.ExePath;
            if (exe == null || !File.Exists(exe)) return a.Name + " 이(가) 설치되어 있지 않습니다";
            string output = null;
            int code = await Task.Run(() => Kit.Run(exe, args, out output, 60000));
            Kit.Log(a.Name + " " + args + " → " + code + " " + output);
            return code == 0 ? null : (string.IsNullOrWhiteSpace(output) ? "종료 코드 " + code : output.Trim());
        }

        public static List<Link> All()
        {
            var list = new List<Link>();

            // ── Claude Code ↔ ClaNotiNow ──
            var cla = A("ClaNotiNow");
            if (cla != null)
                list.Add(new Link
                {
                    Title = "Claude Code ↔ ClaNotiNow",
                    Desc = "Claude Code 가 일을 마치거나 확인을 기다리면 폰으로 알림이 오도록 Claude Code 후크를 ClaNotiNow 에 연결합니다. 폰 연결(QR)은 ClaNotiNow 창에서 한 번만 하면 됩니다.",
                    Apps = new[] { "ClaNotiNow" },
                    Status = () =>
                    {
                        if (!Directory.Exists(ClaudeDir)) return (false, "이 PC 에서 Claude Code 를 찾지 못했습니다 (~\\.claude 없음)");
                        if (!cla.Installed) return (false, "ClaNotiNow 가 설치되어 있지 않습니다");
                        if (ClaudeHas("deck-claude")) return (true, "연결됨 — DeckNow 플러그인 방식");
                        return ClaudeHas("ClaNotiNow") ? (true, "연결됨 — Claude Code 후크 설치됨") : (false, "아직 연결되지 않았습니다");
                    },
                    Actions =
                    {
                        new LinkAction { Text = "자동 설정", Primary = true, Run = () => RunApp(cla, "mode installed") },
                        new LinkAction { Text = "ClaNotiNow 열기 (폰 연결)", Run = () => { if (cla.ExePath != null) Kit.Open(cla.ExePath); return Task.FromResult<string>(null); } },
                    }
                });

            // ── ServerNow ↔ ClientNow ──
            var srv = A("ServerNow"); var cli = A("ClientNow");
            if (srv != null && cli != null)
                list.Add(new Link
                {
                    Title = "ServerNow ↔ ClientNow",
                    Desc = "이 PC 의 ServerNow 를 ClientNow 사이트 목록에 'NowLink (이 PC)' 로 등록합니다. 접속 토큰과 인증서 지문까지 함께 넣으므로 비밀번호 없이 바로 연결됩니다.",
                    Apps = new[] { "ServerNow", "ClientNow" },
                    Status = () =>
                    {
                        if (!srv.Installed || !cli.Installed) return (false, "두 앱이 모두 설치되어 있어야 합니다");
                        return Kit.Run(cli.ExePath, "site has-local", 10000) == 0 ? (true, "연결됨 — ClientNow 에 이 PC 서버가 등록되어 있습니다") : (false, "아직 등록되지 않았습니다");
                    },
                    Actions =
                    {
                        new LinkAction { Text = "자동 설정", Primary = true, Run = async () =>
                        {
                            string json = null;
                            int code = await Task.Run(() => Kit.Run(srv.ExePath, "nowlink pair --json", out json, 30000));
                            if (code != 0 || string.IsNullOrWhiteSpace(json)) return "ServerNow 에서 접속 정보를 받지 못했습니다: " + (json ?? "").Trim();
                            string tmp = Path.Combine(Path.GetTempPath(), "nowlink-" + Guid.NewGuid().ToString("N") + ".json");
                            File.WriteAllText(tmp, json.Trim(), new UTF8Encoding(false));
                            try { return await RunApp(cli, "site import " + Kit.Quote(tmp)); }
                            finally { try { File.Delete(tmp); } catch { } }
                        } },
                    }
                });

            // ── ReNow ↔ DeckNow ↔ ClaNotiNow ──
            var re = A("ReNow"); var deck = A("DeckNow");
            if (re != null && deck != null)
                list.Add(new Link
                {
                    Title = "ReNow ↔ DeckNow",
                    Desc = "DeckNow 태블릿의 '클립' 탭 · 리플레이 버튼은 ReNow 로컬 API(포트 48200)로 동작합니다. 두 앱의 테마(다크/라이트)도 하나로 맞춥니다.",
                    Apps = new[] { "ReNow", "DeckNow" },
                    Status = () =>
                    {
                        if (!re.Installed || !deck.Installed) return (false, "두 앱이 모두 설치되어 있어야 합니다");
                        return ThemeSyncOn ? (true, "테마 맞추기 켜짐 · ReNow API 사용 가능") : (false, "테마 맞추기가 꺼져 있습니다");
                    },
                    Actions =
                    {
                        new LinkAction { Text = "자동 설정", Primary = true, Run = () => { WriteThemeSync(true); return Task.FromResult<string>(null); } },
                        new LinkAction { Text = "ReNow API 확인", Run = async () =>
                        {
                            try { using (var r = await Updater.Http.GetAsync("http://127.0.0.1:48200/")) return "ReNow API 응답: HTTP " + (int)r.StatusCode + " (DeckNow 클립 탭을 쓸 수 있습니다)"; }
                            catch { return "ReNow 가 꺼져 있거나 API 가 꺼져 있습니다 (ReNow › 설정 › 연동 · 공유)"; }
                        } },
                    }
                });
            if (cla != null && deck != null)
                list.Add(new Link
                {
                    Title = "ClaNotiNow → DeckNow",
                    Desc = "ClaNotiNow 폰 앱 대신 DeckNow 태블릿 앱이 Claude Code 알림을 띄우게 합니다 (DeckNow 가 켜져 있어야 합니다).",
                    Apps = new[] { "ClaNotiNow", "DeckNow" },
                    Status = () =>
                    {
                        if (!cla.Installed || !deck.Installed) return (false, "두 앱이 모두 설치되어 있어야 합니다");
                        return ClaudeHas("deck-claude") ? (true, "연결됨 — 알림을 DeckNow 로 보냅니다") : (false, "사용 안 함 (ClaNotiNow 폰 앱으로 보냄)");
                    },
                    Actions =
                    {
                        new LinkAction { Text = "DeckNow 로 보내기", Primary = true, Run = () => RunApp(cla, "mode decknow") },
                        new LinkAction { Text = "ClaNotiNow 폰 앱으로 되돌리기", Run = () => RunApp(cla, "mode installed") },
                    }
                });
            return list;
        }

        static string SyncPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeckNow-ReNow", "theme-sync.json");
        static bool ThemeSyncOn { get { try { return File.Exists(SyncPath) && System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(SyncPath), "\"on\"\\s*:\\s*true"); } catch { return false; } } }
        static void WriteThemeSync(bool on)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SyncPath));
            string theme = Kit.SystemDark ? "심플 다크" : "심플 라이트";
            File.WriteAllText(SyncPath, "{\n  \"on\": " + (on ? "true" : "false") + ",\n  \"theme\": \"" + theme + "\",\n  \"follow\": true,\n  \"from\": \"LauncherNow\",\n  \"time\": \"" + DateTime.Now.ToString("s") + "\"\n}\n", new UTF8Encoding(false));
        }
    }
}
