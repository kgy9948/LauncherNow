// 1.1.0: 변경 내역 · 앱 목록 내보내기/가져오기 · 실험실 (베타 받기 · 이전 버전 · 동시에 받기 · 설정 백업)
// 실험실 기능은 설정 키 lab.<이름> 이 켜져 있을 때만 돈다 — 꺼져 있으면 앱 동작이 예전과 같다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NowKit;

namespace LauncherNow
{
    public static class Labs
    {
        public const string Beta = "beta", Rollback = "rollback", Parallel = "parallel", Backup = "backup";
        public const string Prewarm = "prewarm", Boost = "launchBoost", MinAfterRun = "minAfterRun";   // 1.2.0
        public const string Warning = "실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요.";

        public sealed class Item { public string Id, Name, Desc, Risk; }
        public static readonly Item[] All =
        {
            new Item { Id = Beta, Name = "🧪 베타(사전 릴리스) 받기", Desc = "새 버전 확인 · 업데이트에 사전 릴리스도 넣습니다. 먼저 써 볼 수 있지만 버그가 있을 수 있습니다.",
                       Risk = "사전 릴리스는 시험 중인 판이라 앱이 멈추거나 설정이 바뀔 수 있습니다. 켤까요?" },
            new Item { Id = Rollback, Name = "🧪 이전 버전으로 되돌리기", Desc = "앱의 '관리' 메뉴에 '이전 버전 설치…'가 생깁니다 (최근 릴리스 중에서 고름).",
                       Risk = "옛 버전은 새 버전이 만든 설정을 읽지 못할 수 있습니다. 되돌리기 전에 설정 백업(실험실)도 켜 두는 것을 권합니다. 켤까요?" },
            new Item { Id = Parallel, Name = "🧪 여러 앱 동시에 받기", Desc = "'모두 업데이트' 등에서 설치 파일을 한 번에 3개까지 함께 받아 더 빨리 끝냅니다." },
            new Item { Id = Backup, Name = "🧪 업데이트 · 삭제 전에 앱 설정 백업", Desc = "업데이트 · 재설치 · 완전 삭제 전에 그 앱의 설정 폴더를 ZIP 으로 보관하고 (앱마다 최근 5개), '관리 → 설정 백업에서 복원…'으로 되돌립니다." },
            new Item { Id = Prewarm, Name = "🧪 앱 미리 읽어 두기", Desc = "LauncherNow 를 켤 때 설치된 Now 앱의 프로그램 파일(exe · dll)을 낮은 우선순위로 한 번 읽어 Windows 캐시에 올려 둡니다. 처음 실행이 빨라집니다 (최대 400 MB, 시스템 값은 바꾸지 않음)." },
            new Item { Id = Boost, Name = "🧪 실행 직후 우선순위 올리기", Desc = "'실행'으로 연 앱을 처음 15초 동안 '보통보다 높음' 우선순위로 돌려 다른 작업 중에도 빨리 뜨게 한 뒤 '보통'으로 되돌립니다 (그 앱에만, 시스템 값은 바꾸지 않음)." },
            new Item { Id = MinAfterRun, Name = "🧪 실행하면 LauncherNow 최소화", Desc = "앱을 '실행'하면 LauncherNow 창을 작업 표시줄로 내려 실행한 앱이 바로 앞에 보이게 합니다." },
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
        public const string Type = "LauncherNow.apps";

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
            if (MiniJson.Str(root, "type") != Type) throw new InvalidDataException(I18n.T("LauncherNow 앱 목록 파일이 아닙니다."));
            var list = new List<(AppEntry, bool)>();
            foreach (var o in MiniJson.Arr(MiniJson.Get(root, "apps")) ?? new List<object>())
            {
                string id = MiniJson.Str(o, "id");
                var a = Catalog.Apps.FirstOrDefault(x => x.IsPc && string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (a == null) { if (!string.IsNullOrEmpty(id)) unknown.Add(id); continue; }
                if (list.Any(x => x.Item1 == a)) continue;
                list.Add((a, MiniJson.Bool(o, Ops.DefaultAllUsers, "allUsers")));
            }
            return list;
        }
    }

    /// <summary>🧪 앱 설정 백업: %APPDATA%\NAMU.LABS\앱 (+ %APPDATA%\앱) 을 LauncherNow 데이터 폴더의 backups\앱\*.zip 으로</summary>
    public static class SettingsBackup
    {
        public const int Keep = 5;
        const long MaxFile = 20L << 20;   // 큰 파일(녹화 · 캐시 등)은 넣지 않음

        public static string Root => Path.Combine(Kit.DataDir, "backups");
        static string Dir(AppEntry a) => Path.Combine(Root, string.Concat(a.Name.Where(char.IsLetterOrDigit)));

        /// <summary>백업할 폴더: (zip 안 이름, 실제 폴더)</summary>
        static List<(string tag, string dir)> Sources(AppEntry a)
        {
            string ad = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var l = new List<(string, string)> { ("namu", Path.Combine(ad, "NAMU.LABS", a.Name)), ("appdata", Path.Combine(ad, a.Name)) };
            // LauncherNow 자신의 폴더는 백업 폴더를 품고 있으므로 넣지 않음
            return l.Where(x => Directory.Exists(x.Item2) && !string.Equals(Path.GetFullPath(x.Item2).TrimEnd('\\'), Path.GetFullPath(Kit.DataDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public static bool CanBackup(AppEntry a) => a.IsPc && Sources(a).Count > 0;

        /// <summary>백업 하나 만들기. 만든 파일 (백업할 것이 없으면 null)</summary>
        public static string Make(AppEntry a, string reason)
        {
            var src = Sources(a);
            if (src.Count == 0) return null;
            string d = Dir(a);
            Directory.CreateDirectory(d);
            string file = Path.Combine(d, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_v" + (a.InstalledVersion ?? "0") + "_" + reason + ".zip");
            int n = 0;
            using (var fs = new FileStream(file, FileMode.Create, FileAccess.Write))
            using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
                foreach (var (tag, dir) in src)
                    foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            var fi = new FileInfo(f);
                            if (fi.Length > MaxFile) continue;
                            var e = z.CreateEntry(tag + "/" + f.Substring(dir.Length).TrimStart('\\').Replace('\\', '/'), CompressionLevel.Optimal);
                            e.LastWriteTime = fi.LastWriteTime;
                            using (var inp = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            using (var o = e.Open()) inp.CopyTo(o);
                            n++;
                        }
                        catch (Exception ex) { Kit.Log("백업에서 뺌 " + f + ": " + ex.Message); }
                    }
            if (n == 0) { try { File.Delete(file); } catch { } return null; }
            // 오래된 것 정리 (최근 Keep 개)
            foreach (var old in List(a).Skip(Keep)) try { File.Delete(old); } catch { }
            Kit.Log("설정 백업 " + a.Name + " → " + file + " (" + n + "개 파일)");
            return file;
        }

        /// <summary>이 앱의 백업 (최근 순)</summary>
        public static List<string> List(AppEntry a)
        {
            try { return Directory.Exists(Dir(a)) ? Directory.GetFiles(Dir(a), "*.zip").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        /// <summary>목록에 보일 이름: 2026-12-18 14:03 · v1.2.0 · 업데이트 전</summary>
        public static string Label(string file)
        {
            var p = Path.GetFileNameWithoutExtension(file).Split('_');
            string when = p[0];
            if (DateTime.TryParseExact(p[0], "yyyyMMdd-HHmmss", null, System.Globalization.DateTimeStyles.None, out var t)) when = t.ToString("yyyy-MM-dd HH:mm");
            string why = p.Length > 2 ? (p[2] == "update" ? "업데이트 전" : p[2] == "purge" ? "완전 삭제 전" : p[2] == "rollback" ? "되돌리기 전" : p[2] == "restore" ? "복원 전" : p[2] == "manual" ? "직접 백업" : p[2]) : "";
            return when + (p.Length > 1 ? " · " + p[1] : "") + (why.Length > 0 ? " · " + I18n.T(why) : "");
        }

        /// <summary>앱이 켜져 있는지 (켜진 채로 복원하면 앱이 닫힐 때 옛 설정으로 덮어씀)</summary>
        public static bool Running(AppEntry a)
        {
            if (string.IsNullOrEmpty(a.Exe)) return false;
            try { var ps = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(a.Exe)); bool r = ps.Length > 0; foreach (var p in ps) p.Dispose(); return r; }
            catch { return false; }
        }

        /// <summary>복원: 지금 설정을 먼저 백업하고, ZIP 의 파일로 덮어씀. 오류 글 (없으면 null)</summary>
        public static string Restore(AppEntry a, string zip)
        {
            if (Running(a)) return I18n.F("{0} 이(가) 켜져 있습니다. 앱을 끄고 다시 해 주세요.", a.Name);
            string ad = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var roots = new Dictionary<string, string> { ["namu"] = Path.Combine(ad, "NAMU.LABS", a.Name), ["appdata"] = Path.Combine(ad, a.Name) };
            try
            {
                var bytes = File.ReadAllBytes(zip);   // 먼저 읽어 둠 (아래 백업이 오래된 백업을 정리하면서 이 파일을 지울 수 있음)
                Make(a, "restore");
                using (var z = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
                    foreach (var e in z.Entries)
                    {
                        if (e.FullName.EndsWith("/")) continue;
                        int slash = e.FullName.IndexOf('/');
                        if (slash <= 0 || !roots.TryGetValue(e.FullName.Substring(0, slash), out var root)) continue;
                        string dest = Path.GetFullPath(Path.Combine(root, e.FullName.Substring(slash + 1).Replace('/', '\\')));
                        if (!dest.StartsWith(Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) continue;   // ZIP 밖으로 나가는 경로 막기
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        e.ExtractToFile(dest, true);
                    }
                Kit.Log("설정 복원 " + a.Name + " ← " + zip);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
