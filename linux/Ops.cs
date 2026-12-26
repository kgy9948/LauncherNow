// 설치 · 업데이트 · 제거 · 실행. 모두 내 계정 폴더에만 하므로 관리자 권한을 묻지 않음.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    public static partial class Ops
    {
        public static bool DefaultAllUsers => false;
        static string DownDir => Path.Combine(Kit.CacheDir, "download");

        /// <summary>최신 릴리스로 설치 또는 업데이트</summary>
        /// <param name="again">다시 설치: 지금 버전 그대로 (정식보다 앞선 베타를 쓰는데 옛 정식으로 되돌리면 안 됨)</param>
        public static Task InstallAsync(AppEntry a, Action<double, string> p, CancellationToken ct, bool again)
        {
            if (!again || a.InstalledVer == null || a.Latest?.Ver == null || a.Latest.Ver >= a.InstalledVer) return InstallAsync(a, p, ct); var r = Catalog.Exact(a) ?? throw new IOException(I18n.F("지금 버전 v{0} 의 설치 파일을 찾지 못했습니다. 새 버전이 나오면 업데이트하세요.", a.InstalledVersion)); return InstallAsync(a, r, r.Match(a.AssetPattern), p, ct);
        }
        public static Task InstallAsync(AppEntry a, Action<double, string> p, CancellationToken ct) => InstallAsync(a, a.Latest, a.LatestAssetName ?? throw new InvalidOperationException(I18n.F("{0}: 받을 수 있는 리눅스 릴리스가 없습니다", a.Name)), p, ct);
        /// <summary>정해진 릴리스로 설치 (버전 고르기)</summary>
        public static async Task InstallAsync(AppEntry a, ReleaseInfo r, string asset, Action<double, string> p, CancellationToken ct)
        {
            var i = LinuxApps.Of(a); string url = r.UrlOf(asset), tmp = Path.Combine(DownDir, Path.GetFileName(asset)); p(0, I18n.F("{0} v{1} 받는 중…", a.Name, r.VerText)); r.Info.TryGetValue(asset, out var info); string sha = await Updater.ShaAsync(r, asset).ConfigureAwait(false);
            void At(double x) => p(x * 0.92, I18n.F("{0} v{1} 받는 중… {2}%", a.Name, r.VerText, (int)(x * 100)));
            if (Edition.Get == null || !await Edition.Get(a, url, tmp, info.size, At, ct).ConfigureAwait(false)) await Updater.DownloadAsync(url, tmp, info.size, new Cli.Direct(At), ct, sha).ConfigureAwait(false);
            else if (sha != null && await Updater.HashAsync(tmp, ct).ConfigureAwait(false) != sha) { File.Delete(tmp); throw new IOException(I18n.T("받은 파일의 SHA-256 이 다릅니다. 다시 받아 주세요")); }
            ct.ThrowIfCancellationRequested(); p(0.93, I18n.F("{0} 설치하는 중…", a.Name)); await Task.Run(() => { Edition.BeforeChange(new List<AppEntry> { a }, a.Installed ? "update" : "install", (x, m) => { }); Put(a, tmp, r.VerText, sha); }, CancellationToken.None).ConfigureAwait(false); try { File.Delete(tmp); } catch (IOException) { }
            LinuxApps.Fill(a); Kit.Log((a.Installed ? "설치함 " : "설치 확인 안 됨 ") + a.Name + " " + r.VerText);
        }

        /// <summary>받은 AppImage 를 제자리에 두고 메뉴 · 명령을 등록. 도중에 실패해도 옛 판은 그대로</summary>
        static void Put(AppEntry a, string file, string ver, string sha)
        {
            if (!Updater.IsAppImage(file)) throw new IOException(I18n.T("받은 파일이 이 시스템에서 도는 AppImage 가 아닙니다")); string dir = LinuxApps.DirOf(a), to = LinuxApps.FileOf(a); Directory.CreateDirectory(dir); Updater.ReplaceAppImage(to, file); LinuxApps.WriteRecord(a, ver, sha);
            try { Register(a); } catch (Exception ex) { Kit.Log("메뉴 등록 실패 " + a.Name + ": " + ex); }
        }

        /// <summary>앱 메뉴 · 아이콘 · 파일 종류 · 터미널 명령. AppImage 안의 .desktop 과 아이콘을 꺼내 그대로 씀</summary>
        public static void Register(AppEntry a)
        {
            var i = LinuxApps.Of(a); string file = LinuxApps.FileOf(a), tmp = Path.Combine(Kit.CacheDir, "x-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(tmp); var e = new DesktopEntry { Id = i.Cmd, Name = a.Name, Comment = string.IsNullOrEmpty(a.DescEn) ? a.Desc : a.DescEn, CommentKo = a.Desc, Exec = file, ExtractAndRun = !DesktopEntry.FuseOk }; byte[] png = Catalog.IconPng(a);
            try
            {
                foreach (var what in new[] { "*.desktop", "*.png", "usr/share/mime/packages/*.xml" }) { var psi = Kit.Psi(file, new[] { "--appimage-extract", what }); psi.WorkingDirectory = tmp; psi.RedirectStandardOutput = psi.RedirectStandardError = true; using var x = Process.Start(psi); x.OutputDataReceived += (s, v) => { }; x.ErrorDataReceived += (s, v) => { }; x.BeginOutputReadLine(); x.BeginErrorReadLine(); if (!x.WaitForExit(60000)) x.Kill(true); }
                string root = new[] { "squashfs-root", "AppDir" }.Select(n => Path.Combine(tmp, n)).FirstOrDefault(Directory.Exists);
                if (root != null)
                {
                    var d = Directory.GetFiles(root, "*.desktop").FirstOrDefault(); if (d != null)
                    {
                        string sec = ""; foreach (var raw in File.ReadLines(d)) { var l = raw.Trim(); if (l.StartsWith('[')) { sec = l; continue; } int q = l.IndexOf('='); if (q < 0) continue; string k = l.Substring(0, q), v = l.Substring(q + 1).Trim();
                            if (System.Text.RegularExpressions.Regex.Match(sec, @"^\[Desktop Action ([A-Za-z0-9-]+)\]$") is { Success: true } m) { string id = m.Groups[1].Value; int n = e.Actions.FindIndex(y => y.id == id); if (n < 0) { e.Actions.Add((id, id, null, "")); n = e.Actions.Count - 1; } var t = e.Actions[n]; if (k == "Name") t.name = v; else if (k == "Name[ko]") t.ko = v; else if (k == "Exec") { int s0 = v.IndexOf(' '); t.args = s0 < 0 ? "" : v.Substring(s0 + 1); } e.Actions[n] = t; continue; }
                            if (sec == "[Desktop Entry]") switch (k) { case "Comment": e.Comment = v; break; case "Comment[ko]": e.CommentKo = v; break; case "Categories": e.Categories = v; break; case "MimeType": e.Mime = v; break; case "Keywords": e.Keywords = v; break; case "Keywords[ko]": e.KeywordsKo = v; break; case "StartupWMClass": e.WmClass = v; break; case "Exec": int sp = v.IndexOf(' '); e.Args = sp < 0 ? "" : v.Substring(sp + 1); break; } }
                    }
                    var pic = Directory.GetFiles(root, "*.png").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault(); if (pic != null) png = File.ReadAllBytes(pic); string mime = Path.Combine(root, "usr/share/mime/packages");
                    if (Directory.Exists(mime)) { string md = Path.Combine(Kit.DataHome, "mime/packages"); Directory.CreateDirectory(md); foreach (var x in Directory.GetFiles(mime, "*.xml")) File.Copy(x, Path.Combine(md, i.Cmd + ".xml"), true); if (Kit.Which("update-mime-database") is { } um) Kit.Run(um, new[] { Path.Combine(Kit.DataHome, "mime") }, out _, 30000); }
                }
            }
            finally { try { Directory.Delete(tmp, true); } catch (IOException) { } }
            e.Install(png); string link = Path.Combine(Kit.BinHome, i.Cmd); DesktopEntry.Command(link, file);
        }

        /// <summary>제거. data 면 설정 · 기록까지. 지우지 못한 것을 돌려줌</summary>
        public static List<string> Remove(AppEntry a, bool data)
        {
            var i = LinuxApps.Of(a); var bad = new List<string>(); void Try(string what, Action act) { try { act(); } catch (Exception ex) { bad.Add(what + ": " + ex.Message); } }
            if (i.Source == "system") return new List<string> { I18n.F("시스템 꾸러미로 설치한 앱이라 터미널에서 지워야 합니다: {0}", SystemRemove(i.Cmd)) };
            if (i.Source == "now") Try(a.Name, () => { string d = LinuxApps.DirOf(a); foreach (var f in new[] { LinuxApps.FileOf(a), Path.Combine(d, "app.json") }) File.Delete(f); if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); });
            if (i.Source == "tar") Try(a.Name, () => Directory.Delete(Path.Combine(Kit.Home, ".local/lib", i.Cmd), true));
            string link = Path.Combine(Kit.BinHome, i.Cmd), mx = Path.Combine(Kit.DataHome, "mime/packages", i.Cmd + ".xml"), auto = Path.Combine(Kit.ConfigHome, "autostart", i.Cmd + ".desktop");
            Try(i.Cmd, () => { if (DesktopEntry.OurCommand(link)) File.Delete(link); }); Try(".desktop", () => { if (i.Source == "tar") File.Delete(DesktopEntry.PathOf(i.Cmd)); DesktopEntry.Remove(i.Cmd); }); Try("autostart", () => { if (File.Exists(auto)) File.Delete(auto); });
            Try("mime", () => { if (!File.Exists(mx)) return; File.Delete(mx); if (Kit.Which("update-mime-database") is { } um) Kit.Run(um, new[] { Path.Combine(Kit.DataHome, "mime") }, out _, 30000); }); if (data) foreach (var d in i.DataDirs) if (Directory.Exists(d)) Try(d, () => Directory.Delete(d, true));
            LinuxApps.Fill(a); Kit.Log("제거 " + a.Name + (data ? " (설정까지)" : "") + " → " + (bad.Count == 0 ? "됨" : string.Join(" | ", bad))); return bad;
        }
        public static string SystemRemove(string cmd) => Kit.Which("apt-get") != null ? "sudo apt-get remove " + cmd : Kit.Which("dnf") != null ? "sudo dnf remove " + cmd : Kit.Which("pacman") != null ? "sudo pacman -R " + cmd : Kit.Which("zypper") != null ? "sudo zypper remove " + cmd : "sudo rpm -e " + cmd;

        public static bool Open(AppEntry a, params string[] args)
        {
            var i = LinuxApps.Of(a); if (i.File == null) return false; bool x = i.Source == "now" && !DesktopEntry.FuseOk; return x ? Kit.Spawn("/usr/bin/env", new[] { "APPIMAGE_EXTRACT_AND_RUN=1", i.File }.Concat(args).ToArray()) : Kit.Spawn(i.File, args);
        }

        // ── 기록 ──
        /// <summary>최근 것부터: 시간 · 앱 · 작업 · 버전 · 결과</summary>
        public static List<string[]> ReadHistory() { try { return File.Exists(HistPath) ? File.ReadLines(HistPath).Reverse().Take(2000).Select(l => l.Split('\t')).Where(c => c.Length >= 5).ToList() : new(); } catch (IOException) { return new(); } }
        public static string HistPath => Path.Combine(Kit.StateDir, "history.txt");
        public static void History(string op, AppEntry a, string ver, string err) { try { File.AppendAllText(HistPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\t" + a.Name + "\t" + op + "\t" + ver + "\t" + (err == null ? "성공" : "실패 · " + err.Replace('\n', ' ').Replace('\t', ' ')) + "\n", new UTF8Encoding(false)); } catch (IOException) { } }

        /// <summary>런처 자신(AppImage)을 NowApps 로 옮겨 설치하고 메뉴에 등록. 옮긴 새 경로를 돌려줌 (이미 거기면 null)</summary>
        public static string InstallSelf()
        {
            string me = Kit.AppImage; if (me == null) return null; string to = SelfFile, dir = Path.GetDirectoryName(to); if (Path.GetFullPath(me) == to) return null; Directory.CreateDirectory(dir); Updater.ReplaceAppImage(to, me);
            SelfMenu.Add(); foreach (var f in new[] { DesktopEntry.PathOf(Kit.Meta.Cmd) }) File.WriteAllText(f, File.ReadAllText(f).Replace(DesktopEntry.ExecQuote(me), DesktopEntry.ExecQuote(to))); string link = Path.Combine(Kit.BinHome, Kit.Meta.Cmd); DesktopEntry.Command(link, to); return to;
        }
        /// <summary>런처가 설치되는 자리</summary>
        static string SelfFile => Path.Combine(LinuxApps.Root, Kit.Meta.Name, Kit.Meta.Name + ".AppImage");
        /// <summary>받은 파일로 켰는데 설치된 런처가 이것보다 옛것이면 그 버전 (아니면 null)</summary>
        public static string OlderSelf() { if (SelfInstalled || !File.Exists(SelfFile)) return null; bool x = !DesktopEntry.FuseOk; if (Kit.Run(x ? "env" : SelfFile, x ? new[] { "APPIMAGE_EXTRACT_AND_RUN=1", SelfFile, "version", "--json" } : new[] { "version", "--json" }, out string o, 20000) != 0) return null; try { string v = MiniJson.Str(MiniJson.Parse(o.Substring(Math.Max(0, o.IndexOf('{')))), "version"); return Updater.Parse(v) is { } old && old < Updater.Current ? v : null; } catch (FormatException) { return null; } }
        /// <summary>런처 자신 지우기: 프로그램 · 메뉴 · 명령 · 자동 실행, data 면 설정 · 기록까지. 하지 못한 것을 돌려줌. 앱은 곧 끝낼 것</summary>
        public static List<string> RemoveSelf(bool data)
        {
            var bad = new List<string>(); void Try(string what, Action act) { try { act(); } catch (Exception ex) { bad.Add(what + ": " + ex.Message); } } void Drop(string d) => Try(d, () => { if (Directory.Exists(d)) Directory.Delete(d, true); });
            var pk = Kit.Package; string lib = Path.Combine(Kit.Home, ".local/lib", Kit.Meta.Cmd); bool tar = pk == PackageKind.Tar && Path.GetFullPath(Kit.ExeDir).TrimEnd('/') == lib;   // 프로그램 폴더는 맨 나중에: 지운 뒤에는 이 앱도 제 파일을 더 읽지 못함
            if (pk is PackageKind.Deb or PackageKind.Rpm or PackageKind.Pacman) bad.Add(I18n.F("시스템 꾸러미로 설치한 앱이라 터미널에서 지워야 합니다: {0}", SystemRemove(Kit.Meta.Cmd)));
            else if (tar) { foreach (var f in new[] { DesktopEntry.PathOf(Kit.Meta.Cmd), Path.Combine(Kit.BinHome, Kit.Meta.Cmd) }) Try(f, () => File.Delete(f)); foreach (var s in new[] { "16x16", "24x24", "32x32", "48x48", "64x64", "128x128", "256x256", "512x512", "scalable" }) Try(s, () => { string f = Path.Combine(Kit.DataHome, "icons/hicolor", s, "apps", Kit.Meta.Cmd + (s == "scalable" ? ".svg" : ".png")); if (File.Exists(f)) File.Delete(f); }); }
            Try("autostart", () => Autostart.Set(false)); if (pk is PackageKind.AppImage or PackageKind.Dev) Try("menu", SelfMenu.Remove); Drop(Path.GetDirectoryName(SelfFile)); Try(LinuxApps.Root, () => { if (Directory.Exists(LinuxApps.Root) && !Directory.EnumerateFileSystemEntries(LinuxApps.Root).Any()) Directory.Delete(LinuxApps.Root); });
            if (!SelfInstalled && File.Exists(Kit.AppImage)) bad.Add(I18n.F("받은 파일은 직접 지우세요: {0}", Kit.AppImage)); if (data) foreach (var d in new[] { Kit.DataDir, Path.Combine(Kit.DataHome, Kit.Meta.Name), Kit.CacheDir, Kit.StateDir }) Drop(d); if (tar) Drop(lib); return bad;
        }
        public static bool SelfInstalled => Kit.AppImage == null || Path.GetFullPath(Kit.AppImage).StartsWith(LinuxApps.Root + "/", StringComparison.Ordinal);
    }
}
