// 새로 설치할 폴더: 설정에서 한 번 정해 두면 그 아래에 앱 이름의 폴더를 만들어 설치 (G:\앱 → G:\앱\Rewynd). 업데이트 · 재설치는 지금 있는 폴더 그대로
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NowKit;

namespace LauncherNow
{
    public static class InstallTo
    {
        /// <summary>정한 폴더. 비어 있으면 설치 프로그램의 기본 위치</summary>
        public static string Base { get => Kit.Get("install.dir", "") ?? ""; set => Kit.Set("install.dir", Clean(value)); }
        public static bool On => Base.Length > 0;
        /// <summary>폴더를 정했으면 묻지 않고 바로 설치. 켜면 앱마다 설치 창을 띄움 (폴더는 채워 둠)</summary>
        public static bool Ask { get => Kit.GetBool("install.ask", false); set => Kit.Set("install.ask", value); }
        public static bool Desktop { get => Kit.GetBool("install.desktop", true); set => Kit.Set("install.desktop", value); }

        public static string Clean(string dir)
        {
            dir = (dir ?? "").Trim().Trim('"').Trim().Replace('/', '\\'); if (dir.Length == 0) return "";
            dir = dir.TrimEnd('\\'); return dir.Length == 2 && dir[1] == ':' ? dir + "\\" : dir;
        }

        /// <summary>쓸 수 없는 까닭 (쓸 수 있으면 null). me = 나만 쓰는 설치 (관리자 권한 없이 만들 수 있어야 함)</summary>
        public static string Problem(string dir, bool me)
        {
            dir = Clean(dir);
            if (dir.Length < 3 || !char.IsLetter(dir[0]) || dir[1] != ':' || dir[2] != '\\') return "드라이브부터 적힌 폴더를 골라 주세요 (예: D:\\앱).";
            if (dir.IndexOfAny(new[] { '"', '<', '>', '|', '*', '?' }) >= 0 || dir.IndexOf(':', 2) >= 0 || dir.Split('\\').Any(x => x == "..")) return "폴더 이름에 쓸 수 없는 글자가 있습니다.";
            if (dir.Length > 150) return "폴더 경로가 너무 깁니다.";
            try
            {
                var d = new DriveInfo(dir.Substring(0, 1)); if (!d.IsReady) return "그 드라이브가 연결되어 있지 않습니다.";
                if (d.DriveType == DriveType.CDRom || d.DriveType == DriveType.Network) return "이 PC 의 디스크를 골라 주세요.";
            }
            catch (Exception) { return "그 드라이브가 연결되어 있지 않습니다."; }
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (Under(dir, win) || Under(dir, Path.GetTempPath())) return "Windows 폴더나 임시 폴더에는 설치할 수 없습니다.";
            if (me && new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData }.Any(x => Under(dir, Environment.GetFolderPath(x)))) return "이 폴더에는 '모든 사용자' 로만 설치할 수 있습니다.";
            if (me && !CanWrite(dir)) return "이 폴더에 쓸 권한이 없습니다. 다른 폴더를 고르거나 '모든 사용자' 로 설치하세요.";
            return null;
        }
        /// <summary>관리자 권한 없이 그 폴더(없으면 가장 가까운 위 폴더)에 폴더를 만들 수 있는가</summary>
        static bool CanWrite(string dir)
        {
            try
            {
                while (!Directory.Exists(dir)) { dir = Path.GetDirectoryName(dir); if (string.IsNullOrEmpty(dir)) return false; }
                string t = Path.Combine(dir, ".nowdock-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(t); Directory.Delete(t); return true;
            }
            catch (Exception) { return false; }
        }
        static bool Under(string p, string dir) => dir.Length > 0 && (p.TrimEnd('\\') + "\\").StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        /// <summary>그 앱이 들어갈 폴더. 같은 이름의 폴더에 이미 다른 것이 들어 있으면 (우리 설치 기록이 없으면) 섞지 않고 옆에 새로 만듦</summary>
        public static string For(string baseDir, string app)
        {
            string n = new string((app ?? "").Where(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) < 0).ToArray()).Trim(' ', '.'), dir = Path.Combine(Clean(baseDir), n);
            for (int i = 0; i < 20; i++)
            {
                string d = i == 0 ? dir : dir + (i == 1 ? " (NAMU.LABS)" : " (NAMU.LABS " + i + ")");
                if (Free(d)) return d;
            }
            return dir + " (" + DateTime.Now.ToString("yyyyMMddHHmmss") + ")";
        }
        static bool Free(string d)
        {
            try { return !Directory.Exists(d) && !File.Exists(d) || Directory.Exists(d) && (File.Exists(Path.Combine(d, "uninstall.dat")) || !Directory.EnumerateFileSystemEntries(d).Any()); }
            catch (Exception) { return false; }
        }

        /// <summary>새로 설치할 때 설치 프로그램에 줄 인자</summary>
        public static string Arg(string app) => " \"/D=" + For(Base, app) + "\"";

        /// <summary>이미 여러 앱을 넣어 둔 폴더 (둘 이상이 같은 폴더 아래에 있고 기본 위치가 아닐 때)</summary>
        public static string Guess(IEnumerable<string> installDirs)
        {
            string[] std = { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") };
            var up = new List<string>();
            foreach (var d in installDirs) try { string p = string.IsNullOrEmpty(d) ? null : Path.GetDirectoryName(d.TrimEnd('\\')); if (!string.IsNullOrEmpty(p) && !std.Any(s => Under(p, s)) && Problem(p, false) == null) up.Add(Clean(p)); } catch (Exception) { }
            return up.GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
        }
    }
}
