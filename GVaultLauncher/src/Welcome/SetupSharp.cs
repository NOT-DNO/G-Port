using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>How large and sharp the background pictures are made. One of the user's own pictures shows it: small and old on one side, after the upscaler on the other.</summary>
    public class SharpSetup : SetupStep
    {
        class Item { public Band Box; public Border Dot, Heart; public TextBlock Name; }

        const double Top = 356, W = 800, H = 450, High = 112;
        static readonly string[] About = { "Pictures stay as they are.", "Full HD, for most screens.", "Sharper, for 1440p screens.", "The sharpest, for 4K screens and TVs." };

        readonly List<Item> items = new List<Item>();
        readonly Grid view = new Grid { Width = W, Height = H, Background = Ui.Clear };
        readonly Border before, after, line;
        readonly TextBlock old1, new1; // the names of the two sides
        readonly RectangleGeometry cut = new RectangleGeometry(new Rect(W, 0, 0, H));
        readonly TranslateTransform place = new TranslateTransform(W, 0);
        readonly string was;
        static readonly DependencyProperty SplitProperty = DependencyProperty.Register("Split", typeof(double), typeof(SharpSetup), new PropertyMetadata(1.0, (o, e) => ((SharpSetup)o).Split((double)e.NewValue)));
        int zone; // the four, then the buttons

        public SharpSetup(Shell s) : base(s, 3, "Sharper pictures", "AI makes old and small background pictures large and sharp.")
        {
            was = s.Settings.Upscaler;
            CornerRadius r = new CornerRadius(22);
            before = Ui.Unmirrored(new Border { CornerRadius = r });
            after = Ui.Unmirrored(new Border { CornerRadius = r, Clip = cut });
            line = new Border { Width = 4, Background = Ui.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-2, 0, 0, 0), RenderTransform = place, Opacity = 0, IsHitTestVisible = false };
            old1 = Starter.Text(Lang.T("Old picture"), 24, Ui.White);
            new1 = Starter.Text("", 24, Ui.White);
            Ui.Unmirrored(view);
            view.Children.Add(new Border { CornerRadius = r, Background = Starter.Track, Opacity = 0.4 });
            foreach (UIElement e in new UIElement[] { before, after, line }) view.Children.Add(e);
            view.Children.Add(Ui.At(new Border { Background = Ui.Solid(150, 0, 0, 0), CornerRadius = new CornerRadius(17), Padding = new Thickness(18, 3, 18, 8), Child = old1 }, HorizontalAlignment.Left, VerticalAlignment.Bottom, 20, 0, 0, 20));
            view.Children.Add(Ui.At(new Border { Background = Ui.Solid(150, 0, 0, 0), CornerRadius = new CornerRadius(17), Padding = new Thickness(18, 3, 18, 8), Child = new1, Opacity = 0 }, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 20, 20));
            view.MouseMove += delegate(object o, MouseEventArgs e) { if (Shell.MouseMoved && line.Opacity > 0) To(e.GetPosition(view).X / W); };
            view.MouseLeave += delegate { if (line.Opacity > 0) Sweep(); };
            Put(view, Left + 47, Top);
            for (int i = 0; i < Upscaler.Choices.Length; i++) Add(i);
            zone = Chosen;
            Unloaded += delegate { BeginAnimation(SplitProperty, null); };
            Game g = s.VisibleGames().Where(x => !x.IsApp && x.HeroPath != null).OrderByDescending(x => x.LastPlayed).FirstOrDefault();
            if (g != null) Images.Load(g.HeroPath, 1920, b => { if (b != null) Show(b); else Drawn(); }); else Drawn();
            Paint();
        }

        int Chosen { get { return Array.IndexOf(Upscaler.Choices, Upscaler.Chosen(S.Settings)); } }
        /// <summary>For the self-test.</summary>
        public string Choice { get { return Upscaler.Chosen(S.Settings); } }
        public bool Compared { get { return sizes[3] != null; } }

        /// <summary>No game has a picture yet: a drawn one, made on a thread of its own.</summary>
        void Drawn()
        {
            Thread t = new Thread(() => { BitmapSource b = Scenes.Get(1); Dispatcher.BeginInvoke((Action)(() => Show(b))); });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        // The sample is made once: whoever comes back to this page finds it.
        // What is seen of it is only a small part, as large as if one stood close to the screen: so the dots of every size are to be seen.
        const double Part = 0.12;
        static BitmapSource old, big;
        static readonly BitmapSource[] sizes = new BitmapSource[4]; // of the part, one for every choice
        static Rect part;
        static bool making;
        static event Action Made;
        /// <summary>The setup is over.</summary>
        public static void Forget() { old = big = null; Array.Clear(sizes, 0, 4); }

        /// <summary>The part with most to see in it, not too near to an edge.</summary>
        static Rect Lively(BitmapSource b)
        {
            const int w = 192, h = 108;
            byte[] a = new byte[w * h * 4];
            new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform((double)w / b.PixelWidth, (double)h / b.PixelHeight)), PixelFormats.Bgr32, null, 0).CopyPixels(new Int32Rect(0, 0, w, h), a, w * 4, 0);
            Func<int, int, double> at = (x, y) => 0.6 * a[(y * w + x) * 4 + 1] + 0.3 * a[(y * w + x) * 4 + 2] + 0.1 * a[(y * w + x) * 4];
            int pw = (int)(w * Part), ph = (int)(h * Part);
            double best = -1;
            Rect r = new Rect(0.5 - Part / 2, 0.5 - Part / 2, Part, Part);
            for (int y = h / 10; y < h * 9 / 10 - ph; y += 4)
                for (int x = w / 10; x < w * 9 / 10 - pw; x += 4)
                {
                    double sum = 0;
                    for (int j = y; j < y + ph; j++) for (int i = x; i < x + pw; i++) sum += Math.Min(40, Math.Abs(at(i + 1, j) - at(i, j)) + Math.Abs(at(i, j + 1) - at(i, j)));
                    if (sum > best) { best = sum; r = new Rect((double)x / w, (double)y / h, Part, Part); }
                }
            return r;
        }

        static ImageBrush See1(BitmapSource b) { ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; k.Freeze(); return k; }
        static BitmapSource Cut(BitmapSource b)
        {
            int w = b.PixelWidth, h = b.PixelHeight;
            BitmapSource c = new WriteableBitmap(new CroppedBitmap(b, new Int32Rect((int)(part.X * w), (int)(part.Y * h), Math.Max(1, (int)(part.Width * w)), Math.Max(1, (int)(part.Height * h)))));
            c.Freeze();
            return c;
        }

        /// <summary>The middle of the picture, as small as in old games, and what the upscaler makes of it.</summary>
        void Show(BitmapSource b)
        {
            if (old == null)
            {
                int w = b.PixelWidth, h = b.PixelHeight, cw = Math.Min(w, (int)(h * W / H)), ch = Math.Min(h, (int)(w * H / W));
                const double Small = 960; // 540 lines, as many old pictures have
                JpegBitmapEncoder j = new JpegBitmapEncoder { QualityLevel = 78 };
                j.Frames.Add(BitmapFrame.Create(new TransformedBitmap(new CroppedBitmap(b, new Int32Rect((w - cw) / 2, (h - ch) / 2, cw, ch)), new ScaleTransform(Small / cw, Small / cw))));
                BitmapImage i = new BitmapImage();
                using (System.IO.MemoryStream m = new System.IO.MemoryStream())
                {
                    j.Save(m);
                    m.Position = 0;
                    i.BeginInit();
                    i.CacheOption = BitmapCacheOption.OnLoad;
                    i.StreamSource = m;
                    i.EndInit();
                }
                i.Freeze();
                old = i;
                part = Lively(old);
                sizes[0] = Cut(old);
            }
            before.Background = See1(sizes[0]);
            before.Opacity = 0;
            Ui.To(before, OpacityProperty, 1, 400);
            if (big != null) { Compare(); return; }
            if (!Upscaler.Works) return;
            new1.Text = Lang.T("Making it sharp...");
            See(new1, 1);
            Made += Compare;
            if (making) return;
            making = true;
            Upscaler.Show(old, 2160, x =>
            {
                making = false;
                if (old != null) big = x;
                Action all = Made;
                Made = null; // it comes only once, and no page is held by it
                if (all != null) all();
            });
        }

        void Compare()
        {
            if (big == null) { See(new1, 0); return; } // it did not work: only the choice is left
            if (sizes[3] == null)
                for (int n = 1; n < 4; n++) // the smaller ones are made from the largest, as for the games
                {
                    double k = (double)Upscaler.HeightOf(Upscaler.Choices[n]) / big.PixelHeight;
                    BitmapSource b = new WriteableBitmap(n == 3 ? big : new TransformedBitmap(big, new ScaleTransform(k, k)));
                    b.Freeze();
                    sizes[n] = Cut(b);
                }
            seen = -1;
            Preview();
            Sweep();
        }

        int seen = -1;
        /// <summary>The picture in the size one is on.</summary>
        void Preview()
        {
            if (sizes[3] == null) return;
            int n = zone < items.Count ? zone : Chosen;
            if (n == seen) return;
            seen = n;
            after.Background = n == 0 ? null : See1(sizes[n]);
            Ui.To(line, OpacityProperty, n == 0 ? 0 : 1, 200);
            new1.Text = n == 0 ? "" : Upscaler.NameOf(Upscaler.Choices[n]);
            ((Border)new1.Parent).Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (n == 0) return;
            after.BeginAnimation(OpacityProperty, null);
            after.Opacity = 0;
            Ui.To(after, OpacityProperty, 1, 260);
        }
        /// <summary>For the self-test: the choice one is on, and how many dots wide what is seen is.</summary>
        public int On { get { return zone; } }
        public int Dots { get { ImageBrush b = after.Background as ImageBrush; return b == null ? 0 : ((BitmapSource)b.ImageSource).PixelWidth; } }

        /// <summary>A name with its box.</summary>
        static void See(TextBlock name, double much) { ((UIElement)name.Parent).Opacity = Math.Max(0, Math.Min(1, much)); }

        /// <summary>The line goes from side to side by itself, until the mouse takes it.</summary>
        void Sweep()
        {
            if (!S.Settings.Motion) { To(0.5); return; }
            double now = (double)GetValue(SplitProperty);
            BeginAnimation(SplitProperty, new DoubleAnimation(now, 0.12, TimeSpan.FromSeconds(2.6 * Math.Max(0.2, Math.Abs(now - 0.12)))) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
            Ui.After((int)(2600 * Math.Max(0.2, Math.Abs(now - 0.12))) + 40, () => { if (IsLoaded && !view.IsMouseOver) Ui.Loop(this, SplitProperty, 0.12, 0.88, 4.5); });
        }

        void To(double x)
        {
            BeginAnimation(SplitProperty, null);
            SetValue(SplitProperty, Math.Max(0, Math.Min(1, x)));
        }

        void Split(double x)
        {
            place.X = x * W;
            cut.Rect = new Rect(x * W, 0, (1 - x) * W, H);
            See(old1, (x - 0.2) * 14); // neither stands on the other's side
            if (Compared) See(new1, (0.8 - x) * 14);
        }

        void Add(int n)
        {
            Item r = new Item { Box = new Band { Width = Wide - W - 47 - 60, Height = High - 10, Cursor = Cursors.Hand } };
            r.Heart = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Starter.Accent };
            r.Dot = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), BorderThickness = new Thickness(3), Child = r.Heart, Margin = new Thickness(30, 0, 30, 0), VerticalAlignment = VerticalAlignment.Center };
            r.Name = Starter.Text(Upscaler.NameOf(Upscaler.Choices[n]), 36, Ui.White);
            StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -6, 0, 0) };
            words.Children.Add(r.Name);
            words.Children.Add(Starter.Text(Lang.T(About[n]), 23, Starter.Quiet));
            r.Box.Children.Add(Ui.At(Ui.Row(r.Dot, words), HorizontalAlignment.Left, VerticalAlignment.Center, 0, 0, 0, 0));
            if (Upscaler.Choices[n] == Upscaler.Chosen(new Settings())) r.Box.Children.Add(Ui.At(new Border { BorderBrush = Starter.Hair, BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(17), Padding = new Thickness(18, 3, 18, 8), Child = Starter.Text(Lang.T(Power.Light ? "Best for this PC" : "Your screen"), 22, Starter.Pale) }, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 26, 0));
            r.Box.MouseEnter += delegate { if (Shell.MouseMoved && zone != n) Zone(n); };
            Ui.OnClick(r.Box, () => { Zone(n); Choose(n); });
            items.Add(r);
            Put(r.Box, Left + 47 + W + 60, Top + 6 + n * High);
        }

        void Choose(int n)
        {
            S.Audio.Play(Sfx.Select);
            S.Settings.Upscaler = Upscaler.Choices[n];
            Paint();
        }

        void Zone(int z) { zone = z; Paint(); }

        void Paint()
        {
            for (int n = 0; n < items.Count; n++)
            {
                bool yes = n == Chosen;
                items[n].Box.On = n == zone;
                items[n].Heart.Visibility = yes ? Visibility.Visible : Visibility.Hidden;
                items[n].Dot.BorderBrush = yes ? (Brush)Starter.Accent : Starter.Track;
            }
            Preview();
            PaintButtons();
        }

        protected override bool AtButtons { get { return zone == items.Count; } }
        protected override void ToButtons() { Zone(items.Count); }
        protected override void Leave(bool keep)
        {
            if (!keep) S.Settings.Upscaler = was;
            S.ApplyUpscaler();
        }
        public override void Refresh() { Paint(); }

        public override void OnNav(Nav n)
        {
            if (Common(n)) return;
            if (n == Nav.Accept) { Choose(zone); return; }
            int to = zone + (n == Nav.Up ? -1 : n == Nav.Down ? 1 : 0);
            if (to < 0 || to == zone) return;
            S.Audio.Play(Sfx.Move);
            Zone(Math.Min(items.Count, to));
        }

        protected override IEnumerable<FrameworkElement> Tips() { return new[] { Tip("Select", Nav.Up, Nav.Down), Tip("Change", Nav.Accept) }; }
    }
}