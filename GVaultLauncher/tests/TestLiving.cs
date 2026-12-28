using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--selftest folder --launch living": depth maps are made once, pictures come alive, and every switch and
    /// fault falls back to the plain picture. Needs model\depth.onnx beside the exe and no data\depth.
    /// </summary>
    static partial class SelfTest
    {
        static int RunLiving(LibraryStore store)
        {
            Settings old = Json.New().Deserialize<Settings>("{\"Motion\":true,\"GameVideos\":true}");
            Check("settings from 2.9: still MP4 video", !old.LivingPictures && old.PictureMovement == 5);
            store.Load();
            store.Settings.LivingPictures = true;
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = 0, Top = 0, ShowInTaskbar = false, ShowActivated = false, Topmost = true };
            shell.Loaded += delegate
            {
                shell.Send(Nav.Accept);
                Check("this graphics card can draw it", Living.Works);
                List<Game> all = shell.VisibleGames().Where(g => !g.IsApp).ToList();
                Ui.After(1500, () => Alive(all.Where(g => g.HeroPath != null).ToList(), all.FirstOrDefault(g => g.HeroPath == null && g.CoverPath != null), 0));
            };
            app.Run(shell);
            return Finish();
        }

        /// <summary>What is really on the screen: the effect is drawn by the graphics card, so Shot cannot see it.</summary>
        static void Screenshot(string name)
        {
            System.Drawing.Rectangle all = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(all.Width, all.Height))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(all.X, all.Y, 0, 0, b.Size);
                b.Save(Path.Combine(dir, name + ".jpg"), System.Drawing.Imaging.ImageFormat.Jpeg);
            }
        }

        static void Alive(List<Game> games, Game plain, int n)
        {
            if (n == games.Count) { Again(games, plain); return; }
            Game g = games[n];
            bool had = File.Exists(DepthMaps.FileFor(g.HeroPath));
            Stopwatch w = Stopwatch.StartNew();
            Reveal(g);
            WaitFor(() => B.Alive, 15, ok =>
            {
                Check(g.Title + ": alive after " + w.Elapsed.TotalSeconds.ToString("0.0") + " s" + (had ? " (map was there)" : ""), ok && File.Exists(DepthMaps.FileFor(g.HeroPath)));
                Ui.After(4300, () =>
                {
                    Screenshot("living" + n);
                    Check(g.Title + ": full effect, no zoom of its own", B.Alive && B.LivingPower > 0.99 && Math.Abs(B.Zoom - 1) < 0.001 && !B.ClipOn);
                    Alive(games, plain, n + 1);
                });
            });
        }

        static void Again(List<Game> games, Game plain)
        {
            Check("no temporary files left", Directory.GetFiles(Paths.Depth, "*.tmp").Length == 0);
            Game g = games[0];
            Stopwatch w = Stopwatch.StartNew();
            Reveal(g);
            WaitFor(() => B.Alive, 5, ok =>
            {
                Check("second visit: alive after " + w.Elapsed.TotalSeconds.ToString("0.0") + " s", ok && w.Elapsed.TotalSeconds < 1);
                Ui.After(2500, () => Cpu("living picture", () =>
                {
                    Check("no trailer by itself", !B.ClipOn);
                    double at = B.LivingSeconds;
                    B.PauseClip(true);
                    Ui.After(700, () =>
                    {
                        double held = B.LivingSeconds;
                        Ui.After(600, () =>
                        {
                            Check("another program in front: it rests", at > 1 && B.LivingSeconds == held);
                            B.PauseClip(false);
                            Ui.After(600, () => { Check("and goes on from there", B.LivingSeconds > held && B.LivingSeconds < held + 2); Switches(games, plain); });
                        });
                    });
                }));
            });
        }

        static void Switches(List<Game> games, Game plain)
        {
            shell.Settings.LivingPictures = false;
            shell.ApplyTheme();
            double zoom = B.Zoom;
            Ui.After(2000, () =>
            {
                Check("Living pictures off: slow zoom, " + zoom.ToString("0.000") + " to " + B.Zoom.ToString("0.000"), !B.Alive && B.Zoom > 1.04 && B.PictureVisible);
                shell.Settings.LivingPictures = true;
                shell.Settings.Motion = false;
                shell.ApplyTheme();
                Ui.After(900, () =>
                {
                    Check("Moving background off: a still picture", !B.Alive && B.Zoom == 1 && B.PictureVisible);
                    shell.Settings.Motion = true;
                    shell.ApplyTheme();
                    WaitFor(() => B.Alive, 4, ok =>
                    {
                        Check("on again without choosing another game", ok);
                        Plain(games, plain);
                    });
                });
            });
        }

        static void Plain(List<Game> games, Game plain)
        {
            if (plain == null) { report.AppendLine("note  every game has a background picture"); Trailer(games); return; }
            Reveal(plain);
            WaitFor(() => B.Alive, 2.5, ok => Ui.After(500, () =>
            {
                Check("only a cover (" + plain.Title + "): its colours, slowly moving", !ok && B.PictureVisible && B.Zoom > 1);
                Screenshot("living-cover");
                Trailer(games);
            }));
        }

        static void Trailer(List<Game> games)
        {
            // Any video will do as the user's own; a trailer part kept from before is one.
            string clip = Directory.Exists(Paths.Clips) ? Directory.GetFiles(Paths.Clips, "*.mp4").FirstOrDefault() : null;
            if (clip == null) { report.AppendLine("note  no video here: the user's own video was not checked"); Faults3(games); return; }
            Game g = games[1 % games.Count];
            string own = Path.Combine(dir, "own.mp4");
            File.Copy(clip, own, true);
            shell.SetClip(g, own, 0, false);
            Reveal(g);
            WaitFor(() => B.ClipVisible, 8, ok =>
            {
                Check("the user's own video still plays with 3D pictures", ok);
                shell.ClipMenu(g);
                Ui.After(500, () =>
                {
                    Shot("living-menu");
                    shell.Send(Nav.Back);
                    shell.SetClip(g, null, 0, false);
                    Ui.After(900, () => { Check("then back to the living picture", !B.ClipOn && B.Alive); Faults3(games); });
                });
            });
        }

        static void Faults3(List<Game> games)
        {
            // A damaged map is thrown away; without the model the old zoom takes over.
            Game g = games[games.Count - 1];
            string file = DepthMaps.FileFor(g.HeroPath), model = DepthMaps.Model;
            Reveal(games[0]);
            File.WriteAllText(file, "not a picture");
            DepthMaps.Model = Path.Combine(dir, "nothing.onnx");
            Ui.After(300, () =>
            {
                Reveal(g);
                Ui.After(2000, () =>
                {
                    Check("a damaged map: the picture zooms, the map is removed", !B.Alive && B.PictureVisible && B.Zoom > 1.04 && !File.Exists(file));
                    Reveal(games[0]);
                    Ui.After(300, () =>
                    {
                        Reveal(g);
                        Ui.After(2500, () =>
                        {
                            Check("no model: the picture zooms", !B.Alive && B.PictureVisible && B.Zoom > 1.04 && !File.Exists(file));
                            DepthMaps.Model = model;
                            shell.OpenSettings();
                            shell.Send(Nav.Down);
                            shell.Send(Nav.Down);
                            Ui.After(700, () => { Shot("living-settings"); shell.Close(); });
                        });
                    });
                });
            });
        }
    }
}
