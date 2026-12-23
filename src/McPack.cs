// 마인크래프트 Java 팩(데이터팩 + 리소스팩이 든 세계) 설치 · 업데이트 · 실행 · 제거
//  쓰는 런처(공식 · Prism · MultiMC · CurseForge · Modrinth · ATLauncher · GDLauncher · 직접 고르기)와 인스턴스를 골라, saves 에 세계 하나를 넣는다.
//  리소스팩은 세계 안의 resourcepacks\resources.zip (1.x 는 resources.zip) 으로 → 그 세계를 열 때만 게임이 알아서 켠다 (다른 세계 · options.txt 는 건드리지 않음)
//  업데이트는 데이터팩과 리소스팩 파일만 바꾼다 → 세계 · 기록 · 설정은 그대로
//  카탈로그: install { type:"minecraft", asset:"^X-[\\d.]+-mc[\\d.]+-ko-world\\.zip$", prefix:"X", mc:["26.4","26.3"], langs:["ko","en"], world:"X" }
//  릴리스 파일: <prefix>-<버전>-mc<mc>-<언어>-world.zip · …-resourcepack.zip
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using NowKit;

namespace LauncherNow
{
    /// <summary>찾은 게임 폴더(인스턴스). Mc = 마인크래프트 버전 (모르면 null)</summary>
    public sealed class McDir { public string Name, Dir, Mc, Id; }
    /// <summary>설치한 자리 하나</summary>
    public sealed class McPlace { public string Launcher = "", Exe = "", Dir = "", Instance = "", World = "", Ver = "", Mc = "", Lang = ""; public string WorldDir => Path.Combine(Dir, "saves", World); }

    public static class McPack
    {
        public static readonly (string key, string name)[] Launchers = { ("official", "공식 마인크래프트 런처"), ("prism", "Prism Launcher"), ("multimc", "MultiMC"), ("curseforge", "CurseForge"), ("modrinth", "Modrinth App"), ("atlauncher", "ATLauncher"), ("gdlauncher", "GDLauncher"), ("custom", "직접 고르기 (다른 런처)") };
        const string StoreApp = @"shell:AppsFolder\Microsoft.4297127D64EC6_8wekyb3d8bbwe!Minecraft", Marker = "now-pack.json";
        /// <summary>시험할 때 다른 곳을 보게</summary>
        public static string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        // ── 카탈로그 ──
        public static string Prefix(AppEntry a) => MiniJson.Str(a.Raw, "install", "prefix") ?? a.Id;
        public static string WorldName(AppEntry a) => MiniJson.Str(a.Raw, "install", "world") ?? a.Id;
        static List<string> List(AppEntry a, string k) => (MiniJson.Arr(MiniJson.Get(a.Raw, "install", k)) ?? new List<object>()).OfType<string>().ToList();
        public static List<string> Versions(AppEntry a) => List(a, "mc");
        public static List<string> Langs(AppEntry a) => List(a, "langs");

        // ── 설치한 자리 (런처 설정에 기억) ──
        public static List<McPlace> Places(AppEntry a) => (MiniJson.Arr(Kit.GetRaw("mc." + a.Id)) ?? new List<object>()).Select(o => new McPlace { Launcher = MiniJson.Str(o, "launcher") ?? "", Exe = MiniJson.Str(o, "exe") ?? "", Dir = MiniJson.Str(o, "dir") ?? "", Instance = MiniJson.Str(o, "instance") ?? "", World = MiniJson.Str(o, "world") ?? "", Ver = MiniJson.Str(o, "ver") ?? "", Mc = MiniJson.Str(o, "mc") ?? "", Lang = MiniJson.Str(o, "lang") ?? "" })
            .Where(p => p.Dir.Length > 0 && p.World.Length > 0 && File.Exists(Path.Combine(p.WorldDir, "level.dat"))).ToList();   // 세계를 게임에서 지웠으면 설치 안 된 것
        static void Save(AppEntry a, IEnumerable<McPlace> l) => Kit.Set("mc." + a.Id, l.Select(p => (object)MiniJson.O("launcher", p.Launcher, "exe", p.Exe, "dir", p.Dir, "instance", p.Instance, "world", p.World, "ver", p.Ver, "mc", p.Mc, "lang", p.Lang)).ToList());

        public static void FillState(AppEntry a)
        {
            var l = Places(a); foreach (var p in l) FixPack(p); a.Installed = l.Count > 0; a.InstallDir = l.FirstOrDefault()?.WorldDir;
            a.InstalledVersion = l.Count == 0 ? null : l.Select(p => p.Ver).OrderBy(v => Updater.Parse(v) ?? new Version(0, 0)).First();   // 여러 곳이면 가장 옛것 기준으로 업데이트 알림
        }

        // ── 런처 · 인스턴스 찾기 ──
        static string Read(string f) { try { return File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8) : null; } catch { return null; } }
        static string McOf(string inst)
        {
            string s = Read(Path.Combine(inst, "mmc-pack.json"));
            if (s != null) foreach (var c in MiniJson.Arr(MiniJson.Get(MiniJson.Parse(s), "components")) ?? new List<object>()) if (MiniJson.Str(c, "uid") == "net.minecraft") return MiniJson.Str(c, "version");
            s = Read(Path.Combine(inst, "minecraftinstance.json")); if (s != null) { var j = MiniJson.Parse(s); return MiniJson.Str(j, "gameVersion") ?? MiniJson.Str(j, "baseModLoader", "minecraftVersion"); }
            s = Read(Path.Combine(inst, "instance.json")); if (s != null) { var j = MiniJson.Parse(s); return MiniJson.Str(j, "id") ?? MiniJson.Str(j, "game_configuration", "version", "release"); }
            return null;
        }
        static string Cfg(string file, string key) => Read(file)?.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)).Select(l => l.Substring(key.Length + 1).Trim('"')).FirstOrDefault();

        /// <summary>이 런처의 게임 폴더들. exe = 고른 런처 실행 파일 (포터블 Prism · MultiMC 는 그 옆에 인스턴스가 있음)</summary>
        public static List<McDir> Dirs(string key, string exe = null)
        {
            var r = new List<McDir>();
            void Inst(string root, params string[] subs)
            {
                try
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
                    foreach (var d in Directory.GetDirectories(root))
                    {
                        string g = subs.Length == 0 ? d : subs.Select(s => Path.Combine(d, s)).FirstOrDefault(Directory.Exists); if (g == null && subs.Length > 0 && (File.Exists(Path.Combine(d, "mmc-pack.json")))) g = Path.Combine(d, subs[0]);   // 한 번도 안 켠 인스턴스
                        if (g == null || Path.GetFileName(d).StartsWith(".") || Path.GetFileName(d).StartsWith("_") || r.Any(x => string.Equals(x.Dir, g, StringComparison.OrdinalIgnoreCase))) continue;
                        r.Add(new McDir { Id = Path.GetFileName(d), Name = Cfg(Path.Combine(d, "instance.cfg"), "name") ?? Path.GetFileName(d), Dir = g, Mc = McOf(d) });
                    }
                }
                catch { }
            }
            string Next(string rel) => string.IsNullOrEmpty(exe) ? null : Path.Combine(Path.GetDirectoryName(exe), rel);
            void Mmc(string data) { if (data == null || !Directory.Exists(data)) return; string id = new[] { "prismlauncher.cfg", "multimc.cfg", "polymc.cfg" }.Select(f => Cfg(Path.Combine(data, f), "InstanceDir")).FirstOrDefault(x => x != null) ?? "instances"; Inst(Path.IsPathRooted(id) ? id : Path.Combine(data, id), ".minecraft", "minecraft"); }
            switch (key)
            {
                case "official":
                    string mc = Path.Combine(Roaming, ".minecraft"); if (!Directory.Exists(mc)) break;
                    r.Add(new McDir { Id = "", Name = I18n.T("기본 게임 폴더"), Dir = mc });
                    try { if (MiniJson.Get(MiniJson.Parse(Read(Path.Combine(mc, "launcher_profiles.json")) ?? "{}"), "profiles") is object ps) foreach (var kv in MiniJson.Obj(ps)) if (MiniJson.Str(kv.Value, "gameDir") is string gd && Directory.Exists(gd) && !r.Any(x => string.Equals(x.Dir, gd, StringComparison.OrdinalIgnoreCase))) r.Add(new McDir { Id = kv.Key, Name = MiniJson.Str(kv.Value, "name") ?? kv.Key, Dir = gd, Mc = Regex.Match(MiniJson.Str(kv.Value, "lastVersionId") ?? "", @"^\d+\.\d+(\.\d+)?$").Value is string v && v.Length > 0 ? v : null }); } catch { }
                    break;
                case "prism": Mmc(Next("")); Mmc(Path.Combine(Roaming, "PrismLauncher")); break;
                case "multimc": Mmc(Next("")); foreach (var d in new[] { Path.Combine(Home, "MultiMC"), Path.Combine(Home, "Desktop", "MultiMC"), Path.Combine(Home, "Downloads", "MultiMC"), @"C:\MultiMC" }) Mmc(d); break;
                case "curseforge": Inst(Path.Combine(Home, "curseforge", "minecraft", "Instances")); break;
                case "modrinth": Inst(Path.Combine(Roaming, "ModrinthApp", "profiles")); Inst(Path.Combine(Roaming, "com.modrinth.theseus", "profiles")); break;
                case "atlauncher": Inst(Path.Combine(Roaming, "ATLauncher", "instances")); Inst(Next("instances")); break;
                case "gdlauncher": Inst(Path.Combine(Roaming, "gdlauncher_carbon", "data", "instances"), "instance"); Inst(Path.Combine(Roaming, "gdlauncher_next", "instances")); break;
            }
            foreach (var d in r) try { d.Dir = Path.GetFullPath(d.Dir); } catch { }   // 설정 파일의 '/' 를 Windows 표기로
            foreach (var g in r.GroupBy(d => d.Name).Where(g => g.Count() > 1).ToList()) foreach (var d in g) if (d.Id != d.Name) d.Name += " [" + d.Id + "]";   // 이름이 같은 인스턴스는 폴더 이름으로 구분
            return r;
        }

        /// <summary>직접 고른 폴더가 게임 폴더인지 보고 맞춤 (인스턴스 폴더를 골라도 안쪽 .minecraft 로)</summary>
        public static McDir FromFolder(string d)
        {
            foreach (var s in new[] { "", ".minecraft", "minecraft", "instance" }) { string g = s.Length == 0 ? d : Path.Combine(d, s); if (Directory.Exists(Path.Combine(g, "saves")) || File.Exists(Path.Combine(g, "options.txt"))) return new McDir { Id = Path.GetFileName(d), Name = Path.GetFileName(d), Dir = g, Mc = McOf(d) ?? McOf(Path.GetDirectoryName(d) ?? d) }; }
            return null;
        }

        /// <summary>런처 실행 파일 (설치 등록 → 흔한 자리). 못 찾으면 ""</summary>
        public static string FindExe(string key)
        {
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86); string[] name, at;
            switch (key)
            {
                case "official": name = new[] { "Minecraft Launcher" }; at = new[] { Path.Combine(pf86, "Minecraft Launcher", "MinecraftLauncher.exe") }; break;
                case "prism": name = new[] { "Prism Launcher" }; at = new[] { Path.Combine(Local, "Programs", "PrismLauncher", "prismlauncher.exe") }; break;
                case "multimc": name = new[] { "MultiMC" }; at = new[] { Path.Combine(Home, "MultiMC", "MultiMC.exe"), @"C:\MultiMC\MultiMC.exe" }; break;
                case "curseforge": name = new[] { "CurseForge" }; at = new[] { Path.Combine(Local, "Programs", "CurseForge Windows", "CurseForge.exe") }; break;
                case "modrinth": name = new[] { "Modrinth App" }; at = new[] { Path.Combine(Local, "Modrinth App", "Modrinth App.exe"), Path.Combine(Local, "Programs", "Modrinth App", "Modrinth App.exe") }; break;
                case "atlauncher": name = new[] { "ATLauncher" }; at = new[] { Path.Combine(Roaming, "ATLauncher", "ATLauncher.exe") }; break;
                case "gdlauncher": name = new[] { "GDLauncher" }; at = new[] { Path.Combine(Local, "Programs", "@gddesktop", "GDLauncher.exe") }; break;
                default: return "";
            }
            foreach (var f in at) if (File.Exists(f)) return f;
            foreach (var (h, v) in new[] { (RegistryHive.CurrentUser, RegistryView.Default), (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32) })
                try
                {
                    using (var b = RegistryKey.OpenBaseKey(h, v)) using (var u = b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                        if (u != null) foreach (var n in u.GetSubKeyNames()) using (var k = u.OpenSubKey(n))
                            if (k?.GetValue("DisplayName") is string dn && name.Any(x => dn.StartsWith(x, StringComparison.OrdinalIgnoreCase)) && k.GetValue("DisplayIcon") is string ic) { string e = Regex.Replace(ic, @",-?\d+$", "").Trim('"'); if (e.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(e) && Path.GetFileName(e).IndexOf("unins", StringComparison.OrdinalIgnoreCase) < 0) return e; }
                }
                catch { }
            return "";
        }

        // ── 설치 ──
        /// <summary>세계가 열려 있는지: 게임은 세계를 여는 동안 session.lock 을 잠가 둔다</summary>
        public static bool WorldOpen(string world) { string f = Path.Combine(world, "session.lock"); if (!File.Exists(f)) return false; try { using (var s = new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete)) { s.Lock(0, 8); s.Unlock(0, 8); } return false; } catch (IOException) { return true; } catch { return false; } }
        public static string SafeName(string s) { s = Regex.Replace(s ?? "", "[\\\\/:*?\"<>|\\x00-\\x1f]", "").Trim().TrimEnd('.'); return s.Length > 60 ? s.Substring(0, 60).Trim() : s; }

        static string Asset(AppEntry a, string mc, string lang, string part, out string url)
        {
            string name = Prefix(a) + "-" + a.Latest.VerText + "-mc" + mc + "-" + lang + "-" + part + ".zip"; url = a.Latest.Assets.FirstOrDefault(x => string.Equals(x.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
            if (url == null) throw new InvalidOperationException(I18n.F("릴리스에 {0} 파일이 없습니다.", name)); return name;
        }

        /// <summary>게임이 세계의 리소스팩을 읽는 자리. 1.x 는 세계 바로 아래, 26 판부터는 resourcepacks 안 (26.3 LevelResource 로 확인. 옛 자리는 읽지 않음)</summary>
        public static string PackPath(string mc) => (mc ?? "").StartsWith("1.") ? "resources.zip" : @"resourcepacks\resources.zip";
        /// <summary>세계 파일 안에 리소스팩이 이미 들어 있는지 (그러면 따로 받지 않음)</summary>
        public static bool HasPack(string worldZip, string mc) { string tail = "/" + PackPath(mc).Replace('\\', '/'); using (var z = ZipFile.OpenRead(worldZip)) return z.Entries.Any(e => e.FullName.EndsWith(tail) && e.FullName.IndexOf('/') == e.FullName.Length - tail.Length); }
        /// <summary>1.7.0 이 옛 자리에 넣은 리소스팩을 맞는 자리로 옮김 (LauncherNow 가 넣은 세계만, 열려 있으면 다음에)</summary>
        public static bool FixPack(McPlace p)
        {
            try
            {
                string was = Path.Combine(p.WorldDir, "resources.zip"), now = Path.Combine(p.WorldDir, PackPath(p.Mc)); if (was == now || !File.Exists(was) || File.Exists(now) || !File.Exists(Path.Combine(p.WorldDir, Marker)) || WorldOpen(p.WorldDir)) return false;
                Directory.CreateDirectory(Path.GetDirectoryName(now)); File.Move(was, now); Kit.Log("리소스팩 자리를 고침: " + now); return true;
            }
            catch (Exception ex) { Kit.Log("리소스팩 자리 고치기 실패: " + ex.Message); return false; }
        }

        /// <summary>받아서 넣기 (새로 · 업데이트). 이미 있는 세계면 팩 파일만 바꿈</summary>
        public static async Task InstallAsync(AppEntry a, McPlace p, Action<double, string> progress, CancellationToken ct)
        {
            if (a.Latest == null || a.Latest.Error != null) throw new InvalidOperationException("릴리스 정보를 아직 받지 못했습니다.");
            string dir = Path.Combine(Ops.DownDir, a.Id + "-" + a.Latest.VerText), wn = Asset(a, p.Mc, p.Lang, "world", out string wu);
            progress(0, "세계 받는 중…"); string w = await Updater.DownloadAsync(wu, Path.Combine(dir, wn), 0, new Progress<double>(x => progress(x * .45, null)), ct);
            string r = null; if (!HasPack(w, p.Mc)) { string rn = Asset(a, p.Mc, p.Lang, "resourcepack", out string ru); progress(.45, "리소스팩 받는 중…"); r = await Updater.DownloadAsync(ru, Path.Combine(dir, rn), 0, new Progress<double>(x => progress(.45 + x * .45, null)), ct); }
            progress(.9, "마인크래프트에 넣는 중…"); await Task.Run(() => Put(a, p, w, r, a.Latest.VerText)); try { Directory.Delete(dir, true); } catch { }
        }

        /// <summary>받은 두 파일을 자리에 넣고 기억. 새 세계는 임시 폴더에 다 만든 뒤 이름을 바꿔 넣음 (도중에 실패해도 반쯤 된 세계가 남지 않게)</summary>
        public static void Put(AppEntry a, McPlace p, string worldZip, string resZip, string ver)
        {
            if (!Directory.Exists(p.Dir)) { if (!Directory.Exists(Path.GetDirectoryName(p.Dir))) throw new IOException(I18n.F("게임 폴더가 없습니다: {0}", p.Dir)); Directory.CreateDirectory(p.Dir); }
            string dst = p.WorldDir; bool mine = File.Exists(Path.Combine(dst, Marker));
            if (Directory.Exists(dst) && !mine) throw new IOException(I18n.F("같은 이름의 세계가 이미 있습니다: {0}. 다른 이름으로 설치해 주세요.", p.World));
            if (mine && WorldOpen(dst)) throw new IOException(I18n.F("{0} 세계가 열려 있습니다. 게임에서 나온 뒤 다시 해 주세요.", p.World));
            string tmp = Path.Combine(p.Dir, "saves", ".now-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(tmp);
            try
            {
                using (var z = ZipFile.OpenRead(worldZip))
                {
                    var lv = z.Entries.FirstOrDefault(e => e.FullName.EndsWith("/level.dat") && e.FullName.Count(c => c == '/') == 1) ?? throw new InvalidDataException("받은 파일에 세계가 없습니다."); string root = lv.FullName.Substring(0, lv.FullName.Length - "level.dat".Length), full = Path.GetFullPath(tmp) + "\\";
                    foreach (var e in z.Entries.Where(e => e.FullName.StartsWith(root) && !e.FullName.EndsWith("/")))
                    {
                        string to = Path.GetFullPath(Path.Combine(tmp, e.FullName.Substring(root.Length).Replace('/', '\\'))); if (!to.StartsWith(full, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("올바르지 않은 압축 파일입니다."); Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to);
                    }
                }
                var packs = Directory.Exists(Path.Combine(tmp, "datapacks")) ? Directory.GetFiles(Path.Combine(tmp, "datapacks"), "*.zip") : new string[0]; if (packs.Length == 0) throw new InvalidDataException("받은 파일에 데이터팩이 없습니다.");
                string rp = PackPath(p.Mc), rpTmp = Path.Combine(tmp, rp); if (resZip != null) { Directory.CreateDirectory(Path.GetDirectoryName(rpTmp)); File.Copy(resZip, rpTmp, true); }
                bool good = false; if (File.Exists(rpTmp)) using (var z = ZipFile.OpenRead(rpTmp)) good = z.GetEntry("pack.mcmeta") != null; if (!good) throw new InvalidDataException("받은 리소스팩이 올바르지 않습니다.");
                File.WriteAllText(Path.Combine(tmp, Marker), MiniJson.Write(MiniJson.O("id", a.Id, "ver", ver, "mc", p.Mc, "lang", p.Lang, "packs", packs.Select(x => (object)Path.GetFileName(x)).ToList())), new UTF8Encoding(false));
                if (!mine) Directory.Move(tmp, dst);
                else
                {
                    // 업데이트: 옛 팩 파일을 옆으로 치우고 새 것을 넣음. 하나라도 실패하면 되돌림
                    var old = (MiniJson.Arr(MiniJson.Get(MiniJson.Parse(Read(Path.Combine(dst, Marker)) ?? "{}"), "packs")) ?? new List<object>()).OfType<string>().Select(x => @"datapacks\" + Path.GetFileName(x)).Concat(new[] { "resources.zip" }); var add = packs.Select(x => @"datapacks\" + Path.GetFileName(x)).Concat(new[] { rp, Marker }).ToList();
                    var moved = new List<string>(); var put = new List<string>(); Directory.CreateDirectory(Path.Combine(dst, "datapacks")); Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dst, rp)));
                    try
                    {
                        foreach (var f in old.Concat(add).Distinct(StringComparer.OrdinalIgnoreCase)) { string x = Path.Combine(dst, f); if (!File.Exists(x)) continue; if (File.Exists(x + ".old")) File.Delete(x + ".old"); File.Move(x, x + ".old"); moved.Add(x); }
                        foreach (var f in add) { File.Move(Path.Combine(tmp, f), Path.Combine(dst, f)); put.Add(Path.Combine(dst, f)); }
                    }
                    catch { foreach (var f in put) try { File.Delete(f); } catch { } foreach (var f in moved) try { File.Move(f + ".old", f); } catch { } throw; }
                    foreach (var f in moved) try { File.Delete(f + ".old"); } catch { }
                }
            }
            finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
            p.Ver = ver; var l = Places(a).Where(x => !string.Equals(x.WorldDir, dst, StringComparison.OrdinalIgnoreCase)).ToList(); l.Insert(0, p); Save(a, l); Kit.Log(a.Id + " " + ver + " 설치: " + dst + " (" + p.Launcher + ", mc " + p.Mc + ", " + p.Lang + ")");
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileOp { public IntPtr hwnd; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr map; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref FileOp f);
        /// <summary>제거: 세계 폴더를 휴지통으로 (기록까지 되살릴 수 있게)</summary>
        public static void Remove(AppEntry a, McPlace p)
        {
            if (!File.Exists(Path.Combine(p.WorldDir, Marker))) throw new IOException("LauncherNow 가 넣은 세계가 아니라서 지우지 않았습니다.");
            if (WorldOpen(p.WorldDir)) throw new IOException(I18n.F("{0} 세계가 열려 있습니다. 게임에서 나온 뒤 다시 해 주세요.", p.World));
            var op = new FileOp { func = 3, from = p.WorldDir + "\0", flags = 0x40 | 0x10 | 0x4 | 0x400 }; int r = SHFileOperation(ref op); if (r != 0 || Directory.Exists(p.WorldDir)) throw new IOException(I18n.F("세계를 휴지통으로 보내지 못했습니다 (코드 {0}).", r));
            Save(a, Places(a).Where(x => !string.Equals(x.WorldDir, p.WorldDir, StringComparison.OrdinalIgnoreCase))); Kit.Log(a.Id + " 제거: " + p.WorldDir);
        }

        // ── 실행 ──
        /// <summary>실행할 명령 (파일, 인자). Prism 은 그 인스턴스 · 세계로 바로, 나머지는 런처를 염</summary>
        public static (string file, string args) Command(McPlace p)
        {
            string exe = p.Exe.Length > 0 && File.Exists(p.Exe) ? p.Exe : FindExe(p.Launcher);
            if (exe.Length == 0) return p.Launcher == "official" ? (StoreApp, "") : (null, null);
            if (p.Launcher == "prism" && p.Instance.Length > 0) return (exe, "-l " + Kit.Quote(p.Instance) + " -w " + Kit.Quote(p.World));
            if (p.Launcher == "multimc" && p.Instance.Length > 0) return (exe, "-l " + Kit.Quote(p.Instance));
            return (exe, "");
        }
        /// <summary>실행. 문제가 있으면 설명</summary>
        public static string Play(AppEntry a)
        {
            var p = Places(a).FirstOrDefault(); if (p == null) return I18n.T("설치된 세계를 찾지 못했습니다."); var (f, args) = Command(p); if (f == null) return I18n.T("마인크래프트 런처를 찾지 못했습니다. '관리 › 설치 위치 · 런처 바꾸기'에서 런처를 골라 주세요.");
            try { Process.Start(new ProcessStartInfo(f, args) { UseShellExecute = true, WorkingDirectory = File.Exists(f) ? Path.GetDirectoryName(f) : "" }); return null; } catch (Exception ex) { return ex.Message; }
        }
        public static string LauncherName(string key) => I18n.T(Launchers.FirstOrDefault(x => x.key == key).name ?? key);
        /// <summary>이미 설치한 자리의 런처 실행 파일만 바꿈</summary>
        public static void SetExe(AppEntry a, McPlace p, string exe) { var l = Places(a); foreach (var x in l) if (string.Equals(x.WorldDir, p.WorldDir, StringComparison.OrdinalIgnoreCase)) x.Exe = exe; Save(a, l); }
    }
}
