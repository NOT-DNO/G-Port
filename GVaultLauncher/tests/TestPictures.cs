using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--launch pictures": the finder gives every game and app a wide picture, another one when asked, and one of its own without internet.</summary>
    static partial class SelfTest
    {
        static int RunPictures(LibraryStore store)
        {
            store.Load();
            store.Settings.Theme = "Classic";
            store.Settings.SetUp = true;
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(1500, () => { shell.Send(Nav.Accept); Ui.After(1500, WidePictures); }); };
            app.Run(shell);
            return Finish();
        }

        static void WidePictures()
        {
            // The copied library may have all its pictures already: some are taken away, in the copy only.
            foreach (Game x in shell.VisibleGames().Where(x => !x.IsApp && x.SteamId == null).Take(2).Concat(shell.VisibleGames().Where(x => x.Platform == "Emulator").Take(1)).ToList()) { x.Hero = x.CustomHero = null; x.WideSeen = null; }
            List<Game> bare = shell.Store.Games.Where(x => x.Installed && !x.Hidden && x.HeroPath == null).ToList();
            DateTime from = DateTime.Now;
            shell.Art.QueueMissing();
            Until(() => shell.Art.Pending == 0, 75, () =>
            {
                report.AppendLine("note: " + bare.Count + " without a picture, looked for in " + (DateTime.Now - from).TotalSeconds.ToString("0") + " s");
                foreach (Game x in bare) Check(x.Title + ": " + Path.GetFileName(x.HeroPath ?? "nothing"), x.HeroPath != null && x.HeroPath.EndsWith("_made.jpg") == (x.Platform == "Emulator"));
                Show(bare, 0, () =>
                {
                    Game one = bare.First(x => !x.IsApp);
                    string was = one.HeroPath;
                    shell.Art.Another(one);
                    Until(() => shell.Art.Pending == 0, 40, () =>
                    {
                        Check("another picture for " + one.Title + ": " + Path.GetFileName(one.HeroPath), one.HeroPath != null && one.HeroPath != was);
                        int apart = ArtService.Apart(was, one.HeroPath);
                        Check("and it looks different (" + apart + " of 256)", apart >= 56);
                        shell.Go("Games");
                        shell.Home.Reveal(one);
                        Ui.After(1500, () =>
                        {
                            Screen("p-another");
                            shell.Store.Settings.OnlineArt = false;
                            Game lost = bare.Last(x => x.IsApp), none = new Game { Id = "user_none", Title = "Zxqv Nothing", Platform = "PC", Launch = "uri", Target = "x:", Installed = true, Source = Scanner.Manual };
                            lost.Hero = null;
                            shell.Store.Games.Add(none);
                            shell.Art.Queue(lost);
                            shell.Art.Queue(none);
                            Until(() => shell.Art.Pending == 0, 20, () =>
                            {
                                Check("made without internet: " + Path.GetFileName(lost.HeroPath) + ", " + Path.GetFileName(none.HeroPath), lost.HeroPath != null && none.HeroPath != null);
                                Ui.After(800, () => Show(new List<Game> { lost, none }, 100, () => shell.Close()));
                            });
                        });
                    });
                });
            });
        }

        static void Until(Func<bool> so, int seconds, Action then)
        {
            if (so()) { then(); return; }
            if (seconds <= 0) { Check("done in time", false); then(); return; }
            Ui.After(1000, () => Until(so, seconds - 1, then));
        }

        static void Show(List<Game> list, int from, Action then)
        {
            Action<int> one = null;
            one = n =>
            {
                if (n == list.Count) { then(); return; }
                shell.Go(list[n].IsApp ? "Apps" : "Games");
                shell.Home.Reveal(list[n]);
                Ui.After(1300, () => { Screen("p-" + (from + n) + "-" + Titles.Safe(list[n].Title)); one(n + 1); });
            };
            one(0);
        }
    }
}