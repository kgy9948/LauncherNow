using System;
using System.Drawing;
using NowKit;

namespace LauncherNow
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Kit.Meta = new AppMeta
            {
                Name = "LauncherNow", Repo = "kgy9948/LauncherNow", Brand = Color.FromArgb(0x4F, 0x6B, 0xFF),
                DescKo = "Now 시리즈 런처 · 컴패니언", DescEn = "Now series launcher and companion",
                NeedsAdmin = false, ExtraThemes = true, Cli = false,
            };
            if (Updater.HandleApplyUpdate(args)) return 0;
            if (args.Length >= 3 && args[0] == "--worker") return Ops.Worker(args[1], args[2]);
            if (args.Length >= 2 && args[0] == "--shot") { DevShot.Run(args, () => { Catalog.LoadLocal(); return new MainForm(); }); return 0; }
            if (!Kit.SingleInstance()) return 0;
            Catalog.LoadLocal();
            Kit.RunGui(() => new MainForm());
            return 0;
        }
    }
}
