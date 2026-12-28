using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// More pages of the Still water theme: the apps, search, one game, and the settings.
namespace GVault
{
    /// <summary>The apps float at the shore; the games of the chosen one stand at a second shore, nearer to you.</summary>
    class WaterApps : WaterPage
    {
        const double Large = 230, Small = 140, Apart = 64, Edge2 = 930;
        readonly Fleet fleet, shelf;
        readonly Canvas bank2 = new Canvas { Width = 1920, Height = 1080 }, labels = new Canvas { Width = 1920, Height = 1080 };
        readonly List<TextBlock> names = new List<TextBlock>();
        readonly TranslateTransform markAt = new TranslateTransform();
        readonly Border mark = new Border { Width = Large, Height = 5, CornerRadius = new CornerRadius(2), Background = Ui.Ring };
        readonly TextBlock title = Eve.Bold("", 56), info = Bits.Quiet("", 20), head = Eve.Bold("", 22), say = Eve.Para(20, 30, 900, 5), last, time;
        readonly Word open, options;
        readonly Rectangle line2 = Shoreline.Line(1260, 130);
        readonly StackPanel left = new StackPanel { Width = 520 };
        List<Game> all = new List<Game>(), games = new List<Game>();
        int at, zone, button, cover, first; // zone 0: the apps, 1: the buttons, 2: the games
        double cw, ch;

        public WaterApps(Shell s) : base(s, "Apps", Vista.WaterApps, 470, 210, 0.55, 16)
        {
            fleet = new Fleet(Place.Bank, Place.Edge - 14);
            Place.Bank.Children.Add(mark);
            mark.RenderTransform = markAt;
            Canvas.SetTop(mark, Place.Edge - 6);
            Place.Children.Add(labels);
            info.Margin = new Thickness(3, 4, 0, 0);
            left.Children.Add(title);
            left.Children.Add(info);
            title.HorizontalAlignment = info.HorizontalAlignment = HorizontalAlignment.Left;
            info.MaxWidth = 500;
            Place.Put(left, 98, 552);
            open = new Word(Glyph.Play, Lang.T("Open"), () => Run()) { Margin = new Thickness(0, 0, 14, 0) };
            options = new Word(null, Lang.T("Options"), () => { if (App != null) S.GameMenu(App); });
            Place.Put(Ui.Row(open, options), 100, 688);
            last = Place.Fact(Lang.T("Last used"), 100, 820, 250);
            time = Place.Fact(Lang.T("Playtime"), 380, 820, 200);
            head.MaxWidth = 1100;
            Place.Put(head, 640, 622);
            Place.Put(say, 640, 668);
            Water sea = new Water(bank2, 0.45, 8);
            sea.Lay(1920, Edge2, 80);
            Place.Put(sea, 0, Edge2);
            Place.Children.Add(bank2);
            Place.Put(line2, 600, Edge2 - 1);
            shelf = new Fleet(bank2, Edge2);
            Refresh();
        }

        Game App { get { return at < all.Count ? all[at] : null; } }
        void Run() { if (App == null) S.AddProgram(true); else { S.Audio.Play(Sfx.Open); S.Launch(App); } }

        public override void Refresh()
        {
            base.Refresh();
            Game keep = App;
            all = S.VisibleGames().Where(g => g.IsApp).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
            int i = keep == null ? -1 : all.IndexOf(keep);
            at = i >= 0 ? i : Math.Max(0, Math.Min(at, all.Count - 1));
            fleet.Clear();
            labels.Children.Clear();
            names.Clear();
            for (int n = 0; n <= all.Count; n++)
            {
                int k = n;
                Game g = n < all.Count ? all[n] : null;
                Grid box = new Grid { Width = Large, Height = Large, Background = Ui.Clear, Cursor = Cursors.Hand };
                if (g == null) box.Children.Add(new Border { CornerRadius = new CornerRadius(38), Background = Shoreline.Key, Child = Ui.Icon(Glyph.Add, 78, Ui.White) });
                else box.Children.Add(TileApps.Face(g, Large));
                Border light = new Border { CornerRadius = new CornerRadius(54), Background = Tints.Light, Opacity = 0, IsHitTestVisible = false };
                box.Children.Add(light);
                Ui.OnHover(box, on => Ui.To(light, OpacityProperty, on ? 1 : 0, 130));
                Ui.OnClick(box, () => { zone = 0; if (k == at) Run(); else Go(k); });
                fleet.Add(box, Large, null);
                TextBlock t = Bits.Quiet(g == null ? Lang.T("Add an app") : Lang.Name(g.Title), 20);
                t.Foreground = Ui.White;
                t.Width = Small + 50;
                t.TextAlignment = TextAlignment.Center;
                Canvas.SetTop(t, Place.Edge + 18);
                labels.Children.Add(t);
                names.Add(t);
            }
            Float(false);
            Show(false);
            Paint();
        }

        /// <summary>The chosen one is the large one. A few stay where they are, in the middle; a long row moves along.</summary>
        void Float(bool animate)
        {
            int n = fleet.Count;
            double whole = (n - 1) * (Small + Apart) + Large, start = 960 - whole / 2;
            if (whole > 1720) start = Math.Max(1820 - whole, Math.Min(100, 960 - at * (Small + Apart) - Large / 2));
            Func<int, double> x = i => Math.Round(start + i * (Small + Apart) + (i > at ? Large - Small : 0));
            fleet.Lay(i => new Berth(x(i), i == at ? 1 : Small / Large, x(i) < -60 || x(i) > 1960 ? 0 : i == at ? 1 : 0.86), animate);
            for (int i = 0; i < n; i++) { Canvas.SetLeft(names[i], x(i) - 25); names[i].Visibility = i == at ? Visibility.Hidden : Visibility.Visible; }
            if (animate) { Eve.Fade(labels); Ui.To(markAt, TranslateTransform.XProperty, x(at), 300); }
            else { markAt.BeginAnimation(TranslateTransform.XProperty, null); markAt.X = x(at); }
        }

        void Go(int to)
        {
            if (to < 0 || to > all.Count || to == at) return;
            at = to;
            Bar.SetActive(false);
            S.Audio.Play(Sfx.Move);
            Float(true);
            Show(true);
            Paint();
            S.UpdateHints();
        }

        void Show(bool animate)
        {
            Game g = App;
            EmulatorDef def;
            games = TileApps.Of(S, g, out def);
            cover = first = 0;
            Eve.Titled(title, g == null ? Lang.T("Add an app") : g.Title, 510, 56, 46, 36);
            info.Text = g == null ? "" : def != null ? Lang.Name(string.Join(", ", def.Platforms.Take(2).Select(Lang.Maybe))) + (games.Count > 0 ? "  \u00B7  " + Lang.Games(games.Count) : "") : Lang.T("Last opened") + "  \u00B7  " + g.LastPlayedText;
            open.Caption = g == null ? Lang.T("Add an app") : Lang.T(S.IsRunning(g) ? "Resume" : "Open");
            open.Icon = g == null ? Glyph.Add : Glyph.Play;
            options.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            Game used = games.FirstOrDefault(x => x.LastPlayed > 0);
            last.Text = used != null ? Lang.Name(used.Title) : g != null && g.LastPlayed > 0 ? g.LastPlayedText : "\u2013";
            long sum = g == null ? 0 : def != null ? games.Sum(x => x.TotalSeconds) : g.TotalSeconds;
            time.Text = sum > 0 ? Lang.LongTime(sum) : "\u2013";
            head.Text = g == null ? Lang.T("Add an app") : games.Count > 0 ? Lang.F("Games in {0}", Lang.Name(g.Title)) : Lang.Name(g.Title);
            say.Text = games.Count > 0 ? "" : g == null ? Lang.T("Pick any program or shortcut, or drop files onto this window.") : g.Description != null ? Lang.Name(g.Description) : def != null ? Lang.T("No games for it yet. Add their folder in Settings.") : "";
            Ui.Quote(say);
            line2.Visibility = games.Count > 0 ? Visibility.Visible : Visibility.Hidden;

            double k = HomeScreen.Sized(S.Settings, 0.82, 1, 1.02);
            cw = Math.Round(176 * k);
            ch = Math.Round(250 * k);
            shelf.Clear();
            for (int i = 0; i < games.Count; i++)
            {
                int n = i;
                Game one = games[i];
                Pane p = Cover(cw, ch, () => { zone = 2; cover = n; Paint(); Open(one); });
                shelf.Add(p, ch, () => p.Show(one, null, 17).Lines(3, 21));
            }
            Shelve(false);
            if (animate) { Eve.Fade(bank2); Eve.Fade(left); }
            Told();
        }

        int Fit { get { return Math.Max(1, (int)((1180 + 25) / (cw + 25))); } }

        void Shelve(bool animate)
        {
            first = Math.Max(0, Math.Min(Math.Max(Math.Min(first, cover), cover - Fit + 1), Math.Max(0, games.Count - Fit)));
            shelf.Lay(i => new Berth(640 + (i - first) * (cw + 25), 1, i >= first && i < first + Fit ? 1 : 0), animate);
        }

        void Told()
        {
            if (!S.IsFront(this)) return;
            Game g = zone == 2 && cover < games.Count ? games[cover] : App;
            S.Focus(g);
            Game with = games.FirstOrDefault(x => Shell.PictureOf(x) != null);
            Behind(zone == 2 && g != null ? Shell.PictureOf(g) : with != null ? Shell.PictureOf(with) : g != null ? g.HeroPath : null);
        }

        protected override void Paint()
        {
            bool on = !Bar.Active;
            open.State = zone != 1 || button == 0 ? 2 : 0;
            if (zone == 2) open.State = 0;
            options.State = on && zone == 1 && button == 1 ? 2 : 0;
            mark.Opacity = on && zone == 0 ? 1 : 0.55;
            for (int i = 0; i < shelf.Count; i++) ((Pane)shelf[i]).On = on && zone == 2 && i == cover;
        }

        protected override void Accept() { if (zone == 2) Open(games[cover]); else if (zone == 1 && button == 1) options.Run(); else Run(); }

        protected override bool Step(Nav n)
        {
            if (zone == 0)
            {
                if (n == Nav.Left) Go(at - 1);
                else if (n == Nav.Right) Go(at + 1);
                else if (n == Nav.First) Go(0);
                else if (n == Nav.Last) Go(all.Count);
                else if (n == Nav.Down) { zone = games.Count > 0 ? 2 : 1; button = 0; Told(); return true; }
                return false;
            }
            if (n == Nav.Up) { zone = 0; Told(); return true; }
            if (zone == 1)
            {
                if (n == Nav.Left && button > 0) { button--; return true; }
                if (n == Nav.Right && button == 0 && App != null) { button++; return true; }
                if (n == Nav.Right && games.Count > 0) { zone = 2; cover = first; Told(); return true; }
                return false;
            }
            int to = cover + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (to < 0) { zone = 1; button = App == null ? 0 : 1; Told(); return true; }
            if (to == cover || to >= games.Count) return false;
            cover = to;
            Shelve(true);
            Told();
            return true;
        }

        public override void OnWheel(int d) { Bar.SetActive(false); if (games.Count > Fit) { int to = Math.Max(0, Math.Min(games.Count - Fit, first - d)); if (to == first) return; first = to; cover = Math.Max(first, Math.Min(first + Fit - 1, cover)); Shelve(true); Moved(); } else Go(at - d); }
        protected override void Turn(int d) { S.Audio.Play(Sfx.Tab); S.Go(d < 0 ? "Games" : "Library"); }

        public override void OnNav(Nav n)
        {
            Game g = zone == 2 ? games[cover] : App;
            if (n == Nav.Play) { if (g != null) S.Launch(g); }
            else if (n == Nav.Options) { if (g != null) S.GameMenu(g); }
            else base.OnNav(n);
        }

        public override bool OnText(string s) { return Typed(s); }
        public override void Shown() { zone = 0; Told(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Count { get { return fleet.Count; } }
        public Game Chosen { get { return App; } }
        public int Games { get { return games.Count; } }
        public int Zone { get { return zone; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, zone == 2 ? Lang.T("Details") : Lang.T("Open")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Search

    /// <summary>Search: a line to write on, and what fits stands at the water under it, the best in the middle.</summary>
    class WaterSearch : WaterPage
    {
        const double Tall = 392, Broad = 264, Rest = 0.8; // a cover, and one that is not the chosen one
        readonly Fleet fleet;
        readonly Grid line = new Grid { Width = 900, Height = 92, Background = Ui.Clear, Cursor = Cursors.Hand };
        readonly TextBlock typed = Eve.Bold("", 52), count = Bits.Quiet("", 19), label = Bits.Quiet("", 20), title = Eve.Bold("", 50), info = Bits.Quiet("", 20);
        readonly Border caret = new Border { Width = 4, Background = Ui.Ring, CornerRadius = new CornerRadius(2), Height = 48 };
        readonly Rectangle under = new Rectangle { Width = 900, Height = 2 };
        readonly Word play, details;
        readonly StackPanel words = new StackPanel { Width = 1200 };
        readonly Grid all1 = new Grid { Width = 1920 };
        readonly PopKeys keys;
        readonly RotateTransform arrow;
        List<Game> found = new List<Game>();
        string text = "";
        int hit;
        bool atHits, plain, over;

        public WaterSearch(Shell s, string start) : base(s, "Search", Vista.WaterSearch, 690, 260, 0.45, 20)
        {
            fleet = new Fleet(Place.Bank, Place.Edge);
            // The line one writes on, in the middle at the top.
            TextBlock glass = Ui.Icon(Glyph.Search, 27, Ui.Soft);
            line.Children.Add(Ui.At(glass, HorizontalAlignment.Left, VerticalAlignment.Center, 12, 0, 0, 0));
            StackPanel said = Ui.Row(typed, caret);
            typed.MaxWidth = 720;
            caret.Margin = new Thickness(8, 6, 0, 0);
            line.Children.Add(Ui.At(said, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 4));
            line.Children.Add(Ui.At(Typing.Arrow(Ui.White, out arrow), HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 14, 0));
            line.Children.Add(Ui.At(under, HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 0, 0, 0));
            Ui.OnClick(line, () => { atHits = false; Bar.SetActive(false); Keys(!keys.Open); Paint(); });
            Ui.OnHover(line, on => { over = on; Paint(); });
            Place.Put(line, 510, 118);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            Place.Put(new Grid { Width = 900, Children = { count } }, 510, 222);
            label.Foreground = Ui.Ring;
            title.TextAlignment = TextAlignment.Center;
            title.HorizontalAlignment = label.HorizontalAlignment = info.HorizontalAlignment = HorizontalAlignment.Center;
            info.Margin = new Thickness(0, 4, 0, 0);
            words.Children.Add(label);
            words.Children.Add(title);
            words.Children.Add(info);
            words.HorizontalAlignment = HorizontalAlignment.Center;
            words.VerticalAlignment = VerticalAlignment.Top;
            all1.Children.Add(words);
            play = new Word(Glyph.Play, Lang.T("Play"), () => { if (Chosen != null) S.Launch(Chosen); }) { Margin = new Thickness(0, 0, 14, 0) };
            details = new Word(null, Lang.T("Details"), () => Open(Chosen));
            StackPanel two = Ui.Row(play, details);
            two.HorizontalAlignment = HorizontalAlignment.Center;
            words.Children.Add(two);
            two.Margin = new Thickness(0, 22, 0, 0);
            Place.Put(all1, 0, 722);
            keys = new PopKeys(true, Press) { Changed = Opened, Taken = () => { atHits = false; Bar.SetActive(false); Paint(); } };
            Place.Put(keys, (1920 - PopKeys.Wide) / 2, 716);
            text = start ?? "";
            Find();
            atHits = text.Length > 0;
            Paint();
        }

        /// <summary>For the self-test.</summary>
        public PopKeys Board2 { get { return keys; } }

        void Keys(bool open)
        {
            if (open == keys.Open) return;
            S.Audio.Play(open ? Sfx.Open : Sfx.Back);
            keys.Pop(open, S.Settings.Motion);
        }

        void Opened()
        {
            Ui.To(arrow, RotateTransform.AngleProperty, keys.Open ? 180 : 0, 260);
            all1.IsHitTestVisible = !keys.Open;
            Ui.To(all1, OpacityProperty, keys.Open ? 0 : 1, 200); // the keyboard lies there
            Paint();
            S.UpdateHints();
        }

        void Press(int n)
        {
            if (n == PopKeys.Done) { atHits = found.Count > 0; Keys(false); return; }
            string was = text;
            text = Typing.Pressed(text, n);
            if (text == was) return;
            S.Audio.Play(Sfx.Move);
            Find();
        }

        public Game Chosen { get { return hit < found.Count ? found[hit] : null; } }
        public List<Game> Found { get { return found; } }
        public bool Plain { get { return plain; } }
        public bool AtHits { get { return atHits; } }

        void Find()
        {
            string s = text.Trim();
            List<Game> all = S.VisibleGames().ToList();
            found = Typing.Find(all, s, 9, out plain);
            hit = plain && text.Length == 0 ? found.Count / 2 : 0; // the latest games stand on both sides of the middle
            count.Text = plain ? s.Length > 0 ? Lang.F("Nothing matches \u201C{0}\u201D.", s) : "" : Lang.Games(found.Count);
            typed.Text = text.Length == 0 ? Lang.T("Type to search") : Lang.Name(text);
            typed.Foreground = text.Length == 0 ? Ui.Soft : Ui.White;
            typed.FontSize = text.Length == 0 ? 30 : 52;
            Typing.Quiet(keys, all, s);
            fleet.Clear();
            for (int i = 0; i < found.Count && i < 40; i++)
            {
                int n = i;
                Game g = found[i];
                Pane p = Cover(Broad, Tall, () => { bool now = n == hit && !keys.Open; atHits = true; keys.Pop(false, S.Settings.Motion); if (now) Open(g); else Go(n); Paint(); });
                fleet.Add(p, Tall, () => p.Show(g, null, 23).Lines(3, 28));
            }
            fleet.Lay(Where, false);
            Tell(false);
            Paint();
            if (S.IsFront(this)) S.UpdateHints();
        }

        /// <summary>The chosen one in the middle, the others on both sides of it.</summary>
        Berth Where(int i)
        {
            int k = i - hit;
            const double gap = 26, side = Broad * Rest + gap;
            double x = k == 0 ? 960 - Broad / 2 : k > 0 ? 960 + Broad / 2 + gap + (k - 1) * side : 960 - Broad / 2 + k * side;
            return new Berth(Math.Round(x), k == 0 ? 1 : Rest, x < -400 || x > 2100 ? 0 : 1);
        }

        void Go(int to)
        {
            if (to < 0 || to >= fleet.Count || to == hit) return;
            hit = to;
            S.Audio.Play(Sfx.Move);
            fleet.Lay(Where, true);
            Tell(true);
            Moved(false);
        }

        void Tell(bool animate)
        {
            Game g = Chosen;
            words.Visibility = g == null ? Visibility.Hidden : Visibility.Visible;
            if (g != null)
            {
                label.Text = Lang.T(plain ? "Your latest games" : hit == 0 ? "Best match" : "Also found");
                OneLine(title, g.Title, 1200, 50, 42, 34);
                info.Text = Bits.From(g) + "  \u00B7  " + Bits.LastPlayed(g);
                play.Caption = Lang.T(g.IsApp ? "Open" : S.IsRunning(g) ? "Resume" : "Play");
            }
            if (animate) Eve.Fade(words);
            if (!S.IsFront(this)) return;
            S.Focus(g, true);
            Behind(g == null ? null : Shell.PictureOf(g));
        }

        protected override void Paint()
        {
            bool on = !Bar.Active;
            keys.Paint(on && keys.Open);
            under.Fill = on && !atHits ? (Brush)Ui.Ring : over ? Shoreline.Lit : Shoreline.Fine;
            caret.Opacity = keys.Open || text.Length > 0 || !atHits ? 1 : 0;
            for (int i = 0; i < fleet.Count; i++) ((Pane)fleet[i]).On = on && atHits && i == hit;
            play.State = 2;
        }

        protected override void Accept() { if (keys.Open) keys.Press(); else if (atHits) Open(Chosen); else Keys(true); }

        protected override bool Step(Nav n)
        {
            if (keys.Open)
            {
                if (keys.Step(n)) return true;
                if (n != Nav.Up) return false;
                atHits = found.Count > 0; // up and out of it: to what was found
                Keys(false);
                return false;
            }
            if (!atHits)
            {
                if (n == Nav.Down && found.Count > 0) { atHits = true; return true; }
                return false;
            }
            if (n == Nav.Up) { atHits = false; return true; }
            Go(n == Nav.Left ? hit - 1 : n == Nav.Right ? hit + 1 : n == Nav.First ? 0 : n == Nav.Last ? fleet.Count - 1 : hit);
            return false;
        }

        protected override void Leave()
        {
            if (keys.Open) { Keys(false); return; }
            if (text.Length == 0) { S.GoBack(); return; }
            text = "";
            atHits = false;
            S.Audio.Play(Sfx.Back);
            Find();
        }

        public override void OnWheel(int d) { if (keys.Open) return; atHits = true; Bar.SetActive(false); Go(hit - d); Paint(); }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Search) { atHits = false; Bar.SetActive(false); Keys(!keys.Open); Paint(); }
            else if (n == Nav.Play) { if (keys.Open) Press(PopKeys.Space); else if (Chosen != null) S.Launch(Chosen); }
            else if (n == Nav.Options) { if (keys.Open) Press(PopKeys.Delete); else if (Chosen != null) S.GameMenu(Chosen); }
            else base.OnNav(n);
        }

        public override bool TextMode { get { return true; } }
        public override bool OnText(string s)
        {
            string was = text;
            text = Typing.Typed(text, s);
            if (text == was) return true;
            Bar.SetActive(false);
            atHits = true;
            S.Audio.Play(Sfx.Move);
            keys.Pop(false, S.Settings.Motion); // there is a real one
            Find();
            return true;
        }

        public override void Shown() { Tell(false); base.Shown(); }
        public override void Refresh() { base.Refresh(); int keep = hit; Find(); if (keep > 0 && keep < fleet.Count) { hit = keep; fleet.Lay(Where, false); Tell(false); Paint(); } }

        public override Hint[] Hints
        {
            get
            {
                if (keys.Open) return new[] { new Hint(Nav.Accept, Lang.T("Type")), new Hint(Nav.Options, Lang.T("Delete")), new Hint(Nav.Back, Lang.T("Close")) };
                List<Hint> l = new List<Hint> { new Hint(Nav.Accept, atHits ? Lang.T("Details") : Lang.T("Keyboard")) };
                if (S.UsingPad) l.Add(new Hint(Nav.Play, Lang.T("Play")));
                l.Add(new Hint(Nav.Options, Lang.T("Options")));
                l.Add(new Hint(Nav.Back, text.Length > 0 ? Lang.T("Clear") : Lang.T("Back")));
                return l.ToArray();
            }
        }
    }

    // ------------------------------------------------------------ One game

    /// <summary>One game's page: its whole picture and its own reflection. The achievements stand at the shore.</summary>
    class WaterGame : BoardGame
    {
        readonly Shell S;
        readonly Shore place = new Shore(700, 190, 0.45, 16);
        readonly TextBlock title = Eve.Bold("", 92), about = Eve.Para(21, 31, 800, 2), from = Bits.Quiet("", 19), wonHead, time, last;
        readonly DayClock clock;
        readonly PlayerTag tag;
        readonly Word play, close, heart, pictures, more, won, song;
        readonly Grid part = new Grid { Width = 558, Height = 5 };
        readonly List<Border> plates = new List<Border>();
        int ticket, at;
        string sung = "?";

        public WaterGame(Shell s, Game g)
        {
            S = s;
            Game = g;
            Children.Add(place);
            Word back = new Word(Glyph.Back, Lang.T("Back"), () => S.GoBack(), 30, 60, true);
            place.Put(back, 100, 40);
            tag = new PlayerTag(Ui.Text(Lang.Name(s.PlayerName), 20, Ui.White, Ui.Semi), 15) { Margin = new Thickness(14, -3, 4, 0) };
            StackPanel right = Ui.Row(clock = new DayClock(s, 22, Ui.Normal, 15), new Avatar(s, 44) { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(0), Margin = new Thickness(24, 0, 0, 0) }, tag);
            Canvas.SetRight(right, 100);
            Canvas.SetTop(right, 44);
            place.Children.Add(right);
            Grid name = new Grid { Width = 1060, Height = 400 };
            title.VerticalAlignment = VerticalAlignment.Bottom;
            title.HorizontalAlignment = HorizontalAlignment.Left;
            name.Children.Add(title);
            place.Put(name, 96, 286);
            play = new Word(Glyph.Play, Lang.T("Play"), () => S.Launch(Game));
            close = new Word(Glyph.Close, Lang.T("Close game"), () => S.AskCloseGame());
            heart = new Word(Glyph.Heart, Lang.T("Favorite"), () => { S.Audio.Play(Sfx.Select); S.ToggleFavorite(Game); });
            pictures = new Word(Glyph.Picture, Lang.T("Pictures"), () => S.PictureMenu(Game));
            more = new Word(Glyph.More, null, () => S.GameMenu(Game));
            foreach (Word w in new[] { play, close, heart, pictures }) w.Margin = new Thickness(0, 0, 14, 0);
            place.Put(Ui.Row(play, close, heart, pictures, more), 100, 752);
            place.Put(about, 102, 872);
            from.MaxWidth = 800;
            place.Put(from, 102, 956);
            won = new Word(null, "", () => S.OpenAchievements(Game), 40, 62, true);
            wonHead = Bits.Quiet("", 20);
            wonHead.Margin = new Thickness(26, 9, 0, 0);
            place.Put(Ui.Row(won, wonHead), 1262, 752);
            place.Put(part, 1262, 830);
            time = place.Fact(Lang.T("Playtime"), 1262, 880, 190);
            last = place.Fact(Lang.T("Last played"), 1470, 880, 160);
            place.Put(Bits.Quiet(Lang.T("Now playing"), 18), 1622, 880);
            song = new Word(null, "", () => { if (!Game.IsApp) S.MusicMenu(Game); }, 21, 44, true) { Room = 208 };
            place.Put(song, 1622, 902);
            Show();
        }

        List<Word> Stops { get { return new[] { play, close, heart, pictures, more, won, song }.Where(w => w.Visibility == Visibility.Visible).ToList(); } }
        /// <summary>For the self-test.</summary>
        public Water Sea { get { return place.Sea; } }
        public int At { get { return at; } }

        public override void Shown() { S.Evening.Show(Shell.PictureOf(Game) ?? Game.CoverPath, Vista.WaterPage); Paint(); }
        public override void Tick() { clock.Tick(); tag.Tick(null, null); Song(); }

        public override void Show()
        {
            Game g = Game;
            int mine = ++ticket;
            bool running = S.IsRunning(g);
            WaterPage.OneLine(title, g.Title, 1050, 92, 78, 66, 56);
            about.Text = Lang.Name(g.Description ?? "");
            Ui.Quote(about);
            from.Text = (string.IsNullOrEmpty(g.Developer) ? "" : Lang.Name(g.Developer) + "  \u00B7  ") + Bits.From(g);
            play.Caption = running ? Lang.T("Resume") : g.IsApp ? Lang.T("Open") : Lang.T("Play");
            close.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            heart.Icon = g.Favorite ? Glyph.HeartFull : Glyph.Heart;
            time.Text = g.TotalSeconds > 0 ? Lang.LongTime(g.TotalSeconds) : "\u2013";
            last.Text = g.LastPlayed > 0 ? g.LastPlayedText : "\u2013";
            Won(Achievements.Known(g));
            Achievements.Get(g, a => { if (mine == ticket) Won(a); });
            sung = "?";
            Song();
            Paint();
        }

        void Won(AchievementSet a)
        {
            int mine = ticket;
            bool some = a != null && a.All.Count > 0;
            foreach (Border b in plates) place.Bank.Children.Remove(b);
            plates.Clear();
            part.Children.Clear();
            won.Visibility = some ? Visibility.Visible : Visibility.Collapsed;
            wonHead.Text = Lang.T(Game.Platform == "PlayStation 3" ? "Trophies" : "Achievements") + (some ? "" : ":  " + Lang.T("None on this PC"));
            wonHead.Margin = new Thickness(some ? 26 : 0, some ? 9 : 18, 0, 0);
            if (!some) { Paint(); return; }
            won.Caption = Lang.F("{0} of {1}", a.Done, a.All.Count);
            part.Children.Add(new Border { Background = Shoreline.Track, CornerRadius = new CornerRadius(2.5) });
            if (a.Done > 0) part.Children.Add(new Border { Background = Ui.Ring, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(5, 558.0 * a.Done / a.All.Count) });
            // The latest ones, and the next that are still to win.
            List<Achievement> l = a.All.Where(x => x.Done).OrderByDescending(x => x.When).Take(5).ToList();
            l.AddRange(a.All.Where(x => !x.Done).Take(6 - l.Count));
            for (int i = 0; i < l.Count; i++)
            {
                Achievement x = l[i];
                Border b = Ui.Unmirrored(new Border { Width = 78, Height = 78, CornerRadius = new CornerRadius(13), Background = x.Done ? Won1 : Shut, Child = x.Done ? (UIElement)Cup.Draw(34, Ui.Ring) : Ui.Icon("\uE72E", 28, Ui.Soft), ToolTip = x.Done ? Lang.Name(x.Name) : null });
                place.Stand(b, 1262 + i * 96, 78);
                plates.Add(b);
                if (!x.Done || x.Icon == null) continue;
                Net.Later("Achievement picture", () => Achievements.Picture(x.Icon), f => { if (f != null && mine == ticket) Images.Load(f, 160, p => { if (p == null) return; ImageBrush k = new ImageBrush(p) { Stretch = Stretch.UniformToFill }; k.Freeze(); b.Background = k; b.Child = null; }); });
            }
            Paint();
        }
        static readonly Brush Won1 = Shoreline.Down(Color.FromRgb(96, 84, 58), Color.FromRgb(48, 42, 32)), Shut = Ui.Solid(255, 34, 35, 38);

        void Song()
        {
            string now = Game.IsApp ? null : S.SongOf(Game);
            if (now == sung) return;
            sung = now;
            song.Caption = now == null ? Lang.T("Menu music") : Lang.Name(now);
        }

        void Paint()
        {
            List<Word> l = Stops;
            at = Math.Max(0, Math.Min(at, l.Count - 1));
            for (int i = 0; i < l.Count; i++) l[i].State = i == at ? 2 : 0;
        }

        public override void OnNav(Nav n)
        {
            List<Word> l = Stops;
            if (n == Nav.Accept) { l[at].Run(); return; }
            int to = at + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (n == Nav.Down && l[at] != song) to = l.IndexOf(song);
            else if (n == Nav.Up && l[at] == song) to = l.Contains(won) ? l.IndexOf(won) : l.Count - 2;
            else if (n == Nav.First) to = 0;
            if (to == at || to < 0 || to >= l.Count) return;
            at = to;
            S.Audio.Play(Sfx.Move);
            Paint();
        }
    }
}
