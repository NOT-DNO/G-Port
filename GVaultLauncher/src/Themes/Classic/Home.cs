using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>The player's round picture: their own, a ready-made logo or the G-Port mark.</summary>
    public class Avatar : Border
    {
        readonly Shell S;
        readonly Emblem mark;
        readonly System.Windows.Shapes.Path shape;
        readonly string only;
        bool bare;
        /// <summary>A mark stands there alone, without the disc behind it. A picture stays as it is.</summary>
        public bool Bare { set { bare = value; Update(); } }

        /// <param name="id">Always shows this logo ("" for the G-Port mark), whatever the player has chosen.</param>
        public Avatar(Shell s, double size, string id = null)
        {
            S = s;
            Ui.Unmirrored(this);
            Width = Height = size;
            CornerRadius = new CornerRadius(size / 2);
            BorderThickness = new Thickness(size > 100 ? 3 : 2);
            BorderBrush = Ui.Rim;
            mark = new Emblem(size * 0.48);
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            only = id;
            double k = size * 0.0066;
            shape = new System.Windows.Shapes.Path { Fill = Ui.White, RenderTransform = new MatrixTransform(k, 0, 0, k, 0, 0) };
            Canvas place = new Canvas { Width = 100 * k, Height = 100 * k, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { shape } };
            Child = new Grid { Children = { mark, place } };
            Update();
        }

        public void Update()
        {
            Background = bare ? Ui.Clear : new LinearGradientBrush(Color.FromRgb(38, 43, 54), Color.FromRgb(9, 11, 15), 70); // as on the program's icon
            mark.Visibility = Visibility.Visible;
            shape.Data = null;
            string file = only ?? S.Settings.Avatar;
            Logo logo = Logo.Find(file);
            BitmapSource picture = logo != null && logo.HasPicture ? logo.Picture(Width > 100) : null;
            if (logo != null && (picture != null || !logo.HasPicture))
            {
                Background = picture != null ? (Brush)new ImageBrush(picture) { Stretch = Stretch.UniformToFill } : bare ? Ui.Clear : new LinearGradientBrush(logo.Light, logo.Dark, 70);
                if (logo.Shape != null) shape.Data = Geometry.Parse(logo.Shape);
                mark.Visibility = Visibility.Hidden;
                return;
            }
            if (string.IsNullOrEmpty(file) || !System.IO.File.Exists(file)) return;
            Images.Load(file, 420, b =>
            {
                if (b == null || file != S.Settings.Avatar) return; // changed while it was loading
                mark.Visibility = Visibility.Hidden;
                Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
            });
        }
    }

    /// <summary>A bordered panel in the theme's metal colour.</summary>
    public class Framed : Border
    {
        public Framed()
        {
            BorderBrush = Ui.Rim;
            BorderThickness = new Thickness(2.5);
            CornerRadius = new CornerRadius(22);
            Background = Ui.Plate;
        }
    }

    /// <summary>First thing on screen: the mark, who is playing, and a button to begin. Scanning goes on behind it.</summary>
    public class Welcome : View
    {
        readonly TextBlock clock, scanText;
        readonly StackPanel scan, prompt = Ui.Row();
        readonly LiveMark mark;
        readonly LiveName word;
        bool leaving;

        public Welcome(Shell s) : base(s)
        {
            Background = Ui.Clear;
            Cursor = Cursors.Hand;
            Ui.OnClick(this, Leave);
            clock = Starter.Text("", 24, Starter.Pale);
            Children.Add(Ui.At(clock, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 24, 48, 0));

            // Scanning shows as a small line at the bottom, out of the way.
            scanText = Starter.Text("", 17, Starter.Quiet);
            scanText.Margin = new Thickness(12, -2, 0, 0);
            System.Windows.Shapes.Ellipse ring = new System.Windows.Shapes.Ellipse { Width = 17, Height = 17, StrokeThickness = 2.2, Stroke = Starter.Pale, StrokeDashArray = new DoubleCollection { 5, 40 }, StrokeDashCap = PenLineCap.Round, RenderTransformOrigin = new Point(0.5, 0.5) };
            RotateTransform spin = new RotateTransform();
            ring.RenderTransform = spin;
            spin.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever });
            scan = Ui.Row(ring, scanText);
            Children.Add(Ui.At(scan, HorizontalAlignment.Left, VerticalAlignment.Bottom, 48, 0, 0, 30));

            const bool moving = true; // always, see SatinSky.Moves
            mark = Ui.Unmirrored(new LiveMark(148));
            word = Ui.Unmirrored(new LiveName(AppInfo.Name, 82));
            word.Visibility = Visibility.Hidden;
            Unloaded += delegate { mark.Stop(); word.Stop(); };
            string who = s.Settings.PlayerName;
            bool known = s.Settings.SetUp && !string.IsNullOrEmpty(who) && who != AppInfo.Name;
            TextBlock hello = Starter.Text(!s.Settings.SetUp ? Lang.T("Welcome") : known ? Lang.F("Welcome back, {0}", who) : Lang.T("Welcome back"), 32, Ui.Solid(214, 232, 234, 238));
            Children.Add(Ui.At(mark, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 282, 0, 0));
            Children.Add(Ui.At(word, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 430, 0, 0));
            Action a = Middle(hello, 540, moving ? 1750 : 0), b = Middle(prompt, 962, moving ? 2100 : 0);
            Action begin = delegate
            {
                word.Visibility = Visibility.Visible;
                mark.Play(moving, LiveMark.Runs);
                word.Play(moving, LiveMark.Letters);
                a();
                b();
                if (!leaving && !S.Audio.Arrive()) S.Audio.Play(moving ? Sfx.Logo : Sfx.Open);
            };
            bool begun = false;
            Loaded += delegate { if (begun) return; begun = true; WhenSeen(begin); };

            Children.Add(Ui.At(Starter.Text(AppInfo.Name + " " + AppInfo.Version, 15, Ui.Dim), HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 48, 28));
            Refresh();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string title);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);

        /// <summary>The setup program opens G-Port under its own dark picture. The logo waits until that is gone, so its beginning is seen.</summary>
        static void WhenSeen(Action begin)
        {
            if (!Program.AfterSetup) { begin(); return; }
            Program.AfterSetup = false;
            DateTime end = DateTime.UtcNow.AddSeconds(8);
            System.Windows.Threading.DispatcherTimer look = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            look.Tick += delegate
            {
                IntPtr w = FindWindow("GPortSetupFull", null);
                if (w != IntPtr.Zero && IsWindowVisible(w) && DateTime.UtcNow < end) return;
                look.Stop();
                begin();
            };
            look.Start();
        }

        /// <summary>In the middle. What it gives back makes it fade in while it rises to its place.</summary>
        Action Middle(FrameworkElement e, double top, int delay)
        {
            Children.Add(Ui.At(e, HorizontalAlignment.Center, VerticalAlignment.Top, 0, top, 0, 0));
            TranslateTransform m = new TranslateTransform(0, 18);
            e.RenderTransform = m;
            e.Opacity = 0;
            return delegate { Ui.To(e, OpacityProperty, 1, 900, delay, null); Ui.To(m, TranslateTransform.YProperty, 0, 1000, delay, null); };
        }

        public override bool Alone { get { return true; } }
        public override Scene Scene { get { return Scene.Waves; } }

        public override void Refresh()
        {
            clock.Text = S.ClockText;
            scan.Visibility = S.Status == null ? Visibility.Hidden : Visibility.Visible;
            if (S.Status != null) scanText.Text = S.Status + "...";
            prompt.Children.Clear();
            prompt.Children.Add(Starter.Text(S.LastInput == PadKind.Mouse ? Lang.T("Click") : Lang.T("Press"), 26, Starter.Pale));
            FrameworkElement key = Starter.Key(S, Nav.Accept, 42);
            key.Margin = new Thickness(16, 5, 16, 0);
            prompt.Children.Add(key);
            prompt.Children.Add(Starter.Text(Lang.T("to continue"), 26, Starter.Pale));
        }

        public override void Shown() { S.Focus(null); Refresh(); }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            S.Audio.FadeLogo();
            S.Audio.Enter();
            Ui.To(this, OpacityProperty, 0, 260, 0, () => S.Dismiss(this));
        }

        public override void Tick() { Refresh(); }
        public override void OnWheel(int d) { }
        public override void OnNav(Nav n) { if (n == Nav.Accept || n == Nav.Menu || n == Nav.Back || n == Nav.Play) Leave(); }
    }

    class RowItem { public Game Game; public string Icon, Title, Text; public Action Run; public Card Card; }

    /// <summary>
    /// Games in a row under the top bar, each with its whole cover. The selected one grows while the others make room.
    /// Its name and facts sit below, and the rest of the screen is its picture.
    /// </summary>
    public class HomeScreen : View
    {
        public static readonly string[] Sizes = { "Small", "Medium", "Large" };
        /// <summary>One of three, by the size chosen in the settings. Every page that shows games asks here.</summary>
        public static double Sized(Settings s, double small, double medium, double large) { return s.TileSize == "Small" ? small : s.TileSize == "Large" ? large : medium; }
        const double Gap = 14, Left0 = 64, Top0 = 106;
        double Tile, TileH, TallW, TallH; // covers are two wide to three high
        int Across;
        readonly Canvas strip = new Canvas();
        /// <summary>Behind the selected cover. Each stays with its own cover until it has faded, so that nothing dark is ever seen between them.</summary>
        readonly Border[] glows = Enumerable.Range(0, 5).Select(i => new Border { CornerRadius = new CornerRadius(14), Opacity = 0, Visibility = Visibility.Hidden }).ToArray();
        int glowing;
        Card shining;
        bool settled; // false while the row is built anew: the glow is simply there
        readonly TranslateTransform slide = new TranslateTransform();
        readonly List<RowItem> items = new List<RowItem>();
        readonly Image logo = new Image();
        readonly TextBlock title, facts, song, sourceText;
        readonly StackPanel centre = new StackPanel();
        readonly Border source, songBox;
        readonly TopBar[] bars;
        readonly StackPanel buttons;
        readonly Pill[] pills;
        readonly Pill play, heart, trophy;
        readonly StatsRow stats;
        bool low;   // the buttons under the name have the focus
        int button; // which one
        int tab, index, first, ticket;
        readonly System.Windows.Shapes.Rectangle line;
        readonly Grid middle;
        bool airy;
        readonly SkyWall wall = new SkyWall { Visibility = Visibility.Collapsed };
        HorizonGames dusk; // in the Horizon theme, in place of everything else here
        public HorizonGames Dusk { get { return dusk; } }
        BoardHome mosaic; // the same in the Tiles and the Still water theme
        public TileGames Mosaic { get { return mosaic as TileGames; } }
        internal WaterGames Water { get { return mosaic as WaterGames; } }
        public override bool Paints { get { return dusk != null || mosaic != null; } }
        /// <summary>Whether the games are a wall of covers under an open sky.</summary>
        public bool Airy { get { return airy; } }
        public SkyWall Wall { get { return wall; } }
        /// <summary>What is painted on the sky beside something that is not a game.</summary>
        public string Instead { get { if (dusk != null) return dusk.Instead; if (mosaic != null) return mosaic.Instead; Game g = items.Count > 0 ? items[0].Game : null; return g == null ? null : g.HeroPath; } }
        readonly int[] remembered = new int[2];

        public HomeScreen(Shell s) : base(s)
        {
            Background = Ui.Clear;
            bars = new[] { new TopBar(s, "Games"), new TopBar(s, "Apps") };
            Children.Add(wall);
            wall.Click = n => { if (n == index && !Bar.Active) Accept(); else Pick(n); };
            wall.Menu = n => { Pick(n); if (items[n].Game != null) S.GameMenu(items[n].Game); };
            wall.Play = n => { Pick(n); if (items[n].Game != null) S.Launch(items[n].Game); };
            logo.MaxHeight = 150;
            logo.MaxWidth = 430;
            logo.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            title = Ui.Text("", 82, Ui.White, Ui.Semi);
            title.TextWrapping = TextWrapping.Wrap;
            title.TextAlignment = TextAlignment.Center;
            title.MaxWidth = 1560;
            title.MaxHeight = 120;
            title.HorizontalAlignment = HorizontalAlignment.Center;

            facts = Ui.Text("", 19, Ui.White, Ui.Semi);
            facts.HorizontalAlignment = HorizontalAlignment.Center;
            facts.TextAlignment = TextAlignment.Center;
            facts.TextWrapping = TextWrapping.Wrap;
            facts.MaxWidth = 1000;
            facts.Margin = new Thickness(0, 10, 0, 0);


            play = new Pill(Glyph.Play, Lang.T("Play"), () => S.Launch(items[index].Game)) { MinWidth = 190 };
            Pill details = new Pill(null, Lang.T("Details"), Accept) { MinWidth = 190 };
            heart = new Pill(Glyph.Heart, null, () => { S.Audio.Play(Sfx.Select); S.ToggleFavorite(items[index].Game); });
            trophy = new Pill(null, null, () => S.OpenAchievements(items[index].Game)) { Art = Cup.Draw(27, Ui.White) };
            pills = new[] { play, details, heart, trophy };
            foreach (Pill p in pills)
            {
                Pill me = p;
                p.Strong = true;
                p.Margin = new Thickness(8, 0, 8, 0);
                p.Hover = () => { Bar.SetActive(false); button = Array.IndexOf(pills, me); Lower(true); Paint(); };
            }
            buttons = Ui.Row(pills);
            buttons.LayoutTransform = new ScaleTransform(0.8, 0.8);
            buttons.HorizontalAlignment = HorizontalAlignment.Center;
            buttons.Margin = new Thickness(0, 24, 0, 0);
            stats = new StatsRow(s) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 0) };
            stats.Found = yes =>
            {
                trophy.Visibility = yes ? Visibility.Visible : Visibility.Collapsed;
                if (!yes && pills[button] == trophy) { button = 0; Paint(); }
            };
            foreach (UIElement e in new UIElement[] { logo, title, facts, buttons, stats }) centre.Children.Add(e);
            middle = new Grid { Height = 420, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 104) };
            centre.VerticalAlignment = VerticalAlignment.Bottom;
            middle.Children.Add(centre);
            Children.Add(middle);

            sourceText = Ui.Text("", 17, Ui.Paper, Ui.Semi);
            source = new Border { Child = sourceText, Background = Ui.Solid(200, 10, 13, 20), CornerRadius = new CornerRadius(12), Padding = new Thickness(20, 8, 20, 11) };
            Children.Add(Ui.At(source, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 44, 25));
            song = Ui.Text("", 16, Ui.White, Ui.Normal);
            song.MaxWidth = 340;
            song.Margin = new Thickness(12, -2, 0, 0);
            songBox = new Border { Child = Ui.Row(Ui.Icon(Glyph.Music, 15, Ui.White), song), Background = Ui.Solid(170, 10, 13, 20), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 8, 20, 10), Opacity = 0 };
            Children.Add(Ui.At(songBox, HorizontalAlignment.Left, VerticalAlignment.Bottom, 44, 0, 0, 25));

            line = new System.Windows.Shapes.Rectangle { Height = 1.5, Fill = Ui.Rim, Opacity = 0.55 };
            LinearGradientBrush ends = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            ends.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.02));
            ends.GradientStops.Add(new GradientStop(Colors.Black, 0.5));
            ends.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.98));
            ends.Freeze();
            line.OpacityMask = ends;
            Children.Add(Ui.At(line, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, 0, 0, 0, 82));
            strip.RenderTransform = slide;
            Children.Add(Ui.At(strip, HorizontalAlignment.Stretch, VerticalAlignment.Top, 0, Top0, 0, 0));
            foreach (TopBar b in bars) Children.Add(b);
            Refresh();
        }

        TopBar Bar { get { return bars[tab]; } }
        public override double HintsFromBottom { get { return 28; } }
        public int Tab { get { return tab; } }
        public override void Tick() { if (bare) return; if (dusk != null) dusk.Tick(); else if (mosaic != null) mosaic.Tick(); else foreach (TopBar b in bars) b.Tick(); }

        public void SwitchTab(int n)
        {
            if (n == tab || Paints) return;
            Bar.SetActive(false);
            remembered[tab] = index;
            tab = n;
            index = remembered[n];
            Refresh();
            strip.BeginAnimation(OpacityProperty, null);
            strip.Opacity = 0;
            Ui.To(strip, OpacityProperty, 1, 280);
        }

        /// <summary>Jumps to a game, e.g. the one that is running.</summary>
        public void Reveal(Game g)
        {
            if (S.Made != null) { S.StudioPick(g); return; }
            if ((S.Airy || S.Evened) && g.IsApp) { S.Go("Apps"); return; }
            if (S.Horizon) { Refresh(); dusk.Reveal(g); return; }
            if (S.Tiled || S.Calm) { Refresh(); mosaic.Reveal(g); return; }
            SwitchTab(g.IsApp ? 1 : 0);
            Refresh();
            int i = items.FindIndex(x => x.Game == g);
            if (i < 0) return;
            index = i;
            Bar.SetActive(false);
            Place(false);
        }

        public override void Refresh()
        {
            if (S.Made != null)
            {
                if (dusk != null) { Children.Remove(dusk); dusk = null; }
                if (mosaic != null) { Children.Remove(mosaic); mosaic = null; }
                foreach (UIElement e in Children) e.Visibility = Visibility.Collapsed;
                strip.Children.Clear();
                items.Clear();
                tab = index = 0;
                bare = true;
                return;
            }
            if (bare) { bare = false; foreach (UIElement e in Children) e.Visibility = Visibility.Visible; }
            if (S.Horizon != (dusk != null) || S.Tiled != (Mosaic != null) || S.Calm != (Water != null))
            {
                if (dusk != null) Children.Remove(dusk);
                if (mosaic != null) Children.Remove(mosaic);
                dusk = S.Horizon ? new HorizonGames(S, this) : null;
                mosaic = S.Tiled ? new TileGames(S, this) : S.Calm ? (BoardHome)new WaterGames(S, this) : null;
                foreach (UIElement e in Children) e.Visibility = Paints ? Visibility.Collapsed : Visibility.Visible; // Arrange hides what the next theme does not need
                if (Paints) { Children.Add(dusk != null ? (UIElement)dusk : mosaic); airy = false; } // nothing stays of the last theme
                tab = index = 0;
                items.Clear();
            }
            if (dusk != null) { dusk.Refresh(); return; }
            if (mosaic != null) { mosaic.Refresh(); return; }
            if (S.Airy && tab == 1) { tab = 0; index = 0; items.Clear(); } // there the apps are a page of their own
            Game keep = index < items.Count ? items[index].Game : null;
            bool sameTab = items.Count > 0 && (int)strip.Tag == tab;
            strip.Tag = tab;
            strip.Children.Clear();
            Theme look = Theme.Get(S.Settings);
            double k = S.Settings.TileSize == "Small" ? 0.84 : S.Settings.TileSize == "Large" ? 1.25 : 1;
            Tile = Math.Round(82 * k) * 2;
            TileH = Tile * 1.5;
            TallW = Math.Round(118 * k) * 2;
            TallH = TallW * 1.5;
            Across = 1 + (int)((1900 - Left0 - TallW) / (Tile + Gap));
            strip.Height = TileH;
            airy = look.Name == "Sky";
            Arrange();
            shining = null;
            settled = false;
            foreach (Border b in glows)
            {
                b.Tag = null;
                b.BeginAnimation(OpacityProperty, null);
                b.Opacity = 0;
                b.Visibility = Visibility.Hidden;
                b.Background = new SolidColorBrush(look.Bottom);
                b.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = look.Rim1, BlurRadius = 42, ShadowDepth = 0, Opacity = 0.55, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance };
                strip.Children.Add(b);
            }
            items.Clear();
            foreach (TopBar b in bars) { b.Refresh(); b.Visibility = b == Bar ? Visibility.Visible : Visibility.Collapsed; }

            bool full = false;
            IEnumerable<Game> visible = S.VisibleGames().Where(g => g.IsApp == (tab == 1));
            if (tab == 0)
            {
                foreach (Game g in S.Row())
                    items.Add(new RowItem { Game = g });
                full = airy && items.Count > 8; // enough for the whole wall: the library is in the bar above, adding a game in the menu
                if (!full) items.Add(new RowItem { Icon = Glyph.Library, Title = Lang.T("Library"), Text = Lang.T("Every game on this PC, sorted and searchable."), Run = () => S.Go("Library") });
            }
            else foreach (Game g in visible.OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title)) items.Add(new RowItem { Game = g });
            if (!full) items.Add(new RowItem { Icon = Glyph.Add, Title = tab == 0 ? Lang.T("Add a game") : Lang.T("Add an app"), Text = Lang.T("Pick any program or shortcut, or drop files onto this window."), Run = () => S.AddProgram(tab == 1) });

            if (sameTab && keep != null) { int at = items.FindIndex(x => x.Game == keep); if (at >= 0) index = at; }
            index = Math.Max(0, Math.Min(items.Count - 1, index));
            if (!sameTab) first = 0;
            wall.Fill(!airy ? new List<GVault.Tile>() : items.Select(x => x.Game != null ? GVault.Tile.For(x.Game) : new GVault.Tile { Key = x.Title, Title = x.Title, Icon = x.Icon }).ToList());
            Place(false);
            settled = true;
            S.UpdateHints();
            // Read ahead, so the numbers are there when a game is selected.
            foreach (RowItem it in items.Take(Shell.RowMost + 2)) if (it.Game != null) Achievements.Get(it.Game, a => { });
        }

        /// <summary>Selects a tile and gives the row the focus.</summary>
        void Pick(int n)
        {
            Bar.SetActive(false);
            Lower(false);
            Move(n);
            Paint();
        }

        void Lower(bool on)
        {
            if (on == low) return;
            low = on;
            S.UpdateHints();
        }

        void Press(Nav n)
        {
            if (n == Nav.Accept) { pills[button].Click(); return; }
            if (n == Nav.Up || n == Nav.Back) { Lower(false); S.Audio.Play(Sfx.Move); Paint(); return; }
            int to = button + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (to == button || to < 0 || to >= pills.Length || pills[to].Visibility != Visibility.Visible) return;
            button = to;
            S.Audio.Play(Sfx.Move);
            Paint();
        }

        void Move(int to)
        {
            if (airy && items.Count > 0) to = (to + items.Count) % items.Count; // the wall goes round
            to = Math.Max(0, Math.Min(items.Count - 1, to));
            if (to == index) return;
            index = to;
            S.Audio.Play(Sfx.Move);
            Place(true);
        }

        /// <summary>Words and buttons in the middle, or under the picture of the Sky theme.</summary>
        void Arrange()
        {
            wall.Visibility = airy ? Visibility.Visible : Visibility.Collapsed;
            strip.Visibility = line.Visibility = airy ? Visibility.Collapsed : Visibility.Visible;
            foreach (Pill p in pills)
            {
                p.Plain(); // made in the evening of the Horizon theme, they would stay so
                p.Margin = new Thickness(8, 0, 8, 0);
                p.MinWidth = p == play || p == pills[1] ? 190 : 68;
            }
            songBox.Background = airy ? null : SongPlate;
            middle.VerticalAlignment = airy ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            middle.Margin = airy ? new Thickness(0, 622, 0, 0) : new Thickness(0, 0, 0, 104); // in Sky the name is always in the same place, right under the paint
            double big = airy ? 0.9 : 0.8, size = Sized(S.Settings, 0.82, 0.95, 1.06);
            buttons.LayoutTransform = new ScaleTransform(big, big);
            play.First = airy;
            title.Effect = airy ? null : new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 26, ShadowDepth = 0, Opacity = 0.75 };
            facts.Effect = airy ? null : new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
            facts.FontFamily = airy ? Ui.Normal : Ui.Semi;
            facts.FontWeight = airy ? FontWeights.Normal : FontWeights.SemiBold;
            facts.FontSize = airy ? 23 : 19;
            facts.LineHeight = airy ? 32 : double.NaN;
            facts.MaxHeight = airy ? 64 : double.PositiveInfinity;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            wall.LayoutTransform = new ScaleTransform(size, size);
            Ui.At(wall, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 102, 28);
            centre.VerticalAlignment = airy ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            title.Margin = new Thickness(0);
            title.FontWeight = airy ? FontWeights.Bold : FontWeights.SemiBold;
            HorizontalAlignment side = airy ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            foreach (FrameworkElement e in new FrameworkElement[] { logo, title, facts, buttons, stats }) e.HorizontalAlignment = side;
            title.TextAlignment = facts.TextAlignment = airy ? TextAlignment.Left : TextAlignment.Center;
            title.MaxWidth = airy ? 800 : 1560;
            facts.MaxWidth = airy ? 770 : 1000;
            centre.HorizontalAlignment = airy ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            buttons.Margin = new Thickness(airy ? -6 : 0, 24, 0, 0);
            centre.Margin = new Thickness(airy ? 104 : 0, 0, 0, 0);
        }
        void Place(bool animate)
        {
            if (airy)
            {
                wall.Go(index, animate);
                Paint();
                ShowSelected(animate);
                return;
            }
            if (index < first) first = index;
            if (index > first + Across - 1) first = index - Across + 1;
            first = Math.Max(0, Math.Min(first, items.Count - Across));
            Put(slide, TranslateTransform.XProperty, -first * (Tile + Gap), animate);
            double left = Left0;
            for (int i = 0; i < items.Count; i++)
            {
                double w = Tile, h = TileH;
                if (i == index)
                {
                    w = TallW;
                    h = TallH;
                }
                double x = left;
                left += w + Gap;
                int away = i < first ? first - i : i >= first + Across ? i - first - Across + 1 : 0;
                Card c = items[i].Card;
                if (away > 12 && c != null) { strip.Children.Remove(c); items[i].Card = c = null; }
                bool fresh = c == null && away <= 6;
                if (fresh) c = items[i].Card = Make(i);
                if (c == null) continue;
                Put(c, Canvas.LeftProperty, x, animate && !fresh);
                Put(c, WidthProperty, w, animate && !fresh);
                Put(c, HeightProperty, h, animate && !fresh);
            }
            Paint();
            ShowSelected(animate);
        }

        /// <summary>One cover of the row. Only those on the screen and a few beside them exist, so the row may be as long as it likes.</summary>
        Card Make(int n)
        {
            Card c = new Card(14) { Width = Tile, Height = TileH, KeepTop = true };
            if (items[n].Game != null) c.ShowGame(items[n].Game, 560, null); else c.ShowAction(items[n].Icon, items[n].Title);
            Ui.OnClick(c, () => { if (index == n && !Bar.Active) Accept(); else Pick(n); });
            // Resting the mouse on a game selects it and starts its music. Half-visible tiles need a click, or the row would run away.
            c.MouseEnter += delegate { if (!Shell.MouseMoved || !S.IsFront(this) || n < first || n >= first + Across) return; Pick(n); };
            // Runs before the window turns the same click into Options or Play.
            c.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) Pick(n); };
            strip.Children.Add(c);
            return c;
        }
        static void Put(DependencyObject o, DependencyProperty p, double v, bool animate)
        {
            System.Windows.Media.Animation.IAnimatable a = (System.Windows.Media.Animation.IAnimatable)o;
            if (animate) { Ui.To(a, p, v, 260); return; }
            a.BeginAnimation(p, null);
            o.SetValue(p, v);
        }

        public IEnumerable<Card> GameCards { get { return items.Where(x => x.Game != null && x.Card != null).Select(x => x.Card); } }

        void Paint()
        {
            if (airy) { wall.Lit(!Bar.Active && !low); play.First = !low || Bar.Active; }
            else for (int i = 0; i < items.Count; i++) if (items[i].Card != null) items[i].Card.Focused(i == index && !Bar.Active && !low, 1);
            for (int i = 0; i < pills.Length; i++) pills[i].HasFocus = low && !Bar.Active && i == button;
            Shine(Bar.Active || low || index >= items.Count ? null : items[index].Card);
        }

        void Shine(Card c)
        {
            if (c == shining) return;
            if (shining != null) { Border old = glows[glowing]; Ui.To(old, OpacityProperty, 0, 200, 0, () => { if (old.Opacity < 0.01) old.Visibility = Visibility.Hidden; }); }
            shining = c;
            if (c == null) return;
            int to = Array.FindIndex(glows, b => b.Tag == c); // it may still be fading there
            if (to < 0)
            {
                to = (glowing + 1) % glows.Length;
                Border b = glows[to];
                b.Tag = c;
                b.BeginAnimation(OpacityProperty, null);
                b.Opacity = 0;
                b.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding { Source = c, Path = new PropertyPath(Canvas.LeftProperty) });
                b.SetBinding(WidthProperty, new System.Windows.Data.Binding("Width") { Source = c });
                b.SetBinding(HeightProperty, new System.Windows.Data.Binding("Height") { Source = c });
            }
            glowing = to;
            glows[to].Visibility = Visibility.Visible;
            if (settled) { Ui.To(glows[to], OpacityProperty, 1, 200); return; }
            glows[to].BeginAnimation(OpacityProperty, null);
            glows[to].Opacity = 1;
        }

        void ShowSelected(bool animate)
        {
            RowItem it = items[index];
            Game g = it.Game;
            int mine = ++ticket;
            logo.Visibility = Visibility.Collapsed;
            title.Visibility = Visibility.Visible;
            string name = g == null ? it.Title : g.Title;
            title.Text = Lang.Name(name);
            title.FontSize = airy ? (name.Length <= 18 ? 74 : name.Length <= 26 ? 56 : name.Length <= 34 ? 44 : 36) : name.Length <= 24 ? 50 : name.Length <= 44 ? 44 : 38; // long names stay on one line
            if (airy) title.Margin = new Thickness(0, Math.Max(0, 90 - title.FontSize * 1.21), 0, 0); // small and large names stand on the same line
            source.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            bool told = airy && g != null && !string.IsNullOrEmpty(g.Description);
            facts.Visibility = g == null || told ? Visibility.Visible : Visibility.Collapsed;
            facts.ClearValue(FlowDirectionProperty);
            facts.TextAlignment = airy ? TextAlignment.Left : TextAlignment.Center;
            if (told) { facts.Text = g.Description; Ui.Quote(facts); }
            buttons.Visibility = stats.Visibility = source.Visibility;
            if (airy) source.Visibility = Visibility.Collapsed; // the line under the buttons says it
            if (g == null) { facts.Text = it.Text; if (low) { Lower(false); Paint(); } }
            else
            {
                play.Caption = S.IsRunning(g) ? Lang.T("Resume") : g.IsApp ? Lang.T("Open") : Lang.T("Play");
                heart.Icon = g.Favorite ? Glyph.HeartFull : Glyph.Heart;
                stats.Show(g);
                sourceText.Text = Lang.Maybe(g.Platform == "PC" ? g.Source : g.Platform);
                if (!airy && !string.IsNullOrEmpty(g.Logo) && System.IO.File.Exists(g.Logo) && !g.TitleEdited)
                    Images.Load(g.Logo, 760, b =>
                    {
                        if (mine != ticket || b == null) return;
                        logo.Source = b;
                        logo.Visibility = Visibility.Visible;
                        title.Visibility = Visibility.Collapsed;
                    });
            }
            if (animate) { centre.BeginAnimation(OpacityProperty, null); centre.Opacity = 0; Ui.To(centre, OpacityProperty, 1, 380, airy ? 130 : 70, null); }
            if (S.IsFront(this)) S.Focus(g);
            if (!airy || !S.IsFront(this)) return;
            Func<int, string> wide = i => { Game x = items[(i + items.Count) % items.Count].Game; return x == null ? null : x.HeroPath; };
            S.Painting.Next(new[] { wide(index + 1), wide(index - 1), wide(index + 2) });
        }

        /// <summary>Names the music that has just started, or hides the label.</summary>
        public void ShowSong(string name)
        {
            if (dusk != null) dusk.ShowSong(name);
            if (mosaic != null) mosaic.ShowSong(name);
            if (!string.IsNullOrEmpty(name)) song.Text = Lang.Name(name);
            Ui.To(songBox, OpacityProperty, string.IsNullOrEmpty(name) ? 0 : 1, 400);
        }

        static readonly Brush SongPlate = Ui.Solid(170, 10, 13, 20);
        /// <summary>For the self-test.</summary>
        public Pill First { get { return play; } }
        bool bare; // the pages of a theme made with the Studio are over it
        public override void Shown() { if (bare) return; if (dusk != null) { dusk.Shown(); return; } if (mosaic != null) { mosaic.Shown(); return; } Bar.SetActive(false); Paint(); ShowSelected(false); Tick(); S.UpdateHints(); }

        void Accept()
        {
            RowItem it = items[index];
            S.Audio.Play(Sfx.Open);
            if (it.Game != null) S.Push(new GameScreen(S, it.Game)); else it.Run();
        }

        public override void OnWheel(int d) { if (dusk != null) dusk.OnWheel(d); else if (mosaic != null) mosaic.OnWheel(d); else Pick(index - d); }

        public override bool OnText(string s)
        {
            if (s == "\b" || s.Trim().Length == 0) return false;
            S.OpenLibrary(true, s);
            return true;
        }

        public override void OnNav(Nav n)
        {
            if (dusk != null) { dusk.OnNav(n); return; }
            if (mosaic != null) { mosaic.OnNav(n); return; }
            Game g = items[index].Game;
            if (n == Nav.PrevTab || n == Nav.NextTab) { int to = n == Nav.PrevTab ? 0 : 1; if (to != tab) { S.Audio.Play(Sfx.Tab); if (airy) S.Go("Apps"); else SwitchTab(to); } }
            else if (n == Nav.Options) { if (g != null) S.GameMenu(g); }
            else if (n == Nav.Play) { if (g != null) S.Launch(g); else Accept(); }
            else if (Bar.Active)
            {
                if (n == Nav.Down || n == Nav.Back) { S.Audio.Play(Sfx.Move); Bar.SetActive(false); Paint(); }
                else Bar.OnNav(n);
            }
            else if (low && n != Nav.First && n != Nav.Last) Press(n);
            else if (n == Nav.First) Pick(0);
            else if (n == Nav.Last) Pick(items.Count - 1);
            else if (n == Nav.Down) { if (g != null) { button = 0; Lower(true); S.Audio.Play(Sfx.Move); Paint(); } }
            else if (n == Nav.Left) Move(index - 1);
            else if (n == Nav.Right) Move(index + 1);
            else if (n == Nav.Accept) Accept();
            else if (n == Nav.Up) { S.Audio.Play(Sfx.Move); Bar.SetActive(true); Paint(); }
            else if (n == Nav.Back) Move(0);
        }

        public override Hint[] Hints
        {
            get
            {
                if (dusk != null) return dusk.Hints;
                if (mosaic != null) return mosaic.Hints;
                Game g = items.Count > index ? items[index].Game : null;
                bool on = g != null && S.IsRunning(g);
                return new[] { new Hint(Nav.Play, on ? Lang.T("Resume") : g != null && g.IsApp ? Lang.T("Open") : Lang.T("Play")), new Hint(Nav.Accept, low ? Lang.T("Select") : Lang.T("Details")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Hub, Lang.T("Hub")), new Hint(Nav.Menu, Lang.T("Menu")) };
            }
        }
    }
}
