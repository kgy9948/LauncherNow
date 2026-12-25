// 앱 목록(카탈로그): exe 에 넣은 catalog.json + 웹사이트의 최신 catalog.json (새 앱이 나오면 런처 업데이트 없이 보임).
// 설치 상태는 '설치된 앱' 레지스트리(Uninstall\<key>, 모든 사용자 · 나만)에서, 최신 버전은 GitHub 릴리스에서 읽는다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using NowKit;

namespace LauncherNow
{
    public sealed class ModifyItem { public string Label, On, Off, Status; public bool Admin; }

    public sealed class AppEntry
    {
        public string Id, Name, Repo, Desc, DescEn, Group, Key, Exe, Cli, InstallType, AssetPattern, InstallArgs, UninstallArgs, Site;
        public Color Color;
        public string[] Flags = new string[9];
        public List<ModifyItem> Modify = new List<ModifyItem>();
        public Dictionary<string, object> Raw;

        // 상태
        public bool Installed;
        public string InstalledVersion, InstallDir, QuietUninstall, Uninstall;
        public bool AllUsers;
        public bool Own;        // 이 판에서만 다루는 앱 (공개 사이트에 묻지 않음)
        public ReleaseInfo Latest;
        public string LatestAssetUrl; public long LatestAssetSize; public string LatestAssetName, LatestAssetSha;
        public string Busy;     // 진행 중인 작업 글 (null = 쉬는 중)

        public bool Flag(int i) => Flags[i] != null && Flags[i].StartsWith("O");
        public string FlagNote(int i) { var f = Flags[i] ?? ""; int c = f.IndexOf(':'); return c < 0 ? null : f.Substring(c + 1); }
        public bool CanRun => Flag(2) && Installed;
        public bool CanManage => Flag(3);
        public bool CanUpdate => Flag(4);
        public bool IsPc => InstallType == "setup" || InstallType == "exe";
        /// <summary>마인크래프트 팩 (McPack.cs 가 설치 · 실행)</summary>
        public bool IsMc => InstallType == "minecraft";
        /// <summary>이 PC 에서 설치 · 관리하는 것 (목록 · 업데이트에 나옴)</summary>
        public bool Listed => (IsPc || IsMc) && (Installed || !Replaced);
        /// <summary>다른 앱으로 합쳐진 앱 (카탈로그의 replacedBy): 깔려 있을 때만 목록에 나옴</summary>
        public bool Replaced => Raw != null && !string.IsNullOrEmpty(MiniJson.Str(Raw, "replacedBy"));
        /// <summary>앱의 옛 이름들 (카탈로그의 was). 옛 이름으로 설치된 것도 이 앱으로 보고, 업데이트하면 설치 프로그램이 새 이름으로 이어받음</summary>
        public List<OldApp> Was = new List<OldApp>();
        /// <summary>지금 설치된 것이 옛 이름의 것이면 그 이름 (아니면 null)</summary>
        public OldApp As;
        /// <summary>지금 깔려 있는 것의 이름 (바로 가기 · 자동 실행 값 · 설정 폴더의 이름). 설치 프로그램은 등록 키와 같은 이름을 쓰고, 보이는 이름과 띄어쓰기가 다를 수 있음</summary>
        public string NameNow => As != null ? As.Key : Key ?? Name;
        /// <summary>지금 이름과 옛 이름 모두 (지금 이름 먼저)</summary>
        public IEnumerable<OldApp> Names => new[] { new OldApp { Name = Name, Key = Key ?? Name, Exe = Exe, Cli = Cli } }.Concat(Was);
        /// <summary>폴더 안에 있는 이 앱의 exe 이름 (없으면 null)</summary>
        public string ExeIn(string dir) => Names.Select(n => n.Exe).FirstOrDefault(x => !string.IsNullOrEmpty(x) && File.Exists(Path.Combine(dir, x)));
        public string ExePath => InstallDir == null || (As?.Exe ?? Exe) == null ? null : Path.Combine(InstallDir, As?.Exe ?? Exe);
        public string CliPath => InstallDir == null || (As != null ? As.Cli : Cli) == null ? null : Path.Combine(InstallDir, (As != null ? As.Cli : Cli) + ".com");
        /// <summary>이 이름(지금 · 옛 이름 · id)이 이 앱인가</summary>
        public bool Is(string id) => string.Equals(Id, id, StringComparison.OrdinalIgnoreCase) || string.Equals(Name, id, StringComparison.OrdinalIgnoreCase) || Was.Any(w => string.Equals(w.Name, id, StringComparison.OrdinalIgnoreCase));
        public Version InstalledVer => Updater.Parse(InstalledVersion);
        public bool HasUpdate => Installed && LatestAssetUrl != null && Catalog.Newer(Latest, InstalledVersion);
        /// <summary>지금 깔린 것이 베타 (사전 릴리스) 인가. Catalog.Mark 가 정함</summary>
        public bool Beta;
        /// <summary>버전 뒤에 붙일 말: 베타를 쓰는 중이면 그렇다고, 정식보다 앞서 있으면 정식 버전도</summary>
        public string BetaText => !Beta ? "" : " · " + (Latest?.Ver != null && !Latest.Pre && InstalledVer > Latest.Ver ? I18n.F("베타 (정식은 v{0})", Latest.VerText) : I18n.T("베타"));
        /// <summary>새 버전을 알아보지 못한 까닭 (알아봤거나 아직 물어보는 중이면 null)</summary>
        public string CheckError => Latest?.Error != null && Latest.Error != Catalog.NoRelease ? Latest.Error : null;
        /// <summary>설치 단추에 적을 말: 확인하지 못한 것을 '출시 준비 중'이라고 하지 않음</summary>
        public string InstallText => Released ? "설치" : Latest == null ? "확인 중…" : CheckError != null ? "다시 확인" : "출시 준비 중";
        /// <summary>사용자가 '이 업데이트 건너뛰기'를 고른 버전 (모두 업데이트 · 자동 업데이트 · 알림 개수에서 뺌)</summary>
        public bool Skipped => HasUpdate && Kit.Get("skip." + Id, "") == Latest.VerText;
        public bool WantsUpdate => HasUpdate && CanUpdate && !Skipped;
        public bool Released => Latest != null && Latest.Error == null && LatestAssetUrl != null;
        public string DescText => I18n.En && !string.IsNullOrEmpty(DescEn) ? DescEn : Desc;
    }

    /// <summary>앱의 옛 이름 하나: 설치 등록 키 · exe · 명령 이름</summary>
    public sealed class OldApp
    {
        public string Name, Key, Exe, Cli;
        static string Bare(string s) => (s ?? "").Replace(" ", "");
        /// <summary>띄어쓰기만 다른 것은 같은 이름 (예: 보이는 이름은 두 단어, 설치 등록은 한 단어)</summary>
        public bool Same(string s) => Bare(s).Equals(Bare(Name), StringComparison.OrdinalIgnoreCase);
        /// <summary>'설치된 앱'에 보이는 이름이 이 앱의 것인가 (뒤에 붙은 말은 봐줌)</summary>
        public bool Shown(string s) => Bare(s).StartsWith(Bare(Name), StringComparison.OrdinalIgnoreCase);
    }

    public static partial class Catalog
    {
        /// <summary>id · 이름으로 찾기. 지금 id · 이름을 먼저 보고, 없으면 옛 이름</summary>
        public static AppEntry Find(IEnumerable<AppEntry> apps, string id)
        {
            var l = apps as ICollection<AppEntry> ?? apps.ToList(); bool Eq(string s) => string.Equals(s, id, StringComparison.OrdinalIgnoreCase);
            return l.FirstOrDefault(x => Eq(x.Id)) ?? l.FirstOrDefault(x => Eq(x.Name) || Eq(x.Key)) ?? l.FirstOrDefault(x => x.Is(id));
        }
        public const string RemoteUrl = "https://kgy9948.github.io/NowDock/catalog.json";
        public static List<AppEntry> Apps = new List<AppEntry>();
        public static string[] FlagNames = new string[9];
        public static event Action Changed;
        public static void RaiseChanged() => Changed?.Invoke();

        static string CachePath => Path.Combine(Kit.DataDir, "catalog.json");

        public static void LoadLocal()
        {
            string json = null;
            try { if (File.Exists(CachePath)) json = File.ReadAllText(CachePath, Encoding.UTF8); } catch { }
            string embedded;
            using (var s = typeof(Catalog).Assembly.GetManifestResourceStream("catalog.json"))
            using (var r = new StreamReader(s, Encoding.UTF8)) embedded = r.ReadToEnd();
            // 받아 둔 것은 내장본보다 새 판(version 이 더 큼)일 때만. 같은 판이면 내장본 (받아 둔 것이 옛 내용일 수 있음 — 최신은 곧 FetchRemoteAsync 가 받음)
            _embeddedVer = MiniJson.Num(MiniJson.Parse(embedded), 0, "version");
            if (json == null || MiniJson.Num(MiniJson.Parse(json), 0, "version") <= _embeddedVer) json = embedded;
            if (!Apply(json)) Apply(embedded);
            RefreshInstalled();
        }

        static double _embeddedVer;

        public const string NoRelease = "아직 릴리스가 없습니다";
        /// <summary>마지막 확인에서 새 버전을 알아보지 못한 까닭 (모두 알아봤으면 null). 이때 '모두 최신'이라고 하면 안 됨</summary>
        public static string CheckError;
        /// <summary>설치 · 업데이트를 하는 중인 수. 그동안은 목록을 새 것으로 바꾸지 않음 (하던 일이 옛 항목을 붙들고 있으므로)</summary>
        public static int Working;

        /// <summary>r 이 깔린 버전보다 새것인가. 번호가 같으면 '1.2.0-beta' 를 쓰는 사람에게 정식 1.2.0 은 새것</summary>
        public static bool Newer(ReleaseInfo r, string installed)
        {
            var v = Updater.Parse(installed); if (r?.Ver == null || v == null) return false;
            return r.Ver > v || r.Ver == v && !r.Pre && Regex.IsMatch(installed, @"^\D*\d+(\.\d+)+\s*-\s*[A-Za-z]");
        }

        /// <summary>마지막으로 웹 카탈로그를 받은 때 (창을 다시 볼 때 10분이 지났으면 또 받음)</summary>
        public static DateTime LastFetch = DateTime.MinValue;

        public static async Task FetchRemoteAsync()
        {
            LastFetch = DateTime.UtcNow;
            var own = Edition.Fetch?.Invoke();   // 함께 받음
            try
            {
                // 10분 단위로 캐시를 넘김 (새 앱이 나오면 런처를 켜 둔 채로도 곧 보이게)
                string j = await Updater.Within(Updater.Http.GetStringAsync(RemoteUrl + "?t=" + DateTime.UtcNow.Ticks / (TimeSpan.TicksPerMinute * 10))).ConfigureAwait(false);
                if (own != null) await Task.WhenAny(own, Task.Delay(4000)).ConfigureAwait(false);   // 늦으면 다음 확인 때 (나머지 목록을 붙잡지 않게)
                if (Working > 0) { LastFetch = DateTime.MinValue; return; }   // 다음에 창을 볼 때 다시
                var keep = Apps;
                // 내장본보다 옛 판이면 무시 (웹사이트가 아직 옛 카탈로그일 때)
                if (MiniJson.Obj(MiniJson.Parse(j)) != null && MiniJson.Num(MiniJson.Parse(j), 0, "version") >= _embeddedVer && Apply(j))
                {
                    // 이미 받은 릴리스 정보는 유지
                    foreach (var a in Apps) { var o = keep.FirstOrDefault(x => x.Id == a.Id); if (o != null) { a.Latest = o.Latest; a.LatestAssetUrl = o.LatestAssetUrl; a.LatestAssetSize = o.LatestAssetSize; a.LatestAssetName = o.LatestAssetName; a.LatestAssetSha = o.LatestAssetSha; } }
                    File.WriteAllText(CachePath, j, new UTF8Encoding(false));
                    RefreshInstalled();
                    Changed?.Invoke();
                }
                if (await FetchIconsAsync().ConfigureAwait(false)) Changed?.Invoke();
            }
            catch (Exception ex) { Kit.Log("카탈로그 받기 실패: " + ex.Message); }
        }

        public const string IconBaseUrl = "https://kgy9948.github.io/NowDock/icons/";
        static string IconCachePath(string id) => Path.Combine(Kit.DataDir, "icons", string.Concat((id ?? "").Where(char.IsLetterOrDigit)) + ".png");

        /// <summary>아이콘을 새로 받을 때마다 늘어남 (화면을 다시 그려야 하는지 가리는 데 씀)</summary>
        public static int IconStamp;

        /// <summary>exe 에 아이콘이 없는 앱(런처보다 늦게 나온 앱)은 웹사이트의 icons/<앱>.png 를 받아 둔다. 새로 받은 게 있으면 true</summary>
        static async Task<bool> FetchIconsAsync()
        {
            bool any = false;
            foreach (var a in Apps.ToList())
            {
                try
                {
                    if (a.Own) continue;
                    if (typeof(Catalog).Assembly.GetManifestResourceInfo("icon." + a.Id + ".png") != null) continue;
                    string f = IconCachePath(a.Id);
                    if (File.Exists(f) && File.GetLastWriteTimeUtc(f) > DateTime.UtcNow.AddDays(-7)) continue;
                    var bytes = await Updater.Within(Updater.Http.GetByteArrayAsync(IconBaseUrl + Uri.EscapeDataString(a.Id) + ".png")).ConfigureAwait(false);
                    if (bytes.Length < 8 || bytes[0] != 0x89 || bytes[1] != (byte)'P') continue;   // PNG 만
                    Directory.CreateDirectory(Path.GetDirectoryName(f));
                    File.WriteAllBytes(f, bytes);
                    any = true; IconStamp++;
                }
                catch { }
            }
            return any;
        }

        static bool Apply(string json)
        {
            try
            {
                var root = MiniJson.Parse(json);
                var names = MiniJson.Arr(MiniJson.Get(root, "flagNames"));
                if (names != null) FlagNames = names.Select(x => x as string).ToArray();
                var list = ReadApps(root);
                if (list.Count == 0) return false;
                Edition.AddApps(list);
                Apps = list;
                return true;
            }
            catch (Exception ex) { Kit.Log("카탈로그 읽기 실패: " + ex.Message); return false; }
        }

        internal static List<AppEntry> ReadApps(object root)
        {
            var list = new List<AppEntry>();
            foreach (var o in MiniJson.Arr(MiniJson.Get(root, "apps")) ?? new List<object>())
            {
                var a = new AppEntry
                {
                    Raw = MiniJson.Obj(o),
                    Id = MiniJson.Str(o, "id"), Name = MiniJson.Str(o, "name"), Repo = MiniJson.Str(o, "repo"),
                    Desc = MiniJson.Str(o, "desc") ?? "", DescEn = MiniJson.Str(o, "descEn"), Group = MiniJson.Str(o, "group") ?? "pc",
                    Key = MiniJson.Str(o, "key"), Exe = MiniJson.Str(o, "exe"), Cli = MiniJson.Str(o, "cli"), Site = MiniJson.Str(o, "site"),
                    InstallType = MiniJson.Str(o, "install", "type") ?? "mobile", AssetPattern = MiniJson.Str(o, "install", "asset"),
                    InstallArgs = MiniJson.Str(o, "install", "args") ?? "", UninstallArgs = MiniJson.Str(o, "uninstallArgs"),
                };
                try { a.Color = ColorTranslator.FromHtml(MiniJson.Str(o, "color") ?? "#777777"); } catch { a.Color = Color.Gray; }
                foreach (var w in MiniJson.Arr(MiniJson.Get(o, "was")) ?? new List<object>())
                {
                    string n = MiniJson.Str(w, "name"); if (string.IsNullOrEmpty(n)) continue;
                    a.Was.Add(new OldApp { Name = n, Key = MiniJson.Str(w, "key") ?? n, Exe = MiniJson.Str(w, "exe") ?? n + ".exe", Cli = MiniJson.Str(w, "cli") });
                }
                var fl = MiniJson.Arr(MiniJson.Get(o, "flags"));
                for (int i = 0; i < 9; i++) a.Flags[i] = fl != null && i < fl.Count ? fl[i] as string : "X";
                foreach (var m in MiniJson.Arr(MiniJson.Get(o, "modify")) ?? new List<object>())
                    a.Modify.Add(new ModifyItem { Label = MiniJson.Str(m, "label"), On = MiniJson.Str(m, "on"), Off = MiniJson.Str(m, "off"), Status = MiniJson.Str(m, "status"), Admin = MiniJson.Bool(m, false, "admin") });
                // 마인크래프트 팩은 새 형식(prefix · mc 목록)만. 1.6.0 까지의 런처는 minecraft 종류를 모두 숨기므로 카탈로그에 넣어도 됨
                if (a.Id != null && a.Name != null && (!a.IsMc || MiniJson.Str(o, "install", "prefix") != null && MiniJson.Arr(MiniJson.Get(o, "install", "mc")) != null)) list.Add(a);
            }
            return list;
        }

#if !LINUX   // 리눅스 판(linux/)은 설치 상태 · 아이콘을 따로 읽음 (linux/LinuxApps.cs)
        const string Uninst = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";

        /// <summary>레지스트리에서 설치 상태 다시 읽기</summary>
        public static void RefreshInstalled()
        {
            foreach (var a in Apps)
            {
                a.Installed = false; a.As = null; a.InstalledVersion = a.InstallDir = a.QuietUninstall = a.Uninstall = null; a.AllUsers = false;
                if (a.IsMc) { McPack.FillState(a); continue; }
                if (a.Key == null) continue;
                // 지금 이름을 먼저, 없으면 옛 이름으로 등록된 것을 찾음
                foreach (var (hive, all, nm) in a.Names.SelectMany(w => new[] { (Registry.LocalMachine, true, w), (Registry.CurrentUser, false, w) }))
                {
                    if (a.Installed) break;
                    string key = nm.Key, exe = nm.Exe;
                    try
                    {
                        using (var k = hive.OpenSubKey(Uninst + key))
                        {
                            if (k == null) continue;
                            string dir = k.GetValue("InstallLocation") as string;
                            if (string.IsNullOrEmpty(dir))
                            {
                                string icon = (k.GetValue("DisplayIcon") as string ?? "").Split(',')[0].Trim('"');
                                if (icon.Length > 0) dir = Path.GetDirectoryName(icon);
                            }
                            if (dir == null || (exe != null && !File.Exists(Path.Combine(dir, exe)))) continue;
                            // 1.1.0: 다른 회사 프로그램을 Now 앱으로 잘못 잡지 않도록 — 표시 이름도 앱 이름이어야 함 (예: WinSCP 6.5.6 은 아님)
                            string shown = k.GetValue("DisplayName") as string;
                            if (!string.IsNullOrEmpty(shown) && !nm.Shown(shown)) { Kit.Log("Now 앱이 아니라 건너뜀: " + key + " = " + shown); continue; }
                            a.Installed = true; a.As = a.Was.Contains(nm) ? nm : null; a.AllUsers = all; a.InstallDir = dir;
                            a.InstalledVersion = k.GetValue("DisplayVersion") as string;
                            a.QuietUninstall = k.GetValue("QuietUninstallString") as string;
                            a.Uninstall = k.GetValue("UninstallString") as string;
                            break;
                        }
                    }
                    catch { }
                }
            }
            FindUnregistered(); Mark();
        }

        // ── 등록이 낡았거나 없는 설치 찾기 ──
        // 등록이 이미 없는 폴더를 가리키면(폴더를 옮겨 설치 · 등록만 남음) 실행 중인 앱과 로그온 자동 실행 값의 폴더를 본다.
        // 그 폴더에 앱 exe · uninstall.exe · 우리 설치 기록(uninstall.dat, 같은 앱 · 시험 설치 아님)이 모두 있을 때만 설치본 (포터블 · 개발 빌드는 아님)
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        internal static string ProcessPath(int pid)
        {
            var h = OpenProcess(0x1000, false, pid);   // 관리자 권한으로 도는 앱의 경로도 읽힘
            if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : null; } finally { CloseHandle(h); }
        }

        static readonly HashSet<string> _found = new HashSet<string>();
        static void FindUnregistered()
        {
            var miss = Apps.Where(a => !a.Installed && a.InstallType == "setup" && a.Key != null && !string.IsNullOrEmpty(a.Exe)).ToList();
            if (miss.Count == 0) return;
            var ps = System.Diagnostics.Process.GetProcesses();
            try
            {
                foreach (var a in miss)
                {
                    var exes = new List<string>(); var names = a.Names.Select(n => Path.GetFileNameWithoutExtension(n.Exe)).ToList();
                    foreach (var p in ps) try { if (names.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase)) exes.Add(ProcessPath(p.Id)); } catch { }
                    try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) foreach (var n in a.Names) if (k?.GetValue(n.Key) is string run) { Ops.SplitCommand(run, out string exe, out _); exes.Add(exe.Trim()); } } catch { }
                    exes.Add(DiskScan.Known(a));   // 디스크 검사에서 찾은 자리
                    foreach (var e in exes) if (e != null && Adopt(a, e)) { if (_found.Add(a.Id + "|" + a.InstallDir)) Kit.Log("등록과 다른 폴더에서 찾음: " + a.Name + " " + a.InstallDir); break; }
                }
            }
            finally { foreach (var p in ps) p.Dispose(); }
        }

        static bool Adopt(AppEntry a, string exe)
        {
            try
            {
                if (!Path.IsPathRooted(exe) || !(a.Names.FirstOrDefault(n => string.Equals(Path.GetFileName(exe), n.Exe, StringComparison.OrdinalIgnoreCase)) is OldApp nm)) return false;
                string dir = Path.GetDirectoryName(Path.GetFullPath(exe)), un = Path.Combine(dir, "uninstall.exe"), dat = Path.Combine(dir, "uninstall.dat");
                if (!File.Exists(exe) || !File.Exists(un) || !File.Exists(dat)) return false;
                var d = File.ReadAllLines(dat, Encoding.UTF8).Where(l => l.IndexOf('=') > 0).GroupBy(l => l.Substring(0, l.IndexOf('='))).ToDictionary(g => g.Key, g => g.First().Substring(g.Key.Length + 1).Trim());
                string D(string k) => d.TryGetValue(k, out var v) ? v : "";
                if (!nm.Same(D("name")) || D("tag").Length > 0) return false;
                var ver = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).ProductVersion?.Split('+')[0].Trim();
                a.InstalledVersion = Updater.Parse(ver) != null ? ver : D("version"); a.InstallDir = dir; a.AllUsers = D("scope") == "all";
                a.Uninstall = "\"" + un + "\" /uninstall"; a.QuietUninstall = a.Uninstall + " /S"; a.As = a.Was.Contains(nm) ? nm : null; a.Installed = true;
                return true;
            }
            catch { return false; }
        }

#endif
        // ── 최신 릴리스 (저장소마다 한 번, 30분 캐시) ──
        static readonly Dictionary<string, (DateTime at, ReleaseInfo r)> _rel = new Dictionary<string, (DateTime, ReleaseInfo)>();
        static readonly SemaphoreSlim _relLock = new SemaphoreSlim(1, 1);

        public static async Task FetchReleasesAsync(bool force)
        {
            var repos = Apps.Where(a => a.Repo != null && a.InstallType != "mobile").Select(a => a.Repo).Distinct().ToList();
            var man = await ManifestAsync().ConfigureAwait(false);
            if (man != null) Manifest = man;
            // 이 판에서만 다루는 저장소는 다른 길로 물어 늦을 수 있음 → 나머지를 먼저 보여 줌
            var slow = new HashSet<string>(Apps.Where(a => a.Own && a.Repo != null).Select(a => a.Repo)); var late = repos.Where(slow.Contains).Select(r => ReleaseFor(r, force, man)).ToList();
            var got = await Task.WhenAll(repos.Where(r => !slow.Contains(r)).Select(r => ReleaseFor(r, force, man))).ConfigureAwait(false);
            if (late.Any(t => !t.IsCompleted)) { foreach (var a in Apps.Where(a => !a.Own)) ApplyRelease(a); Mark(); Changed?.Invoke(); }
            got = got.Concat(await Task.WhenAll(late).ConfigureAwait(false)).ToArray();
            CheckError = got.Select(r => r.Error).FirstOrDefault(e => e != null && e != NoRelease);
            foreach (var a in Apps) ApplyRelease(a);
            Mark();
            Changed?.Invoke();
        }

        // 사이트가 30분마다 만드는 모든 저장소의 최근 릴리스 목록 (안드로이드 LauncherNow 와 같은 파일).
        // 저장소 20개를 하나씩 GitHub API 로 물으면 시간당 60회 한도에 걸려 새 버전이 안 보이므로, 이 파일을 먼저 읽는다.
        public const string ReleasesUrl = "https://kgy9948.github.io/releases.json";
        const string Owner = "kgy9948";

        /// <summary>releases.json 의 repos (저장소 이름 → 최근 릴리스 배열). 못 받았거나 3시간보다 오래됐으면 (자동 갱신이 멈춤) null → 저장소마다 API 로</summary>
        internal static async Task<Dictionary<string, object>> ManifestAsync()
        {
            try
            {
                string j = await Updater.Within(Updater.Http.GetStringAsync(ReleasesUrl + "?t=" + DateTime.UtcNow.Ticks / (TimeSpan.TicksPerMinute * 5))).ConfigureAwait(false);
                var m = MiniJson.Parse(j);
                if (MiniJson.Str(m, "owner") != Owner) return null;
                long gen = (long)MiniJson.Num(m, 0, "generated");
                if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - gen > 3 * 3600) { Kit.Log("releases.json 이 오래됨 → 저장소마다 확인"); return null; }
                return MiniJson.Obj(MiniJson.Get(m, "repos"));
            }
            catch (Exception ex) { Kit.Log("releases.json 받기 실패: " + ex.GetBaseException().Message); return null; }
        }

        /// <summary>마지막으로 받은 releases.json 의 repos (변경 내역 · 이전 버전에 씀)</summary>
        public static Dictionary<string, object> Manifest;

        /// <summary>releases.json 에서 저장소의 가장 높은 정식 릴리스 (초안 제외, 베타는 받겠다고 했을 때만). 올린 차례가 아니라 번호로 고름. 없으면 null</summary>
        internal static ReleaseInfo FromManifest(Dictionary<string, object> man, string repo) => Parsed(man, repo, Edition.Prerelease).OrderByDescending(r => r.Ver).ThenBy(r => r.Pre).FirstOrDefault();

        /// <summary>앱 저장소의 아는 릴리스 모두 (베타 포함, 높은 버전 먼저)</summary>
        public static List<ReleaseInfo> Known(AppEntry a) => a.Repo == null ? new List<ReleaseInfo>() : ((a.Own ? Edition.Recent?.Invoke(a.Repo) : null) ?? Parsed(Manifest, a.Repo, true)).OrderByDescending(r => r.Ver).ThenBy(r => r.Pre).ToList();
        /// <summary>앱 저장소의 최근 릴리스들 (높은 버전 먼저, 베타는 받겠다고 했을 때만)</summary>
        public static List<ReleaseInfo> RecentReleases(AppEntry a) => Known(a).Where(r => !r.Pre || Edition.Prerelease).ToList();
        /// <summary>지금 깔린 것과 같은 버전의 릴리스 (설치 파일이 있는 것만, 없으면 null)</summary>
        public static ReleaseInfo Exact(AppEntry a) => Known(a).FirstOrDefault(r => r.Ver == a.InstalledVer && AssetFor(a, r) != null);
        /// <summary>깔린 것이 베타인지 적어 둠</summary>
        static void Mark() { foreach (var a in Apps) a.Beta = a.Installed && a.InstalledVer != null && Known(a).FirstOrDefault(r => r.Ver == a.InstalledVer)?.Pre == true; }

        static List<ReleaseInfo> Parsed(Dictionary<string, object> man, string repo, bool pre)
        {
            var l = new List<ReleaseInfo>();
            if (man == null || repo == null || !repo.StartsWith(Owner + "/", StringComparison.OrdinalIgnoreCase)) return l;
            if (!man.TryGetValue(repo.Substring(Owner.Length + 1), out var rels)) return l;
            foreach (var rel in MiniJson.Arr(rels) ?? new List<object>())
            {
                if (MiniJson.Bool(rel, false, "draft")) continue;
                var r = ParseRelease(rel, repo);
                if (r != null && (pre || !r.Pre)) l.Add(r);
            }
            return l;
        }

        internal static ReleaseInfo ParseRelease(object rel, string repo)
        {
            var r = new ReleaseInfo { Url = MiniJson.Str(rel, "html_url") ?? "https://github.com/" + repo + "/releases" };
            r.Tag = MiniJson.Str(rel, "tag_name") ?? ""; r.Pre = MiniJson.Bool(rel, false, "prerelease") || Regex.IsMatch(r.Tag, @"\d-\s*[A-Za-z]");
            r.Ver = Updater.Parse(r.Tag);
            if (r.Ver == null) return null;
            r.Notes = MiniJson.Str(rel, "body") ?? "";
            if (DateTime.TryParse(MiniJson.Str(rel, "published_at") ?? "", null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var pub)) r.Published = pub;
            foreach (var a in MiniJson.Arr(MiniJson.Get(rel, "assets")) ?? new List<object>())
                r.Add(a);   // 크기 · SHA-256 까지
            return r;
        }

        /// <summary>릴리스에서 이 앱의 설치 파일 (이름 · 주소). 없으면 null</summary>
        public static KeyValuePair<string, string>? AssetFor(AppEntry a, ReleaseInfo r)
        {
            if (a.AssetPattern == null || r == null) return null;
            foreach (var kv in r.Assets) if (Regex.IsMatch(kv.Key, a.AssetPattern, RegexOptions.IgnoreCase)) return kv;
            return null;
        }

        static async Task<ReleaseInfo> ReleaseFor(string repo, bool force, Dictionary<string, object> man)
        {
            lock (_rel) if (!force && _rel.TryGetValue(repo, out var c) && (DateTime.UtcNow - c.at).TotalMinutes < 30 && c.r.Error == null) return c.r;
            var r = (Edition.Release != null ? await Edition.Release(repo).ConfigureAwait(false) : null) ?? FromManifest(man, repo) ?? await Updater.LatestAsync(repo, "-").ConfigureAwait(false);
            if (r.Error != null) Kit.Log("릴리스 확인 실패 " + repo + ": " + r.Error);
            // 잠깐 끊긴 것 때문에 알고 있던 새 버전까지 잊지 않음 (1분 뒤에는 다시 물어봄)
            lock (_rel) if (r.Error == null || r.Error == NoRelease || !_rel.TryGetValue(repo, out var had) || had.r.Error != null) _rel[repo] = (DateTime.UtcNow, r); else _rel[repo] = (DateTime.UtcNow.AddMinutes(-29), had.r);
            return r;
        }

        public static void ApplyRelease(AppEntry a)
        {
            if (a.Repo == null) return;
            lock (_rel) { if (!_rel.TryGetValue(a.Repo, out var c)) return; a.Latest = c.r; }
            a.LatestAssetUrl = null; a.LatestAssetName = null; a.LatestAssetSize = 0; a.LatestAssetSha = null;
            if (a.Latest.Error != null) return;
            if (a.AssetPattern == null) { a.LatestAssetUrl = a.Latest.Url; return; }
            // 가장 높은 릴리스에 이 앱의 설치 파일이 (아직) 없으면, 있는 것 가운데 가장 높은 것
            var r = AssetFor(a, a.Latest) != null ? a.Latest : RecentReleases(a).FirstOrDefault(x => AssetFor(a, x) != null); if (r == null) return;
            var f = AssetFor(a, r).Value; a.Latest = r; a.LatestAssetUrl = f.Value; a.LatestAssetName = f.Key;
#if !LINUX
            if (r.Info.TryGetValue(f.Key, out var i)) { a.LatestAssetSize = i.Key; a.LatestAssetSha = i.Value; }
#endif
        }

#if !LINUX
        public static Image Icon(AppEntry a)
        {
            try
            {
                var s = typeof(Catalog).Assembly.GetManifestResourceStream("icon." + a.Id + ".png");
                if (s != null) return Image.FromStream(s);
                // 런처를 만든 뒤에 나온 앱: 웹사이트에서 받아 둔 아이콘 (FetchIconsAsync)
                string f = IconCachePath(a.Id);
                if (File.Exists(f)) using (var fs = File.OpenRead(f)) return new Bitmap(Image.FromStream(fs));
            }
            catch { }
            // 아이콘이 없는 앱: 브랜드 색 타일 + 첫 글자
            var bmp = new Bitmap(112, 112);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var p = NowKit.UI.Theme.RoundRect(new RectangleF(0, 0, 111, 111), 25))
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 112, 112), Kit.Mix(a.Color, Color.White, 0.18), Kit.Mix(a.Color, Color.Black, 0.18), 45f))
                    g.FillPath(b, p);
                using (var f = new Font("Segoe UI", 44, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(a.Name.Substring(0, 1), f, Brushes.White, new RectangleF(0, 2, 112, 112), sf);
            }
            return bmp;
        }
#endif
    }
}
