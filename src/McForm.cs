// 마인크래프트 팩: 설치 창(런처 · 인스턴스 · 버전 · 언어 고르기), 관리 메뉴, 업데이트 · 제거
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    public sealed partial class MainForm
    {
        /// <summary>설치 · 업데이트 · 재설치 · 제거 요청을 마인크래프트 팩 방식으로</summary>
        async Task McDo(AppEntry a, string op)
        {
            var places = McPack.Places(a); if (op == "install" || places.Count == 0) { if (op != "uninstall") McInstall(a); await Task.CompletedTask; return; }
            var errors = new List<string>(); bool ok;
            if (op == "uninstall")
            {
                if (places.Count > 1) { int i = Dialogs.Pick(this, I18n.F("{0} 을(를) 어디에서 제거할까요?", a.Name), places.Select(PlaceText).ToList(), 0); if (i < 0) return; places = new List<McPlace> { places[i] }; }
                ok = true; foreach (var p in places) try { McPack.Remove(a, p); } catch (Exception ex) { errors.Add(ex.GetBaseException().Message); }
            }
            else ok = Dialogs.Progress(this, op == "update" ? "업데이트" : "재설치", async (pr, ct) => { int n = 0; foreach (var p in places) { int k = n++; try { await McPack.InstallAsync(a, p, (x, m) => pr((k + x) / places.Count, m), ct); } catch (OperationCanceledException) { throw; } catch (Exception ex) { errors.Add(PlaceText(p) + ": " + ex.GetBaseException().Message); } } });
            if (ok) History(op, new List<AppEntry> { a }, errors); Catalog.RefreshInstalled(); OnCatalog();
            if (errors.Count > 0) Dialogs.Error(this, string.Join("\n", errors)); else if (ok) Banner(I18n.F(op == "uninstall" ? "{0} 세계를 휴지통으로 보냈습니다." : "{0} 을(를) v{1} 로 바꿨습니다. 세계와 기록은 그대로입니다.", a.Name, a.InstalledVersion ?? ""), ("닫기", () => Banner(null), false));
        }

        static string PlaceText(McPlace p) => McPack.LauncherName(p.Launcher) + (p.Instance.Length > 0 ? " · " + p.Instance : "") + " · " + p.World + " (" + p.Mc + ")";
        static string LangName(string l) => l == "ko" ? "한국어" : l == "en" ? "English" : l;

        /// <summary>설치 창</summary>
        void McInstall(AppEntry a)
        {
            var vers = McPack.Versions(a); var langs = McPack.Langs(a); var had = McPack.Places(a).FirstOrDefault(); McPlace result = null;
            TCombo lk = null, dir = null, mc = null, lang = null; TInput world = null; Label exeText = null, note = null; string exe = ""; List<McDir> dirs = new List<McDir>(); McDir custom = null; string customExe = Kit.Get("mc.exe.custom", "");
            string cd = Kit.Get("mc.dir.custom", ""); if (cd.Length > 0) custom = McPack.FromFolder(cd);
            bool Fits(McDir d) => d.Mc == null || vers.Contains(d.Mc);
            string Key() => McPack.Launchers[Math.Max(0, lk.SelectedIndex)].key;
            void Dirs()
            {
                string k = Key(); exe = k == "custom" ? customExe : Kit.Get("mc.exe." + k, ""); if (exe.Length == 0 || !File.Exists(exe)) exe = McPack.FindExe(k);
                dirs = (k == "custom" ? (custom == null ? new List<McDir>() : new List<McDir> { custom }) : McPack.Dirs(k, exe)).OrderByDescending(Fits).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); if (custom != null && k != "custom" && !dirs.Any(d => string.Equals(d.Dir, custom.Dir, StringComparison.OrdinalIgnoreCase))) dirs.Add(custom);
                dir.SetItems(dirs.Count == 0 ? new object[] { I18n.T("찾지 못했습니다. 오른쪽에서 직접 골라 주세요.") } : dirs.Select(d => (object)(d.Name + (d.Mc != null ? "  ·  " + d.Mc : "") + (Fits(d) ? "" : "  ·  " + I18n.T("버전이 맞지 않음")))).ToArray(), Math.Max(0, had == null ? 0 : dirs.FindIndex(d => string.Equals(d.Dir, had.Dir, StringComparison.OrdinalIgnoreCase)))); Pick();
            }
            void Pick()
            {
                var d = dir.SelectedIndex >= 0 && dir.SelectedIndex < dirs.Count ? dirs[dir.SelectedIndex] : null; if (d?.Mc != null && vers.Contains(d.Mc)) mc.SelectedIndex = vers.IndexOf(d.Mc); mc.Enabled = d == null || d.Mc == null;
                exeText.Text = exe.Length > 0 ? exe : Key() == "official" ? I18n.T("Microsoft Store 판 마인크래프트 런처") : I18n.T("런처 실행 파일을 찾지 못했습니다 (설치는 되고, '실행'만 안 됩니다)");
                note.ForeColor = d != null && !Fits(d) ? T.Cur.Warn : T.Cur.SubText;
                note.Text = d == null ? "" : !Fits(d) ? I18n.F("이 인스턴스는 마인크래프트 {0} 입니다. {1} 은(는) {2} 에서만 됩니다. 런처에서 그 버전의 인스턴스를 새로 만들어 골라 주세요.", d.Mc, a.Name, string.Join(" · ", vers)) : Path.Combine(d.Dir, "saves") + (d.Mc == null ? "\n" + I18n.T("이 폴더의 마인크래프트 버전을 알 수 없습니다. 실제로 켤 버전을 골라 주세요.") : "");
            }
            int r = Dialogs.Custom(this, a.Name + " " + I18n.T("설치"), I18n.F("{0} 은(는) 마인크래프트 Java 용 세계입니다. 쓰는 런처와 넣을 곳을 고르면 싱글플레이 목록에 세계가 생기고, 리소스팩은 그 세계에서만 저절로 켜집니다.", a.Name), new[] { "설치", "취소" }, b =>
            {
                Control Line(string s, params Control[] c) { var l = L.Text(s, true, 130); l.MinimumSize = new Size(T.Dpi(120), 0); l.Margin = new Padding(0, T.Dpi(8), 0, 0); var row = L.Row(new Control[] { l }.Concat(c).ToArray()); row.Margin = new Padding(0, T.Dpi(4), 0, T.Dpi(2)); b.Body.Controls.Add(row); return row; }
                lk = new TCombo(300, McPack.Launchers.Select(x => (object)I18n.T(x.name)).ToArray()); dir = new TCombo(300); mc = new TCombo(120, vers.Cast<object>().ToArray()); lang = new TCombo(120, langs.Select(x => (object)LangName(x)).ToArray()); world = new TInput(300); world.Box.Text = had?.World ?? McPack.WorldName(a); exeText = L.Text("", true, 300); exeText.Margin = new Padding(0, T.Dpi(8), T.Dpi(6), 0); note = L.Text("", true, 520);
                var pickDir = new TButton("폴더 고르기…", BtnKind.Normal); var pickExe = new TButton("런처 고르기…", BtnKind.Normal);
                Line("런처", lk); Line("넣을 곳", dir, pickDir); b.Body.Controls.Add(note); Line("마인크래프트", mc); Line("언어", lang); Line("세계 이름", world); Line("런처 실행 파일", exeText, pickExe);
                pickDir.Click += (s, e) => { using (var d = new FolderBrowserDialog { Description = I18n.T("게임 폴더나 인스턴스 폴더를 골라 주세요 (saves 가 있는 폴더)") }) if (d.ShowDialog(b) == DialogResult.OK) { var x = McPack.FromFolder(d.SelectedPath); if (x == null) { Dialogs.Error(b, I18n.T("마인크래프트 게임 폴더가 아닙니다. saves 나 options.txt 가 있는 폴더를 골라 주세요. 새 인스턴스라면 한 번 켰다 끈 뒤에 골라 주세요.")); return; } custom = x; Kit.Set("mc.dir.custom", x.Dir); Dirs(); dir.SelectedIndex = Math.Max(0, dirs.FindIndex(y => y.Dir == x.Dir)); } };
                pickExe.Click += (s, e) => { using (var d = new OpenFileDialog { Filter = I18n.T("런처") + " (*.exe)|*.exe", FileName = exe }) if (d.ShowDialog(b) == DialogResult.OK) { Kit.Set("mc.exe." + Key(), d.FileName); if (Key() == "custom") customExe = d.FileName; int keep = dir.SelectedIndex; Dirs(); if (keep < dirs.Count) dir.SelectedIndex = keep; } };
                lk.SelectedIndexChanged += (s, e) => Dirs(); dir.SelectedIndexChanged += (s, e) => Pick();
                int ui = langs.IndexOf(had?.Lang ?? (I18n.En ? "en" : "ko")); lang.SelectedIndex = Math.Max(0, ui);
                // 처음: 지난번 런처 → 맞는 인스턴스가 있는 런처 → 공식
                string first = had?.Launcher ?? Kit.Get("mc.launcher", ""); int fi = Array.FindIndex(McPack.Launchers, x => x.key == first); if (fi < 0) fi = Array.FindIndex(McPack.Launchers, x => McPack.Dirs(x.key, McPack.FindExe(x.key)).Any(d => d.Mc != null && vers.Contains(d.Mc))); lk.SelectedIndex = Math.Max(0, fi); Dirs();
            }, 620);
            if (r != 0) return; var sel = dir.SelectedIndex >= 0 && dir.SelectedIndex < dirs.Count ? dirs[dir.SelectedIndex] : null; string name = McPack.SafeName(world.Box.Text);
            if (sel == null) { Dialogs.Info(this, "넣을 게임 폴더를 골라 주세요."); return; } if (!Fits(sel)) { Dialogs.Info(this, note.Text); return; } if (name.Length == 0) { Dialogs.Info(this, "세계 이름을 적어 주세요."); return; }
            result = new McPlace { Launcher = Key(), Exe = exe, Dir = sel.Dir, Instance = sel.Id ?? "", World = name, Mc = vers[Math.Max(0, mc.SelectedIndex)], Lang = langs[Math.Max(0, lang.SelectedIndex)] }; Kit.Set("mc.launcher", result.Launcher);
            bool ok = Dialogs.Progress(this, "설치", (p, ct) => McPack.InstallAsync(a, result, p, ct)); if (!ok) return; History("install", new List<AppEntry> { a }, new List<string>()); Catalog.RefreshInstalled(); OnCatalog();
            Banner(I18n.F("{0} 을(를) 넣었습니다. 마인크래프트 {1} › 싱글플레이 › {2}", a.Name, result.Mc, result.World), ("실행", () => Run(a), true), ("닫기", () => Banner(null), false));
        }

        ContextMenuStrip McMenu(AppEntry a)
        {
            var m = new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font }; var l = McPack.Places(a);
            if (a.HasUpdate) m.Items.Add(I18n.F("업데이트 (v{0})", a.Latest.VerText), null, async (s, e) => await McDo(a, "update"));
            m.Items.Add(I18n.T("설치 위치 · 런처 바꾸기…"), null, (s, e) => McInstall(a)).Enabled = a.Released;
            m.Items.Add(I18n.T("팩 파일 다시 넣기 (세계는 그대로)"), null, async (s, e) => await McDo(a, "reinstall")).Enabled = a.Released;
            foreach (var p in l) { var x = p; m.Items.Add(I18n.F("세계 폴더 열기: {0}", PlaceText(x)), null, (s, e) => Kit.Open(x.WorldDir)); }
            m.Items.Add(I18n.T("변경 내역 보기…"), null, (s, e) => NotesDialog(a)).Enabled = a.Latest != null && a.Latest.Error == null; if (a.HasUpdate && !a.Skipped) m.Items.Add(I18n.F("이 업데이트 건너뛰기 (v{0})", a.Latest.VerText), null, (s, e) => { Kit.Set("skip." + a.Id, a.Latest.VerText); OnCatalog(); });
            m.Items.Add(new ToolStripSeparator()); m.Items.Add(I18n.T("제거"), null, async (s, e) => { if (Dialogs.Confirm(this, I18n.F("{0} 세계를 휴지통으로 보낼까요?\n\n그 세계의 플레이 기록도 함께 갑니다. 되살리려면 휴지통에서 복원하세요. 다른 세계와 마인크래프트는 건드리지 않습니다.", a.Name), "제거", "취소", true)) await McDo(a, "uninstall"); }); return m;
        }
    }
}
