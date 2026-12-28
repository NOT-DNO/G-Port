using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

// The Still water theme: every page has a shore, things stand at it, and the water under them shows them once more.
// The picture of the game and its reflection are painted by Evening. See Water.hlsl for the ripples.
namespace GVault
{
    /// <summary>The ripples, drawn by the graphics card.</summary>
    class Ripple : ShaderEffect
    {
        static readonly byte[] code = Code();
        static byte[] Code() { using (System.IO.Stream s = typeof(Ripple).Assembly.GetManifestResourceStream("Water.ps")) using (System.IO.MemoryStream m = new System.IO.MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }

        static DependencyProperty Number(string name, int n) { return DependencyProperty.Register(name, typeof(double), typeof(Ripple), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(n))); }
        static readonly DependencyProperty AboveProperty = RegisterPixelShaderSamplerProperty("Above", typeof(Ripple), 0, SamplingMode.Bilinear);
        public static readonly DependencyProperty TimeProperty = Number("Time", 0), WideProperty = Number("Wide", 1), HighProperty = Number("High", 2), SwingProperty = Number("Swing", 3), StrongProperty = Number("Strong", 4);

        public Ripple(double strong, double swing)
        {
            // One of its own: a shared one would hold on to every water there ever was, and so to its whole page.
            PixelShader mine = new PixelShader { ShaderRenderMode = ShaderRenderMode.HardwareOnly };
            using (System.IO.MemoryStream m = new System.IO.MemoryStream(code)) mine.SetStreamSource(m);
            PixelShader = mine;
            foreach (DependencyProperty p in new[] { AboveProperty, TimeProperty, WideProperty, HighProperty, SwingProperty, StrongProperty }) UpdateShaderValue(p);
            SetValue(StrongProperty, strong);
            SetValue(SwingProperty, swing);
        }
    }

    /// <summary>A piece of water under a shore. It is painted small and enlarged: it is soft anyway, and so it costs little.</summary>
    class Water : Grid
    {
        const double Round = 48; // seconds
        static readonly List<Water> seen = new List<Water>();
        static bool moves;
        /// <summary>The water moves, or it is a still mirror.</summary>
        public static bool Moves { get { return moves; } set { if (value == moves) return; moves = value; foreach (Water w in seen) w.Flow(); } }

        readonly Rectangle sheet = new Rectangle();
        readonly VisualBrush above;
        readonly Ripple ripple;
        bool flows;

        /// <param name="what">What stands at the shore. It starts at the corner of the page, and is not moved itself.</param>
        public Water(Visual what, double strong, double swing)
        {
            IsHitTestVisible = false;
            above = new VisualBrush(what) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
            sheet.Fill = above;
            if (Living.Works) { sheet.Effect = ripple = new Ripple(strong, swing); CacheMode = new BitmapCache(0.6); }
            else
            {
                // Without the ripples: a plain mirror.
                sheet.RenderTransformOrigin = new Point(0.5, 0.5);
                sheet.RenderTransform = new ScaleTransform(1, -1);
                sheet.OpacityMask = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb((byte)(255 * Math.Min(1, strong)), 0, 0, 0), 90);
            }
            Children.Add(sheet);
            IsVisibleChanged += delegate { if (IsVisible) { if (!seen.Contains(this)) seen.Add(this); } else seen.Remove(this); Flow(); };
        }

        /// <summary>Where the shore is, and how far the water reaches from there.</summary>
        public void Lay(double wide, double line, double length)
        {
            Width = sheet.Width = wide;
            Height = sheet.Height = length;
            above.Viewbox = new Rect(0, line - length, wide, length);
            if (ripple == null) return;
            ripple.SetValue(Ripple.WideProperty, wide);
            ripple.SetValue(Ripple.HighProperty, length);
        }

        void Flow()
        {
            bool yes = moves && IsVisible && ripple != null;
            if (yes == flows) return;
            flows = yes;
            if (!yes) { ripple.BeginAnimation(Ripple.TimeProperty, null); return; }
            DoubleAnimation a = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(Round)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(a, 30);
            ripple.BeginAnimation(Ripple.TimeProperty, a);
        }

        /// <summary>For the self-test.</summary>
        public bool Flows { get { return flows; } }
        public static int Seen { get { return seen.Count; } }
    }

    /// <summary>What the theme is painted with. What is gold here follows the chosen colour.</summary>
    static class Shoreline
    {
        public static readonly Color Night = Color.FromRgb(5, 7, 10);
        public static readonly Brush Fine = Ui.Solid(110, 255, 250, 240), Lit = Ui.Solid(235, 255, 250, 240), Track = Ui.Solid(60, 255, 250, 240), Key = Ui.Solid(44, 255, 250, 240), KeyLit = Ui.Solid(84, 255, 250, 240),
            Post = Down(Color.FromRgb(214, 206, 190), Color.FromRgb(96, 92, 86)), Deep = Down(Color.FromArgb(0, 5, 7, 10), Color.FromArgb(130, 5, 7, 10));
        /// <summary>Light that comes up from the line, under the pointer.</summary>
        static readonly Brush Rise = Down(Color.FromArgb(0, 255, 250, 240), Color.FromArgb(62, 255, 250, 240));
        public static readonly LinearGradientBrush Glow = new LinearGradientBrush(Colors.White, Colors.White, 90);

        public static Brush Down(Color a, Color b) { LinearGradientBrush x = new LinearGradientBrush(a, b, 90); x.Freeze(); return x; }
        public static Brush Across(params object[] s)
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i < s.Length; i += 2) b.GradientStops.Add(new GradientStop(Color.FromArgb(Convert.ToByte(s[i]), 5, 7, 10), Convert.ToDouble(s[i + 1])));
            b.Freeze();
            return b;
        }

        /// <summary>The line where the water begins, fading out to both sides.</summary>
        public static Rectangle Line(double wide, byte strong = 120)
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            foreach (int i in new[] { 0, 1, 2 }) b.GradientStops.Add(new GradientStop(Color.FromArgb(i == 1 ? strong : (byte)0, 255, 236, 200), i / 2.0));
            b.Freeze();
            return new Rectangle { Width = wide, Height = 1.6, Fill = b, IsHitTestVisible = false };
        }

        public static void Dye(Color c) { Glow.GradientStops[0].Color = Ui.Fade(c, 95); Glow.GradientStops[1].Color = Ui.Fade(c, 0); Two(GoldFill, c, 88, 26); Two(GoldEdge, c, 255, 130); Two(GoldFillLow, c, 34, 0); Two(GoldEdgeLow, c, 110, 0); }

        // The glass of the main buttons, and what the water shows of it. The one that matters is in the chosen colour.
        static readonly Brush Ground = Ui.Solid(120, 5, 7, 10), Pane = Down(Color.FromArgb(48, 255, 250, 240), Color.FromArgb(20, 255, 250, 240)), PaneLow = Down(Color.FromArgb(22, 255, 250, 240), Color.FromArgb(0, 255, 250, 240)),
            Side = Down(Color.FromArgb(135, 255, 250, 240), Color.FromArgb(56, 255, 250, 240)), SideLow = Down(Color.FromArgb(60, 255, 250, 240), Color.FromArgb(0, 255, 250, 240)), Light = Ui.Solid(34, 255, 250, 240);
        static readonly LinearGradientBrush GoldFill = Both(), GoldEdge = Both(), GoldFillLow = Both(), GoldEdgeLow = Both();
        static LinearGradientBrush Both() { return new LinearGradientBrush(Colors.White, Colors.White, 90); }
        static void Two(LinearGradientBrush b, Color c, byte from, byte to) { b.GradientStops[0].Color = Ui.Fade(c, from); b.GradientStops[1].Color = Ui.Fade(c, to); }

        /// <summary>A button of glass, and the start of its reflection under it.</summary>
        public static void Glass(DrawingContext d, double wide, double high, bool gold, bool over)
        {
            if (wide < 4) return;
            double thick = gold ? 2 : 1.3, h = thick / 2;
            Rect r = new Rect(h, h, wide - thick, high - thick);
            d.DrawRoundedRectangle(Ground, null, r, 12, 12);
            d.DrawRoundedRectangle(gold ? GoldFill : Pane, new Pen(gold ? GoldEdge : Side, thick), r, 12, 12);
            if (over) d.DrawRoundedRectangle(Light, null, r, 12, 12);
            const double seen = 22;
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                double y = high + 4 + h;
                c.BeginFigure(new Point(h, high + 4 + seen), true, false);
                c.LineTo(new Point(h, y + 12), true, true);
                c.ArcTo(new Point(h + 12, y), new Size(12, 12), 0, false, SweepDirection.Clockwise, true, true);
                c.LineTo(new Point(wide - h - 12, y), true, true);
                c.ArcTo(new Point(wide - h, y + 12), new Size(12, 12), 0, false, SweepDirection.Clockwise, true, true);
                c.LineTo(new Point(wide - h, high + 4 + seen), true, true);
            }
            g.Freeze();
            d.DrawGeometry(gold ? GoldFillLow : PaneLow, new Pen(gold ? GoldEdgeLow : SideLow, thick), g);
        }

        /// <summary>The line under a word. 0: fine. 1: the open one of several. 2: the one that matters, and it shines down into the water.</summary>
        public static void Draw(DrawingContext d, double wide, double y, int how, bool over, double deep = 26)
        {
            if (wide <= 0) return;
            if (how == 2) d.DrawRectangle(Glow, null, new Rect(0, y + 4, wide, deep));
            if (over) d.DrawRectangle(Rise, null, new Rect(0, y - 34, wide, 34));
            double thick = how == 2 ? 4 : how == 1 ? 3 : over ? 2.6 : 1.6;
            d.DrawRoundedRectangle(how > 0 ? Ui.Ring : over ? Lit : Fine, null, new Rect(0, y, wide, thick), thick / 2, thick / 2);
        }
    }

    /// <summary>A button of this theme. The main ones of a page are of glass; the small ones, for filters and choices, are a word with the line of the water under it.</summary>
    class Word : Border
    {
        readonly TextBlock icon, text;
        readonly bool bare, glass;
        const double Box = 62; // the glass; the rest of the height is for its reflection
        int state;
        bool over;
        public Action Run;

        /// <param name="bare">Without the line, for a word that is something to read as well.</param>
        public Word(string glyph, string caption, Action run, double size = 23, double high = 72, bool bare = false)
        {
            Run = run;
            this.bare = bare;
            glass = !bare && high == 72;
            Height = high;
            Padding = glass ? new Thickness(28, 0, 28, high - Box) : new Thickness(bare ? 0 : 6, 0, bare ? 0 : 6, high * 0.11);
            Cursor = Cursors.Hand;
            icon = Ui.Icon(glyph ?? "", Math.Round(size * 0.87), Ui.White);
            text = Eve.Bold(caption ?? "", size);
            Ui.Unmirrored(icon);
            if (glyph == null) icon.Visibility = Visibility.Collapsed;
            if (caption == null) text.Visibility = Visibility.Collapsed;
            else text.Margin = new Thickness(glyph == null ? 0 : 13, 0, 0, 3);
            if (caption == null && !glass) icon.Margin = new Thickness(10, 0, 10, 0);
            Child = Ui.Row(icon, text);
            HorizontalAlignment = HorizontalAlignment.Left;
            Ui.OnClick(this, () => { if (Run != null) Run(); });
            Ui.OnHover(this, on => { over = on; InvalidateVisual(); });
        }

        /// <summary>0: one like the others. 1: the open one. 2: the chosen one.</summary>
        public int State { get { return state; } set { if (value == state) return; state = value; icon.Foreground = text.Foreground = state > 0 ? (Brush)Ui.Ring : Ui.White; InvalidateVisual(); } }
        public string Caption { get { return text.Text; } set { text.Text = Lang.Name(value ?? ""); } }
        public string Icon { set { icon.Text = value; } }
        public double Room { set { text.MaxWidth = value; } }
        internal bool Over { get { return over; } }

        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight)); // for the mouse
            if (bare) { if (over || state > 0) d.DrawRoundedRectangle(state > 0 ? (Brush)Ui.Ring : Shoreline.Fine, null, new Rect(0, ActualHeight - 6, ActualWidth, 2.4), 1.2, 1.2); return; }
            if (glass) { Shoreline.Glass(d, ActualWidth, Box, state == 2, over); return; }
            Shoreline.Draw(d, ActualWidth, Math.Round(ActualHeight * 0.834), state, over, Math.Min(26, ActualHeight * 0.36));
        }
    }

    /// <summary>A page at the water: what stands on Bank is seen in the water under it.</summary>
    class Shore : Canvas
    {
        public readonly Canvas Bank = new Canvas { Width = 1920, Height = 1080 };
        public readonly Water Sea;
        public readonly double Edge;

        public Shore(double line, double length, double strong, double swing)
        {
            Edge = line;
            Width = 1920;
            Height = 1080;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
            Sea = new Water(Bank, strong, swing);
            Sea.Lay(1920, line, length);
            Put(Sea, 0, line);
            Children.Add(Bank);
        }

        public T Put<T>(T e, double x, double y) where T : FrameworkElement { SetLeft(e, x); SetTop(e, y); Children.Add(e); return e; }
        /// <summary>With its feet at the water.</summary>
        public T Stand<T>(T e, double x, double high) where T : FrameworkElement { SetLeft(e, x); SetTop(e, Edge - high); Bank.Children.Add(e); return e; }

        /// <summary>Words that say what something is, and under them the thing itself.</summary>
        public TextBlock Fact(string label, double x, double y, double room)
        {
            Put(Bits.Quiet(label, 18), x, y).MaxWidth = room;
            TextBlock t = Put(Eve.Bold("", 26), x, y + 25);
            t.MaxWidth = room;
            return t;
        }

        /// <summary>Middle of the text at the middle of this room.</summary>
        public TextBlock Middle(double size, bool bold, double x, double y, double room)
        {
            TextBlock t = bold ? Eve.Bold("", size) : Bits.Quiet("", size);
            t.Width = room;
            t.TextAlignment = TextAlignment.Center;
            return Put(t, x, y);
        }
    }

    /// <summary>Where one of a row stands: how far along, how large, and how much there is to see of it.</summary>
    struct Berth
    {
        public double X, Size, Seen;
        public Berth(double x, double size, double seen) { X = x; Size = size; Seen = seen; }
    }

    /// <summary>A row of things at the shore that glide to other places and sizes. Only moved and enlarged, so it is smooth.</summary>
    class Fleet
    {
        class Boat { public Func<FrameworkElement> Make; public double High; public FrameworkElement All; public ScaleTransform Size = new ScaleTransform(1, 1); public TranslateTransform Place = new TranslateTransform(); public Action Come; public bool Here, Set; public Berth At; }
        readonly List<Boat> boats = new List<Boat>();
        readonly Canvas bank;
        readonly double line;

        public Fleet(Canvas bank, double line) { this.bank = bank; this.line = line; }
        public int Count { get { return boats.Count; } }
        public FrameworkElement this[int i] { get { return boats[i].All; } }

        /// <param name="come">Called once, when it is about to be seen: its picture is not loaded before.</param>
        public void Add(FrameworkElement e, double high, Action come)
        {
            Boat b = new Boat { Come = come };
            Fill(b, e, high);
            boats.Add(b);
        }

        /// <summary>One of very many: it exists only while it is near.</summary>
        public void Add(Func<FrameworkElement> make, double high) { boats.Add(new Boat { Make = make, High = high }); }

        void Fill(Boat b, FrameworkElement e, double high)
        {
            b.All = e;
            e.RenderTransformOrigin = new Point(0, 1);
            e.RenderTransform = new TransformGroup { Children = { b.Size, b.Place } };
            // No CacheMode here: what is cached and seen in the water as well is never given back by Windows, about 5 MB with every page.
            e.Visibility = Visibility.Hidden;
            e.Opacity = 0;
            Canvas.SetTop(e, line - high);
            bank.Children.Add(e);
        }

        public void Clear() { foreach (Boat b in boats) if (b.All != null) bank.Children.Remove(b.All); boats.Clear(); }

        public void Lay(Func<int, Berth> where, bool animate)
        {
            for (int i = 0; i < boats.Count; i++)
            {
                Boat b = boats[i];
                Berth to = where(i);
                bool seen = to.Seen > 0;
                if (b.Make != null)
                {
                    if (b.All != null && !seen && !b.Here && (to.X < -2500 || to.X > 4500)) { bank.Children.Remove(b.All); b.All = null; b.Set = false; b.Size = new ScaleTransform(1, 1); b.Place = new TranslateTransform(); }
                    if (b.All == null) { if (!seen) continue; Fill(b, b.Make(), b.High); }
                }
                if (seen && b.Come != null) { Action come = b.Come; b.Come = null; come(); }
                bool slowly = animate && b.Set && (seen || b.Here);
                if (seen) b.All.Visibility = Visibility.Visible;
                b.All.IsHitTestVisible = seen;
                if (b.Set && slowly && to.X == b.At.X && to.Size == b.At.Size && to.Seen == b.At.Seen) continue;
                b.At = to;
                b.Here = seen;
                b.Set = true;
                Move(b.Place, TranslateTransform.XProperty, to.X, slowly);
                Move(b.Size, ScaleTransform.ScaleXProperty, to.Size, slowly);
                Move(b.Size, ScaleTransform.ScaleYProperty, to.Size, slowly);
                if (slowly) { Boat x = b; Ui.To(b.All, UIElement.OpacityProperty, to.Seen, 300, 0, seen ? (Action)null : () => { if (!x.Here) x.All.Visibility = Visibility.Hidden; }); }
                else { b.All.BeginAnimation(UIElement.OpacityProperty, null); b.All.Opacity = to.Seen; if (!seen) b.All.Visibility = Visibility.Hidden; }
            }
        }

        static void Move(IAnimatable e, DependencyProperty p, double to, bool slowly)
        {
            if (slowly) { Ui.To(e, p, to, 300); return; }
            e.BeginAnimation(p, null);
            ((DependencyObject)e).SetValue(p, to);
        }
    }
}
