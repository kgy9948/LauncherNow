// 여러 앱을 한꺼번에 설치 · 업데이트 · 재설치 · 제거: 앱마다 결과를 따로 적는다 (창 · 명령줄이 같이 씀).
// 하나를 받지 못해도 나머지는 그대로 하고, 취소하면 이미 끝난 것은 끝난 것으로, 하지 않은 것은 '취소'로 남긴다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace LauncherNow
{
    public sealed class BatchItem
    {
        public AppEntry App; public Job Job; public string Error, File, Ver; public bool Cancelled;
        /// <summary>설치는 됐고 Windows 를 다시 시작하면 끝남</summary>
        public bool Restart => Job != null && (Job.Code == 3010 || Job.Code == 1641);
        public bool Good => Job != null && (Job.Code == 0 || Restart);
        /// <summary>기록 · 오류 창에 적을 말</summary>
        public string Result => Good ? Restart ? "성공 · 다시 시작하면 끝남" : "성공" : Cancelled ? "취소했습니다" : "실패 · " + Error;
    }

    public static partial class Ops
    {
        /// <summary>op = install · import · update · reinstall · uninstall. scope: 새로 설치할 때 모든 사용자로 할지 (null = 설정대로). interactive: 설치 창을 띄워도 되는지. before: 파일을 다 받은 뒤, 설치하기 바로 전</summary>
        public static async Task<List<BatchItem>> BatchAsync(List<AppEntry> apps, string op, Func<AppEntry, bool?> scope, bool interactive, bool parallel, Action<double, string> progress, CancellationToken ct, Func<Task> before = null)
        {
            var items = apps.Select(a => new BatchItem { App = a, Ver = op == "uninstall" ? a.InstalledVersion : a.Latest?.VerText }).ToList();
            if (op == "uninstall") foreach (var x in items) { x.Job = UninstallJob(x.App); if (x.Job == null) x.Error = "제거 방법을 찾지 못했습니다"; }
            else
            {
                async Task Get(BatchItem x, Action<double, string> p)
                {
                    try
                    {
                        // 재설치는 지금 버전 그대로: 정식보다 앞선 베타를 쓰는데 '재설치'가 옛 정식으로 되돌리면 안 됨
                        if (op == "reinstall" && x.App.InstalledVer != null && x.App.Latest?.Ver < x.App.InstalledVer)
                        {
                            var r = Catalog.Exact(x.App); if (r == null) throw new IOException(I18n.F("지금 버전 v{0} 의 설치 파일을 찾지 못했습니다. 새 버전이 나오면 업데이트하세요.", x.App.InstalledVersion));
                            var f = Catalog.AssetFor(x.App, r).Value; r.Info.TryGetValue(f.Key, out var i); x.Ver = r.VerText; x.File = await DownloadAsync(x.App, f.Value, f.Key, r.VerText, i.Key, p, ct, i.Value);
                        }
                        else x.File = await DownloadAsync(x.App, p, ct);
                    }
                    catch (Exception ex) { if (ct.IsCancellationRequested) return; Kit.Log(x.App.Name + " 받기 실패: " + ex.GetBaseException().Message); x.Error = I18n.F("받지 못했습니다: {0}", I18n.T(ex.GetBaseException().Message)); }
                }
                if (parallel && items.Count > 1)
                {
                    // 🧪 동시에 받기 (3개까지)
                    var part = new double[items.Count];
                    using (var gate = new SemaphoreSlim(3))
                        await Task.WhenAll(items.Select(async (x, k) =>
                        {
                            await gate.WaitAsync();
                            try { if (!ct.IsCancellationRequested) await Get(x, (p, m) => { part[k] = p; progress(part.Sum() / items.Count, m != null ? I18n.F("동시에 받는 중 ({0}개)…", items.Count) : null); }); }
                            finally { gate.Release(); }
                        }));
                }
                else for (int k = 0; k < items.Count && !ct.IsCancellationRequested; k++) { int kk = k; await Get(items[k], (p, m) => progress((kk + p) / items.Count * 0.8, m)); }
                if (!ct.IsCancellationRequested) foreach (var x in items.Where(x => x.File != null))
                    try { var j = InstallJob(x.App, x.File, interactive && !x.App.Installed, scope?.Invoke(x.App)); x.Error = Room(x.App, j); if (x.Error == null) x.Job = j; }
                    catch (Exception ex) { x.Error = I18n.T(ex.GetBaseException().Message); }
            }
            var todo = items.Where(x => x.Job != null).ToList();
            if (todo.Count > 0 && !ct.IsCancellationRequested)
            {
                if (before != null) await before();
                try { await RunJobsAsync(todo.Select(x => x.Job).ToList(), progress, ct); } catch (OperationCanceledException) { }
            }
            foreach (var x in items)
            {
                if (x.Error != null) continue;
                if (x.Job == null || x.Job.Code == int.MinValue || Cancelled(x.Job)) { x.Cancelled = true; continue; }
                if (!x.Good) x.Error = I18n.T(Explain(x.Job.Code)) + (string.IsNullOrEmpty(x.Job.Output) || x.Job.Code == -1223 ? "" : " — " + I18n.T(x.Job.Output));
            }
            return items;
        }
    }
}
