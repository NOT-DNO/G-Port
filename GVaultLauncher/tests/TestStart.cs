using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GVault
{
    /// <summary>"--selftest folder --launch start" (or startarabic): the first opening, and a library with pictures but no video or music.</summary>
    static partial class SelfTest
    {
        static int RunStart(LibraryStore store, bool arabic)
        {
            store.Load();
            Check("the first opening asks", !store.Settings.SetUp);
            store.Settings.Language = arabic ? "Arabic" : "English";
            ScanResult r = Scanner.Run(store.Settings, null);
            store.Merge(r);
            Emulators.Found = r.Emulators;
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { shell.Art.QueueMissing(); Ui.After(2000, Opening); };
            app.Run(shell);
            Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            foreach (string s in cut.OrderBy(x => x)) report.AppendLine("cut   " + s);
            return Finish();
        }

        static void Opening()
        {
            shell.StartOver();
            Ui.After(1800, () =>
            {
                Shot("start-1-welcome");
                Tap(Key.Enter);
                Ui.After(1000, Sound);
            });
        }

        /// <summary>The sound comes first. Everything can be changed, or skipped.</summary>
        static void Sound()
        {
                Settings o = shell.Settings;
                int music = o.MusicVolume, games = o.GameMusicVolume, effects = o.EffectsVolume;
                Check("the sound comes first", shell.Front is SoundSetup);
                Check("with music to hear it by", !shell.Audio.Silent);
                bool ar = Lang.Rtl;
                Tap(ar ? Key.Left : Key.Right); Tap(ar ? Key.Left : Key.Right);
                Check("the arrow makes the menu music louder", o.MusicVolume == music + 2);
                shell.Send(Nav.Down); for (int i = 0; i < 12; i++) shell.Send(Nav.Left);
                Check("game music down to off, and no further", o.GameMusicVolume == 0);
                shell.Send(Nav.Down); shell.Front.OnWheel(1);
                Check("the wheel works, on this one only", o.EffectsVolume == effects + 1 && o.MusicVolume == music + 2 && o.GameMusicVolume == 0);
                Ui.After(400, () =>
                {
                Shot("start-1b-sound"); Look("sound");
                shell.Send(Nav.Down); shell.Send(Nav.Left);
                shell.Send(Nav.Accept);
                Check("Skip setup puts it back and goes to the games", shell.Front is HomeScreen && o.SetUp && o.MusicVolume == music && o.GameMusicVolume == games && o.EffectsVolume == effects);
                o.SetUp = false;
                shell.SetupStep(null, 0);
                shell.Send(Nav.Back);
                Check("before the first step is the welcome screen", shell.Front is Welcome);
                shell.Dismiss(shell.Front);
                Check("and then the first step again", shell.Front is SoundSetup);
                shell.Send(Nav.Left); shell.Send(Nav.Menu);
                Check("Continue keeps and saves it", !(shell.Front is SoundSetup) && File.ReadAllText(Paths.Settings).Contains("\"MusicVolume\":" + (music - 1)));
                o.MusicVolume = music;
                Ui.After(1000, () =>
                {
                    FirstTime f = shell.Front as FirstTime;
                    Check("then it asks for a name", f != null);
                    shell.SetDevice(PadKind.Keyboard);
                    shell.SendText("Sa"); shell.SendText("mx"); Tap(Key.Back); shell.SendText(" 7");
                    Check("typing works, and so does Backspace: " + f.Typed, f.Typed == "Sam 7");
                    Check("shortcuts wait until it is done", !Tap(Key.F1) && shell.Front == f);
                    Tap(Key.Enter);
                    shell.Send(Nav.Right); shell.Send(Nav.Right); shell.Send(Nav.Accept);
                    Check("a logo is chosen: " + shell.Settings.Avatar, shell.Settings.Avatar == Logo.All[1].Id);
                    Ui.After(600, () =>
                    {
                        Shot("start-2-profile"); Look("profile");
                        for (int i = 0; i < 6; i++) shell.Send(Nav.Down); // past every row of logos
                        shell.Send(Nav.Accept);
                        Ui.After(900, () =>
                        {
                            string saved = File.ReadAllText(Paths.Settings);
                            Check("name and logo are saved", saved.Contains("\"PlayerName\":\"Sam 7\"") && saved.Contains("\"Avatar\":\"" + Logo.All[1].Id + "\"") && saved.Contains("\"SetUp\":false"));
                            Pictures(() =>
                            {
                                Check("then the games", shell.Front is HomeScreen && File.ReadAllText(Paths.Settings).Contains("\"SetUp\":true"));
                                Shot("start-3-home");
                                shell.ShowModal(new PickLogo(shell));
                                Ui.After(500, () => { Shot("start-4-picklogo"); Look("logos"); shell.Send(Nav.Back); Nameless(); });
                            });
                        });
                    });
                });
            });
        }

        /// <summary>Video, 3D or still, then the switches, and the way back.</summary>
        static void Pictures(Action then)
        {
            Settings o = shell.Settings;
            bool motion = o.Motion, living = o.LivingPictures, clock = o.Clock24, intro = o.Intro, full = o.Fullscreen, starts = shell.StartsWithWindows;
            PictureSetup p = shell.Front as PictureSetup;
            Check("then what is behind the games", p != null && p.Chosen == 0);
            shell.Send(Nav.Left);
            Check("the first choice stays the first", p.Chosen == 0);
            shell.Send(Nav.Right);
            Check("3D picture", o.Motion && o.LivingPictures);
            Ui.After(700, () =>
            {
                Shot("start-2b-pictures"); Look("pictures");
                shell.Send(Nav.Right); shell.Send(Nav.Right);
                Check("still picture", !o.Motion && p.Chosen == 2);
                shell.Send(Nav.Down); shell.Send(Nav.Left); shell.Send(Nav.Accept);
                Check("Skip setup here puts the video back", shell.Front is HomeScreen && o.Motion == motion && o.LivingPictures == living);
                o.SetUp = false;
                shell.SetupStep(null, 2);
                shell.Send(Nav.Back);
                FirstTime f = shell.Front as FirstTime;
                Check("Back goes to the profile, with the name still there", f != null && f.Typed == "Sam 7");
                shell.Send(Nav.Menu);
                shell.Send(Nav.Right); shell.Send(Nav.Accept); shell.Send(Nav.Accept);
                SharpSetup sharp = shell.Front as SharpSetup;
                string first = sharp == null ? "" : sharp.Choice;
                Check("then how sharp the pictures are, as the screen is", sharp != null && first == Upscaler.Chosen(new Settings()));
                while (sharp.Choice != "4K") { shell.Send(Nav.Down); shell.Send(Nav.Accept); }
                Check("4K is chosen, and used", o.Upscaler == "4K");
                Shot("start-2b2-sharp"); Look("sharp");
                shell.Send(Nav.Down); shell.Send(Nav.Accept);
                Check("and saved", File.ReadAllText(Paths.Settings).Contains("\"Upscaler\":\"4K\"") && Upscaler.Lines == (Upscaler.Works ? 2160 : 0));
                o.Upscaler = ""; shell.ApplyUpscaler();
                Check("Continue keeps the 3D picture", shell.Front is ExtrasSetup && File.ReadAllText(Paths.Settings).Contains("\"LivingPictures\":true"));
                shell.Send(Nav.Down); shell.Send(Nav.Accept);
                shell.Send(Nav.Right); shell.Send(Nav.Accept);
                Check("the switches work", o.Intro == !intro && o.Clock24);
                Check("the others are as they were", o.Fullscreen == full && shell.StartsWithWindows == starts);
                Ui.After(500, () =>
                {
                    Shot("start-2c-extras"); Look("extras");
                    shell.Send(Nav.Down); shell.Send(Nav.Accept);
                    Check("Continue saves them", File.ReadAllText(Paths.Settings).Contains("\"Clock24\":true"));
                    Check("then the games are made ready", shell.Front is ReadySetup);
                    shell.Send(Nav.Back);
                    Check("Back goes to the switches", shell.Front is ExtrasSetup);
                    shell.Send(Nav.Menu);
                    shell.Send(Nav.Left);
                    Shot("start-2d-ready"); Look("ready");
                    shell.Send(Nav.Accept);
                    o.Clock24 = clock; o.Intro = intro; o.LivingPictures = living; o.Motion = motion;
                    shell.ApplyTheme();
                    Ui.After(900, then);
                });
            });
        }

        /// <summary>Without a name typed, the player is called G-Port.</summary>
        static void Nameless()
        {
            Check("every logo can be read", Logo.All.All(l => !l.HasPicture || (l.Picture(true) != null && l.Picture(false) != null)));
            foreach (string before in new[] { AppInfo.Name, Environment.UserName, "Sam 7" })
            {
                shell.Settings.PlayerName = before;
                System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
                FirstTime f = new FirstTime(shell);
                shell.Push(f);
                report.AppendLine("      made in " + w.ElapsedMilliseconds + " ms");
                if (before == "Sam 7") shell.SendText("\0"); // typed, then cleared
                bool empty = f.Typed == "";
                shell.Send(Nav.Down); shell.Send(Nav.Down); shell.Send(Nav.Down); shell.Send(Nav.Down); shell.Send(Nav.Down); shell.Send(Nav.Accept);
                Check("no name typed: it becomes G-Port", empty && shell.PlayerName == "G-Port" && File.ReadAllText(Paths.Settings).Contains("\"PlayerName\":\"G-Port\"") && shell.Front is PictureSetup);
                shell.GoBack();
            }
            shell.Settings.PlayerName = "Sam 7";
            shell.EditName();
            shell.SendText("\0"); shell.Send(Nav.Accept);
            Check("the same when the name is cleared later", shell.PlayerName == "G-Port");
            Calm();
        }

        /// <summary>The home row has a game's picture behind it, with music. So has the library, but silent and without a video.</summary>
        static void Calm()
        {
            Reveal(A);
            Ui.After(2500, () =>
            {
                Check("home: the game's picture is behind it", shell.Backdrop.PictureVisible);
                Heard("home: there is music", 0, () =>
                {
                shell.Go("Library");
                shell.Send(Nav.Right);
                Ui.After(6000, () =>
                {
                    Shot("start-5-library");
                    Check("library: the menu music", !shell.Audio.Silent);
                    Check("library: the game's picture, no video", shell.Backdrop.PictureVisible && !shell.Backdrop.ClipOn && shell.Focused != null);
                    shell.Go("Games");
                    Reveal(A);
                    Ui.After(2500, () =>
                    {
                        Check("home again: the picture is back", shell.Backdrop.PictureVisible);
                        Heard("home again: the music is back", 0, shell.Close);
                    });
                });
                });
            });
        }

        /// <summary>A track may have to be looked up first, so this waits up to 12 seconds.</summary>
        static void Heard(string what, int tries, Action then)
        {
            if (shell.Audio.Silent && tries < 40) { Ui.After(300, () => Heard(what, tries + 1, then)); return; }
            Check(what + " (" + (shell.Audio.PlayingFile == null ? "menu music" : "the game's own") + ")", !shell.Audio.Silent);
            then();
        }
    }
}
