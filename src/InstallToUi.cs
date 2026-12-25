// 설정 › 앱 설치 · 업데이트: 새로 설치할 폴더
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace LauncherNow
{
    public sealed partial class MainForm
    {
        void InstallDirRows(TCard c)
        {
            string b = InstallTo.Base, bad = InstallTo.On ? InstallTo.Problem(b, !Ops.DefaultAllUsers) : null, guess = InstallTo.On ? null : InstallTo.Guess(Catalog.Apps.Where(a => a.IsPc && a.Installed).Select(a => a.InstallDir));
            void Use(string dir)
            {
                dir = InstallTo.Clean(dir); string why = dir.Length == 0 ? null : InstallTo.Problem(dir, !Ops.DefaultAllUsers);
                if (why != null) { Dialogs.Info(this, I18n.T(why)); return; }
                InstallTo.Base = dir; RefreshKeepScroll();
            }
            var pick = new TButton(InstallTo.On ? "바꾸기…" : "폴더 정하기…", InstallTo.On ? BtnKind.Normal : BtnKind.Primary);
            pick.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = I18n.T("앱을 넣을 폴더를 골라 주세요. 그 아래에 앱마다 폴더가 생깁니다."), ShowNewFolderButton = true, SelectedPath = InstallTo.On ? b : guess ?? "" })
                    if (d.ShowDialog(this) == DialogResult.OK) Use(d.SelectedPath);
            };
            if (InstallTo.On)
            {
                var off = new TButton("기본 위치로", BtnKind.Ghost); off.Click += (s, e) => Use("");
                Row(c, "설치할 폴더", L.Row(L.Text(b, false, 380), pick, off));
                Full(c, bad != null ? Sub(I18n.T(bad)) : Sub(I18n.F("새 앱은 이 아래에 앱마다 폴더를 만들어 설치합니다. 예: {0}", InstallTo.For(b, "Rewynd"))));
                var now = new TCheck("설치 창을 띄우지 않고 바로 설치") { Checked = !InstallTo.Ask };
                var desk = new TCheck("바탕 화면 바로 가기도 만들기") { Checked = InstallTo.Desktop, Enabled = now.Checked };
                now.CheckedChanged += (s, e) => { InstallTo.Ask = !now.Checked; desk.Enabled = now.Checked; };
                desk.CheckedChanged += (s, e) => InstallTo.Desktop = desk.Checked;
                Full(c, now); Full(c, desk);
            }
            else
            {
                if (guess != null) { var g = new TButton(I18n.F("{0} 쓰기", guess.Length <= 40 ? guess : guess.Substring(0, 3) + "…\\" + guess.Substring(guess.LastIndexOf('\\') + 1)), BtnKind.Normal); g.Click += (s, e) => Use(guess); Row(c, "설치할 폴더", L.Row(L.Text("기본 위치", true, 120), pick, g)); }
                else Row(c, "설치할 폴더", L.Row(L.Text("기본 위치", true, 120), pick));
                Full(c, Sub("폴더를 한 번 정해 두면 설치할 때마다 고르지 않아도 됩니다. 그 아래에 앱마다 폴더가 생기고, 설치 창 없이 바로 설치합니다."));
            }
            Full(c, Sub("이미 설치한 앱은 지금 있는 곳에서 업데이트합니다. PingMen 은 정해진 자리에만 설치됩니다."));
        }
    }
}
