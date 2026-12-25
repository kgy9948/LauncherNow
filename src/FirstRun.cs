// 1.3.0: 첫 실행 설정 마법사 — 처음 켤 때 한 번 (설정 › '처음 설정 다시…' 로 언제든 다시).
// ① 모양 → ② 시작 → ③ 앱 설치 · 업데이트 → ④ Now 앱 고르기 → ⑤ 실험실 → ⑥ 끝.
// 단계마다 '다음'을 눌러야 그 단계의 값이 저장되고, '건너뛰기'는 그 단계를 그대로 둔다 (아무것도 안 고르면 동작이 예전과 같음).
// 실험실 단계만 설정 페이지와 같이 바로 적용 (시스템 기능은 원래의 경고 창을 그대로 거침).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    // ── 키보드로도 쓰는 컨트롤 (Tab 으로 옮겨 다니고 Space · Enter · 화살표, 포커스 테두리) ──
    static class FocusRing
    {
        public static void Draw(Control c, Graphics g)
        {
            if (!c.Focused) return;
            Theme.HQ(g);
            using (var pen = new Pen(T.Cur.Accent, Math.Max(1.5f, T.Dpi(2))) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot })
            using (var p = Theme.RoundRect(new RectangleF(1, 1, c.Width - 3, c.Height - 3), T.Dpi(6))) g.DrawPath(pen, p);
        }
    }
    sealed class KButton : TButton
    {
        public KButton(string text, BtnKind kind = BtnKind.Normal) : base(text, kind) { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        protected override bool IsInputKey(Keys k) => k == Keys.Enter || k == Keys.Space || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && Enabled) { e.Handled = e.SuppressKeyPress = true; OnClick(EventArgs.Empty); return; }
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); FocusRing.Draw(this, e.Graphics); }
    }
    sealed class KCheck : TCheck
    {
        public KCheck(string text) : base(text) { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        protected override bool IsInputKey(Keys k) => k == Keys.Space || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space && Enabled) { e.Handled = e.SuppressKeyPress = true; OnClick(EventArgs.Empty); return; }
            base.OnKeyDown(e);
        }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); FocusRing.Draw(this, e.Graphics); }
    }
    sealed class KSeg : TSegment
    {
        readonly int _n;
        public KSeg(params string[] items) : base(items) { _n = items.Length; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left && Enabled) { SelectedIndex = Math.Max(0, SelectedIndex - 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Right && Enabled) { SelectedIndex = Math.Min(_n - 1, SelectedIndex + 1); e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); FocusRing.Draw(this, e.Graphics); }
    }

    /// <summary>Windows 에 로그인하면 LauncherNow 실행 (HKCU Run "LauncherNow" — 설치 프로그램의 '로그인하면 자동 실행'과 같은 값)</summary>
    public static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run"; static string Name => Kit.Meta.Name;
        public const string MinArg = "--minimized";
        static string Value { get { try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(Name) as string; } catch { return null; } } }
        static string ExePart(string cmd)
        {
            cmd = (cmd ?? "").Trim();
            if (cmd.StartsWith("\"")) { int e = cmd.IndexOf('"', 1); return e > 0 ? cmd.Substring(1, e - 1) : cmd.Trim('"'); }
            int sp = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return sp > 0 ? cmd.Substring(0, sp + 4) : cmd;
        }
        /// <summary>이 exe 가 로그인 때 실행되게 등록되어 있는가</summary>
        public static bool On { get { var v = Value; return v != null && string.Equals(ExePart(v), Kit.ExePath, StringComparison.OrdinalIgnoreCase); } }
        public static bool Minimized => On && Value.IndexOf(MinArg, StringComparison.OrdinalIgnoreCase) >= 0;
        public static void Set(bool on, bool minimized)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(Name, "\"" + Kit.ExePath + "\"" + (minimized ? " " + MinArg : ""));
                else if (On) k.DeleteValue(Name, false);   // 다른 위치(설치본 · 다른 포터블)를 가리키는 값은 그대로
            }
            if (on) Kit.Set("startup.minimized", minimized ? (object)true : null);
            else Kit.Set("startup.minimized", null);
        }
        /// <summary>업데이트(설치 프로그램)가 값을 다시 쓰면서 --minimized 가 빠졌으면 되살림</summary>
        public static void Heal()
        {
            try { if (Kit.GetBool("startup.minimized", false) && On && !Minimized) Set(true, true); } catch { }
        }
    }

    public static class FirstRun
    {
        /// <summary>이번에 켜면서 마법사를 띄울 차례인가 (설정 파일이 아예 없던 첫 실행)</summary>
        public static bool Pending;
        /// <summary>마법사에서 고른 '설치할 앱' · '목록 파일로 설치' (창을 다시 만든 뒤에도 남도록 정적)</summary>
        public static List<string> InstallIds = new List<string>();
        public static bool WantImport;
        public static bool HasWork => InstallIds.Count > 0 || WantImport;

        /// <summary>Main 에서 한 번: 완료 표시가 없고 설정 파일도 없으면 첫 실행. 설정이 이미 있으면(업데이트한 사용자) 본 것으로 침</summary>
        public static void Detect()
        {
            if (Kit.GetBool("firstRun.done", false)) return;
            if (File.Exists(Path.Combine(Kit.DataDir, "settings.json"))) Kit.Set("firstRun.done", true);
            else Pending = true;
        }

        /// <summary>마법사를 띄움 (모달). 테마 · 언어가 바뀌었으면 true (메인 창을 다시 만들 것)</summary>
        public static bool Run(IWin32Window owner)
        {
            Kit.Set("firstRun.done", true);   // 중간에 닫아도 '본 것'
            string th0 = Kit.Get("theme", "auto"), lg0 = Kit.Get("lang", "auto");
            int step = 0;
            while (true)
            {
                bool again;
                using (var f = new FirstRunForm(step))
                {
                    f.ShowDialog(owner);
                    again = f.Restart; step = f.Step;
                }
                if (!again) break;
                I18n.Init(Kit.Get("lang", "auto")); Kit.ApplyTheme();   // 바뀐 테마 · 언어로 다음 단계를 다시 엶
            }
            return Kit.Get("theme", "auto") != th0 || Kit.Get("lang", "auto") != lg0;
        }

        /// <summary>(개발 · 검수용) 마법사 단계를 화면 밖에서 그려 PNG 로:  LauncherNow.exe --wizard-shot &lt;폴더&gt; [--en]
        /// 단계마다 '다음'을 (아무것도 바꾸지 않고) 눌러 보고, 설정 파일이 그대로인지 결과 파일에 적는다</summary>
        public static void Shot(string[] args)
        {
            string dir = args[1]; Directory.CreateDirectory(dir);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            bool en = args.Contains("--en");
            I18n.Init(en ? "en" : "ko");
            Catalog.LoadLocal();
            string setPath = Path.Combine(Kit.DataDir, "settings.json");
            string keepTheme = Kit.Get("theme", "auto");
            string before = Snapshot(setPath);
            var log = new System.Text.StringBuilder();
            try
            {
                foreach (var th in new[] { "light", "dark", "claude-light" })
                {
                    Kit.Set("theme", th); Kit.ApplyTheme();
                    for (int s = 0; s < FirstRunForm.Count; s++)
                    {
                        using (var f = new FirstRunForm(s) { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false })
                        {
                            f.Show(); Pump(500);
                            using (var bmp = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size)); bmp.Save(Path.Combine(dir, "wizard-" + (s + 1) + "-" + th + (en ? "-en" : "") + ".png")); }
                            f.Next(); Pump(100);
                            log.AppendLine(th + " step " + (s + 1) + ": next → step " + (f.Step + 1) + (f.Restart ? " (restart)" : "") + (f.IsDisposed || !f.Visible ? " closed" : ""));
                            if (f.Visible) f.Close();
                        }
                    }
                }
            }
            catch (Exception ex) { log.AppendLine("ERROR " + ex); }
            finally { Kit.Set("theme", keepTheme == "auto" ? null : keepTheme); }
            string after = Snapshot(setPath);
            log.AppendLine("settings unchanged by Next-without-choices: " + (before == after));
            if (before != after) log.AppendLine("before: " + before + "\nafter:  " + after);
            File.WriteAllText(Path.Combine(dir, "wizard-result" + (en ? "-en" : "") + ".txt"), log.ToString());
        }
        /// <summary>설정 파일 내용 (완료 표시 · 테마 키 빼고)</summary>
        static string Snapshot(string p)
        {
            try
            {
                if (!File.Exists(p)) return "";
                var d = MiniJson.Obj(MiniJson.Parse(File.ReadAllText(p)));
                return string.Join(", ", d.Where(kv => kv.Key != "firstRun.done" && kv.Key != "theme").OrderBy(kv => kv.Key).Select(kv => kv.Key + "=" + Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture)));
            }
            catch (Exception ex) { return "?" + ex.Message; }
        }
        static void Pump(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }
    }

    sealed class FirstRunForm : ThemedForm
    {
        public const int Count = 6;
        static readonly string[] Titles = { "모양", "시작", "앱 설치 · 업데이트", "Now 앱 고르기", "실험실", "준비 끝" };
        static readonly string[] Descs =
        {
            "NowDock 의 테마와 언어를 고릅니다. 기본은 '자동' — Windows 의 밝은/어두운 모드와 표시 언어를 따릅니다.",
            "Windows 를 켤 때 NowDock 을 함께 켤지, NowDock 자신의 업데이트를 어떻게 할지 고릅니다.",
            "Now 앱을 어디에 설치하고 어떻게 업데이트할지, 앱 목록을 어떻게 보여 줄지 고릅니다.",
            "처음 쓸 Now 앱을 골라 두면 마법사를 마친 뒤 새 버전을 확인하고 한 번에 설치합니다. 아무것도 고르지 않아도 됩니다.",
            "먼저 써 보는 실험 기능입니다. 모두 기본 꺼짐이고, 켜고 끄는 즉시 적용됩니다.",
            "고른 내용입니다. 설정에서 언제든 바꿀 수 있습니다.",
        };

        public int Step;
        /// <summary>테마 · 언어가 바뀌어 Step 단계부터 다시 열어야 함</summary>
        public bool Restart;
        readonly Label _count, _title, _desc;
        readonly Panel _dots;
        readonly FlowLayoutPanel _body;
        readonly KButton _back, _skip, _next, _close;
        Action _apply;   // '다음'을 누르면 이 단계에서 고른 값 저장

        public FirstRunForm(int step)
        {
            T.DpiScale = T.FormScale(this);
            var t = T.Cur;
            Step = Math.Max(0, Math.Min(Count - 1, step));
            Text = "NowDock — 처음 설정"; ShowMinMax = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = true; KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { }
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(T.Dpi(760), wa.Width - 40), Math.Min(T.Dpi(600) + T.Dpi(t.TitleHeight), wa.Height - 40));
            MinimumSize = new Size(T.Dpi(560), T.Dpi(440));

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = t.Window, Padding = new Padding(T.Dpi(28), T.Dpi(16), T.Dpi(28), T.Dpi(16)) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var head = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill, BackColor = t.Window, Margin = Padding.Empty };
            _count = new Label { AutoSize = true, ForeColor = t.Accent, BackColor = Color.Transparent, Font = t.Bold, Margin = new Padding(0, 0, 0, T.Dpi(6)) };
            _dots = new Panel { Size = new Size(T.Dpi(260), T.Dpi(8)), BackColor = t.Window, Margin = new Padding(0, 0, 0, T.Dpi(14)) };
            _dots.Paint += PaintDots;
            _title = new Label { AutoSize = true, Font = t.Header, ForeColor = t.Text, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(4)) };
            _desc = new Label { AutoSize = true, ForeColor = t.SubText, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(12)) };
            head.Controls.Add(_count); head.Controls.Add(_dots); head.Controls.Add(_title); head.Controls.Add(_desc);
            _body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Dock = DockStyle.Fill, BackColor = t.Window, Margin = Padding.Empty };
            var foot = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true, Dock = DockStyle.Fill, BackColor = t.Window, Margin = new Padding(0, T.Dpi(12), 0, 0) };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _close = new KButton("모두 건너뛰기", BtnKind.Ghost) { Margin = Padding.Empty };
            _back = new KButton("이전") { Margin = new Padding(T.Dpi(6), 0, 0, 0) };
            _skip = new KButton("건너뛰기") { Margin = new Padding(T.Dpi(6), 0, 0, 0) };
            _next = new KButton("다음", BtnKind.Primary) { Margin = new Padding(T.Dpi(6), 0, 0, 0) };
            _close.Click += (s, e) => Close();
            _back.Click += (s, e) => { if (Step > 0) Go(Step - 1); };
            _skip.Click += (s, e) => { if (Step < Count - 1) Go(Step + 1); };
            _next.Click += (s, e) => Next();
            var right = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = t.Window, Margin = Padding.Empty };
            right.Controls.Add(_back); right.Controls.Add(_skip); right.Controls.Add(_next);
            foot.Controls.Add(_close, 0, 0); foot.Controls.Add(right, 1, 0);
            root.Controls.Add(head, 0, 0); root.Controls.Add(_body, 0, 1); root.Controls.Add(foot, 0, 2);
            Controls.Add(root);
            _body.Resize += (s, e) => FitWidths();
            Shown += (s, e) => _next.Focus();
            Go(Step);
        }

        /// <summary>Esc 닫기 · Alt+→ / PageDown 다음 · Alt+← / PageUp 이전 (Enter 는 포커스가 있는 버튼, 처음엔 '다음')</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            if (k == (Keys.Alt | Keys.Right) || k == Keys.PageDown) { Next(); return true; }
            if ((k == (Keys.Alt | Keys.Left) || k == Keys.PageUp) && Step > 0) { Go(Step - 1); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        void PaintDots(object sender, PaintEventArgs e)
        {
            var t = T.Cur; var g = e.Graphics; Theme.HQ(g);
            int h = _dots.Height, gap = T.Dpi(6), w = (_dots.Width - gap * (Count - 1)) / Count;
            for (int i = 0; i < Count; i++)
                using (var p = Theme.RoundRect(new RectangleF(i * (w + gap), 0, w, h - 1), h / 2f))
                using (var b = new SolidBrush(i <= Step ? t.Accent : t.Border)) g.FillPath(b, p);
        }

        /// <summary>'다음': 이 단계의 값을 저장하고 다음 단계 (마지막이면 닫기)</summary>
        public void Next()
        {
            try { _apply?.Invoke(); }
            catch (Exception ex) { Kit.Log("처음 설정 저장 실패: " + ex); Dialogs.Error(this, ex.Message); return; }
            if (Step >= Count - 1) { Close(); return; }
            if (Restart) { Step++; Close(); return; }   // 테마 · 언어를 바꿈 → 새 모양으로 다음 단계를 다시 엶
            Go(Step + 1);
        }

        void Go(int step)
        {
            Step = step; _apply = null;
            _count.Text = I18n.F("{0} / {1} 단계", Step + 1, Count);
            _title.Text = Titles[Step]; _desc.Text = Step == 1 && !Kit.Meta.SelfUpdate ? "Windows 를 켤 때 NowDock 을 함께 켤지 고릅니다." : Descs[Step];
            _dots.Invalidate();
            _back.Enabled = Step > 0;
            _skip.Visible = _close.Visible = Step < Count - 1;
            _next.Text = Step == Count - 1 ? "시작하기" : "다음";
            SuspendLayout(); _body.SuspendLayout();
            foreach (Control c in _body.Controls.Cast<Control>().ToList()) { _body.Controls.Remove(c); c.Dispose(); }
            switch (Step)
            {
                case 0: Look(); break;
                case 1: Start(); break;
                case 2: Apps(); break;
                case 3: Pick(); break;
                case 4: LabsStep(); break;
                default: Done(); break;
            }
            _body.ResumeLayout(true); ResumeLayout(true);
            FitWidths();
            _body.AutoScrollPosition = Point.Empty;
            if (IsHandleCreated && Visible && !_next.Focused) _next.Focus();
        }

        void FitWidths()
        {
            int w = Math.Max(T.Dpi(300), _body.ClientSize.Width - T.Dpi(24));
            _desc.MaximumSize = new Size(w, 0);
            foreach (Control c in _body.Controls) if (c is Label l) l.MaximumSize = new Size(w, 0); else if (c is FlowLayoutPanel f) foreach (Control x in f.Controls) if (x is Label l2 && l2.Tag as string == "wrap") l2.MaximumSize = new Size(w - T.Dpi(46), 0);
        }

        // ── 모양 꾸미기 ──
        void Add(Control c, int top = 4) { c.Margin = new Padding(0, T.Dpi(top), 0, T.Dpi(4)); _body.Controls.Add(c); }
        void Field(string label, Control c)
        {
            var t = T.Cur;
            var l = new Label { Text = label, AutoSize = false, Size = new Size(T.Dpi(170), T.Fh(34)), TextAlign = ContentAlignment.MiddleLeft, ForeColor = t.Text, BackColor = Color.Transparent, Margin = Padding.Empty };
            c.Margin = Padding.Empty;
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
            row.Controls.Add(l); row.Controls.Add(c);
            Add(row, 6);
        }
        Label Sub(string s) { var l = L.Text(s, true, 680); Add(l, 2); return l; }
        void Section(string s) { var l = new Label { Text = s, AutoSize = true, Font = T.Cur.Bold, ForeColor = T.Cur.Text, BackColor = Color.Transparent }; Add(l, 14); }
        /// <summary>스위치 + 아래 한 줄 설명</summary>
        KCheck Check(string text, bool on, string desc = null)
        {
            var c = new KCheck(text) { Checked = on };
            if (desc == null) { Add(c, 6); return c; }
            var d = new Label { Text = desc, AutoSize = true, ForeColor = T.Cur.SubText, Font = T.Cur.Small, BackColor = Color.Transparent, Tag = "wrap", Margin = new Padding(T.Dpi(46), 0, 0, T.Dpi(2)) };
            var st = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Color.Transparent };
            c.Margin = Padding.Empty;
            st.Controls.Add(c); st.Controls.Add(d);
            Add(st, 6);
            return c;
        }
        static void SetIf(string key, string v, string def) { if (Kit.Get(key, def) != v) Kit.Set(key, v); }
        static void SetBool(string key, bool v, bool def) { if (Kit.GetBool(key, def) != v) Kit.Set(key, v); }

        // ① 모양
        static readonly string[] Langs = { "auto", "ko", "en" };
        void Look()
        {
            var choices = Kit.ThemeChoices;
            var th = new TCombo(300, choices.Select(Kit.ThemeLabel).Cast<object>().ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(choices, Kit.Get("theme", "auto"))) };
            var lg = new TCombo(300, "자동 (Windows 언어)", "한국어", "English") { SelectedIndex = Math.Max(0, Array.IndexOf(Langs, Kit.Get("lang", "auto"))) };
            Field("테마", th);
            Field("언어", lg);
            Sub("심플 라이트 · 심플 다크 외에 추가 테마도 고를 수 있습니다. 바꾸면 다음 단계부터 새 모양으로 보입니다.");
            _apply = () =>
            {
                string nt = choices[th.SelectedIndex], nl = Langs[lg.SelectedIndex];
                if (nt != Kit.Get("theme", "auto") || nl != Kit.Get("lang", "auto")) Restart = true;
                SetIf("theme", nt, "auto"); SetIf("lang", nl, "auto");
            };
        }

        // ② 시작
        void Start()
        {
            bool on = Startup.On, min = Startup.Minimized;
            var run = Check("Windows 에 로그인하면 NowDock 실행", on, "이 사용자만 · 관리자 권한 필요 없음. 켤 때 하는 일(앱 새 버전 확인, 켜 두었으면 자동 업데이트)이 로그인하자마자 이뤄집니다.");
            var mn = Check("작업 표시줄로 내려 둔 채 시작", min, "로그인할 때 창을 띄우지 않고 작업 표시줄에 둡니다.");
            mn.Enabled = run.Checked;
            run.CheckedChanged += (s, e) => mn.Enabled = run.Checked;
            if (Kit.Portable) Sub("포터블로 실행 중: 이 폴더의 NowDock.exe 를 등록합니다. 폴더를 옮기면 다시 켜 주세요.");
            KCheck auto = null, inst = null;
            if (Kit.Meta.SelfUpdate)   // 이 스위치가 하는 일이 없는 판에서는 보이지 않음
            {
                Section("NowDock 업데이트");
                auto = Check("NowDock 새 버전을 자동으로 확인 (하루 한 번)", Updater.AutoCheck);
                inst = Check("받아 둔 새 버전을 창을 닫을 때 자동 설치", Updater.AutoInstall);
            }
            _apply = () =>
            {
                if (run.Checked != on || (run.Checked && mn.Checked != min)) Startup.Set(run.Checked, run.Checked && mn.Checked);
                if (auto != null) { SetBool("update.auto", auto.Checked, true); SetBool("update.install", inst.Checked, true); }
            };
        }

        // ③ 앱 설치 · 업데이트 · 보기
        void Apps()
        {
            var scope = new KSeg("모든 사용자 (Program Files)", "나만 (사용자 폴더)") { SelectedIndex = Ops.DefaultAllUsers ? 0 : 1 };
            Field("새로 설치할 위치", scope);
            Sub("모든 사용자로 설치할 때만 관리자 권한(UAC)을 한 번 요청합니다. 여러 앱을 한꺼번에 설치 · 업데이트해도 요청은 한 번입니다.");
            var au = Check("NowDock 을 켤 때 업데이트가 있는 앱을 자동으로 업데이트", Kit.GetBool("apps.autoupdate", false), "'이 업데이트 건너뛰기'를 고른 버전은 빠집니다.");
            // 목록 모양이 따로 있는 판(왼쪽 목록 + 오른쪽 내용)에서는 보기 · 정렬이 하는 일이 없음
            bool plain = Kit.Meta.SelfUpdate; if (plain) Section("앱 목록");
            var view = new KSeg(MainForm.ViewNames) { SelectedIndex = Math.Max(0, Array.IndexOf(MainForm.ViewIds, MainForm.View)) };
            if (plain) Field("보기", view);
            var sort = new TCombo(260, MainForm.SortNames.Cast<object>().ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(MainForm.SortIds, MainForm.SortBy)) };
            if (plain) Field("정렬", sort);
            _apply = () =>
            {
                SetIf("install.scope", scope.SelectedIndex == 0 ? "all" : "user", "all");
                SetBool("apps.autoupdate", au.Checked, false);
                SetIf("view", MainForm.ViewIds[view.SelectedIndex], "list");
                SetIf("sort", MainForm.SortIds[Math.Max(0, sort.SelectedIndex)], "installed");
            };
        }

        // ④ Now 앱 고르기
        void Pick()
        {
            var t = T.Cur;
            var cands = Catalog.Apps.Where(a => a.IsPc && !a.Installed && a.Id != "NowDock").ToList();
            var have = Catalog.Apps.Where(a => a.IsPc && a.Installed && a.Id != "NowDock").Select(a => a.Name).ToList();
            var checks = new List<(AppEntry a, KCheck c)>();
            if (cands.Count == 0) Sub("설치할 수 있는 Now 앱이 모두 설치되어 있습니다.");
            foreach (var a in cands) checks.Add((a, Check(a.Name, FirstRun.InstallIds.Contains(a.Id), a.DescText)));
            if (have.Count > 0) Sub(I18n.T("이미 설치됨: ") + string.Join(", ", have));
            Sub(I18n.F("설치 위치: {0} (③에서 바꿈). 아직 릴리스가 없는 앱은 건너뜁니다.", I18n.T(Ops.DefaultAllUsers ? "모든 사용자" : "나만")));
            Section("다른 PC 에서 옮겨 오기");
            var imp = Check("내보낸 앱 목록 파일로 설치 (마치면 파일을 고릅니다)", FirstRun.WantImport, "다른 PC 의 NowDock 에서 설정 › '목록 내보내기…'로 저장한 파일입니다.");
            _apply = () =>
            {
                FirstRun.InstallIds = checks.Where(x => x.c.Checked).Select(x => x.a.Id).ToList();
                FirstRun.WantImport = imp.Checked;
            };
        }

        // ⑤ 실험실 (설정 › 실험실과 같은 동작: 위험한 것은 확인, 시스템 기능은 원래 경고 창)
        void LabsStep()
        {
            var warn = L.Text(Labs.Warning, false, 680); warn.ForeColor = T.Cur.Warn; Add(warn, 2);
            foreach (var it in Labs.All)
            {
                var item = it;
                var cb = Check(item.Name, Labs.On(item.Id), item.Desc);
                cb.CheckedChanged += (s, e) =>
                {
                    if (cb.Checked == Labs.On(item.Id)) return;
                    if (cb.Checked && item.Risk != null && !Dialogs.Confirm(this, I18n.T(item.Risk) + "\n\n" + I18n.T(Labs.Warning), "켜기", "취소", true, I18n.T(item.Name))) { cb.Checked = false; return; }
                    Labs.Set(item.Id, cb.Checked);
                };
            }
            foreach (var tw in Tune.All)
            {
                var tweak = tw;
                var cb = Check(tweak.Name, Labs.On(tweak.Id), tweak.Desc);
                cb.CheckedChanged += (s, e) =>
                {
                    if (cb.Checked == Labs.On(tweak.Id)) return;
                    string err;
                    if (cb.Checked)
                    {
                        if (!MainForm.TweakWarning(this, tweak)) { cb.Checked = false; return; }
                        err = Tune.Enable(tweak);
                    }
                    else err = Tune.Disable(tweak);
                    if (err != null) Dialogs.Error(this, I18n.T(tweak.Name) + "\n\n" + err);
                    cb.Checked = Labs.On(tweak.Id);
                };
            }
            Sub("설정 › 실험실 › '모두 되돌리기'로 언제든 모두 끄고 시스템 값을 원래대로 되돌릴 수 있습니다.");
        }

        // ⑥ 끝: 요약
        void Done()
        {
            string On(bool b) => I18n.T(b ? "켬" : "끔");
            var choices = Kit.ThemeChoices;
            string lang = Kit.Get("lang", "auto");
            var lines = new List<(string k, string v)>
            {
                ("테마", I18n.T(Kit.ThemeLabel(Kit.Get("theme", "auto")))),
                ("언어", I18n.T(lang == "ko" ? "한국어" : lang == "en" ? "English" : "자동 (Windows 언어)")),
                ("로그인하면 실행", Startup.On ? On(true) + (Startup.Minimized ? " · " + I18n.T("작업 표시줄로") : "") : On(false)),
                ("NowDock 업데이트", I18n.T(Updater.AutoCheck ? "자동 확인" : "직접 확인") + (Updater.AutoCheck && Updater.AutoInstall ? " · " + I18n.T("닫을 때 설치") : "")),
                ("새로 설치할 위치", I18n.T(Ops.DefaultAllUsers ? "모든 사용자" : "나만")),
                ("앱 자동 업데이트", On(Kit.GetBool("apps.autoupdate", false))),
                ("앱 목록", I18n.T(MainForm.ViewNames[Math.Max(0, Array.IndexOf(MainForm.ViewIds, MainForm.View))]) + " · " + I18n.T(MainForm.SortNames[Math.Max(0, Array.IndexOf(MainForm.SortIds, MainForm.SortBy))])),
                ("설치할 앱", FirstRun.InstallIds.Count == 0 ? I18n.T("없음") : string.Join(", ", FirstRun.InstallIds.Select(id => Catalog.Apps.FirstOrDefault(a => a.Id == id)?.Name ?? id))),
            };
            if (FirstRun.WantImport) lines.Add(("목록 파일로 설치", On(true)));
            var labs = Labs.All.Where(x => Labs.On(x.Id)).Select(x => I18n.T(x.Name)).Concat(Tune.All.Where(x => Labs.On(x.Id)).Select(x => I18n.T(x.Name))).ToList();
            lines.Add(("켠 실험 기능", labs.Count == 0 ? I18n.T("없음") : string.Join(", ", labs)));
            var t = T.Cur;
            foreach (var (k, v) in lines)
            {
                var kl = new Label { Text = k, AutoSize = false, Size = new Size(T.Dpi(190), T.Fh(26)), ForeColor = t.SubText, BackColor = Color.Transparent, Margin = Padding.Empty };
                var vl = new Label { Text = v, AutoSize = true, MaximumSize = new Size(T.Dpi(460), 0), ForeColor = t.Text, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(4)) };
                var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
                row.Controls.Add(kl); row.Controls.Add(vl);
                Add(row, 2);
            }
            Sub(FirstRun.HasWork ? "'시작하기'를 누르면 새 버전을 확인한 뒤 고른 앱을 설치합니다." : "'시작하기'를 누르면 NowDock 을 엽니다.");
            Sub("이 마법사는 설정 › '처음 설정 다시…'로 언제든 다시 열 수 있습니다.");
        }
    }
}
