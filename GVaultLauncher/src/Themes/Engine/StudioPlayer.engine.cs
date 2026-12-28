using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GStudio
{
    public enum Nav { None, Up, Down, Left, Right, Accept, Back, Play, Options, Search, Filter, Hub, PrevTab, NextTab, Menu, First, Last }

    /// <summary>All movement goes through here. It starts from where a thing is now, so quick presses never make it jump.</summary>
    static class A
    {
        static readonly IEasingFunction soft = Make();
        static IEasingFunction Make() { QuinticEase e = new QuinticEase { EasingMode = EasingMode.EaseOut }; e.Freeze(); return e; }

        public static void To(IAnimatable o, DependencyProperty p, double value, int ms, int wait = 0, Action done = null, double? from = null)
        {
            if (ms <= 0) { o.BeginAnimation(p, null); ((DependencyObject)o).SetValue(p, value); if (done != null) done(); return; }
            DoubleAnimation a = new DoubleAnimation { To = value, From = from, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = soft };
            if (wait > 0) { a.BeginTime = TimeSpan.FromMilliseconds(wait); if (from.HasValue) ((DependencyObject)o).SetValue(p, from.Value); }
            if (done != null) a.Completed += delegate { done(); };
            o.BeginAnimation(p, a);
        }
        public static void Tint(SolidColorBrush b, Color c, int ms)
        {
            if (ms <= 0) { b.BeginAnimation(SolidColorBrush.ColorProperty, null); b.Color = c; }
            else b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, TimeSpan.FromMilliseconds(ms)));
        }
    }

    /// <summary>Shows a theme and lets it be used: the same class draws the page in the editor, in the small pictures and in Play.</summary>
    public class Player : Canvas
    {
        public Theme T;
        public bool Live;
        public bool Calm; // drawn again where it stands: nothing comes in
        public int Now;
        public string Place = "Games", Query = "";
        public bool Liked;
        public event Action Exit, Picked;
        public event Action<string> Opened;

        readonly Canvas behind = Sheet(), pages = Sheet(), front = Sheet(), notes = Sheet();
        Canvas holder;
        public readonly Dictionary<Block, View> Views = new Dictionary<Block, View>();
        readonly List<View> frame = new List<View>(), shown = new List<View>();
        readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        Target focus;
        string before = "Games";

        public class Target { public Rect Box; public View Of; public int Game = -1; public bool Item; } // Item: from a list, it does not follow the chosen game

        static Canvas Sheet() { return new Canvas { Width = Theme.Wide, Height = Theme.High }; }

        public Player()
        {
            Width = Theme.Wide; Height = Theme.High; ClipToBounds = true;
            FlowDirection = World.Now.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; // the editor may be mirrored without its theme
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            foreach (Canvas c in new[] { behind, pages, front, notes }) Children.Add(c);
            notes.IsHitTestVisible = false;
            clock.Tick += delegate { Clock(); };
            Unloaded += delegate { clock.Stop(); }; Loaded += delegate { if (Live) clock.Start(); };
        }

        public void Clock() { foreach (View v in frame.Concat(shown).ToArray()) if (v.B.Text.Contains("{Clock}")) v.Changed(0); }
        /// <summary>Something outside has changed: other keys, a new price, a picture that came late.</summary>
        public void Fresh(bool keysOnly = false) { foreach (View v in frame.Concat(shown).ToArray()) if (!keysOnly || v is KeysView) v.Changed(0); }

        public Page Current { get { return T.Pages.FirstOrDefault(p => p.Name == Place) ?? T.Pages[0]; } }
        public int Ms(int ms) { return Live ? ms : 0; }
        public int Count { get { return Game.All.Count; } }
        public int Wrap(int i) { int n = Count; return n == 0 ? 0 : ((i % n) + n) % n; }
        public Game Chosen { get { return Now >= 0 && Now < Count ? Game.All[Now] : null; } }

        // ------------------------------------------------------------------ search

        public bool Searching { get { return Current.Blocks.Any(b => b.Kind == "Field"); } }
        public List<int> Found
        {
            get
            {
                List<int> all = Enumerable.Range(0, Count).ToList();
                if (!Searching || Query.Trim() == "") return all;
                string q = Query.Trim();
                return all.Where(i => Game.All[i].Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || Game.All[i].Kind.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }
        }

        /// <summary>The game a piece shows: a fixed place in the list, or so many games after the chosen one. -1 = none.</summary>
        public int GameOf(Block b)
        {
            if (!b.Pinned) return Count == 0 || Math.Abs(b.Slot) >= Count ? -1 : Wrap(Now + b.Slot);
            if (ListOf(b) != "Games") return -1;
            List<int> f = Found; int at = b.Slot == -1 ? Aim("Games") : b.Slot + Offset("Games");
            return b.Slot >= -1 && at < f.Count ? f[at] : -1;
        }

        // ------------------------------------------------------------------ lists: news, offers, apps, settings

        /// <summary>Where a piece takes its place from. A pinned piece of the hub is news, one of the store an offer, unless it says otherwise.</summary>
        public string ListOf(Block b)
        {
            if (!b.Pinned) return "Games";
            if (b.Kind == "Switch") return "Rows";
            if (b.From != "") return b.From;
            return T.Frame.Contains(b) ? "Games" : Place == "Hub" ? "News" : Place == "Store" ? "Offers" : Place == "Apps" ? "Apps" : "Games";
        }

        // ------------------------------------------------------------------ the one a page is about

        readonly Dictionary<string, int> aims = new Dictionary<string, int>();
        /// <summary>Which news, offer or app was chosen last. Pieces in the place -1 show that one.</summary>
        public int Aim(string list) { int a; return aims.TryGetValue(list, out a) ? Math.Max(0, Math.Min(Length(list) - 1, a)) : 0; }
        bool Follows(Block b, string list) { return b.Kind == "Games" ? b.From == list : b.Pinned && b.Slot == -1 && ListOf(b) == list; }
        public void AimAt(string list, int i)
        {
            int n = Length(list); if (n == 0) return; i = ((i % n) + n) % n; int was = Aim(list); aims[list] = i; if (was == i) return;
            int d = i - was; if (d > n / 2) d -= n; else if (d < -n / 2) d += n;
            foreach (View v in shown.ToArray()) if (Follows(v.B, list)) v.Changed(d);
        }
        /// <summary>A click on something the page is not about yet only shows it. The next click opens it.</summary>
        public bool OnlyAim(View v)
        {
            Block b = v.B; if (!b.Pinned || b.Slot < 0) return false; string l = ListOf(b);
            if (!Current.Blocks.Any(x => Follows(x, l)) || Aim(l) == b.Slot + Offset(l)) return false;
            FocusOn(v); World.Now.Sound("Move"); return true;
        }

        readonly Dictionary<string, int> offsets = new Dictionary<string, int>();
        public int Offset(string list) { int o; return offsets.TryGetValue(list, out o) ? o : 0; }
        public int Section;
        public int Length(string list) { return list == "Rows" ? World.Now.Rows(Section).Count : list == "Games" ? Found.Count : World.Now.List(list).Count; }

        /// <summary>What a piece shows: a game, news, an offer, an app. Null: nothing there.</summary>
        public Game ItemOf(Block b)
        {
            string list = ListOf(b);
            if (list == "Games") { int i = GameOf(b); return i < 0 ? null : Game.All[i]; }
            if (list == "Rows") return null;
            List<Game> l = World.Now.List(list); int at = b.Slot == -1 ? Aim(list) : b.Slot + Offset(list);
            return b.Slot >= -1 && at < l.Count ? l[at] : null;
        }
        public Row RowOf(Block b)
        {
            if (!b.Pinned || b.Kind != "Switch") return null;
            List<Row> l = World.Now.Rows(Section); int at = b.Slot + Offset("Rows");
            return b.Slot >= 0 && at < l.Count ? l[at] : null;
        }
        int Slots(string list) { int n = 0; foreach (Block b in Current.Blocks) if (b.Pinned && !b.Hidden && (b.Kind == "Picture" || b.Kind == "Button" || b.Kind == "Switch") && ListOf(b) == list) n = Math.Max(n, b.Slot + 1); return n; }

        /// <summary>There is more than fits on the page: the next ones take the same places. Settings go on line by line.</summary>
        bool Turn(string list, int d)
        {
            int n = Slots(list), all = Length(list), o = Offset(list); if (n == 0) return false;
            bool line = list == "Rows"; int to = Math.Max(0, Math.Min(line ? Math.Max(0, all - n) : Math.Max(0, (all - 1) / n * n), o + d * (line ? 1 : n)));
            if (to == o) return false;
            offsets[list] = to;
            foreach (View v in shown.ToArray()) if (v.B.Pinned) v.Changed(d);
            if (line) { Mark(); return true; }
            List<Target> there = Targets().Where(t => t.Of.B.Pinned && t.Of.B.Slot >= 0 && ListOf(t.Of.B) == list).OrderBy(t => t.Of.B.Slot).ToList();
            if (there.Count > 0) { focus = d > 0 ? there[0] : there[there.Count - 1]; if (focus.Game >= 0) Pick(focus.Game); }
            Mark(); return true;
        }
        /// <summary>The page with the chosen game on it.</summary>
        void Reach1() { if (Searching) return; int n = Slots("Games"); offsets["Games"] = n == 0 ? 0 : Now / n * n; }

        public void GoSection(int i, bool again = false)
        {
            int n = World.Now.List("Sections").Count; if (n == 0) return;
            i = Math.Max(0, Math.Min(n - 1, i)); if (i == Section && !again) return;
            Section = i; offsets["Rows"] = 0;
            foreach (View v in shown.ToArray()) v.Changed(1);
            Mark();
        }

        // ------------------------------------------------------------------ building

        public void Load(Theme t, string place) { T = t; Place = place; Build(); }

        public void Build()
        {
            FlowDirection = World.Now.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; if (Now >= Count) Now = 0;
            Views.Clear(); frame.Clear(); behind.Children.Clear(); front.Children.Clear(); pages.Children.Clear(); notes.Children.Clear();
            Background = T.Paint("Back");
            foreach (Block b in T.Frame) Put(b, (b.Kind == "Scene" || (b.Kind == "Art" || b.Kind == "Picture" || b.Kind == "Box") && (b.W * b.H > 40000 || b.W >= 1900)) ? behind : front, frame); // a small mark stays in front of the pictures of a page
            holder = Fill();
            pages.Children.Add(holder);
            ShowFrame();
            if (Live) { clock.Start(); focus = FirstFocus(); Mark(); } else { clock.Stop(); focus = null; }
        }

        Canvas Fill()
        {
            Canvas c = Sheet(); Reach1();
            shown.Clear();
            foreach (Block b in Current.Blocks) Put(b, c, shown);
            return c;
        }

        void Put(Block b, Canvas c, List<View> list)
        {
            View v = View.For(b, this);
            Views[b] = v; list.Add(v);
            if (b.Hidden) v.Visibility = Visibility.Collapsed;
            c.Children.Add(v);
        }

        /// <summary>The same page again, after the library has changed. What had the focus keeps it.</summary>
        public void Again()
        {
            Calm = true; string had = FocusId; Build(); Calm = false;
            Target t = Targets().FirstOrDefault(x => IdOf(x) == had); if (t != null) { focus = t; Mark(); }
        }
        static string IdOf(Target t) { return t.Of.B.Kind + t.Of.B.X + "," + t.Of.B.Y + "," + t.Game; }

        /// <summary>The editor changed one piece: only that piece is drawn again.</summary>
        public void Renew(Block b)
        {
            View old; Canvas c;
            if (!Views.TryGetValue(b, out old) || (c = old.Parent as Canvas) == null) { Build(); return; }
            View v = View.For(b, this); if (b.Hidden) v.Visibility = Visibility.Collapsed;
            int i = c.Children.IndexOf(old); c.Children.RemoveAt(i); c.Children.Insert(i, v); Views[b] = v;
            List<View> l = frame.Contains(old) ? frame : shown; l[l.IndexOf(old)] = v;
        }
        public void Shift(Block b) { View v; if (Views.TryGetValue(b, out v)) { SetLeft(v, b.X); SetTop(v, b.Y); } }
        public int Reach { get { return Targets().Count; } }
        public string FocusId { get { return focus == null ? "" : focus.Of.B.Kind + focus.Of.B.X + "," + focus.Of.B.Y + "," + focus.Game; } }
        public IEnumerable<string> AllIds { get { return Targets().Select(t => t.Of.B.Kind + t.Of.B.X + "," + t.Of.B.Y + "," + t.Game); } }

        void ShowFrame()
        {
            bool room = !Current.Plain, bar = room && !Current.NoBar;
            behind.IsHitTestVisible = room; front.IsHitTestVisible = bar;
            A.To(behind, OpacityProperty, room ? 1 : 0, Ms(300)); A.To(front, OpacityProperty, bar ? 1 : 0, Ms(300));
        }

        public void Open(string name)
        {
            if (name == Place || !T.Pages.Any(p => p.Name == name)) return;
            if (Place != "Game page") before = Place;
            foreach (Block b in Current.Blocks) Views.Remove(b);
            Place = name;
            if (!Searching) Query = ""; offsets.Clear(); aims.Clear();
            Canvas old = holder;
            int ms = T.Move == "None" ? 0 : Ms(T.MoveMs);
            holder = Fill();
            pages.Children.Add(holder);
            while (pages.Children.Count > 3) pages.Children.RemoveAt(0);
            old.IsHitTestVisible = false;
            Slip(old, holder, ms);
            ShowFrame();
            foreach (View v in frame) v.Moved();
            focus = FirstFocus(); Mark();
            if (Opened != null) Opened(name);
        }

        void Slip(Canvas old, Canvas next, int ms)
        {
            Action gone = delegate { pages.Children.Remove(old); };
            if (ms <= 0) { gone(); return; }
            A.To(old, OpacityProperty, 0, ms * 6 / 10, 0, gone);
            A.To(next, OpacityProperty, 1, ms, ms / 6, null, 0);
            if (T.Move == "Fade") return;
            if (T.Move == "Zoom")
            {
                ScaleTransform s = new ScaleTransform(1, 1, Theme.Wide / 2, Theme.High / 2); next.RenderTransform = s;
                A.To(s, ScaleTransform.ScaleXProperty, 1, ms, 0, null, 0.965); A.To(s, ScaleTransform.ScaleYProperty, 1, ms, 0, null, 0.965);
                return;
            }
            DependencyProperty p = T.Move == "Slide" ? TranslateTransform.XProperty : TranslateTransform.YProperty;
            List<string> order = T.Pages.Select(x => x.Name).ToList();
            double way = T.Move == "Slide" && order.IndexOf(Place) < order.IndexOf(before) ? -1 : 1;
            TranslateTransform a = new TranslateTransform(), b = new TranslateTransform();
            next.RenderTransform = a; old.RenderTransform = b;
            A.To(a, p, 0, ms, 0, null, 70 * way); A.To(b, p, -50 * way, ms);
        }

        public void Pick(int i)
        {
            i = Wrap(i);
            if (i == Now) return;
            int n = Count, d = i - Now;
            if (d > n / 2) d -= n; else if (d < -n / 2) d += n;
            Now = i; if (Slots("Games") > 0 && !Searching) { int was = Offset("Games"); Reach1(); if (was != Offset("Games")) d = Math.Max(1, Math.Abs(d)) * Math.Sign(d); }
            foreach (View v in frame.Concat(shown).ToArray()) v.Changed(d);
            Mark(); if (Picked != null) Picked();
        }

        /// <summary>The wheel of the mouse.</summary>
        public void Wheel(int d)
        {
            if (Place != "Settings" && focus != null && focus.Of.Turnable(Nav.Right)) Press(d > 0 ? Nav.Left : Nav.Right); else Press(d > 0 ? Nav.Up : Nav.Down);
        }
        /// <summary>From the lines of the settings to the part they belong to.</summary>
        public void FocusSection() { Target t = Targets().FirstOrDefault(x => x.Of.B.Pinned && ListOf(x.Of.B) == "Sections" && x.Of.B.Slot + Offset("Sections") == Section); if (t != null) { focus = t; Mark(); } }
        public void FocusRow(int i) { Target t = Targets().FirstOrDefault(x => x.Of.B.Kind == "Switch" && x.Of.B.Pinned && x.Of.B.Slot + Offset("Rows") == i); if (t != null) { focus = t; Mark(); } }

        public void Type(string text)
        {
            if (!Live || !Searching) return;
            if (text == "\b") { if (Query.Length > 0) Query = Query.Substring(0, Query.Length - 1); }
            else if (text.Length > 0 && !char.IsControl(text[0]) && Query.Length < 28) Query += text;
            offsets["Games"] = 0; List<int> f = Found;
            if (f.Count > 0 && !f.Contains(Now)) Now = f[0];
            foreach (View v in shown.ToArray()) v.Changed(0);
            focus = FirstFocus(); Mark(); if (Picked != null) Picked();
        }
        /// <summary>The whole text at once, from a keyboard on the screen.</summary>
        public void Ask(string text) { if (!Searching) return; Query = ""; Type(""); foreach (char c in text) Type(c.ToString()); }

        // ------------------------------------------------------------------ keys and controller

        List<Target> Targets()
        {
            List<Target> all = new List<Target>();
            foreach (View v in shown)
            {
                if (v.B.Hidden) continue;
                v.AddTargets(all);
            }
            return all;
        }

        Target FirstFocus()
        {
            List<Target> all = Targets();
            if (Place == "Settings") { Target s = all.FirstOrDefault(t => t.Of.B.Pinned && ListOf(t.Of.B) == "Sections" && t.Of.B.Slot + Offset("Sections") == Section); if (s != null) return s; }
            return all.FirstOrDefault(t => t.Of is GamesView && (t.Game < 0 || t.Game == Now)) ?? all.FirstOrDefault(t => t.Game == Now) ?? all.FirstOrDefault(t => t.Item && t.Of.B.Slot == 0 && Current.Blocks.Any(b => Follows(b, ListOf(t.Of.B)))) ?? all.FirstOrDefault(t => t.Of.B.Main) ?? all.FirstOrDefault();
        }

        /// <summary>The parts of the settings lie side by side, and their lines are below them.</summary>
        public bool Lying { get { List<Target> p = Targets().Where(t => t.Of.B.Pinned && ListOf(t.Of.B) == "Sections").ToList(); return p.Count > 1 && p.Max(t => t.Box.Y) - p.Min(t => t.Box.Y) < 20; } }

        void Mark() { if (focus != null && focus.Game >= 0) { int g = Found.IndexOf(focus.Game); if (g >= 0) AimAt("Games", g); } if (focus != null && focus.Item && focus.Of.B.Slot >= 0) { string l = ListOf(focus.Of.B); if (l != "Sections" && l != "Rows") AimAt(l, focus.Of.B.Slot + Offset(l)); } foreach (View v in shown) { v.Focus(focus != null && focus.Of == v); if (v.B.Text.Contains("{Hint}")) v.Changed(0); } }
        /// <summary>What the chosen line of the settings is about.</summary>
        public string Hint { get { Row r = focus == null ? null : RowOf(focus.Of.B); if (r != null) return r.About ?? ""; List<Game> l = World.Now.List("Sections"); string part = Section < l.Count ? l[Section].Tag as string ?? l[Section].Title : ""; int i = Array.FindIndex(abouts, a => a.StartsWith(part + "|")); return part == "" || i < 0 ? "" : World.Now.T(abouts[i].Substring(part.Length + 1)); } }
        /// <summary>While a part of the settings is chosen and not yet one of its lines.</summary>
        public static readonly string[] abouts = { "Profile|Your name and your picture.", "Look|The language, the theme and the size of things.", "Background|What moves behind the pages.", "Sound|Music, effects and how loud they are.", "Controls|The keys and the gamepad.", "Library|Where your games are and which ones are shown.", "Emulators|Programs for the games of old consoles.", "System|How the program starts and what it may do.", "Credits|The people and the works behind it." };
        public void FocusOn(View v) { Target t = Targets().FirstOrDefault(x => x.Of == v); if (t != null) { focus = t; Mark(); } }
        /// <summary>From the open part of the settings to its first line, wherever that stands.</summary>
        public void Lines() { Target line = Targets().Where(t => RowOf(t.Of.B) != null).OrderBy(t => t.Of.B.Slot).FirstOrDefault(); if (line != null) { focus = line; Mark(); } }
        internal List<View> Hearts() { return shown.Where(v => v.B.Go == "Like").ToList(); }
        public View Focused { get { return focus == null ? null : focus.Of; } }

        public void Press(Nav n)
        {
            if (!Live) return;
            switch (n)
            {
                case Nav.Up: case Nav.Down: case Nav.Left: case Nav.Right: Step(n); return;
                case Nav.Back:
                    if (Place == "Settings" && focus != null && RowOf(focus.Of.B) != null)
                    {
                        Target part = Targets().FirstOrDefault(t => t.Of.B.Pinned && ListOf(t.Of.B) == "Sections" && t.Of.B.Slot + Offset("Sections") == Section);
                        if (part != null) { World.Now.Sound("Back"); focus = part; Mark(); return; }
                    }
                    World.Now.Sound("Back"); if (Place == "Game page" && T.Pages.Any(p => p.Name == before)) Open(before);
                    else if (Exit != null) Exit();
                    return;
                case Nav.PrevTab: case Nav.NextTab:
                    Block bar = T.Frame.FirstOrDefault(b => b.Kind == "Bar" && !b.Hidden); List<string> stops = BarView.Stops(this, bar == null ? "" : bar.Text); stops.AddRange(BarView.Stops(this, "").Except(stops).ToList()); // in the order one sees in the bar, then the pages it does not name
                    int at = stops.IndexOf(Place); if (at < 0) at = stops.IndexOf(before); if (stops.Count == 0) return; World.Now.Sound("Tab");
                    Open(stops[(at + (n == Nav.NextTab ? 1 : stops.Count - 1) + stops.Count) % stops.Count]);
                    return;
                case Nav.Search: World.Now.Sound("Open"); Open("Search"); return;
                case Nav.Hub: World.Now.Sound("Open"); Open(Place == "Hub" ? "Games" : "Hub"); return;
                case Nav.Filter: World.Now.Sound("Open"); Open("Library"); return;
                case Nav.Menu: Open("Settings"); return;
                case Nav.Play: Do("Play", null); return;
                case Nav.Options: Do("Options", null); return;
                case Nav.First: Pick(0); return;
                case Nav.Last: Pick(Count - 1); return;
                case Nav.Accept:
                    if (focus == null) return;
                    if (focus.Game >= 0) { if (focus.Game == Now) { World.Now.Sound("Open"); Open("Game page"); } else Pick(focus.Game); }
                    else focus.Of.Press();
                    return;
            }
        }

        void Step(Nav n)
        {
            List<Target> all = Targets();
            if (all.Count == 0) { if (n == Nav.Left) Pick(Now - 1); else if (n == Nav.Right) Pick(Now + 1); return; }
            Target from = focus == null ? null : all.FirstOrDefault(t => t.Of == focus.Of && t.Game == focus.Game) ?? all.FirstOrDefault(t => t.Of == focus.Of);
            if (from == null) { focus = FirstFocus(); Mark(); return; }
            if (from.Of.Turnable(n)) { int d = n == Nav.Left || n == Nav.Up ? -1 : 1; if (from.Of.Step(d)) { World.Now.Sound("Move"); if (from.Game >= 0) focus = Targets().FirstOrDefault(t => t.Of == from.Of && t.Game == Now) ?? focus; Mark(); return; } }
            string list = from.Of.B.Pinned && from.Of.B.Slot >= 0 ? ListOf(from.Of.B) : ""; bool upright = n == Nav.Up || n == Nav.Down, lines = upright && (list == "Rows" || list == "Sections");
            int more = n == Nav.Right || n == Nav.Down ? 1 : -1;
            if (upright && list == "Rows") // at the last line that is seen, the ones after it come up
            {
                int edge = more > 0 ? all.Where(t => RowOf(t.Of.B) != null).Max(t => t.Of.B.Slot) : 0;
                if (from.Of.B.Slot == edge && Turn(list, more)) { World.Now.Sound("Move"); return; }
                Target line = all.FirstOrDefault(t => RowOf(t.Of.B) != null && t.Of.B.Slot == from.Of.B.Slot + more); if (line == null && more < 0 && Lying) line = all.FirstOrDefault(t => t.Of.B.Pinned && ListOf(t.Of.B) == "Sections" && t.Of.B.Slot + Offset("Sections") == Section); if (line == null && more < 0) line = Above(all, from);
                if (line != null) { World.Now.Sound("Move"); focus = line; Mark(); } return;
            }
            bool lying = (list == "Sections" || list == "Rows") && Lying;
            if (lying && upright) { Target line = more > 0 ? all.FirstOrDefault(t => RowOf(t.Of.B) != null && t.Of.B.Slot == 0) : Above(all, from); if (line != null) { World.Now.Sound("Move"); focus = line; Mark(); } return; }
            if (lying && list == "Rows") return;
            bool sheet = !lying && !upright && list == "Sections" && all.Any(t => t.Of.B.Pinned && ListOf(t.Of.B) == "Sections" && Math.Abs(t.Box.Y - from.Box.Y) < 20 && Math.Abs(t.Box.X - from.Box.X) > 20); // the parts stand in rows and columns

            Point a = Mid(from.Box); Target best = null; double least = double.MaxValue;
            foreach (Target t in all)
            {
                bool same = list != "" && t.Of.B.Pinned && t.Of.B.Slot >= 0 && ListOf(t.Of.B) == list;
                if (t == from || (lines && !same) || (!upright && same && list == "Sections" && !lying && !(sheet && Math.Abs(t.Box.Y - from.Box.Y) < 20)) || (lying && !same)) continue;
                Point b = Mid(t.Box);
                double ahead, aside;
                if (n == Nav.Left || n == Nav.Right) { ahead = n == Nav.Right ? b.X - a.X : a.X - b.X; aside = Apart(from.Box.Top, from.Box.Bottom, t.Box.Top, t.Box.Bottom); if (aside > 0) aside += 90; }
                else { ahead = n == Nav.Down ? b.Y - a.Y : a.Y - b.Y; aside = Apart(from.Box.Left, from.Box.Right, t.Box.Left, t.Box.Right) + Math.Abs(a.X - b.X) * 0.05; }
                if (ahead < 8) continue;
                if (!upright && Math.Min(from.Box.Right, t.Box.Right) - Math.Max(from.Box.Left, t.Box.Left) > Math.Min(from.Box.Width, t.Box.Width) * .6) continue; // above or below, not beside
                bool beside = upright && Math.Min(from.Box.Bottom, t.Box.Bottom) - Math.Max(from.Box.Top, t.Box.Top) > Math.Min(from.Box.Height, t.Box.Height) * .6;
                if (beside && same) continue;
                double cost = ahead + aside * 3 + (beside ? 3000 : 0);
                if (list == "Rows" && n == Nav.Left && t.Of.B.Pinned && ListOf(t.Of.B) == "Sections") cost = t.Of.B.Slot + Offset("Sections") == Section ? 0 : cost + 9000; // back to the part these lines belong to
                if (list == "Sections" && n == Nav.Right && RowOf(t.Of.B) != null) cost = t.Of.B.Slot + (sheet ? 5000 : 0); // the first line, after the parts beside
                if (cost < least) { least = cost; best = t; }
            }
            if (best == null && list == "Sections" && n == Nav.Up) best = Above(all, from);
            if (best != null && list != "Sections" && best.Of.B.Pinned && ListOf(best.Of.B) == "Sections") best = all.FirstOrDefault(t => t.Of.B.Pinned && ListOf(t.Of.B) == "Sections" && t.Of.B.Slot + Offset("Sections") == Section) ?? best; // the open part stays the open one
            if (best != null && more < 0 && list != "" && list != "Sections" && list != "Rows" && Offset(list) > 0 && !(best.Of.B.Pinned && ListOf(best.Of.B) == list) && Turn(list, -1)) { World.Now.Sound("Move"); return; } // first back to the ones before, then to what lies beside the list
            if (best == null) { if (list != "" && (!upright || Current.Blocks.Any(b => b.Pinned && b.Kind == from.Of.B.Kind && ListOf(b) == list && Apart(b.Y, b.Y + b.H, from.Box.Top, from.Box.Bottom) > 0)) && Turn(list, more)) World.Now.Sound("Move"); return; }
            World.Now.Sound(best.Of.B.Pinned && ListOf(best.Of.B) == "Sections" && best.Of.B.Slot + Offset("Sections") != Section ? "Section" : "Move"); focus = best;
            if (best.Of.B.Pinned && ListOf(best.Of.B) == "Sections") GoSection(best.Of.B.Slot + Offset("Sections"));
            if (best.Game >= 0) Pick(best.Game);
            Mark();
        }
        /// <summary>A button over the lines of the settings, like the one that goes back.</summary>
        static Target Above(List<Target> all, Target from) { return all.Where(t => !t.Of.B.Pinned && t.Of.B.Kind == "Button" && t.Box.Bottom <= from.Box.Top + 2).OrderBy(t => Math.Abs(Mid(t.Box).X - Mid(from.Box).X)).FirstOrDefault(); }
        static double Apart(double a0, double a1, double b0, double b1) { return Math.Max(0, Math.Max(b0 - a1, a0 - b1)); }
        static Point Mid(Rect r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }

        public void Do(string go, View by)
        {
            if (!Live || go == "") return;
            if (go == "Play" || go == "Options") { Game g = Aimed; if (g != null) World.Now.Do(this, go, g); }
            else if (go == "Back") Press(Nav.Back);
            else if (go == "Like") { Game g = Chosen; if (g == null) return; World.Now.Do(this, go, g); foreach (View v in shown) if (v.B.Go == "Like") v.Changed(0); }
            else { World.Now.Sound("Open"); Open(go); }
        }

        /// <summary>What Play and Options are about: the thing with the focus, or the chosen game.</summary>
        public Game Aimed { get { if (focus != null && focus.Of.B.Kind == "Games" && focus.Of.B.From != "") { string f = focus.Of.B.From; List<Game> all = World.Now.List(f); return (f == "Apps" || f == "Played") && Aim(f) < all.Count ? all[Aim(f)] : null; } if (focus != null && focus.Item) { string l = ListOf(focus.Of.B); return l == "Apps" || l == "Played" || l == "Games" ? ItemOf(focus.Of.B) : null; } return Place == "Settings" || Place == "Store" || Place == "Hub" || Place == "Apps" ? null : Chosen; } }

        public void Say(string text)
        {
            notes.Children.Clear();
            Border b = new Border { Background = T.Paint("Text"), CornerRadius = new CornerRadius(Math.Min(T.Corner, 28)), Padding = new Thickness(34, 14, 34, 16), Child = new TextBlock { Text = text, FontSize = 25, FontFamily = new FontFamily(T.BodyFont), Foreground = T.Paint("Back") } };
            b.Measure(new Size(1600, 200)); SetLeft(b, (Theme.Wide - b.DesiredSize.Width) / 2); SetTop(b, 900);
            notes.Children.Add(b);
            A.To(b, OpacityProperty, 1, 220, 0, delegate { A.To(b, OpacityProperty, 0, 500, 1500, delegate { notes.Children.Remove(b); }); }, 0);
        }

        /// <summary>A still picture of a page. Used for the small pages, the theme cards and the exported pictures.</summary>
        public static System.Windows.Media.Imaging.BitmapSource Photo(Theme t, string place, double width, int game = 0)
        {
            bool was = Pics.AtOnce; Pics.AtOnce = true;
            try
            {
                Player p = new Player { Now = game }; if (place == "Settings") p.Section = 1;
                p.Load(t, place);
                double k = width / Theme.Wide;
                Grid g = new Grid { Width = width, Height = Theme.High * k };
                g.Children.Add(new Viewbox { Child = p });
                g.Measure(new Size(width, g.Height)); g.Arrange(new Rect(0, 0, width, g.Height)); g.UpdateLayout();
                System.Windows.Media.Imaging.RenderTargetBitmap b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)width, (int)Math.Round(Theme.High * k), 96, 96, PixelFormats.Pbgra32);
                b.Render(g); b.Freeze();
                return b;
            }
            finally { Pics.AtOnce = was; }
        }
    }
}
