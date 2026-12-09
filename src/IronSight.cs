// IRONSIGHT (마인크래프트 Java 데이터팩 + 리소스팩) 설치 · 자동 업데이트.
// 어떤 런처를 쓰는지 묻고(공식 런처 / Prism · MultiMC · CurseForge · Modrinth · ATLauncher · GDLauncher / 직접 폴더),
// 게임 폴더(.minecraft 또는 인스턴스)를 찾아 리소스팩을 넣고 켜며, 고른 세계에 데이터팩을 넣는다.
// 새 세계용 데이터팩 사본은 <게임 폴더>\IRONSIGHT 에 둔다 (세계 만들기 › 데이터 팩 › 폴더 열기 로 끌어 넣기).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    public sealed class McTarget
    {
        public string GameDir;          // resourcepacks · saves 가 있는 폴더
        public string Label;
        public List<string> Worlds = new List<string>();
        public bool ResourcePack = true;
    }

    public static class IronSight
    {
        public const string Dp = "IRONSIGHT_datapack.zip", Rp = "IRONSIGHT_resourcepack.zip";
        public static readonly string[] Launchers = { "공식 마인크래프트 런처", "Prism Launcher", "MultiMC", "CurseForge", "Modrinth App", "ATLauncher", "GDLauncher", "직접 폴더 고르기" };
        public static readonly string[] LauncherKeys = { "official", "prism", "multimc", "curseforge", "modrinth", "atlauncher", "gdlauncher", "custom" };

        static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        /// <summary>DevShot: 화면에 실제 사용자 이름 대신 예시 이름</summary>
        public static bool Demo;
        public static string Show(string p) => Demo && p != null && p.StartsWith(Home, StringComparison.OrdinalIgnoreCase) ? @"C:\Users\minji" + p.Substring(Home.Length) : p;

        // ── 상태 저장 (LauncherNow 설정) ──
        public static string LauncherKey { get => Kit.Get("ironsight.launcher", ""); set => Kit.Set("ironsight.launcher", value); }
        public static string InstalledTag { get => Kit.Get("ironsight.tag", ""); set => Kit.Set("ironsight.tag", value); }
        public static bool AutoUpdate { get => Kit.GetBool("ironsight.auto", true); set => Kit.Set("ironsight.auto", value); }
        public static List<McTarget> Targets
        {
            get
            {
                var list = new List<McTarget>();
                foreach (var o in MiniJson.Arr(Kit.GetRaw("ironsight.targets")) ?? new List<object>())
                {
                    var t = new McTarget { GameDir = MiniJson.Str(o, "dir"), Label = MiniJson.Str(o, "label"), ResourcePack = MiniJson.Bool(o, true, "rp") };
                    foreach (var w in MiniJson.Arr(MiniJson.Get(o, "worlds")) ?? new List<object>()) if (w is string s) t.Worlds.Add(s);
                    if (t.GameDir != null) list.Add(t);
                }
                return list;
            }
            set => Kit.Set("ironsight.targets", value.Select(t => (object)MiniJson.O("dir", t.GameDir, "label", t.Label ?? "", "rp", t.ResourcePack, "worlds", t.Worlds.Cast<object>().ToList())).ToList());
        }

        public static void FillState(AppEntry a)
        {
            var ts = Targets.Where(t => Directory.Exists(t.GameDir)).ToList();
            a.Installed = ts.Count > 0 && InstalledTag.Length > 0;
            a.InstalledVersion = a.Installed ? InstalledTag : null;
            a.InstallDir = ts.FirstOrDefault()?.GameDir;
        }

        /// <summary>런처별 게임 폴더 후보 (이름, 폴더)</summary>
        public static List<(string label, string dir)> FindGameDirs(string key)
        {
            var r = new List<(string, string)>();
            void Inst(string root, string sub = null)
            {
                try
                {
                    if (!Directory.Exists(root)) return;
                    foreach (var d in Directory.GetDirectories(root))
                    {
                        string g = sub == null ? d : Path.Combine(d, sub);
                        string alt = Path.Combine(d, "minecraft");
                        if (sub != null && !Directory.Exists(g) && Directory.Exists(alt)) g = alt;
                        if (Directory.Exists(g)) r.Add((Path.GetFileName(d), g));
                    }
                }
                catch { }
            }
            switch (key)
            {
                case "official":
                    string mc = Path.Combine(Roaming, ".minecraft");
                    if (Directory.Exists(mc)) r.Add(("기본 (.minecraft)", mc));
                    break;
                case "prism": Inst(Path.Combine(Roaming, "PrismLauncher", "instances"), ".minecraft"); break;
                case "multimc":
                    foreach (var root in new[] { Path.Combine(Home, "MultiMC", "instances"), Path.Combine(Home, "Desktop", "MultiMC", "instances"), @"C:\MultiMC\instances", Path.Combine(Home, "Downloads", "MultiMC", "instances") })
                        Inst(root, ".minecraft");
                    break;
                case "curseforge": Inst(Path.Combine(Home, "curseforge", "minecraft", "Instances")); break;
                case "modrinth":
                    Inst(Path.Combine(Roaming, "ModrinthApp", "profiles"));
                    Inst(Path.Combine(Roaming, "com.modrinth.theseus", "profiles"));
                    break;
                case "atlauncher":
                    foreach (var root in new[] { Path.Combine(Roaming, "ATLauncher", "instances"), Path.Combine(Home, "ATLauncher", "instances") }) Inst(root);
                    break;
                case "gdlauncher":
                    Inst(Path.Combine(Roaming, "gdlauncher_next", "instances"));
                    Inst(Path.Combine(Roaming, "gdlauncher_carbon", "data", "instances"), "instance");
                    break;
            }
            return r;
        }

        public static List<string> Worlds(string gameDir)
        {
            try
            {
                string saves = Path.Combine(gameDir, "saves");
                return Directory.Exists(saves) ? Directory.GetDirectories(saves).Where(d => File.Exists(Path.Combine(d, "level.dat"))).OrderByDescending(Directory.GetLastWriteTime).Select(Path.GetFileName).ToList() : new List<string>();
            }
            catch { return new List<string>(); }
        }

        public static bool MinecraftRunning
        {
            get
            {
                try { return Process.GetProcessesByName("javaw").Concat(Process.GetProcessesByName("java")).Any(p => { try { return p.MainWindowTitle.IndexOf("Minecraft", StringComparison.OrdinalIgnoreCase) >= 0; } catch { return false; } }); }
                catch { return false; }
            }
        }

        /// <summary>최신 릴리스 두 파일을 받아 모든 대상에 넣기</summary>
        public static async Task InstallAsync(AppEntry a, List<McTarget> targets, Action<double, string> progress, CancellationToken ct)
        {
            var r = a.Latest ?? throw new InvalidOperationException("IRONSIGHT 릴리스 정보를 아직 받지 못했습니다.");
            string dpUrl = r.Assets.FirstOrDefault(x => x.Key == Dp).Value, rpUrl = r.Assets.FirstOrDefault(x => x.Key == Rp).Value;
            if (dpUrl == null || rpUrl == null) throw new InvalidOperationException("릴리스에 데이터팩 · 리소스팩 파일이 없습니다.");
            string dir = Path.Combine(Ops.DownDir, "IRONSIGHT-" + r.Tag);
            progress(0, "데이터팩 받는 중…");
            string dp = await Updater.DownloadAsync(dpUrl, Path.Combine(dir, Dp), 0, new Progress<double>(p => progress(p * 0.4, null)), ct);
            progress(0.4, "리소스팩 받는 중…");
            string rp = await Updater.DownloadAsync(rpUrl, Path.Combine(dir, Rp), 0, new Progress<double>(p => progress(0.4 + p * 0.4, null)), ct);
            int i = 0;
            foreach (var t in targets)
            {
                ct.ThrowIfCancellationRequested();
                progress(0.8 + 0.2 * i++ / Math.Max(1, targets.Count), (t.Label ?? t.GameDir) + " 에 넣는 중…");
                CopyInto(t, dp, rp);
            }
            Targets = targets;
            InstalledTag = r.Tag;
            Kit.Log("IRONSIGHT " + r.Tag + " 설치: " + string.Join(", ", targets.Select(t => t.GameDir)));
        }

        static void Copy(string src, string dst)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            for (int k = 0; ; k++)
            {
                try { File.Copy(src, dst, true); return; }
                catch (IOException) when (k < 6) { Thread.Sleep(500); }
                catch (IOException) { throw new IOException("파일이 사용 중입니다 (마인크래프트를 끈 뒤 다시 시도하세요): " + dst); }
            }
        }

        static void CopyInto(McTarget t, string dp, string rp)
        {
            // 새 세계용 사본
            Copy(dp, Path.Combine(t.GameDir, "IRONSIGHT", Dp));
            Copy(rp, Path.Combine(t.GameDir, "IRONSIGHT", Rp));
            if (t.ResourcePack)
            {
                Copy(rp, Path.Combine(t.GameDir, "resourcepacks", Rp));
                EnableResourcePack(t.GameDir);
            }
            foreach (var w in t.Worlds)
            {
                string wd = Path.Combine(t.GameDir, "saves", w);
                if (Directory.Exists(wd)) Copy(dp, Path.Combine(wd, "datapacks", Dp));
            }
        }

        /// <summary>options.txt 의 resourcePacks 목록에 넣기 (게임이 꺼져 있을 때만 반영됨)</summary>
        static void EnableResourcePack(string gameDir)
        {
            string opt = Path.Combine(gameDir, "options.txt"), id = "\"file/" + Rp + "\"";
            try
            {
                if (!File.Exists(opt)) { File.WriteAllText(opt, "resourcePacks:[\"vanilla\"," + id + "]\n", new UTF8Encoding(false)); return; }
                var lines = File.ReadAllLines(opt, Encoding.UTF8).ToList();
                int i = lines.FindIndex(l => l.StartsWith("resourcePacks:"));
                if (i < 0) { lines.Add("resourcePacks:[\"vanilla\"," + id + "]"); }
                else if (!lines[i].Contains(id))
                {
                    string v = lines[i].Substring("resourcePacks:".Length).Trim();
                    lines[i] = "resourcePacks:" + (v == "[]" || v.Length < 2 ? "[\"vanilla\"," + id + "]" : v.Substring(0, v.Length - 1) + "," + id + "]");
                }
                else return;
                File.Copy(opt, opt + ".launchernow.bak", true);
                File.WriteAllLines(opt, lines, new UTF8Encoding(false));
            }
            catch (Exception ex) { Kit.Log("options.txt 수정 실패: " + ex.Message); }
        }

        /// <summary>넣은 파일 지우기 (세계 자체는 건드리지 않음)</summary>
        public static void Remove()
        {
            foreach (var t in Targets)
            {
                TryDel(Path.Combine(t.GameDir, "resourcepacks", Rp));
                foreach (var w in t.Worlds) TryDel(Path.Combine(t.GameDir, "saves", w, "datapacks", Dp));
                try { string d = Path.Combine(t.GameDir, "IRONSIGHT"); if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
            }
            Targets = new List<McTarget>(); InstalledTag = "";
        }
        static void TryDel(string p) { try { if (File.Exists(p)) File.Delete(p); } catch { } }

        /// <summary>런처를 켤 때: 자동 업데이트가 켜져 있고 새 태그면 조용히 갱신 (게임 실행 중이면 건너뜀)</summary>
        public static async Task<string> AutoUpdateAsync(AppEntry a)
        {
            if (!AutoUpdate || InstalledTag.Length == 0 || a.Latest == null || a.Latest.Error != null || a.Latest.Tag == InstalledTag) return null;
            if (MinecraftRunning) return "마인크래프트가 켜져 있어 IRONSIGHT 업데이트를 미뤘습니다";
            try { await InstallAsync(a, Targets, (p, m) => { }, CancellationToken.None); return "IRONSIGHT 를 " + a.Latest.Tag + " 로 업데이트했습니다"; }
            catch (Exception ex) { Kit.Log("IRONSIGHT 자동 업데이트 실패: " + ex.Message); return "IRONSIGHT 자동 업데이트 실패: " + ex.Message; }
        }
    }
}
