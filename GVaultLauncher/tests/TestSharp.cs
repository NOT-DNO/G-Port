using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>"--launch sharp-Sky" or "sharp-Sky-Arabic": the picture upscaler, pulling the volume with the mouse, and the light on tabs under the mouse.</summary>
    static partial class SelfTest
    {
        static int RunSharp(LibraryStore store, string mode)
        {
            string look = mode.Split('-')[1].Replace("_", " ");
            store.Load();
            store.Settings.Theme = look;
            store.Settings.Language = mode.EndsWith("Arabic") ? "Arabic" : "English";
            store.Settings.LivingPictures = true;
            store.Settings.Upscaler = "Off";
            store.Settings.SetUp = true;
            Lang.Use(store.Settings.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { shell.Send(Nav.Accept); Ui.After(1500, OldPicture); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        /// <summary>A game gets a small, old picture. The upscaler makes it sharp while it is on the screen.</summary>
        static void OldPicture()
        {
            Game g = shell.VisibleGames().Where(x => !x.IsApp && x.HeroPath != null).OrderByDescending(x => x.LastPlayed).First();
            string old = Path.Combine(dir, "old.jpg");
            BitmapSource b = new BitmapImage(new Uri(g.HeroPath));
            JpegBitmapEncoder j = new JpegBitmapEncoder { QualityLevel = 80 };
            j.Frames.Add(BitmapFrame.Create(new TransformedBitmap(b, new ScaleTransform(960.0 / b.PixelWidth, 960.0 / b.PixelWidth))));
            using (FileStream f = File.Create(old)) j.Save(f);
            g.CustomHero = old;
            shell.Home.Refresh();
            shell.Home.Reveal(g);
            bool own = shell.Airy || shell.Evened;
            Ui.After(2600, () =>
            {
                Screen("s-1-old");
                Check("off: nothing is made", Upscaler.Better(old) == old && Upscaler.Made == 0);
                foreach (string size in new[] { "4K" }) shell.Settings.Upscaler = size;
                var w = System.Diagnostics.Stopwatch.StartNew();
                shell.ApplyUpscaler();
                List<double> frames = new List<double>();
                var one = System.Diagnostics.Stopwatch.StartNew();
                EventHandler look = delegate { frames.Add(one.Elapsed.TotalMilliseconds); one.Restart(); };
                CompositionTarget.Rendering += look;
                WaitFor(() => Upscaler.Better(old) != old, 30, made =>
                {
                    CompositionTarget.Rendering -= look;
                    string size = "";
                    if (made) using (FileStream f = File.OpenRead(Upscaler.Better(old))) { BitmapFrame x = BitmapDecoder.Create(f, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0]; size = x.PixelWidth + "x" + x.PixelHeight; }
                    Check("4K: made in " + w.Elapsed.TotalSeconds.ToString("0.0") + " s, " + size, made && size.EndsWith("x2160"));
                    report.AppendLine("frames meanwhile: " + frames.Count + ", " + (frames.Count / w.Elapsed.TotalSeconds).ToString("0") + " fps, longest " + frames.DefaultIfEmpty(0).Max().ToString("0") + " ms");
                    Ui.After(2200, () =>
                    {
                        Screen("s-2-sharp");
                        if (!own) Check("and on the screen: " + B.PictureSize, B.PictureSize.EndsWith("x2160"));
                        Check("the user's own file is as it was", new BitmapImage(new Uri(old)).PixelWidth == 960);
                        shell.Settings.Upscaler = "1080p";
                        shell.ApplyUpscaler();
                        Ui.After(250, () => Upscaler.Rest(true)); // as if a game had started in the middle of it; the window sees that there is none and lets it go on
                        WaitFor(() => Upscaler.Better(old) != old, 20, smaller => Ui.After(1500, () =>
                        {
                            Check("another size works as well, also when a game starts in the middle" + (own ? "" : ": " + B.PictureSize), smaller && (own || B.PictureSize.EndsWith("x1080")));
                            Pulling();
                        }));
                    });
                });
            });
        }

        static void Mouse1(UIElement e, RoutedEvent what)
        {
            Shell.MouseMoved = true;
            e.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = what });
        }

        static void Button(UIElement e, RoutedEvent what) { e.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = what }); }

        static void Pulling()        {
            shell.Push(new SettingsScreen(shell, "Sound"));
            Ui.After(900, () =>
            {
                SettingsScreen s = (SettingsScreen)shell.Front;
                List<LevelBar> bars = s.Bars;
                Check("three volumes to pull", bars.Count == 3);
                Settings o = shell.Settings;
                List<int> heard = new List<int>();
                for (int x = 0; x <= (int)bars[1].Width; x += 5) { bars[1].Hold(x); if (heard.Count == 0 || heard[heard.Count - 1] != o.MusicVolume) heard.Add(o.MusicVolume); }
                Check("pulled from left to right it goes through every level: " + string.Join(" ", heard), heard.SequenceEqual(Enumerable.Range(0, 11)));
                bars[1].Hold(bars[1].Width * 0.31);
                bars[1].LetGo();
                Check("let go at 3, and saved", o.MusicVolume == 3 && File.ReadAllText(Paths.Settings).Contains("\"MusicVolume\":3"));
                bars[2].Hold(-40);
                bars[2].LetGo();
                Check("pulled past the end it is off", o.EffectsVolume == 0);
                bars[2].Hold(bars[2].Width * 0.6); bars[2].LetGo();
                // The button of the mouse itself, wherever the pointer is: the bar takes it, and the row must not hear a click as well.
                Button(bars[0], Mouse.MouseDownEvent);
                bool took = bars[0].Held;
                int there = o.GameMusicVolume;
                Button(bars[0], Mouse.MouseUpEvent);
                Check("the button goes down and up: held, let go, and the row does nothing of its own", took && !bars[0].Held && o.GameMusicVolume == there && shell.Front == s);
                bars[0].Hold(bars[0].Width * 0.4); bars[0].LetGo();
                Ui.After(400, () =>
                {
                    Screen("s-3-sound");
                    shell.GoBack();
                    shell.Push(new SettingsScreen(shell, "Background", 3));
                    Ui.After(700, () => { Check("the upscaler is in the settings", ((SettingsScreen)shell.Front).Every.Any(p => p.Value.Any(x => x.Name == Lang.T("Picture upscaler")))); Screen("s-4-background"); shell.GoBack(); Tabs(new Queue<string>(new[] { "Store", "Library", "Hub" })); });
                });
            });
        }

        static IEnumerable<T> Under1<T>(DependencyObject o) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                DependencyObject c = VisualTreeHelper.GetChild(o, i);
                if (c is T) yield return (T)c;
                foreach (T x in Under1<T>(c)) yield return x;
            }
        }

        static RenderTargetBitmap Photo(FrameworkElement e)
        {
            Point p = e.TranslatePoint(new Point(-4, -4), shell), q = e.TranslatePoint(new Point(e.ActualWidth + 4, e.ActualHeight + 4), shell);
            Rect r = new Rect(p, q);
            RenderTargetBitmap b = new RenderTargetBitmap((int)Math.Max(4, r.Width), (int)Math.Max(4, r.Height), 96, 96, PixelFormats.Pbgra32);
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext d = v.RenderOpen()) d.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None }, null, new Rect(0, 0, r.Width, r.Height));
            b.Render(v);
            return b;
        }

        static byte[] Pixels(FrameworkElement e) { return Pixels(Photo(e)); }
        static byte[] Pixels(BitmapSource b)
        {
            byte[] a = new byte[b.PixelWidth * b.PixelHeight * 4];
            b.CopyPixels(a, b.PixelWidth * 4, 0);
            return a;
        }

        static int pairs;
        /// <summary>One file with a thing as it is and, beside it, under the pointer: to look at.</summary>
        static void Pair(string page, BitmapSource a, BitmapSource b)
        {
            DrawingVisual v = new DrawingVisual();
            double w = Math.Min(460, a.Width), h = Math.Min(230, a.Height);
            using (DrawingContext d = v.RenderOpen())
            {
                d.DrawRectangle(new SolidColorBrush(shell.Airy ? Color.FromRgb(150, 196, 224) : Color.FromRgb(34, 38, 48)), null, new Rect(0, 0, 2 * w + 60, h + 40));
                d.PushClip(new RectangleGeometry(new Rect(20, 20, w, h)));
                d.DrawImage(a, new Rect(20, 20, a.Width, a.Height));
                d.Pop();
                d.PushClip(new RectangleGeometry(new Rect(w + 40, 20, w, h)));
                d.DrawImage(b, new Rect(w + 40, 20, b.Width, b.Height));
            }
            RenderTargetBitmap r = new RenderTargetBitmap((int)(2 * w + 60), (int)(h + 40), 96, 96, PixelFormats.Pbgra32);
            r.Render(v);
            PngBitmapEncoder p = new PngBitmapEncoder();
            p.Frames.Add(BitmapFrame.Create(r));
            using (FileStream f = File.Create(Path.Combine(dir, "h-" + (pairs++).ToString("00") + "-" + page + ".png"))) p.Save(f);
        }

        /// <summary>The pointer comes to a tab that is not open: the tab must look different, and as before when it is gone.</summary>
        static void Tabs(Queue<string> places)
        {
            if (places.Count == 0) { Others(new Queue<string>(new[] { "Hub", "Library", "Search", "Look", "Controls", "Game", "Games" })); return; }
            string place = places.Dequeue();
            shell.Go(place);
            Ui.After(1800, () =>
            {
                HashSet<string> names = new HashSet<string>(StoreScreen.Names.Concat(new[] { "Library news", "Latest news" }).Select(Lang.T).Concat(shell.VisibleGames().Select(g => Lang.Maybe(g.Platform))).Concat(new[] { Lang.Maybe("All"), Lang.Maybe("Favorites") }));
                List<FrameworkElement> tabs = Under1<TextBlock>((DependencyObject)shell.Front).Where(t => t.IsVisible && names.Contains(t.Text)).Select(t => { DependencyObject p = t; while (p != null && !(p is Border && ((Border)p).Cursor == Cursors.Hand)) p = VisualTreeHelper.GetParent(p); return (FrameworkElement)p; }).Where(x => x != null && x.ActualHeight < 90).Distinct().Take(6).ToList();
                if (tabs.Count < 2) { report.AppendLine("note " + place + ": no tabs"); if (place == "Store") Check("the store has tabs", shell.Tiled || shell.Calm); Tabs(places); return; }
                FrameworkElement last = tabs[1];
                byte[] a = Pixels(last);
                Mouse1(last, Mouse.MouseEnterEvent);
                Ui.After(350, () =>
                {
                    byte[] b = Pixels(last);
                    Screen("s-5-" + place.ToLowerInvariant());
                    Mouse1(last, Mouse.MouseLeaveEvent);
                    Ui.After(350, () =>
                    {
                        byte[] c = Pixels(last);
                        double lit = a.Length != b.Length ? 99 : a.Zip(b, (x, y) => Math.Abs(x - y)).Average(), after = a.Length != c.Length ? 99 : a.Zip(c, (x, y) => Math.Abs(x - y)).Average();
                        Check(place + ": " + tabs.Count + " tabs, one under the mouse lights up (" + lit.ToString("0.0") + ") and goes back (" + after.ToString("0.0") + ")", lit > 2 && after < 0.6);
                        Tabs(places);
                    });
                });
            });
        }

        /// <summary>A click could reach it. The window of a test takes no real mouse, so its own switch does not count.</summary>
        static bool Reached(DependencyObject e)
        {
            for (; e != null && e != shell; e = VisualTreeHelper.GetParent(e)) if (false.Equals(e.ReadLocalValue(UIElement.IsHitTestVisibleProperty))) return false;
            return true;
        }

        /// <summary>Everything else that can be clicked: two of each kind on every page, and each kind must look different under the pointer.</summary>
        static void Others(Queue<string> pages)
        {
            if (pages.Count == 0) { shell.Close(); return; }
            string page = pages.Dequeue();
            shell.Go("Games");
            if (page == "Look" || page == "Controls") shell.Push(new SettingsScreen(shell, page));
            else if (page == "Game") shell.Push(new GameScreen(shell, shell.VisibleGames().Where(x => !x.IsApp).OrderByDescending(x => Achievements.Known(x) != null).First()));
            else if (page != "Games") shell.Go(page);
            Ui.After(1900, () =>
            {
                Dictionary<string, double> kinds = new Dictionary<string, double>();
                Queue<KeyValuePair<string, FrameworkElement>> all = new Queue<KeyValuePair<string, FrameworkElement>>();
                foreach (FrameworkElement e in Under1<FrameworkElement>(page == "Games" ? (DependencyObject)shell.Home : shell.Front))
                {
                    object c = e.ReadLocalValue(FrameworkElement.CursorProperty);
                    if ((c != Cursors.Hand && c != Cursors.IBeam) || !e.IsVisible || !Reached(e) || e.ActualWidth < 8 || e.ActualHeight < 8 || e.ActualWidth > 1300) continue;
                    Point p = e.TranslatePoint(new Point(e.ActualWidth / 2, e.ActualHeight / 2), shell);
                    if (p.X < 0 || p.X > 1920 || p.Y < 0 || p.Y > 1080) continue;
                    string kind = e.GetType().Name + " " + Math.Round(e.ActualHeight) + " high, " + (Under1<TextBlock>(e).Select(t => t.Text).FirstOrDefault(t => t.Length > 1) == null ? "no words" : "words") + ", in " + VisualTreeHelper.GetParent(e).GetType().Name;
                    if (all.Count(x => x.Key == kind) < 2) all.Enqueue(new KeyValuePair<string, FrameworkElement>(kind, e));
                }
                Next(page, all, kinds, () => Others(pages));
            });
        }

        static void Next(string page, Queue<KeyValuePair<string, FrameworkElement>> all, Dictionary<string, double> kinds, Action then)
        {
            while (all.Count > 0 && !all.Peek().Value.IsVisible) all.Dequeue();
            if (all.Count == 0)
            {
                string[] still = kinds.Where(x => x.Value < 0.4).Select(x => "\n        " + x.Key).ToArray();
                report.AppendLine("note " + page + ": " + kinds.Count + " kinds of things to click, " + still.Length + " without a light of their own" + string.Concat(still));
                then();
                return;
            }
            KeyValuePair<string, FrameworkElement> one = all.Dequeue();
            BitmapSource first = Photo(one.Value);
            byte[] a = Pixels(first);
            Mouse1(one.Value, Mouse.MouseEnterEvent);
            Ui.After(280, () =>
            {
                BitmapSource second = Photo(one.Value);
                byte[] b = Pixels(second);
                if (!(one.Value is Pill)) Pair(page, first, second);
                if (page == "Games" && one.Value is Card) Screen("s-6-cover-" + all.Count); // the edge round a cover is outside of it
                Mouse1(one.Value, Mouse.MouseLeaveEvent);
                double lit = a.Length != b.Length ? 99 : a.Zip(b, (x, y) => Math.Abs(x - y)).Average(), was;
                string words = Under1<TextBlock>(one.Value).Select(t => t.Text).FirstOrDefault(t => t.Length > 1);
                string key = one.Key + (words == null ? "" : ", like \"" + words + "\"");
                string same = kinds.Keys.FirstOrDefault(k => k.StartsWith(one.Key));
                if (same == null) kinds[key] = lit; else { was = kinds[same]; kinds[same] = Math.Max(was, lit); }
                Ui.After(220, () => Next(page, all, kinds, then));
            });
        }
    }
}