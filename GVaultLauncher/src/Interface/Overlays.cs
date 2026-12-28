using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GVault
{
    public class Hint
    {
        public Nav Key;
        public string Text;
        public Hint(Nav k, string t) { Key = k; Text = t; }
    }

    /// <summary>Anything that fills the window and receives navigation: screens and the panels over them.</summary>
    public abstract class View : Grid
    {
        protected readonly Shell S;
        protected View(Shell s) { S = s; }
        public abstract void OnNav(Nav n);
        public virtual void Shown() { }
        public virtual void Refresh() { }
        public virtual void Tick() { }
        /// <summary>In the Sky theme: the page says itself what is painted on the sky. See Shell.Focus.</summary>
        public virtual bool Paints { get { return false; } }
        /// <summary>Nothing on the page may move or change: it is fading.</summary>
        public virtual void Hold(bool on) { }
        /// <summary>The background used when no game is selected.</summary>
        public virtual Scene Scene { get { return Scene.Streaks; } }
        /// <summary>Above zero: button hints sit in the middle, this far up. Otherwise bottom right.</summary>
        public virtual double HintsFromBottom { get { return 0; } }
        public virtual void OnWheel(int direction) { OnNav(direction > 0 ? Nav.Up : Nav.Down); }
        /// <summary>Return true if the typed text was used. "\b" is backspace.</summary>
        public virtual bool OnText(string s) { return false; }
        /// <summary>Shown before the launcher itself: the keys that go to other pages do nothing yet.</summary>
        public virtual bool Alone { get { return false; } }
        public virtual bool TextMode { get { return false; } }
        /// <summary>False if left and right stay as they are in a right-to-left language.</summary>
        public virtual bool Mirrored { get { return true; } }
        public virtual Hint[] Hints { get { return new Hint[0]; } }
    }

    public class MenuItemDef
    {
        public string Icon, Text, Value, Under; // Under: a small second line, or null
        public Action Run;
        /// <summary>A colour in place of the icon.</summary>
        public Color? Dot;
        public MenuItemDef(string icon, string text, Action run) { Icon = icon; Text = text; Run = run; }
    }

    /// <summary>Menu that slides in from the right.</summary>
    public class Sheet : View
    {
        readonly List<MenuItemDef> items;
        readonly List<Border> rows = new List<Border>();
        readonly ScrollViewer scroll;
        readonly TranslateTransform slide = new TranslateTransform(620, 0);
        readonly bool calm, dusk, tiled; // in the Horizon theme; in Tiles
        static readonly Brush Night = Falling();

        /// <summary>The evening falls over the side where the menu is. It has no edge.</summary>
        static Brush Falling()
        {
            GradientStopCollection g = new GradientStopCollection();
            for (int i = 0; i <= 10; i++) { double t = i / 10.0; g.Add(new GradientStop(Color.FromArgb((byte)(56 + 197 * t * t * (3 - 2 * t)), 11, 12, 16), 0.28 + 0.46 * t)); }
            LinearGradientBrush b = new LinearGradientBrush(g, new Point(0, 0), new Point(1, 0));
            b.Freeze();
            return b;
        }
        int index;

        /// <param name="at">The row that is chosen at first.</param>
        public Sheet(Shell s, string title, string subtitle, List<MenuItemDef> list, int at = 0) : base(s)
        {
            items = list;
            calm = s.Calm;
            dusk = s.Horizon || calm; // the same words without a box, but with the line of the water under the chosen one
            tiled = s.Tiled;
            Background = dusk ? Night : Ui.Veil;
            Ui.OnClick(this, () => S.CloseModal(this));

            StackPanel body = new StackPanel();
            for (int i = 0; i < items.Count; i++)
            {
                int n = i;
                MenuItemDef d = items[i];
                Grid g = new Grid();
                TextBlock icon = Ui.Icon(d.Icon, 24, Ui.White);
                icon.HorizontalAlignment = HorizontalAlignment.Left;
                if (d.Dot != null) icon.Inlines.Add(new System.Windows.Documents.InlineUIContainer(new System.Windows.Shapes.Ellipse { Width = 26, Height = 26, Fill = Ui.Solid(255, d.Dot.Value.R, d.Dot.Value.G, d.Dot.Value.B), Stroke = Ui.Solid(90, 128, 128, 128), StrokeThickness = 1 }));
                TextBlock text = Ui.Text(d.Text, 25, Ui.White, Ui.Normal);
                text.Margin = new Thickness(50, -3, 0, 0);
                TextBlock value = Ui.Text(d.Value, 21, Ui.Soft, Ui.Normal);
                value.HorizontalAlignment = HorizontalAlignment.Right;
                value.MaxWidth = 230;
                g.Children.Add(icon);
                g.Children.Add(text);
                g.Children.Add(value);
                Border b = new Border { Child = g, Height = 64, Padding = new Thickness(24, 0, 24, 0), Margin = new Thickness(0, 0, 0, 4), CornerRadius = new CornerRadius(14), Background = Ui.Clear, Cursor = System.Windows.Input.Cursors.Hand };
                b.MouseEnter += delegate { if (Shell.MouseMoved) Select(n, false); };
                Ui.OnClick(b, () => { Select(n, false); Run(); });
                if (d.Under != null)
                {
                    text.Margin = new Thickness(50, -3, d.Value == null ? 0 : 84, 0);
                    text.Inlines.Clear();
                    text.Inlines.Add(new System.Windows.Documents.Run(Lang.Name(d.Text)) { FontSize = 21 });
                    text.Inlines.Add(new System.Windows.Documents.LineBreak());
                    text.Inlines.Add(new System.Windows.Documents.Run(d.Under) { FontSize = 16 });
                    b.Height = 78;
                }
                if (dusk)
                {
                    if (d.Under == null) b.Height = 58;
                    b.CornerRadius = new CornerRadius(0);
                    b.Margin = new Thickness(0);
                    b.Padding = new Thickness(44, 0, 24, 0); // room for the sun
                    text.FontSize = 26;
                    text.Margin = new Thickness(56, -3, d.Under == null || d.Value == null ? 0 : 84, 0);
                    SunDot sun = new SunDot(5) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-22, 0, 0, 0), Opacity = 0 };
                    g.Children.Add(calm ? (UIElement)new System.Windows.Shapes.Rectangle { Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = Ui.Ring, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3), Opacity = 0 } : sun);
                }
                rows.Add(b);
                body.Children.Add(b);
            }

            TextBlock head = Ui.Text(title, 36, Ui.White, Ui.Semi);
            TextBlock sub = Ui.Text(subtitle, 20, Ui.Dim, Ui.Normal);
            head.Margin = new Thickness(24, 0, 0, 0);
            sub.Margin = new Thickness(24, 4, 0, 26);
            if (string.IsNullOrEmpty(subtitle)) sub.FontSize = 1;
            StackPanel top = new StackPanel();
            top.Children.Add(head);
            top.Children.Add(sub);
            scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
            DockPanel dock = new DockPanel { Margin = new Thickness(30, 70, 30, 90) };
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);
            dock.Children.Add(scroll);
            Border panel = new Border { Width = 600, HorizontalAlignment = HorizontalAlignment.Right, Background = Ui.Plate, BorderBrush = Ui.Rim, BorderThickness = new Thickness(2, 0, 0, 0), Child = dock, RenderTransform = slide };
            if (tiled)
            {
                // One more tile, free of the edges.
                panel.Width = 560;
                panel.Margin = new Thickness(0, 34, 34, 34);
                panel.CornerRadius = new CornerRadius(32);
                panel.BorderThickness = new Thickness(1.2);
                panel.BorderBrush = Ui.Line;
                dock.Margin = new Thickness(24, 36, 24, 30);
                head.FontWeight = FontWeights.Bold;
                head.TextWrapping = TextWrapping.Wrap;
                head.MaxHeight = 92;
            }
            if (dusk)
            {
                // No box: a title, a fine line, and words. All of it stands in the middle of the height.
                panel.Background = Ui.Clear;
                panel.BorderThickness = new Thickness(0);
                panel.Width = 640;
                dock.Margin = new Thickness(30, 96, 72, 96);
                dock.VerticalAlignment = VerticalAlignment.Center;
                head.FontSize = 46;
                head.TextWrapping = TextWrapping.Wrap;
                head.MaxHeight = 116;
                head.Margin = new Thickness(44, 0, 0, 0);
                sub.Margin = new Thickness(44, 2, 0, 0);
                top.Children.Add(new Border { Height = 1.5, Background = Eve.Thin, Margin = new Thickness(44, 22, 24, 18) });
                slide.X = 70;
            }
            Ui.OnClick(panel, () => { });
            Children.Add(panel);
            Panel1 = panel;
            Inside = dock;
            Head = head;
            Select(at, false);
        }

        /// <summary>For a list with a look of its own, see ThemeList: its parts, and what shows the chosen row instead of Mark.</summary>
        internal readonly Border Panel1;
        internal readonly DockPanel Inside;
        internal readonly TextBlock Head;
        internal List<Border> Rows { get { return rows; } }
        internal Action<int, bool> Marks;

        /// <summary>For the self-test.</summary>
        internal List<MenuItemDef> Items { get { return items; } }
        internal int At { get { return index; } }

        public override void Shown() { Ui.To(slide, TranslateTransform.XProperty, 0, 240); }

        void Select(int i, bool sound)
        {
            if (items.Count == 0) return;
            i = Math.Max(0, Math.Min(items.Count - 1, i));
            if (sound && i != index) S.Audio.Play(Sfx.Move);
            Mark(false);
            index = i;
            Mark(true);
            if (sound) rows[index].BringIntoView();
        }

        /// <summary>The chosen row.</summary>
        void Mark(bool on)
        {
            if (Marks != null) { Marks(index, on); return; }
            if (dusk)
            {
                Grid row = (Grid)rows[index].Child;
                for (int k = 0; k < 3; k++) { TextBlock t = (TextBlock)row.Children[k]; t.Foreground = on ? calm ? Ui.Ring : Ui.White : k == 2 ? Ui.Soft : Eve.Quiet; if (k == 1) t.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; }
                Ui.To(row.Children[3], OpacityProperty, on ? 1 : 0, 140);
                return;
            }
            bool plate = on && tiled;
            rows[index].Background = !on ? Ui.Clear : tiled ? Ui.White : Ui.PanelStrong;
            UIElementCollection words = ((Grid)rows[index].Child).Children;
            for (int k = 0; k < words.Count; k++) ((TextBlock)words[k]).Foreground = plate ? Ui.Dark : k == 2 ? Ui.Soft : Ui.White;
        }

        void Run()
        {
            MenuItemDef d = items[index];
            S.Audio.Play(Sfx.Select);
            S.CloseModal(this);
            if (d.Run != null) d.Run();
        }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Up) Select(index - 1, true);
            else if (n == Nav.Down) Select(index + 1, true);
            else if (n == Nav.First) Select(0, true);
            else if (n == Nav.Last) Select(items.Count - 1, true);
            else if (n == Nav.Accept) Run();
            else if (n == Nav.Back || n == Nav.Options || n == Nav.Menu) { S.Audio.Play(Sfx.Back); S.CloseModal(this); }
        }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, Lang.T("Select")), new Hint(Nav.Back, Lang.T("Close")) }; } }
    }

    /// <summary>A question with buttons. The last button is the safe one and what Back does.</summary>
    public class Ask : View
    {
        readonly List<Pill> buttons = new List<Pill>();
        int index;

        public Ask(Shell s, string title, string text, string yes, Action onYes, string no) : base(s)
        {
            Background = Ui.Airy ? (Brush)Ui.Veil : Ui.Solid(170, 0, 0, 0);
            StackPanel p = new StackPanel { Width = 760 };
            TextBlock h = Ui.Text(title, 38, Ui.White, Ui.Semi);
            h.TextWrapping = TextWrapping.Wrap;
            TextBlock t = Ui.Text(text, 24, Ui.Soft, Ui.Normal);
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(0, 16, 0, 40);
            p.Children.Add(h);
            p.Children.Add(t);
            StackPanel r = Ui.Row();
            if (yes != null) Add(r, yes, () => { S.CloseModal(this); onYes(); });
            Add(r, no, () => S.CloseModal(this));
            p.Children.Add(r);
            Children.Add(new Border { Child = p, Background = Ui.Plate, BorderBrush = Ui.Rim, BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(28), Padding = new Thickness(56, 48, 56, 48), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            index = buttons.Count - 1;
            Paint();
        }

        void Add(StackPanel r, string caption, Action a)
        {
            int n = buttons.Count;
            Pill b = new Pill(null, caption, () => { S.Audio.Play(Sfx.Select); a(); });
            b.Margin = new Thickness(0, 0, 18, 0);
            b.Hover = () => { index = n; Paint(); };
            buttons.Add(b);
            r.Children.Add(b);
        }

        void Paint() { for (int i = 0; i < buttons.Count; i++) buttons[i].HasFocus = i == index; }

        public override void OnNav(Nav n)
        {
            int was = index;
            if (n == Nav.Left) index = Math.Max(0, index - 1);
            else if (n == Nav.Right) index = Math.Min(buttons.Count - 1, index + 1);
            else if (n == Nav.Accept) buttons[index].Click();
            else if (n == Nav.Back) { S.Audio.Play(Sfx.Back); S.CloseModal(this); }
            if (was != index) { S.Audio.Play(Sfx.Move); Paint(); }
        }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, Lang.T("Select")), new Hint(Nav.Back, Lang.T("Cancel")) }; } }
    }

    /// <summary>Text entry that works from a keyboard or, key by key, from a controller.</summary>
    public class TextPrompt : View
    {
        static readonly string[] Latin = { "1234567890", "qwertyuiop", "asdfghjkl-", "zxcvbnm.,'" };
        // As on an Arabic keyboard, with the letters that need Shift there in the free places.
        static readonly string[] Arabic = { "1234567890-.", "\u0636\u0635\u062B\u0642\u0641\u063A\u0639\u0647\u062E\u062D\u062C\u062F", "\u0634\u0633\u064A\u0628\u0644\u0627\u062A\u0646\u0645\u0643\u0637\u0622", "\u0626\u0621\u0624\u0631\u0649\u0629\u0648\u0632\u0638\u0630\u0623\u0625" };
        string[] Keys = Latin;
        readonly StackPanel board = Ui.Unmirrored(new StackPanel());
        readonly List<List<Pill>> grid = new List<List<Pill>>();
        readonly TextBlock shown;
        readonly Action<string> done, live;
        string text;
        int row = 1, col;
        bool upper;

        public TextPrompt(Shell s, string title, string initial, Action<string> onDone, Action<string> onChange) : base(s)
        {
            text = initial ?? "";
            done = onDone;
            live = onChange;
            Background = Ui.Airy ? (onChange == null ? (Brush)Ui.Veil : Ui.Clear) : Ui.Solid((byte)(onChange == null ? 150 : 40), 0, 0, 0);
            StackPanel p = new StackPanel();
            Ui.Unmirrored(p); // a keyboard has the same shape everywhere
            TextBlock head = Ui.Text(title, 24, Ui.Soft, Ui.Normal);
            if (Lang.Rtl) { head.FlowDirection = FlowDirection.RightToLeft; Ui.At(head, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 14, 0); }
            p.Children.Add(head);
            shown = Ui.Text("", 32, Ui.White, Ui.Normal);
            shown.TextTrimming = TextTrimming.None;
            shown.HorizontalAlignment = HorizontalAlignment.Left;
            p.Children.Add(new Border { Child = shown, ClipToBounds = true, Height = 70, Width = 930, Background = Ui.Panel, CornerRadius = new CornerRadius(14), Padding = new Thickness(22, 0, 22, 4), Margin = new Thickness(0, 12, 0, 18), HorizontalAlignment = HorizontalAlignment.Left });
            p.Children.Add(board);
            Build(Lang.Rtl && text.Any(Lang.IsArabic));
            Children.Add(new Border { Child = p, Background = Ui.Plate, BorderBrush = Ui.Rim, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(28), Padding = new Thickness(40, 30, 30, 26), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 96) });
            Changed();
        }

        /// <summary>Puts up the letters of one script. With Arabic on, a key switches between the two.</summary>
        void Build(bool arabic)
        {
            Keys = arabic ? Arabic : Latin;
            grid.Clear();
            board.Children.Clear();
            for (int r = 0; r < Keys.Length; r++)
            {
                List<Pill> line = new List<Pill>();
                foreach (char c in Keys[r])
                {
                    char k = c;
                    line.Add(Key(k.ToString(), arabic ? 68.3 : 84, () => Type(upper ? char.ToUpperInvariant(k).ToString() : k.ToString())));
                }
                AddLine(board, line);
            }
            List<Pill> last = new List<Pill>();
            if (Lang.Rtl) last.Add(Key(arabic ? "ABC" : "\u0623 \u0628 \u062A", 110, Script));
            last.Add(Key(Lang.T("Shift"), Lang.Rtl ? 120 : 146, () => { upper = !upper; Paint(); }));
            last.Add(Key(Lang.T("Space"), Lang.Rtl ? 226 : 330, () => Type(" ")));
            last.Add(Key(Lang.T("Delete"), Lang.Rtl ? 150 : 160, () => Type("\b")));
            last.Add(Key(Lang.T("Clear"), Lang.Rtl ? 134 : 124, () => { text = ""; Changed(); }));
            last.Add(Key(Lang.T("Done"), Lang.Rtl ? 140 : 134, Finish));
            AddLine(board, last);
            col = Math.Min(col, grid[row].Count - 1);
            Paint();
        }

        void Script() { S.Audio.Play(Sfx.Tab); Build(Keys == Latin); }

        Pill Key(string caption, double width, Action a)
        {
            Pill p = new Pill(null, caption, a);
            p.Padding = new Thickness(0);
            p.Width = width;
            p.Height = 62;
            p.CornerRadius = new CornerRadius(12);
            p.Margin = new Thickness(0, 0, 10, 10);
            return p;
        }

        void AddLine(StackPanel p, List<Pill> line)
        {
            int r = grid.Count;
            StackPanel s = Ui.Row(line.ToArray());
            for (int i = 0; i < line.Count; i++) { int c = i; line[i].Hover = () => { row = r; col = c; Paint(); }; }
            grid.Add(line);
            p.Children.Add(s);
        }

        void Paint()
        {
            for (int r = 0; r < grid.Count; r++)
                for (int c = 0; c < grid[r].Count; c++)
                {
                    grid[r][c].HasFocus = r == row && c == col;
                    if (r < Keys.Length) grid[r][c].Caption = upper ? Keys[r][c].ToString().ToUpperInvariant() : Keys[r][c].ToString();
                }
        }

        void Type(string s)
        {
            if (s == "\0") text = ""; // Ctrl + Backspace
            else if (s == "\b") { if (text.Length > 0) text = text.Substring(0, text.Length - 1); }
            else text = (text + s).Length > 300 ? (text + s).Substring(0, 300) : text + s;
            S.Audio.Play(Sfx.Move);
            Changed();
        }

        void Changed()
        {
            // Arabic text grows to the left, so it is written from the right edge of the box.
            bool left = text.Any(Lang.IsArabic);
            shown.FlowDirection = left ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            shown.HorizontalAlignment = left ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            shown.Text = text + "|";
            shown.Margin = new Thickness(0);
            shown.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double over = Math.Min(0, 880 - shown.DesiredSize.Width);
            shown.Margin = new Thickness(left ? 0 : over, 0, left ? over : 0, 0);
            if (live != null) live(text);
        }

        void Finish()
        {
            S.Audio.Play(Sfx.Select);
            S.CloseModal(this);
            if (done != null) done(text.Trim());
        }

        public override bool TextMode { get { return true; } }
        public override bool Mirrored { get { return false; } }
        public override bool OnText(string s) { Type(s); return true; }
        public override void OnWheel(int d) { }

        public override void OnNav(Nav n)
        {
            int r = row, c = col;
            if (n == Nav.Up || n == Nav.Down)
            {
                r = Math.Max(0, Math.Min(grid.Count - 1, row + (n == Nav.Up ? -1 : 1)));
                if (r != row) c = (int)Math.Round((double)col / Math.Max(1, grid[row].Count - 1) * (grid[r].Count - 1));
            }
            else if (n == Nav.Left) c--;
            else if (n == Nav.Right) c++;
            else if (n == Nav.Accept) { if (!S.UsingPad) Finish(); else grid[row][col].Click(); return; }
            else if (!S.UsingPad && n != Nav.Back) return; // the rest are controller shortcuts
            else if (n == Nav.Play) { Type("\b"); return; }
            else if (n == Nav.Options) { Type(" "); return; }
            else if (n == Nav.Menu) { Finish(); return; }
            else if (n == Nav.PrevTab || n == Nav.NextTab) { if (Lang.Rtl) Script(); return; }
            else if (n == Nav.Back) { S.Audio.Play(Sfx.Back); S.CloseModal(this); return; }
            c = (c + grid[r].Count) % grid[r].Count;
            if (r == row && c == col) return;
            row = r;
            col = c;
            S.Audio.Play(Sfx.Move);
            Paint();
        }

        public override Hint[] Hints
        {
            get
            {
                if (!S.UsingPad) return new[] { new Hint(Nav.Accept, Lang.T("Done")), new Hint(Nav.Back, Lang.T("Close")) };
                return new[] { new Hint(Nav.Accept, Lang.T("Type")), new Hint(Nav.Play, Lang.T("Delete")), new Hint(Nav.Options, Lang.T("Space")), new Hint(Nav.Menu, Lang.T("Done")), new Hint(Nav.Back, Lang.T("Close")) }.Concat(Lang.Rtl ? new[] { new Hint(Nav.NextTab, Lang.T("Letters")) } : new Hint[0]).ToArray();
            }
        }
    }

    /// <summary>Shown between pressing Play and the game's window appearing.</summary>
    public class Starting : View
    {
        public Starting(Shell s, Game g) : base(s)
        {
            // Dark where something of the page lies right behind the card and the name.
            Background = s.Airy ? Ui.Solid(238, 236, 242, 246) : !s.Evened ? Ui.Solid(224, 0, 0, 0) : (Brush)Ui.Fog;
            StackPanel p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Card c = new Card(26) { Width = 270, Height = 405, HorizontalAlignment = HorizontalAlignment.Center };
            c.ShowGame(g, 540, null);
            p.Children.Add(c);
            TextBlock t = Ui.Text(g.Title, 44, Ui.White, Ui.Light);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 36, 0, 22);
            p.Children.Add(t);
            StackPanel dots = Ui.Row();
            dots.HorizontalAlignment = HorizontalAlignment.Center;
            for (int i = 0; i < 3; i++)
            {
                System.Windows.Shapes.Ellipse e = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Margin = new Thickness(8), Fill = Ui.White, Opacity = 0.2 };
                dots.Children.Add(e);
                Ui.After(1 + i * 180, () => Ui.Loop(e, OpacityProperty, 0.15, 1, 0.6));
            }
            p.Children.Add(dots);
            Children.Add(p);
        }

        public override void OnNav(Nav n) { if (n == Nav.Back) { S.Audio.Play(Sfx.Back); S.CloseModal(this); } }
        public override Hint[] Hints { get { return new[] { new Hint(Nav.Back, Lang.T("Keep browsing")) }; } }
    }
}
