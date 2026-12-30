using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>How long the rest of a queue will take, from how fast its last ones went on this PC.</summary>
    public class Pace
    {
        readonly int hands;
        readonly Queue<DateTime> ends = new Queue<DateTime>();
        DateTime began;
        int all;
        public Pace(int h) { hands = h; }

        /// <summary>The queue was empty until now.</summary>
        public void Begin() { lock (ends) { ends.Clear(); ends.Enqueue(began = DateTime.UtcNow); all = 0; } }
        public void Done() { lock (ends) { all++; ends.Enqueue(DateTime.UtcNow); if (ends.Count > 13) ends.Dequeue(); } }

        /// <summary>Seconds.</summary>
        public double Left(int pending)
        {
            if (pending == 0) return 0;
            lock (ends)
            {
                int n = ends.Count - 1;
                // The last ones say how it goes now, all of them keep one slow website from upsetting it
                double one = all < 3 ? 0.8 : ((DateTime.UtcNow - ends.Peek()).TotalSeconds / n + 2 * (DateTime.UtcNow - began).TotalSeconds / all) / 3;
                return one * (pending + Math.Min(pending, hands) * 0.25); // those that are being done end one by one
            }
        }
    }

    /// <summary>
    /// The last step of the first setup: the covers come in one by one while the names, pictures and music are looked for. That began
    /// with the first step. Nobody has to wait: it goes on behind the games.
    /// </summary>
    public class ReadySetup : SetupStep
    {
        const int Most = 22;
        const double Long = 1040, Stay = 11; // seconds the games go round before they come by themselves

        class Tile { public Game Of; public Border Box, Art; public string Shown; public bool Done; }

        readonly List<Tile> tiles = new List<Tile>();
        readonly Canvas wall = new Canvas { Width = Wide, Height = 420 };
        readonly TextBlock says, counts, left, percent;
        readonly HashSet<Game> over = new HashSet<Game>(); // one that is ready stays so, also if something is tried again
        double shown = -1, wrong, most; // seconds left as they are shown; the bar never goes back
        readonly Border bar;
        readonly DispatcherTimer look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        int laid = -1;
        bool on = true, finished;
        readonly System.Diagnostics.Stopwatch full = new System.Diagnostics.Stopwatch();

        public ReadySetup(Shell s) : base(s, 5, "Getting your games ready", "G-Port finds the cover, background and music of every game.")
        {
            Put(wall, Left + 47, 356);
            Put(Ends(says = Starter.Text("", 34, Ui.White), left = Starter.Text("", 34, Ui.White)), Left + 50, 826);
            Grid track = new Grid { Width = Long, Height = 10 };
            track.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = Starter.Track });
            track.Children.Add(bar = new Border { CornerRadius = new CornerRadius(5), Background = Starter.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 });
            Put(track, Left + 50, 886);
            Put(Ends(counts = Starter.Text("", 23, Starter.Quiet), percent = Starter.Text("", 23, Starter.Quiet)), Left + 50, 908);
            NoSkip();
            look.Tick += delegate { Update(); };
            Loaded += delegate { look.Start(); };
            Unloaded += delegate { look.Stop(); if (party != null) party.Stop(); };
            Update();
        }

        ReadyParty party;
        /// <summary>For the self-test: the games go round.</summary>
        public bool Celebrates { get { return party != null; } }

        /// <summary>Everything is there: the bar closes and is gone, the covers rise from their rows into a ring that turns, and behind them one game after the other is to be seen.</summary>
        void Celebrate(List<Game> all)
        {
            Head.Text = Lang.T("Your games are ready");
            Under.Text = "";
            ScaleTransform close = new ScaleTransform(1, 1);
            FrameworkElement track = (FrameworkElement)bar.Parent;
            track.RenderTransformOrigin = new Point(0.5, 0.5);
            track.RenderTransform = close;
            Ui.To(bar, WidthProperty, Long, 200);
            Ui.To(close, ScaleTransform.ScaleXProperty, 0, 620, 260, null);
            Ui.To(close, ScaleTransform.ScaleYProperty, 0.3, 620, 260, null);
            Ui.To(track, OpacityProperty, 0, 260, 700, null);
            foreach (TextBlock t in new[] { says, left, counts, percent }) Ui.To(t, OpacityProperty, 0, 260);
            foreach (Tile t in tiles) { t.Box.BeginAnimation(OpacityProperty, null); t.Box.Opacity = 1; }
            party = new ReadyParty(all.Where(g => g.HeroPath != null).Select(g => g.HeroPath).ToList(), wall, tiles.Select(t => t.Box).ToList(), S.Settings.Motion);
            Children.Insert(0, party);
        }

        public bool Finished { get { return finished; } }
        public string TimeLeft { get { return left.Text; } }

        /// <summary>One at the beginning of the bar, one at its end.</summary>
        static Grid Ends(TextBlock a, TextBlock b)
        {
            Grid g = new Grid { Width = Long };
            a.HorizontalAlignment = HorizontalAlignment.Left;
            b.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(a);
            g.Children.Add(b);
            return g;
        }

        /// <summary>It counts down evenly, a little faster or slower as the search goes, so it does not jump about.</summary>
        void Tell(double real)
        {
            wrong = shown < real * 0.4 - 2 ? wrong + 0.25 : 0;
            if (shown < 0 || wrong > 4) shown = real; // far too little for some seconds: said openly
            else shown = Math.Max(1, shown - 0.25 * Math.Max(0.3, Math.Min(shown > real + 8 ? 4 : 1.6, shown / Math.Max(real, 0.5))));
            int s = (int)Math.Ceiling(shown);
            left.Text = shown < 3 ? Lang.T("Almost done") : Lang.F("Time left {0}", Lang.Number(s / 60 + ":" + (s % 60).ToString("00")));
        }

        void Update()
        {
            List<Game> all = S.VisibleGames().Where(g => !g.IsApp).OrderByDescending(g => g.LastPlayed).ToList();
            if (all.Count != laid && party == null) { Lay(all); most = 0; }
            int steps = 0;
            foreach (Game g in all)
            {
                bool a = over.Contains(g) || !S.Art.Looking(g), b = over.Contains(g) || !S.Music.Looking(g);
                steps += (a ? 1 : 0) + (b ? 1 : 0);
                if (a && b && !S.Scanning) over.Add(g);
            }
            int ready = all.Count(over.Contains);
            foreach (Tile t in tiles)
            {
                string cover = t.Of.CoverPath;
                if (cover != null && cover != t.Shown) Show(t, cover);
                bool done = cover != null && over.Contains(t.Of);
                if (done == t.Done) continue;
                t.Done = done;
                Ui.To(t.Box, OpacityProperty, done ? 1 : 0.55, 400);
            }
            bool end = !S.Scanning && ready == all.Count;
            double part = most = Math.Max(most, all.Count == 0 ? (end ? 1 : 0) : end ? 1 : Math.Min(0.99, steps / (2.0 * all.Count)));
            percent.Text = all.Count == 0 ? "" : Lang.Number((int)(part * 100) + "%");
            if (!end) full.Reset();
            if (end && all.Count > 0)
            {
                // Nobody should sit before a full bar and think that it hangs.
                if (!full.IsRunning) full.Restart();
                if (party == null) { finished = true; SayGo("Start playing"); Celebrate(all); }
                double rest = Stay - full.Elapsed.TotalSeconds;
                if (rest < 0.7) party.Away();
                if (rest <= 0 && !S.Asking) { look.Stop(); GoOn(); return; }
                Under.Text = Lang.F("Starting in {0}", Lang.Number(Math.Max(1, (int)Math.Ceiling(rest)).ToString()));
                left.Text = Lang.F("Starting in {0}", Lang.Number(Math.Max(1, (int)Math.Ceiling(rest)).ToString()));
                shown = -1;
            }
            else if (S.Scanning || all.Count == 0) { left.Text = ""; shown = -1; }
            else Tell(Math.Max(S.Art.Pace.Left(S.Art.Pending), S.Music.Pace.Left(S.Music.Pending)));
            if (party != null) return;
            Ui.To(bar, WidthProperty, Long * part, 500);
            says.Text = S.Scanning && all.Count == 0 ? Lang.T("Looking for your games...") : all.Count == 0 ? Lang.T("No games were found yet. You can add a folder in Settings.") : end ? Lang.T("Your games are ready") : Lang.F("{0} of {1} games are ready", ready, all.Count);
            counts.Text = all.Count == 0 ? "" : Lang.F("Covers {0}   \u00B7   Backgrounds {1}   \u00B7   Music {2}", all.Count(g => g.CoverPath != null), all.Count(g => g.HeroPath != null), all.Count(g => !MusicService.Missing(g)));
            if (end == finished && says.Tag != null) return;
            says.Tag = this;
            finished = end;
            SayGo(end ? "Start playing" : "Continue now");
        }

        /// <summary>One or two rows, as large as fits.</summary>
        void Lay(List<Game> all)
        {
            laid = all.Count;
            wall.Children.Clear();
            tiles.Clear();
            int n = Math.Min(Most, all.Count);
            if (n == 0) return;
            const double gap = 20;
            double wide = 0;
            int columns = 1;
            for (int rows = 1; rows <= 2; rows++)
            {
                int c = (n + rows - 1) / rows;
                double w = Math.Floor(Math.Min(200, Math.Min((wall.Width - 94 - (c - 1) * gap) / c, (wall.Height - (rows - 1) * gap) / rows / 1.5)));
                if (w > wide) { wide = w; columns = c; }
            }
            int lines = (n + columns - 1) / columns;
            double top = Math.Max(0, (wall.Height - lines * wide * 1.5 - (lines - 1) * gap) / 2);
            for (int i = 0; i < n; i++)
            {
                Tile t = new Tile { Of = all[i] };
                t.Art = Ui.Unmirrored(new Border { CornerRadius = new CornerRadius(12), Opacity = 0 });
                Grid g = new Grid();
                g.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = Starter.Track, Opacity = 0.45 });
                g.Children.Add(t.Art);
                if (i == Most - 1 && all.Count > Most)
                {
                    g.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = Ui.Solid(170, 6, 8, 12) });
                    TextBlock more = Starter.Text(Lang.Number("+" + (all.Count - Most + 1)), 34, Ui.White);
                    more.HorizontalAlignment = HorizontalAlignment.Center;
                    g.Children.Add(more);
                }
                t.Box = new Border { Width = wide, Height = wide * 1.5, Child = g, Opacity = 0.55 };
                Canvas.SetLeft(t.Box, i % columns * (wide + gap));
                Canvas.SetTop(t.Box, top + i / columns * (wide * 1.5 + gap));
                RenderOptions.SetBitmapScalingMode(t.Box, BitmapScalingMode.HighQuality);
                wall.Children.Add(t.Box);
                tiles.Add(t);
            }
        }

        void Show(Tile t, string cover)
        {
            bool first = t.Shown == null;
            t.Shown = cover;
            Images.Load(cover, 300, b =>
            {
                if (b == null || t.Shown != cover) return;
                ImageBrush k = new ImageBrush(b) { Stretch = cover.EndsWith("_icon.png") ? Stretch.Uniform : Stretch.UniformToFill };
                k.Freeze();
                t.Art.Background = k;
                if (first) Ui.To(t.Art, OpacityProperty, 1, 450);
            });
        }

        protected override bool AtButtons { get { return on; } }
        protected override void ToButtons() { on = true; PaintButtons(); }
        protected override void Leave(bool keep) { }
        public override void Refresh() { PaintButtons(); }
        public override void OnNav(Nav n) { Common(n); }
        protected override IEnumerable<FrameworkElement> Tips() { return new[] { Tip("Continue", Nav.Accept) }; }
    }

    /// <summary>"Which game is it?": the games a name may mean, with their covers. The one that is chosen gives the name, the pictures and the music.</summary>
    public class FixGame : View
    {
        public const int Most = 12;
        const int Columns = 6;
        const double W = 156, Gap = 26;

        readonly Game game;
        readonly string text;
        readonly List<KnownGame> found;
        readonly List<Card> cards = new List<Card>();
        readonly List<Pill> pills = new List<Pill>();
        int row, col;

        public FixGame(Shell s, Game g, string asked, List<KnownGame> list) : base(s)
        {
            game = g;
            text = asked;
            found = list;
            Background = Ui.Airy ? (Brush)Ui.Veil : Ui.Solid(190, 0, 0, 0);
            Ui.OnClick(this, () => S.CloseModal(this));
            StackPanel p = new StackPanel();
            TextBlock h = Ui.Text(Lang.T("Which game is it?"), 36, Ui.White, Ui.Semi), t = Ui.Text(Lang.T("The name, cover, background and music all change to it."), 21, Ui.Soft, Ui.Normal);
            t.Margin = new Thickness(0, 6, 0, 28);
            p.Children.Add(h);
            p.Children.Add(t);
            Grid shelf = new Grid { Width = Columns * W + (Columns - 1) * Gap, HorizontalAlignment = HorizontalAlignment.Left };
            for (int i = 0; i < found.Count; i++) shelf.Children.Add(Make(i));
            p.Children.Add(shelf);
            StackPanel r = Ui.Row();
            r.Margin = new Thickness(0, 26, 0, 0);
            Add(r, Glyph.Search, Lang.T("Type another name"), () => { S.CloseModal(this); S.FixMenu(game, text); });
            Add(r, Glyph.Check, Lang.F("Only the name: {0}", text.Length > 26 ? text.Substring(0, 25) + "\u2026" : text), () => Choose(new KnownGame { Name = text }));
            p.Children.Add(r);
            Border box = new Border { Child = p, Background = Ui.Plate, BorderBrush = Ui.Rim, BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(28), Padding = new Thickness(56, 40, 56, 44), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Ui.OnClick(box, () => { });
            Children.Add(box);
            row = found.Count > 0 ? 0 : 1;
            Paint();
        }

        public int Count { get { return found.Count; } }
        public KnownGame At(int i) { return found[i]; }

        FrameworkElement Make(int n)
        {
            KnownGame k = found[n];
            Card c = new Card(14) { Width = W, Height = W * 1.5 };
            c.ShowGame(new Game { Id = "found", Title = k.Name }, 320, null);
            cards.Add(c);
            Net.Later("Cover of " + k.Name, () =>
            {
                foreach (string u in k.Thumbs) try { return Net.Picture(u); } catch (System.Net.WebException) { }
                return null;
            }, f => { if (f != null) c.ShowGame(new Game { Id = "found", Title = k.Name, Cover = f }, 320, null); });
            TextBlock name = Ui.Text(Lang.Name(k.Name), 17, Ui.White, Ui.Semi), where = Ui.Text(Lang.Name(string.Join("  \u00B7  ", new[] { k.Platform, k.Year }.Where(x => !string.IsNullOrEmpty(x)).ToArray())), 15, Ui.Soft, Ui.Normal);
            name.Margin = new Thickness(0, 10, 0, 0);
            foreach (TextBlock t in new[] { name, where }) t.TextTrimming = TextTrimming.CharacterEllipsis;
            name.TextWrapping = TextWrapping.Wrap;
            name.MaxHeight = 48;
            StackPanel p = new StackPanel { Width = W };
            foreach (UIElement e in new UIElement[] { c, name, where }) p.Children.Add(e);
            Border b = new Border { Child = p, Background = Ui.Clear, Cursor = System.Windows.Input.Cursors.Hand };
            b.MouseEnter += delegate { if (Shell.MouseMoved) { row = 0; col = n; Paint(); } };
            Ui.OnClick(b, () => Choose(k));
            return Ui.At(b, HorizontalAlignment.Left, VerticalAlignment.Top, n % Columns * (W + Gap), n / Columns * (W * 1.5 + 98), 0, 0);
        }

        void Add(StackPanel r, string icon, string words, Action a)
        {
            int n = pills.Count;
            Pill b = new Pill(icon, words, () => { S.Audio.Play(Sfx.Select); a(); });
            b.Margin = new Thickness(0, 0, 18, 0);
            b.Hover = () => { row = 1; col = n; Paint(); };
            pills.Add(b);
            r.Children.Add(b);
        }

        void Choose(KnownGame k)
        {
            S.Audio.Play(Sfx.Select);
            S.CloseModal(this);
            S.Fix(game, k);
        }

        /// <summary>row 0: the games, col counts through all of them. row 1: the buttons.</summary>
        void Paint()
        {
            for (int i = 0; i < cards.Count; i++) cards[i].Focused(row == 0 && i == col, 1.05);
            for (int i = 0; i < pills.Count; i++) pills[i].HasFocus = row == 1 && i == col;
        }

        public override void OnWheel(int d) { }
        public override void OnNav(Nav n)
        {
            if (n == Nav.Back) { S.Audio.Play(Sfx.Back); S.CloseModal(this); return; }
            if (n == Nav.Accept) { if (row == 0) Choose(found[col]); else pills[col].Click(); return; }
            int r = row, c = col;
            if (n == Nav.Left) c = Math.Max(0, c - 1);
            else if (n == Nav.Right) c = Math.Min((row == 0 ? found.Count : pills.Count) - 1, c + 1);
            else if (n == Nav.Down && row == 0)
            {
                if (c / Columns < (found.Count - 1) / Columns) c = Math.Min(found.Count - 1, c + Columns);
                else { r = 1; c = c % Columns < Columns / 2 ? 0 : 1; }
            }
            else if (n == Nav.Up && row == 0) c = c >= Columns ? c - Columns : c;
            else if (n == Nav.Up && found.Count > 0) { r = 0; c = Math.Min(found.Count - 1, (found.Count - 1) / Columns * Columns + (c == 0 ? 0 : 3)); }
            if (r == row && c == col) return;
            row = r;
            col = c;
            S.Audio.Play(Sfx.Move);
            Paint();
        }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, Lang.T("Select")), new Hint(Nav.Back, Lang.T("Close")) }; } }
    }

    public partial class Shell
    {
        /// <summary>Something of it is still being looked for.</summary>
        public bool Finding(Game g) { return Art.Looking(g) || Music.Looking(g); }

        /// <summary>What a game is without, as far as it may be found.</summary>
        bool Lacks(Game g) { return ArtService.Missing(g) || (Settings.GameMusic && MusicService.Missing(g)); }

        public int StillFinding { get { return VisibleGames().Count(Finding); } }

        readonly DispatcherTimer finding = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };

        /// <summary>From the settings: everything that is missing is looked for now, and not another day.</summary>
        public void FindMissing()
        {
            if (!Net.Online) { Toast(Lang.T(Net.Off)); return; }
            if (!Settings.ArtOnline && !Settings.MusicOnline) { Toast(Lang.T("Finding things online is turned off in Settings.")); return; }
            if (finding.IsEnabled) { Toast(Lang.F("Still looking. {0} left", StillFinding)); return; }
            List<Game> bare = VisibleGames().Where(Lacks).ToList();
            if (bare.Count == 0) { Toast(Lang.T("Nothing is missing. Every game has all it needs.")); return; }
            foreach (Game g in bare)
            {
                if (!g.Matched && g.RealName == null) g.NameVersion = 0;
                g.ArtLook = 0;
                if (ArtService.Missing(g)) Art.Queue(g);
                if (MusicService.Missing(g)) Music.Again(g, false);
            }
            Toast(Lang.F("Looking for what is missing. Games: {0}", bare.Count));
            EventHandler tick = null;
            tick = delegate
            {
                if (bare.Any(Finding)) { RefreshAll(); return; }
                finding.Stop();
                finding.Tick -= tick;
                Store.SaveLibrary();
                RefreshAll();
                int left = bare.Count(Lacks);
                Audio.Own(Sfx.Done);
                Toast(left == 0 ? Lang.T("Everything was found.") : Lang.F("Done. Complete now: {0}. Still missing something: {1}. Try Fix this game in the options of a game.", bare.Count - left, left));
            };
            finding.Tick += tick;
            finding.Start();
        }

        /// <summary>From a game's options: the user says what it is called.</summary>
        public void FixMenu(Game g, string text = null)
        {
            ShowModal(new TextPrompt(this, Lang.T("What is this game called?"), text ?? g.Title, t => FixSearch(g, t), null));
        }

        void FixSearch(Game g, string text)
        {
            if (text.Length == 0) return;
            Toast(Lang.F("Searching for {0}", text));
            Net.Later("Which game it is", () => GamesDb.Choices(text, g.Platform), r =>
            {
                if (r == null) { Toast(Lang.T("The search did not work. Check your connection.")); return; }
                ShowModal(new FixGame(this, g, text, r));
            });
        }

        public void Fix(Game g, KnownGame k)
        {
            if (g.FileTitle == null && !g.TitleEdited) g.FileTitle = g.Title;
            g.Matched = true; // first, so that whoever is looking for it right now does not keep what is found
            g.TitleEdited = false;
            g.RealName = g.Title = k.Name;
            g.CustomCover = g.CustomHero = g.CustomMusic = null;
            g.MusicPicked = false;
            NameFinder.Forget(g);
            g.StoreId = k.StoreId;
            g.DbId = k.DbId;
            g.ClipPart = 0;
            if (g == focused) backdrop.StopClip(true);
            clips.Forget(g);
            Store.SaveLibrary();
            Toast(Lang.F("Getting the pictures and music of {0}", k.Name));
            Art.Queue(g);
            Music.Again(g, true);
            if (g == sung) RestartMusic();
            RefreshAll();
        }
    }
}
