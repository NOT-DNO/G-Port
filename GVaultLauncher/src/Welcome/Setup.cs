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
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>One step of the setup at the first opening: Continue, Back, or skip all that is left. It looks the same in every theme.</summary>
    public abstract class SetupStep : View
    {
        public const int Count = 6;
        protected const double Left = 110, Wide = 1700, Size = 0.8; // the pages are laid out for 1920 x 1080 and shown smaller

        public static SetupStep Make(Shell s, int step)
        {
            return step == 0 ? new SoundSetup(s) : step == 1 ? new FirstTime(s) : step == 2 ? (SetupStep)new PictureSetup(s) : step == 3 ? (SetupStep)new SharpSetup(s) : step == 4 ? (SetupStep)new ExtrasSetup(s) : new ReadySetup(s);
        }

        static int last; // the pages come from the side one is going to
        readonly int step;
        public int Number { get { return step; } }
        readonly StarterButton go, skip;
        readonly Grid foot = new Grid { Height = 36, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(48, 0, 48, 30) };
        PadKind device;
        bool onSkip, done;
        /// <summary>1920 x 1080, in the middle of the screen.</summary>
        protected readonly Grid Page = new Grid { Width = 1920, HorizontalAlignment = HorizontalAlignment.Center };
        protected readonly TextBlock Head, Under;

        protected SetupStep(Shell s, int step, string title, string about) : base(s)
        {
            this.step = step;
            Background = Ui.Clear;
            Children.Add(Page);
            Head = Put(Starter.Text(Lang.T(title), 78, Ui.White), Left + 47, 150);
            Under = Put(Starter.Text(Lang.T(about), 31, Starter.Quiet), Left + 50, 260);
            for (int i = 0; i < Count; i++) // where one is
                Put(new Border { Width = i == step ? 62 : 26, Height = 6, CornerRadius = new CornerRadius(3), Background = i == step ? Starter.Accent : i < step ? Starter.Pale : Starter.Track }, Left + 50 + 38 * i + (i > step ? 36 : 0), 104);
            go = new StarterButton(Lang.T(step == Count - 1 ? "Finish" : "Continue"), true, () => End(true), () => { onSkip = false; ToButtons(); });
            skip = new StarterButton(Lang.T("Skip setup"), false, () => End(false), () => { onSkip = true; ToButtons(); });
            StackPanel buttons = Ui.Row(skip, go);
            go.Margin = new Thickness(34, 0, 0, 0);
            Page.Children.Add(Ui.At(buttons, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 836, 1920 - Left - Wide, 0));
            Children.Add(foot);
            TranslateTransform come = new TranslateTransform();
            TransformGroup put = new TransformGroup();
            put.Children.Add(new ScaleTransform(Size, Size, 960, 620));
            put.Children.Add(come);
            Page.RenderTransform = put;
            DoubleAnimation glide = new DoubleAnimation(step >= last ? 90 : -90, 0, TimeSpan.FromMilliseconds(620)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            glide.Completed += delegate { come.BeginAnimation(TranslateTransform.XProperty, null); come.X = 0; }; // as long as something is moved, Windows draws its letters more coarsely
            come.BeginAnimation(TranslateTransform.XProperty, glide);
            last = step;
        }

        /// <summary>For the last step: there is nothing left to skip.</summary>
        protected void NoSkip() { skip.Visibility = Visibility.Collapsed; }
        protected void SayGo(string words) { go.Words = Lang.T(words); }
        /// <summary>As if the button had been pressed.</summary>
        protected void GoOn() { End(true); }

        protected T Put<T>(T e, double x, double y) where T : FrameworkElement
        {
            Page.Children.Add(Ui.At(e, HorizontalAlignment.Left, VerticalAlignment.Top, x, y, 0, 0));
            return e;
        }

        /// <summary>The pointer is on Continue or Skip setup.</summary>
        protected abstract bool AtButtons { get; }
        public bool ButtonsReached { get { return AtButtons; } }
        protected abstract void ToButtons();
        /// <summary>The step is left. If not kept, what it changed goes back to what it was.</summary>
        protected abstract void Leave(bool keep);
        /// <summary>The keys of this step, for the bottom of the page.</summary>
        protected abstract IEnumerable<FrameworkElement> Tips();

        protected FrameworkElement Tip(string words, params Nav[] keys) { return Starter.Tip(S, Lang.T(words), 32, 21, null, keys); }

        protected void PaintButtons()
        {
            if (!AtButtons) onSkip = false;
            go.On = AtButtons && !onSkip;
            skip.On = AtButtons && onSkip;
        }

        void Foot()
        {
            device = S.LastInput;
            foot.Children.Clear();
            StackPanel p = Ui.Row();
            foreach (FrameworkElement e in Tips()) { e.Margin = new Thickness(0, 0, 44, 0); p.Children.Add(e); }
            foot.Children.Add(Ui.At(p, HorizontalAlignment.Left, VerticalAlignment.Center, 0, 0, 0, 0));
            foot.Children.Add(Ui.At(Starter.Tip(S, Lang.T("Back"), 32, 21, () => S.Send(Nav.Back), Nav.Back), HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 0, 0));
            Devices();
        }

        /// <summary>Another device is in use: other key symbols.</summary>
        protected virtual void Devices() { }

        void End(bool keep)
        {
            if (done) return;
            done = true;
            Leave(keep);
            S.Audio.Play(!keep || step == Count - 1 ? Sfx.Done : Sfx.Page);
            if (!keep || step == Count - 1)
            {
                Settings o = S.Settings;
                if (string.IsNullOrEmpty(o.PlayerName) || string.Equals(o.PlayerName, Environment.UserName, StringComparison.OrdinalIgnoreCase)) o.PlayerName = AppInfo.Name;
                o.SetUp = true;
                last = 0;
                SharpSetup.Forget();
            }
            S.Store.SaveSettings();
            S.SetupStep(this, keep ? step + 1 : Count);
        }

        void Previous()
        {
            if (done) return;
            S.Audio.Play(Sfx.Return);
            if (step == 0) { S.Push(new Welcome(S)); return; }
            done = true;
            Leave(true);
            S.Store.SaveSettings();
            S.SetupStep(this, step - 1);
        }

        /// <summary>The keys that mean the same in every step. True if this was one of them.</summary>
        protected bool Common(Nav n)
        {
            if (n == Nav.Menu) { End(true); return true; }
            if (n == Nav.Back) { Previous(); return true; }
            if (!AtButtons) return false;
            if (n == Nav.Accept) { End(!onSkip); return true; }
            if (n != Nav.Left && n != Nav.Right) return false;
            if (skip.Visibility == Visibility.Visible && onSkip != (n == Nav.Left)) { onSkip = !onSkip; S.Audio.Play(Sfx.Move); PaintButtons(); }
            return true;
        }

        public override bool Alone { get { return true; } }
        public override Scene Scene { get { return Scene.Waves; } }
        public override void Shown() { S.Focus(null); Refresh(); Foot(); }
        public override void Tick() { if (device != S.LastInput) Foot(); }
        public override void OnWheel(int d) { }
    }

    /// <summary>What is behind the games: a video, a 3D picture or a still one. Each is shown by a picture that does just that.</summary>
    public class PictureSetup : SetupStep
    {
        class Card { public Border Picture, Edge; public Grid All; public TextBlock Check; public ScaleTransform Size = new ScaleTransform(1, 1); }

        const double W = 548, H = 308;
        readonly List<Card> cards = new List<Card>();
        readonly List<KeyValuePair<Animatable, DependencyProperty>> moving = new List<KeyValuePair<Animatable, DependencyProperty>>();
        readonly bool motion, living;
        bool below;

        public PictureSetup(Shell s) : base(s, 2, "Behind your games", "What you see when you stop on a game. It is also in Settings.")
        {
            motion = s.Settings.Motion;
            living = s.Settings.LivingPictures;
            Add(0, "MP4 video", "A short, silent part of the game's trailer. Uses the internet.");
            Add(1, "3D picture", "The game's own picture, moving in depth.");
            Add(2, "Still picture", "Nothing moves. Best for a weak PC or a laptop on battery.");
            Unloaded += delegate { foreach (KeyValuePair<Animatable, DependencyProperty> m in moving) m.Key.BeginAnimation(m.Value, null); };
            Game g = s.VisibleGames().Where(x => !x.IsApp && x.HeroPath != null).OrderByDescending(x => x.LastPlayed).FirstOrDefault();
            if (g != null) Images.Load(g.HeroPath, 1000, b => { if (b != null) Show(b); else Drawn(); }); else Drawn();
            Paint();
        }

        public int Chosen { get { return !S.Settings.Motion ? 2 : S.Settings.LivingPictures ? 1 : 0; } }

        /// <summary>No game has a picture yet: a drawn one, made on a thread of its own.</summary>
        void Drawn()
        {
            Thread t = new Thread(() => { BitmapSource b = Scenes.Get(1); Dispatcher.BeginInvoke((Action)(() => Show(b))); });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        void Show(BitmapSource b)
        {
            for (int n = 0; n < 3; n++)
            {
                ImageBrush i = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                if (n < 2)
                {
                    TransformGroup g = new TransformGroup();
                    g.Children.Add(new ScaleTransform(n == 0 ? 1.2 : 1.13, n == 0 ? 1.2 : 1.13, 0.5, 0.5));
                    TranslateTransform m = new TranslateTransform();
                    g.Children.Add(m);
                    i.RelativeTransform = g;
                    if (n == 0) Move(m, TranslateTransform.XProperty, -0.09, 0.09, 7);
                    else { Move(m, TranslateTransform.XProperty, -0.045, 0.045, 3.1); Move(m, TranslateTransform.YProperty, 0.022, -0.022, 2.3); }
                }
                cards[n].Picture.Background = i;
                cards[n].Picture.Opacity = 0;
                Ui.To(cards[n].Picture, OpacityProperty, 1, 400);
            }
        }

        void Add(int n, string name, string about)
        {
            Card c = new Card();
            Grid view = new Grid { Width = W, Height = H, RenderTransform = c.Size, RenderTransformOrigin = new Point(0.5, 0.5) };
            view.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = Starter.Track, Opacity = 0.4 });
            view.Children.Add(c.Picture = Ui.Unmirrored(new Border { CornerRadius = new CornerRadius(20) }));
            if (n == 0)
            {
                // A line shows how far the video is.
                view.Children.Add(Ui.At(new Border { Background = Ui.Solid(120, 0, 0, 0), CornerRadius = new CornerRadius(26), Width = 52, Height = 52, Child = Ui.Icon("\uE768", 22, Ui.White) }, HorizontalAlignment.Left, VerticalAlignment.Top, 20, 20, 0, 0));
                view.Children.Add(Ui.At(new Rectangle { Width = W - 48, Height = 5, RadiusX = 2.5, RadiusY = 2.5, Fill = Ui.PanelStrong }, HorizontalAlignment.Left, VerticalAlignment.Bottom, 24, 0, 0, 24));
                ScaleTransform t = new ScaleTransform(0, 1);
                view.Children.Add(Ui.At(new Rectangle { Width = W - 48, Height = 5, RadiusX = 2.5, RadiusY = 2.5, Fill = Ui.White, RenderTransform = t }, HorizontalAlignment.Left, VerticalAlignment.Bottom, 24, 0, 0, 24));
                Move(t, ScaleTransform.ScaleXProperty, 0, 1, 14);
            }
            view.Children.Add(c.Edge = new Border { Margin = new Thickness(-7), CornerRadius = new CornerRadius(27), BorderThickness = new Thickness(3), BorderBrush = Starter.Accent, Opacity = 0 });
            c.Check = Ui.Icon("\uE73E", 28, Starter.Accent);
            Grid head = new Grid { Width = W - 12, Margin = new Thickness(6, 22, 6, 0) };
            head.Children.Add(Starter.Text(Lang.T(name), 36, Ui.White));
            head.Children.Add(Ui.At(c.Check, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 6, 0, 0));
            TextBlock words = Starter.Text(Lang.T(about), 23, Starter.Quiet);
            words.TextWrapping = TextWrapping.Wrap;
            words.Margin = new Thickness(6, 2, 20, 0);
            StackPanel p = new StackPanel { Width = W };
            foreach (UIElement e in new UIElement[] { view, head, words }) p.Children.Add(e);
            c.All = new Grid { Background = Ui.Clear, Cursor = Cursors.Hand };
            c.All.Children.Add(p);
            c.All.MouseEnter += delegate { if (Shell.MouseMoved && below) { below = false; Paint(); } };
            Ui.OnClick(c.All, () => { below = false; Choose(n); Paint(); });
            cards.Add(c);
            Put(c.All, Left + n * (Wide - W) / 2, 358);
        }

        void Move(Animatable a, DependencyProperty p, double from, double to, double seconds)
        {
            Ui.Loop(a, p, from, to, seconds);
            moving.Add(new KeyValuePair<Animatable, DependencyProperty>(a, p));
        }

        void Choose(int n)
        {
            n = Math.Max(0, Math.Min(2, n));
            if (n == Chosen) return;
            S.Audio.Play(Sfx.Move);
            S.Settings.Motion = n < 2;
            if (n < 2) S.Settings.LivingPictures = n == 1;
            S.ApplyTheme();
            S.Sky.Again();
        }

        void Paint()
        {
            for (int i = 0; i < cards.Count; i++)
            {
                bool on = i == Chosen;
                Card c = cards[i];
                Ui.To(c.All, OpacityProperty, on ? 1 : 0.62, 200);
                Ui.To(c.Edge, OpacityProperty, !on ? 0 : below ? 0.45 : 1, 160);
                Ui.To(c.Size, ScaleTransform.ScaleXProperty, on ? 1.02 : 0.97, 220);
                Ui.To(c.Size, ScaleTransform.ScaleYProperty, on ? 1.02 : 0.97, 220);
                c.Check.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            }
            PaintButtons();
        }

        protected override bool AtButtons { get { return below; } }
        protected override void ToButtons() { below = true; Paint(); }
        protected override void Leave(bool keep)
        {
            if (keep || (S.Settings.Motion == motion && S.Settings.LivingPictures == living)) return;
            S.Settings.Motion = motion;
            S.Settings.LivingPictures = living;
            S.ApplyTheme();
        }

        public override void Refresh() { Paint(); }

        public override void OnNav(Nav n)
        {
            if (Common(n)) return;
            if (n == Nav.Left || n == Nav.Right) { Choose(Chosen + (n == Nav.Right ? 1 : -1)); Paint(); return; }
            bool to = n == Nav.Down || n == Nav.Accept;
            if ((!to && n != Nav.Up) || to == below) return;
            below = to;
            S.Audio.Play(n == Nav.Accept ? Sfx.Select : Sfx.Move);
            Paint();
        }

        protected override IEnumerable<FrameworkElement> Tips() { return new[] { Tip("Change", Nav.Left, Nav.Right), Tip("Next", Nav.Accept) }; }
    }

    /// <summary>Four things to switch on or off, two by two.</summary>
    public class ExtrasSetup : SetupStep
    {
        class Item { public Band Box; public Border Track, On; public Ellipse Knob; public TranslateTransform Slide = new TranslateTransform(); public TextBlock Icon; public Func<bool> Get; public Action<bool> Set; public bool Before; }

        const double Top = 372, High = 204;
        readonly List<Item> items = new List<Item>();
        int zone; // the four, then the buttons
        int column;

        public ExtrasSetup(Shell s) : base(s, 4, "A few last things", "Everything else is in Settings, whenever you want it.")
        {
            Settings o = s.Settings;
            Add("\uE740", "Full screen", "F11 also switches this.", () => o.Fullscreen, v => { o.Fullscreen = v; s.ApplyWindow(); });
            Add("\uE7E8", "Start with Windows", "G-Port opens when you turn on the PC.", () => s.StartsWithWindows, v => s.StartsWithWindows = v);
            Add("\uE80F", "Welcome screen", "Greets you when the launcher starts.", () => o.Intro, v => o.Intro = v);
            Add("\uE823", "24-hour clock", "Shows 18:30 instead of 6:30.", () => o.Clock24, v => o.Clock24 = v);
            Put(new Rectangle { Width = Wide, Height = 1.4, Fill = Starter.Hair }, Left, Top + High);
            Put(new Rectangle { Width = 1.4, Height = 2 * High - 40, Fill = Starter.Hair }, Left + Wide / 2, Top + 20);
        }

        void Add(string icon, string name, string about, Func<bool> get, Action<bool> set)
        {
            int n = items.Count;
            Item r = new Item { Get = get, Set = set, Before = get(), Box = new Band() { Width = Wide / 2 - 60, Height = High - 24, Cursor = Cursors.Hand } };
            r.Icon = Ui.Icon(icon, 46, Starter.Pale);
            r.Icon.Width = 110;
            r.Icon.TextAlignment = TextAlignment.Center;
            StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, -6, 0, 0) };
            words.Children.Add(Starter.Text(Lang.T(name), 38, Ui.White));
            words.Children.Add(Starter.Text(Lang.T(about), 23, Starter.Quiet));
            r.Knob = new Ellipse { Width = 36, Height = 36, Fill = Ui.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 0, 0, 0), RenderTransform = r.Slide };
            r.On = new Border { CornerRadius = new CornerRadius(23), Background = Starter.Accent };
            Grid t = new Grid { Width = 86, Height = 46 };
            t.Children.Add(new Border { CornerRadius = new CornerRadius(23), Background = Starter.Track });
            t.Children.Add(r.On);
            t.Children.Add(r.Knob);
            r.Box.Children.Add(Ui.At(Ui.Row(r.Icon, words), HorizontalAlignment.Left, VerticalAlignment.Center, 0, 0, 0, 0));
            r.Box.Children.Add(Ui.At(t, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 30, 0));
            r.Box.MouseEnter += delegate { if (Shell.MouseMoved && zone != n) Zone(n); };
            Ui.OnClick(r.Box, () => { Zone(n); Switch(); });
            r.On.Opacity = r.Before ? 1 : 0;
            r.Slide.X = r.Before ? 40 : 0;
            items.Add(r);
            Put(r.Box, Left + n % 2 * (Wide / 2 + 60) , Top + n / 2 * High + 12);
        }

        void Switch()
        {
            Item r = items[zone];
            r.Set(!r.Get());
            S.Audio.Play(r.Get() ? Sfx.Select : Sfx.Off);
            Paint();
        }

        void Zone(int z) { zone = z; if (z < items.Count) column = z % 2; Paint(); }

        void Paint()
        {
            for (int n = 0; n < items.Count; n++)
            {
                Item r = items[n];
                bool on = r.Get();
                r.Box.On = n == zone;
                r.Icon.Foreground = n == zone ? (Brush)Starter.Accent : Starter.Pale;
                Ui.To(r.On, OpacityProperty, on ? 1 : 0, 180);
                Ui.To(r.Slide, TranslateTransform.XProperty, on ? 40 : 0, 180);
            }
            PaintButtons();
        }

        protected override bool AtButtons { get { return zone == items.Count; } }
        protected override void ToButtons() { Zone(items.Count); }
        protected override void Leave(bool keep) { if (!keep) foreach (Item r in items) if (r.Get() != r.Before) r.Set(r.Before); }
        public override void Refresh() { Paint(); }

        public override void OnNav(Nav n)
        {
            if (Common(n)) return;
            if (n == Nav.Accept) { Switch(); return; }
            int to = zone;
            if (n == Nav.Up) to = AtButtons ? 2 + column : zone > 1 ? zone - 2 : zone;
            else if (n == Nav.Down) to = Math.Min(items.Count, zone + 2);
            else if (n == Nav.Left) to = zone - zone % 2;
            else if (n == Nav.Right) to = zone - zone % 2 + 1;
            if (to == zone) return;
            S.Audio.Play(Sfx.Move);
            Zone(to);
        }

        protected override IEnumerable<FrameworkElement> Tips() { return new[] { Tip("Select", Nav.Up, Nav.Down, Nav.Left, Nav.Right), Tip("Change", Nav.Accept) }; }
    }
}
