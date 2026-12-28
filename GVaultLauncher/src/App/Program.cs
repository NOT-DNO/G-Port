using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GVault
{
    static class Program
    {
        /// <summary>Opened by the setup program, which still covers the screen.</summary>
        internal static bool AfterSetup;
        /// <summary>When the silk of the setup program began, in ticks of the Stopwatch, or 0. The welcome screen goes on with it.</summary>
        internal static long SilkFrom;

        [STAThread]
        static int Main(string[] args)
        {
            int setup = Array.IndexOf(args, "--after-setup");
            AfterSetup = setup >= 0;
            if (AfterSetup && setup + 1 < args.Length) long.TryParse(args[setup + 1], out SilkFrom);
            if (args.Length == 2 && args[0] == "--upscale") return UpscaleMaker.Run(args[1]); // see Upscaler
            if (args.Length == 4 && args[0] == "--depth") return DepthMaker.Run(args[1], args[2], args[3]); // see DepthMaps
#if TESTS
            int test = Array.IndexOf(args, "--selftest");
            if (test >= 0 && test + 1 < args.Length)
            {
                int launch = Array.IndexOf(args, "--launch");
                return SelfTest.Run(Path.GetFullPath(args[test + 1]), launch >= 0 && launch + 1 < args.Length ? args[launch + 1] : null);
            }
#endif

            bool first;
            using (Mutex one = new Mutex(true, "GVaultLauncher.Single", out first))
            {
                if (!first)
                {
                    Shell.PostMessage((IntPtr)0xFFFF, Shell.ShowMessage, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                try
                {
                    Paths.BringOver();
                    Quicker();
                    LibraryStore store = new LibraryStore();
                    store.Load();
                    Lang.Use(store.Settings.Language);
                    Application app = NewApp();
                    Shell w = new Shell(store, false);
                    w.ApplyWindow();
                    return app.Run(w);
                }
                catch (Exception e)
                {
                    Log.Write("FATAL " + e);
                    MessageBox.Show(Lang.F("G-Port ran into a problem and has to close.\n\n{0}\n\nDetails are in data\\log.txt.", e.Message), "G-Port", MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.OK, Lang.Rtl ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : MessageBoxOptions.None);
                    return 1;
                }
            }
        }

        /// <summary>Windows notes what the start needs, and next time prepares it on the other processor cores.</summary>
        internal static void Quicker()
        {
            try
            {
                Directory.CreateDirectory(Paths.Cache);
                System.Runtime.ProfileOptimization.SetProfileRoot(Paths.Cache);
                System.Runtime.ProfileOptimization.StartProfile("start.profile");
            }
            catch (Exception e) { Log.Error("Preparing a quicker start", e); }
        }

        public static Application NewApp()
        {
            System.Threading.ThreadPool.SetMinThreads(32, 32); // most of them wait for websites; more than this many come only two a second
            Application app = new Application();
            app.DispatcherUnhandledException += (o, e) =>
            {
                Log.Write("UNHANDLED " + e.Exception);
                e.Handled = app.MainWindow != null && app.MainWindow.IsLoaded; // keep a console-style UI alive over a glitch
            };
            return app;
        }
    }
}
