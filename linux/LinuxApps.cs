// 리눅스의 설치 상태. 앱 하나 = ~/.local/share/NowApps/<앱>/<앱>.AppImage + app.json(버전 · 크기 · SHA-256) + 앱 메뉴 + ~/.local/bin/<명령>
// 카탈로그의 "linux": {"asset": "^ZipNow-[\\d.]+-linux-{arch}\\.AppImage$", "cmd": "zipnow", "cli": true} 가 있는 앱만 여기서 설치. ({arch} = x64 | arm64)
//   선택: "autostart": false(앱이 스스로 자동 실행을 챙기면 메뉴에서 뺌) · "repo"(다른 저장소) · "name"(설정 폴더 · 설치 폴더 이름이 앱 이름과 다를 때) · "title"(보이는 이름) · "desc" · "descEn"
// deb · rpm · pacman · tar.gz 로 설치한 것도 알아보고 열 수 있음 (그 업데이트는 앱이 스스로).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using NowKit;

namespace LauncherNow
{
    public enum AppKind { Linux, Windows, Android, Minecraft }

    public sealed class LinuxInfo
    {
        public AppKind Kind; public string Cmd, Dir; public bool Cli, Auto = true;
        /// <summary>어디에 설치됐나: now(이 런처) · tar(~/.local/lib) · system(/usr/lib). 없으면 null</summary>
        public string Source; public string File;
        /// <summary>제거한 뒤에도 남는 설정 · 기록 폴더</summary>
        public string[] DataDirs => new[] { Kit.ConfigHome, Kit.DataHome, Kit.StateHome, Kit.CacheHome }.Select(b => Path.Combine(b, Dir)).ToArray();
    }

    public static class LinuxApps
    {
        static readonly ConditionalWeakTable<AppEntry, LinuxInfo> Info = new(); static readonly LinuxInfo None = new() { Kind = AppKind.Windows };
        public static LinuxInfo Of(AppEntry a) => Info.TryGetValue(a, out var i) ? i : None;
        public static string Root => Path.Combine(Kit.DataHome, "NowApps");
        public static string DirOf(AppEntry a) => Path.Combine(Root, Of(a).Dir); public static string FileOf(AppEntry a) => Path.Combine(DirOf(a), Of(a).Dir + ".AppImage");
        public static IEnumerable<AppEntry> All => Catalog.Apps.Where(a => Of(a).Kind == AppKind.Linux);

        /// <summary>카탈로그를 읽은 직후: 리눅스 빌드가 있는 앱은 그 파일을 받게, 나머지는 릴리스를 묻지 않게 바꿈</summary>
        public static void Prepare(List<AppEntry> list)
        {
            foreach (var a in list)
            {
                var o = MiniJson.Get(a.Raw, "linux"); string cmd = MiniJson.Str(o, "cmd"), asset = MiniJson.Str(o, "asset"), dir = MiniJson.Str(o, "name") ?? a.Name; var i = new LinuxInfo { Dir = dir }; Info.AddOrUpdate(a, i);
                // 받은 목록이라도 경로 · 명령 이름이 될 값은 그대로 믿지 않음
                if (asset != null && Regex.IsMatch(cmd ?? "", "^[a-z0-9][a-z0-9-]{0,39}$") && Regex.IsMatch(dir ?? "", @"^\w[\w -]{0,39}$"))
                {
                    i.Kind = AppKind.Linux; i.Cmd = cmd; i.Cli = MiniJson.Bool(o, true, "cli"); i.Auto = MiniJson.Bool(o, true, "autostart"); a.InstallType = "exe"; a.Key = null; if (MiniJson.Str(o, "title") is { Length: > 0 } title) a.Name = title; a.AssetPattern = asset.Replace("{arch}", Kit.Arch); string repo = MiniJson.Str(o, "repo"); if (repo != null && Regex.IsMatch(repo, @"^[\w.-]+/[\w.-]+$")) a.Repo = repo; a.Desc = MiniJson.Str(o, "desc") ?? a.Desc; a.DescEn = MiniJson.Str(o, "descEn") ?? a.DescEn;
                }
                else { i.Kind = a.IsMc ? AppKind.Minecraft : a.InstallType == "mobile" ? AppKind.Android : AppKind.Windows; a.InstallType = "mobile"; }
            }
        }

        /// <summary>리눅스 파일이 든 가장 최근 릴리스 (가장 새 릴리스가 Windows · Android 파일뿐일 수 있음). 없으면 null → 보통대로</summary>
        public static async System.Threading.Tasks.Task<ReleaseInfo> LatestAsync(string repo)
        {
            var a = All.FirstOrDefault(x => x.Repo == repo); if (a == null) return null; if (Catalog.Manifest != null) return Catalog.RecentReleases(a).FirstOrDefault(r => r.Match(a.AssetPattern) != null);
            // 사이트의 목록을 못 받음: GitHub 에 최근 릴리스를 물어 같은 규칙으로 고름
            try { return (MiniJson.Arr(MiniJson.Parse(await Updater.Within(Updater.Http.GetStringAsync("https://api.github.com/repos/" + repo + "/releases?per_page=20")).ConfigureAwait(false))) ?? new List<object>()).Where(o => !MiniJson.Bool(o, false, "draft") && (Edition.Prerelease || !MiniJson.Bool(o, false, "prerelease"))).Select(o => Catalog.ParseRelease(o, repo)).Where(r => r?.Match(a.AssetPattern) != null).OrderByDescending(r => r.Ver).FirstOrDefault() ?? new ReleaseInfo { Error = Catalog.NoRelease }; }
            catch (Exception ex) { return new ReleaseInfo { Error = Kit.Why(ex) }; }   // 같은 것을 다시 묻느라 오래 기다리지 않게 여기서 끝
        }
        /// <summary>리눅스 파일이 베타에만 있고 베타를 받지 않는 중이면 그 베타. 아니면 null</summary>
        public static ReleaseInfo OnlyBeta(AppEntry a) => a.Released || a.Installed || Edition.Prerelease ? null : Catalog.Betas(a).FirstOrDefault(r => r.Match(a.AssetPattern) != null);
        public static void SetBeta(bool on) { Edition.Prerelease = on; Kit.Set(Edition.BetaKey, on); }

        /// <summary>인터넷 · GitHub 문제로 새 버전을 확인하지 못함 (릴리스가 없는 것과 다름)</summary>
        public static bool NotChecked(AppEntry a) => a.Latest == null || a.CheckError != null;
        /// <summary>이 앱에서 고를 수 있는 버전 (리눅스 파일이 있는 것, 높은 것 먼저, 베타 포함). 다른 판은 Edition.Choices 로 다르게 물음</summary>
        public static async System.Threading.Tasks.Task<List<ReleaseInfo>> ChoicesAsync(AppEntry a) => ((Edition.Choices == null ? null : await Edition.Choices(a).ConfigureAwait(false)) ?? Catalog.Known(a)).Where(r => r.Match(a.AssetPattern) != null).OrderByDescending(r => r.Ver).ThenBy(r => r.Pre).ToList();

        // ── 설치 기록 ──
        static string RecordPath(AppEntry a) => Path.Combine(DirOf(a), "app.json");
        public static Dictionary<string, object> Record(AppEntry a) { try { return File.Exists(RecordPath(a)) ? MiniJson.Obj(MiniJson.Parse(File.ReadAllText(RecordPath(a)))) : null; } catch (Exception ex) { Kit.Log("설치 기록 읽기 실패 " + a.Name + ": " + ex.Message); return null; } }
        static double Stamp(string f) => Math.Floor((File.GetLastWriteTimeUtc(f) - DateTime.UnixEpoch).TotalSeconds);
        public static void WriteRecord(AppEntry a, string version, string sha) { string f = FileOf(a); File.WriteAllText(RecordPath(a), MiniJson.Write(MiniJson.O("id", a.Id, "version", version, "sha256", sha ?? "", "size", (double)new FileInfo(f).Length, "time", Stamp(f), "installed", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"))), new UTF8Encoding(false)); }

        static readonly Dictionary<string, (double stamp, string ver)> Asked = new();
        /// <summary>앱에게 버전을 물음 (앱이 스스로 업데이트해 기록과 달라졌을 때 · 꾸러미로 설치한 앱)</summary>
        static string Ask(AppEntry a, string file)
        {
            double st = Stamp(file); lock (Asked) if (Asked.TryGetValue(file, out var k) && k.stamp == st) return k.ver; string v = null;
            if (Of(a).Cli) { var env = file.EndsWith(".AppImage") && !DesktopEntry.FuseOk ? new[] { "env", "APPIMAGE_EXTRACT_AND_RUN=1", file } : new[] { file }; if (Kit.Run(env[0], env.Skip(1).Concat(new[] { "version", "--json" }), out string o, 8000) == 0) try { v = MiniJson.Str(MiniJson.Parse(o.Substring(Math.Max(0, o.IndexOf('{')))), "version"); } catch (FormatException) { } }
            lock (Asked) Asked[file] = (st, v); return v;
        }
        public static void Fill(AppEntry a)
        {
            var i = Of(a); a.Installed = a.AllUsers = false; a.InstalledVersion = a.InstallDir = null; i.Source = i.File = null; if (i.Kind != AppKind.Linux) return; string f = FileOf(a);
            if (File.Exists(f))
            {
                a.Installed = true; a.InstallDir = DirOf(a); i.Source = "now"; i.File = f; var r = Record(a); a.InstalledVersion = MiniJson.Str(r, "version");
                if (r == null || MiniJson.Num(r, -1, "size") != new FileInfo(f).Length || MiniJson.Num(r, -1, "time") != Stamp(f)) { var v = Ask(a, f); if (v != null) { a.InstalledVersion = v; try { WriteRecord(a, v, null); } catch (IOException) { } } } return;
            }
            foreach (var (src, dir) in new[] { ("tar", Path.Combine(Kit.Home, ".local/lib", i.Cmd)), ("system", "/usr/lib/" + i.Cmd) }) { string x = Path.Combine(dir, i.Cmd); if (!File.Exists(x) || !File.Exists(Path.Combine(dir, ".package"))) continue; a.Installed = true; a.AllUsers = src == "system"; a.InstallDir = dir; i.Source = src; i.File = x; a.InstalledVersion = Ask(a, x); return; }
        }
        /// <summary>이 앱의 켜진 프로세스 번호 (내 계정의 것만)</summary>
        public static List<int> Running(AppEntry a)
        {
            var l = new List<int>(); var i = Of(a); if (i.File == null) return l;
            foreach (var d in Directory.EnumerateDirectories("/proc")) if (int.TryParse(Path.GetFileName(d), out int pid) && pid != Environment.ProcessId) try { string exe = File.ResolveLinkTarget(d + "/exe", false)?.FullName ?? ""; if (exe == i.File || i.Source == "now" && exe.EndsWith("/" + i.Cmd) && File.ReadAllText(d + "/environ").Split('\0').Contains("APPIMAGE=" + i.File)) l.Add(pid); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return l;
        }
    }

    public static partial class Catalog
    {
        /// <summary>베타까지 넣은 최근 릴리스 (높은 버전 먼저)</summary>
        public static List<ReleaseInfo> Betas(AppEntry a) => Known(a);
        public static void RefreshInstalled() { foreach (var a in Apps) LinuxApps.Fill(a); Mark(); }
        /// <summary>앱 아이콘 PNG: 프로그램 안 → 받아 둔 것. 없으면 null (화면이 색 타일을 그림)</summary>
        public static byte[] IconPng(AppEntry a)
        {
            foreach (var n in new[] { "own.icon.", "icon." }) using (var s = typeof(Catalog).Assembly.GetManifestResourceStream(n + a.Id + ".png")) if (s != null) { var b = new byte[s.Length]; s.ReadExactly(b); return b; }   // own = 다른 판이 더한 앱
            try { string f = IconCachePath(a.Id); return File.Exists(f) ? File.ReadAllBytes(f) : null; } catch (IOException) { return null; }
        }
    }

    public static partial class Edition
    {
        /// <summary>다른 판이 앱을 더할 때 (목록을 읽을 때마다)</summary>
        public static Action<List<AppEntry>> More;
        /// <summary>설치 파일을 다르게 받을 때, 진행률까지 (앱, 주소, 저장할 곳, 크기, 진행 0~1). false = 보통대로</summary>
        public static Func<AppEntry, string, string, long, Action<double>, System.Threading.CancellationToken, System.Threading.Tasks.Task<bool>> Get;
        /// <summary>앱에서 고를 수 있는 버전을 다르게 물을 때 (null 을 돌려주면 보통대로)</summary>
        public static Func<AppEntry, System.Threading.Tasks.Task<List<ReleaseInfo>>> Choices;
        /// <summary>'베타 버전도 받기' 설정의 이름</summary>
        public static string BetaKey = "apps.beta";
        static partial void OnApps(List<AppEntry> list) { More?.Invoke(list); LinuxApps.Prepare(list); }
    }

    /// <summary>앱 구역 (웹사이트 · Windows 판과 같은 이름)</summary>
    public sealed class Zone
    {
        public string Id, Name, Tag; public uint Dark, Light;
        public static readonly List<Zone> All = new()
        {
            new Zone { Id = "rec", Name = "Recording LABS", Tag = "당신의 모든 순간을 담아내고 편집하는 곳", Dark = 0xFF5A4A, Light = 0xC3271B }, new Zone { Id = "arcade", Name = "ARCADE ZONE", Tag = "심심한 당신을 채워줄 오락실", Dark = 0xFFD60A, Light = 0xD6196F },
            new Zone { Id = "fix", Name = "PC FIX BUILDING", Tag = "컴퓨터를 고치고, 만들어내다", Dark = 0xFF9F43, Light = 0xB84C00 }, new Zone { Id = "mix", Name = "Connect mix", Tag = "무한한 연결성을 섞은 앱", Dark = 0x5FF0C0, Light = 0x0A7466 }, new Zone { Id = "", Name = "그 밖의 앱", Tag = "", Dark = 0x9AA0AA, Light = 0x5A606B },
        };
        static readonly Dictionary<string, string> Map = new() { ["ReNow"] = "rec", ["DeckNow"] = "rec", ["RealCam"] = "rec", ["EditNow"] = "rec", ["PlayNow"] = "arcade", ["PlayNowAndroid"] = "arcade", ["ControlNow"] = "arcade", ["NoVRC"] = "arcade", ["PinbNow"] = "arcade", ["StoraNow"] = "fix", ["MemNow"] = "fix", ["NetNow"] = "fix", ["MapNow"] = "fix", ["QSetNow"] = "fix", ["TaskNow"] = "fix", ["GOptiNow"] = "fix", ["ZipNow"] = "fix", ["ServerNow"] = "mix", ["ClientNow"] = "mix", ["ShareNow"] = "mix", ["RemoteNow"] = "mix", ["ClaNotiNow"] = "mix", ["AlarmNow"] = "mix" };
        public static Zone Of(AppEntry a) { string id = a.Own ? "own" : MiniJson.Str(a.Raw, "zone") ?? (Map.TryGetValue(a.Id, out var m) ? m : ""); return All.FirstOrDefault(z => z.Id == id) ?? All.Last(); }
    }
}
