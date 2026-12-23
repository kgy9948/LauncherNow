// '앱 찾기 · 중복 검사' 창
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    public sealed class DiskScanForm : ThemedForm
    {
        readonly TList _list = new TList { Dock = DockStyle.Fill, Sortable = false }; readonly Label _state, _disks, _warn; readonly TButton _go, _dup; IEnumerable<string> _roots; readonly TCheck _all; readonly TProgress _bar;
        CancellationTokenSource _cts; ScanResult _r;
        /// <summary>검사를 마쳤을 때 (런처가 설치 상태를 다시 읽게)</summary>
        public Action Done;

        public DiskScanForm()
        {
            var t = T.Cur; T.DpiScale = T.FormScale(this); Text = I18n.T("앱 찾기 · 중복 검사"); ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; ShowMinMax = false; ClientSize = new Size(T.Dpi(1040), T.Dpi(680)); MinimumSize = new Size(T.Dpi(720), T.Dpi(460));
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = t.Window, Padding = new Padding(T.Dpi(22), T.Dpi(14), T.Dpi(22), T.Dpi(10)) };
            top.Controls.Add(L.Text("이 PC 의 모든 물리 디스크(USB 외장 포함)에서 Now 앱을 찾고, 같은 앱이 두 군데 이상 있는지 봅니다. 검사는 읽기만 하고, 지우는 것은 '겹치는 앱 정리'에서 고른 뒤에만 합니다.", false, 920));
            _disks = L.Text("", true, 920); top.Controls.Add(_disks);
            _go = new TButton("검사 시작", BtnKind.Primary); _go.Click += async (s, e) => { if (_cts != null) _cts.Cancel(); else await Scan(); };
            _all = new TCheck("개발 빌드 · 임시 사본도 보기") { Margin = new Padding(T.Dpi(14), T.Dpi(6), 0, 0) }; _all.CheckedChanged += (s, e) => Fill();
            _dup = new TButton("겹치는 앱 정리…", BtnKind.Normal) { Enabled = false }; _dup.Click += (s, e) => { using (var d = new DedupeForm(Dedupe.Groups(_r))) { d.ShowDialog(this); if (d.Changed) { Done?.Invoke(); _ = Scan(_roots); } } };
            var row = L.Row(_go, _dup, _all); row.Margin = new Padding(0, T.Dpi(10), 0, 0); top.Controls.Add(row);
            _bar = new TProgress { Width = T.Dpi(920), Height = T.Dpi(6), Visible = false, Margin = new Padding(0, T.Dpi(10), 0, 0) }; top.Controls.Add(_bar);
            _state = L.Text("", true, 920); _state.Margin = new Padding(0, T.Dpi(8), 0, 0); top.Controls.Add(_state);
            _warn = L.Text("", false, 980); _warn.ForeColor = t.Warn; _warn.Margin = new Padding(0, T.Dpi(8), 0, 0); top.Controls.Add(_warn);
            _list.Col("앱", 140).Col("버전", 70).Col("종류", 100).Col("위치", 300).Col("상태", 380); _list.SetRowHeight(30);
            _list.RowActivated += r => { if (r.Tag is FoundApp f) Kit.Reveal(f.Exe); };
            _list.RowMenu = r => { if (!(r.Tag is FoundApp f)) return null; var m = new ContextMenuStrip(); m.Items.Add(I18n.T("폴더 열기"), null, (s, e) => Kit.Reveal(f.Exe)); m.Items.Add(I18n.T("경로 복사"), null, (s, e) => { try { Clipboard.SetText(f.Dir); } catch { } }); return m; };
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = t.Border, Padding = new Padding(1) }; frame.Controls.Add(_list); var body = new Panel { Dock = DockStyle.Fill, BackColor = t.Window, Padding = new Padding(T.Dpi(22), 0, T.Dpi(22), T.Dpi(18)) }; body.Controls.Add(frame);
            Controls.Add(body); Controls.Add(top); ShowDisks(DiskScan.Disks()); string last = Kit.Get("scan.time", ""); _state.Text = last.Length > 0 ? I18n.F("지난 검사: {0}", last) : I18n.T("디스크 크기에 따라 몇 분 걸릴 수 있습니다. 검사하는 동안 다른 일을 해도 됩니다.");
            FormClosing += (s, e) => _cts?.Cancel();
        }

        void ShowDisks(List<ScanDisk> d)
        {
            int hidden = d.Sum(x => x.Hidden); _disks.Text = string.Join("\n", d.Select(x => "●  " + x.Title)) + (hidden > 0 ? "\n" + I18n.F("드라이브 문자가 없거나 잠긴 볼륨 {0}개(복구 · 부팅 파티션 등)는 볼 수 없습니다.", hidden) : "");
        }

        public async Task Scan(IEnumerable<string> roots = null)
        {
            if (_cts != null) return; _roots = roots; _dup.Enabled = false; var cts = _cts = new CancellationTokenSource(); _go.Text = I18n.T("멈춤"); _bar.Visible = true; _bar.Value = 0; int tick = 0;
            try
            {
                var r = await Task.Run(() => DiskScan.Run(roots, (n, dir, hit) => { try { BeginInvoke(new Action(() => { if (IsDisposed || _cts != cts) return; _bar.Value = tick++ % 50 / 50.0; string at = dir.Length > 70 ? dir.Substring(0, 30) + "…" + dir.Substring(dir.Length - 38) : dir; _state.Text = I18n.F("폴더 {0}개 확인 · {1}", n.ToString("N0"), at); })); } catch { } }, cts.Token));
                if (IsDisposed) return; _r = r; _cts = null; if (roots == null) { ShowDisks(r.Disks); DiskScan.Remember(r); } Fill(); Done?.Invoke();
            }
            catch (Exception ex) { if (!IsDisposed) Dialogs.Error(this, ex.GetBaseException().Message); }
            finally { if (!IsDisposed) { _cts = null; _go.Text = I18n.T("다시 검사"); _bar.Visible = false; } }
        }

        void Fill()
        {
            if (_r == null) return; _dup.Enabled = !_r.Stopped && (_r.Duplicates.Count > 0 || _r.Stale.Count > 0 || _r.Setups.Count > 0); var t = T.Cur; var rows = new List<TRow>(); var dup = _r.Duplicates; var dupApps = new HashSet<AppEntry>(dup.Select(g => g.Key));
            void Head(string s) => rows.Add(new TRow(null, s, "", "", "", "") { Header = true });
            TRow Row(FoundApp f, bool main = false) => new TRow(f, f.App.Name, f.Version.Length > 0 ? f.Version : "?", f.KindText, f.Dir, (main ? I18n.T("★ 기준") + (f.StateText.Length > 0 ? " · " : "") : "") + f.StateText);
            if (dup.Count > 0)
            {
                Head(I18n.F("중복 ({0})", dup.Count));
                foreach (var g in dup) foreach (var f in g) rows.Add(Row(f, f.Main));
            }
            var ones = _r.Found.Where(f => f.Real && !dupApps.Contains(f.App)).ToList(); Head(I18n.F("한 곳에만 ({0})", ones.Count)); foreach (var f in ones) rows.Add(Row(f));
            if (_r.Stale.Count > 0) { Head(I18n.F("옛 기록 ({0})", _r.Stale.Count)); foreach (var s in _r.Stale) rows.Add(new TRow(null, s.name, "", I18n.T(s.all ? "모든 사용자" : "나만"), s.dir, I18n.T("폴더는 없고 설치 기록만 남음")) { Fore = t.SubText }); }
            var rest = _r.Found.Where(f => !f.Real).ToList(); if (_all.Checked && rest.Count > 0) { Head(I18n.F("그 밖 ({0})", rest.Count)); foreach (var f in rest) { var x = Row(f); x.Fore = t.SubText; rows.Add(x); } }
            _list.SetRows(rows); var tips = dup.SelectMany(g => ScanResult.Advice(g).Select(a => "⚠ " + g.Key.Name + ": " + a)).ToList(); _warn.Text = string.Join("\n", tips); _warn.Invalidate();
            _state.Text = (_r.Stopped ? I18n.T("멈췄습니다. 여기까지 찾은 결과입니다.") + " " : "") + I18n.F("폴더 {0}개를 {1}초 동안 확인했습니다.", _r.Folders.ToString("N0"), _r.Time.TotalSeconds.ToString("0")) + " " + (dup.Count == 0 ? I18n.T("중복은 없습니다.") : I18n.F("같은 앱이 여러 곳에 있는 것이 {0}개입니다.", dup.Count))
                + (_r.Denied > 0 ? " " + I18n.F("권한이 없어 못 본 폴더 {0}개.", _r.Denied.ToString("N0")) : "") + (!_all.Checked && rest.Count > 0 ? " " + I18n.F("개발 빌드 · 임시 사본 {0}개는 숨겼습니다.", rest.Count) : "");
        }
    }
}
