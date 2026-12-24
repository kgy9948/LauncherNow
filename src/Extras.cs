// 1.1.0: 변경 내역 · 앱 목록 내보내기/가져오기 · 실험실 (동시에 받기 등)
// 실험실 기능은 설정 키 lab.<이름> 이 켜져 있을 때만 돈다 — 꺼져 있으면 앱 동작이 예전과 같다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NowKit;

namespace LauncherNow
{
    public static class Labs
    {
        public const string Parallel = "parallel";
        public const string Prewarm = "prewarm", Boost = "launchBoost", MinAfterRun = "minAfterRun";   // 1.2.0
        public const string Warning = "실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요.";

        public sealed class Item { public string Id, Name, Desc, Risk; }
        public static readonly Item[] All =
        {
            new Item { Id = Parallel, Name = "🧪 여러 앱 동시에 받기", Desc = "'모두 업데이트' 등에서 설치 파일을 한 번에 3개까지 함께 받아 더 빨리 끝냅니다." },
            new Item { Id = Prewarm, Name = "🧪 앱 미리 읽어 두기", Desc = "NowDock 을 켤 때 설치된 Now 앱의 프로그램 파일(exe · dll)을 낮은 우선순위로 한 번 읽어 Windows 캐시에 올려 둡니다. 처음 실행이 빨라집니다 (최대 400 MB, 시스템 값은 바꾸지 않음)." },
            new Item { Id = Boost, Name = "🧪 실행 직후 우선순위 올리기", Desc = "'실행'으로 연 앱을 처음 15초 동안 '보통보다 높음' 우선순위로 돌려 다른 작업 중에도 빨리 뜨게 한 뒤 '보통'으로 되돌립니다 (그 앱에만, 시스템 값은 바꾸지 않음)." },
            new Item { Id = MinAfterRun, Name = "🧪 실행하면 NowDock 최소화", Desc = "앱을 '실행'하면 NowDock 창을 작업 표시줄로 내려 실행한 앱이 바로 앞에 보이게 합니다." },
        };

        public static bool On(string id) => Kit.GetBool("lab." + id, false);
        public static void Set(string id, bool on) => Kit.Set("lab." + id, on);
    }

    /// <summary>릴리스 노트 (사이트 releases.json 의 최근 릴리스들 · 한국어/영어 부분만)</summary>
    public static class Notes
    {
        /// <summary>한국어 + '---' + 영어 로 쓴 노트에서 지금 언어 부분만</summary>
        public static string LangPart(string body)
        {
            body = (body ?? "").Replace("\r\n", "\n").Trim();
            int sep = -1;
            foreach (var m in System.Text.RegularExpressions.Regex.Matches(body, @"(?m)^-{3,}\s*$").Cast<System.Text.RegularExpressions.Match>()) { sep = m.Index; break; }
            if (sep >= 0) body = I18n.En ? body.Substring(sep).TrimStart('-', ' ', '\n') : body.Substring(0, sep);
            // 마크다운 조금 걷어내기 (### 제목, **굵게**)
            body = System.Text.RegularExpressions.Regex.Replace(body, @"(?m)^#{1,6}\s*", "");
            return body.Replace("**", "").Replace("`", "").Trim();
        }

        /// <summary>설치한 버전보다 새 릴리스들의 노트 (설치 안 했으면 최신 하나). 없으면 최신 릴리스의 노트</summary>
        public static string For(AppEntry a)
        {
            var list = Catalog.RecentReleases(a);
            var pick = a.InstalledVer != null ? list.Where(r => r.Ver > a.InstalledVer).ToList() : list.Take(1).ToList();
            if (pick.Count == 0 && a.Latest != null && a.Latest.Error == null) pick.Add(a.Latest);
            if (pick.Count == 0) return null;
            var sb = new StringBuilder();
            foreach (var r in pick)
            {
                sb.Append("■ v").Append(r.VerText);
                if (r.Published > DateTime.MinValue) sb.Append("  ·  ").Append(r.Published.ToLocalTime().ToString("yyyy-MM-dd"));
                sb.Append("\r\n");
                string n = LangPart(r.Notes);
                sb.Append(n.Length == 0 ? I18n.T("(설명 없음)") : n.Replace("\n", "\r\n")).Append("\r\n\r\n");
            }
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>설치한 앱 목록 내보내기 · 가져오기 (새 PC 로 옮기기 · 다시 설치)</summary>
    public static class AppList
    {
        public const string Type = "LauncherNow.apps";   // 파일 안의 표시는 그대로: 옛 이름의 런처와도 목록을 주고받음

        public static string Export()
        {
            var apps = Catalog.Apps.Where(a => a.IsPc && a.Installed)
                .Select(a => (object)MiniJson.O("id", a.Id, "name", a.Name, "version", a.InstalledVersion ?? "", "allUsers", a.AllUsers)).ToList();
            return MiniJson.Write(MiniJson.O("type", Type, "v", 1.0, "exported", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"), "apps", apps));
        }

        /// <summary>파일 읽기 → (카탈로그의 앱, 모든 사용자로 설치할지). 모르는 앱 이름은 unknown 으로</summary>
        public static List<(AppEntry a, bool allUsers)> Read(string json, out List<string> unknown)
        {
            unknown = new List<string>();
            var root = MiniJson.Parse(json);
            if (MiniJson.Str(root, "type") != Type && MiniJson.Str(root, "type") != "NowDock.apps") throw new InvalidDataException(I18n.T("NowDock 앱 목록 파일이 아닙니다."));
            var list = new List<(AppEntry, bool)>();
            foreach (var o in MiniJson.Arr(MiniJson.Get(root, "apps")) ?? new List<object>())
            {
                string id = MiniJson.Str(o, "id");
                var a = Catalog.Find(Catalog.Apps.Where(x => x.IsPc), id);
                if (a == null) { if (!string.IsNullOrEmpty(id)) unknown.Add(id); continue; }
                if (list.Any(x => x.Item1 == a)) continue;
                list.Add((a, MiniJson.Bool(o, Ops.DefaultAllUsers, "allUsers")));
            }
            return list;
        }
    }
}
