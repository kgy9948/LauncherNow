// '겹치는 앱 정리' 창: 앱마다 남길 것(★)을 보이고, 체크한 사본 · 옛 기록 · 설치 파일을 지움
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    public sealed class DedupeForm : ThemedForm
    {
        readonly TList _list = new TList { Dock = DockStyle.Fill, Sortable = false, Checkable = true }; readonly Label _sum, _note; readonly TButton _go; readonly List<DupGroup> _g; bool _over;
        public bool Changed;
        public DedupeForm(List<DupGroup> groups)
        {
            _g = groups; var t = T.Cur; T.DpiScale = T.FormScale(this); Text = I18n.T("겹치는 앱 정리"); ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; ShowMinMax = false; ClientSize = new Size(T.Dpi(1160), T.Dpi(660)); MinimumSize = new Size(T.Dpi(720), T.Dpi(420));
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = t.Window, Padding = new Padding(T.Dpi(22), T.Dpi(14), T.Dpi(22), T.Dpi(10)) };
            top.Controls.Add(L.Text("앱마다 ★ 하나를 남기고 체크한 것을 지웁니다. 다른 것을 남기려면 그 줄을 두 번 누르세요. 앱의 설정과 데이터는 지우지 않고, 사본은 휴지통으로 갑니다.", false, 1000));
            _list.Col("앱", 130).Col("버전", 64).Col("설치 방식", 160).Col("위치", 270).Col("크기", 74).Col("마지막 사용", 96).Col("알아 둘 것", 140); _list.SetRowHeight(30);
            _list.CheckedChanged += () => { foreach (var r in _list.Rows) if (r.Checked && r.Tag is DupCopy c && _g.Any(g => g.Keep == c)) r.Checked = false; _list.RefreshRows(); Sum(); };
            _list.RowActivated += r => { if (!_over && r.Tag is DupCopy c) { Dedupe.SetKeep(_g.First(g => g.Copies.Contains(c)), c); Fill(); } };
            _list.RowMenu = r => { var m = new ContextMenuStrip(); if (r.Tag is DupCopy c) { if (!_over && _g.All(g => g.Keep != c)) m.Items.Add(I18n.T("이것을 남기기"), null, (s, e) => { Dedupe.SetKeep(_g.First(g => g.Copies.Contains(c)), c); Fill(); }); m.Items.Add(I18n.T("폴더 열기"), null, (s, e) => Kit.Reveal(c.F.Exe)); } else if (r.Tag is string f) m.Items.Add(I18n.T("폴더 열기"), null, (s, e) => Kit.Reveal(f)); return m.Items.Count > 0 ? m : null; };
            _sum = L.Text("", true, 640); _go = new TButton("선택한 것 지우기…", BtnKind.Danger); _go.Click += (s, e) => Remove(); var close = new TButton("닫기"); close.Click += (s, e) => Close(); var bar = L.Row(_go, close, _sum); bar.Dock = DockStyle.Bottom; bar.Padding = new Padding(T.Dpi(22), T.Dpi(10), T.Dpi(22), T.Dpi(12)); bar.BackColor = t.Window; _sum.Margin = new Padding(T.Dpi(14), T.Dpi(9), 0, 0);
            _note = new Label { Dock = DockStyle.Bottom, Height = T.Fh(44), ForeColor = t.SubText, BackColor = t.Window, Padding = new Padding(T.Dpi(24), T.Dpi(8), T.Dpi(22), 0), AutoEllipsis = true };
            _list.SelectedIndexChanged += (s, e) => { var r = _list.SelectedIndices.Count > 0 ? _list.Rows[_list.SelectedIndices[0]] : null; _note.Text = r == null || r.Header ? "" : r.Cells[3] + "\n" + r.Cells[r.Cells.Length - 1]; };
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = t.Border, Padding = new Padding(1) }; frame.Controls.Add(_list); var body = new Panel { Dock = DockStyle.Fill, BackColor = t.Window, Padding = new Padding(T.Dpi(22), 0, T.Dpi(22), 0) }; body.Controls.Add(frame); Controls.Add(body); Controls.Add(_note); Controls.Add(bar); Controls.Add(top); Fill(); Shown += (s, e) => { if (Owner != null) Icon = Owner.Icon; Fill(); };
        }
        static string Mb(long n) => n <= 0 ? "" : n < 1 << 20 ? Math.Max(1, n >> 10) + " KB" : n < 1L << 30 ? (n / 1048576.0).ToString("0.#") + " MB" : (n / 1073741824.0).ToString("0.0") + " GB";
        void Fill()
        {
            var rows = new List<TRow>(); TRow Head(string s) => new TRow(null, s, "", "", "", "", "", "") { Header = true };
            foreach (var g in _g.Where(g => g.Copies.Count > 0))
            {
                rows.Add(Head(g.App.Name));
                foreach (var c in g.Copies.OrderByDescending(c => c == g.Keep)) rows.Add(new TRow(c, c == g.Keep ? I18n.T("★ 남김") : g.App.Name, c.F.Version.Length > 0 ? c.F.Version : "?", c.How, c.Dir, Mb(c.Size), c.Used == default ? "" : c.Used.ToString("yyyy-MM-dd"), c == g.Keep ? g.KeepWhy : c.Notes.Count > 0 ? "⚠ " + string.Join(" · ", c.Notes) : c.Action) { Checked = c.Tick, Fore = c == g.Keep ? T.Cur.Good : c.Notes.Count > 0 ? T.Cur.Warn : (Color?)null });
            }
            var dead = _g.SelectMany(g => g.Dead.Select(d => (g, d))).ToList(); if (dead.Count > 0) { rows.Add(Head(I18n.T("옛 설치 기록"))); foreach (var (g, d) in dead) rows.Add(new TRow((g.App, d), g.App.Name, d.Version, I18n.T(d.All ? "모든 사용자" : "나만"), d.Dir, "", "", I18n.T("백업 파일을 만든 뒤 이 기록만 지움")) { Checked = true }); }
            var files = _g.SelectMany(g => g.Setups.Select(f => (g, f))).ToList(); if (files.Count > 0) { rows.Add(Head(I18n.T("설치 파일"))); foreach (var (g, f) in files) { long n = 0; try { n = new System.IO.FileInfo(f).Length; } catch { } rows.Add(new TRow(f, g.App.Name, "", I18n.T("설치 파일"), f, Mb(n), "", I18n.T("파일을 휴지통으로"))); } }
            _list.SetRows(rows); Sum();
        }
        List<TRow> Picked => _list.Rows.Where(r => r.Checked && !r.Header).ToList();
        void Sum() { if (_over) return; var l = Picked; _go.Enabled = l.Count > 0; _sum.Text = l.Count == 0 ? I18n.T("체크한 것이 없습니다.") : I18n.F("{0}개를 지웁니다 · {1}", l.Count, Mb(l.Sum(r => r.Tag is DupCopy c ? c.Size : 0)) is var m && m.Length > 0 ? m : "0 MB"); }

        async void Remove()
        {
            var l = Picked; var gone = l.Select(r => r.Tag).OfType<DupCopy>().Select(c => (_g.First(g => g.Copies.Contains(c)), c)).ToList(); var dead = l.Where(r => r.Tag is ValueTuple<AppEntry, DupReg>).Select(r => (ValueTuple<AppEntry, DupReg>)r.Tag).ToList(); var files = l.Select(r => r.Tag).OfType<string>().ToList(); if (l.Count == 0) return;
            var say = new List<string>(); foreach (var (g, c) in gone.Take(12)) say.Add("•  " + g.App.Name + " v" + c.F.Version + "  " + c.Dir + "\n     " + c.Action + (c.HasData ? "  ⚠ " + I18n.T("설정과 기록(data)도 함께 휴지통으로 갑니다") : "")); if (gone.Count > 12) say.Add("•  " + I18n.F("그 밖 {0}개", gone.Count - 12)); if (dead.Count > 0) say.Add("•  " + I18n.F("폴더가 없는 옛 설치 기록 {0}개 (백업 파일을 만듦)", dead.Count)); if (files.Count > 0) say.Add("•  " + I18n.F("받아 둔 설치 파일 {0}개", files.Count));
            var run = await Task.Run(() => Dedupe.Running(gone.Select(x => x.c))); if (run.Count > 0) say.Add("\n" + I18n.F("실행 중이라 먼저 끝냅니다: {0}. 저장하지 않은 것이 있으면 먼저 저장하세요.", string.Join(", ", run.Select(p => p.ProcessName).Distinct())));
            if (!Dialogs.Confirm(this, I18n.T("아래를 지울까요?") + "\n\n" + string.Join("\n", say), "지우기", "취소", true)) return; List<DupResult> res = null; Exception bad = null;
            Dialogs.Progress(this, "겹치는 앱 정리", async (p, ct) => { try { await Task.Run(() => Dedupe.Close(run)); res = await Dedupe.RemoveAsync(gone, dead, files, p, ct); } catch (Exception ex) { bad = ex; } }, false); Changed = true; if (bad != null || res == null) { Dialogs.Error(this, bad?.GetBaseException().Message ?? ""); return; }
            _over = true; _go.Visible = false; _list.Checkable = false; _list.Columns.Clear(); _list.Col("앱", 130).Col("지운 것", 380).Col("결과", 260).Col("되돌리려면", 380); _list.SetRows(res.Select(x => new TRow(x, x.App, x.What, x.Text, x.Undo) { Fore = x.Ok ? T.Cur.Good : T.Cur.Warn }).ToList()); _sum.Text = I18n.F("{0}개 중 {1}개를 정리했습니다.", res.Count, res.Count(x => x.Ok));
        }
    }
}
