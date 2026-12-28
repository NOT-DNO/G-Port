using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using WPath = System.Windows.Shapes.Path;

namespace GStudio
{
    public static class Shapes
    {
        public static Geometry Make(string shape, double w, double h, double corner)
        {
            w = Math.Max(1, w); h = Math.Max(1, h); if (Array.IndexOf(MoreShapes.Names, shape) >= 0) { Geometry own = MoreShapes.Make(shape, w, h, corner); if (own != null) return own; }
            double r = Math.Max(0, Math.Min(corner, Math.Min(w, h) / 2));
            if (shape == "Round") r = Math.Min(w, h) / 2; if (shape == "Glass" || shape == "Water line") shape = "Soft";
            if (shape == "Hill") // the ground: high in the middle, low at the sides
            {
                double up = corner > 0 ? Math.Min(corner, h * .9) : h * .3; StreamGeometry m = new StreamGeometry();
                using (StreamGeometryContext c = m.Open()) { c.BeginFigure(new Point(0, up), true, true); c.QuadraticBezierTo(new Point(w / 2, -up), new Point(w, up), true, true); c.PolyLineTo(new[] { new Point(w, h), new Point(0, h) }, true, true); }
                m.Freeze(); return m;
            }
            if (shape == "Round" || shape == "Soft") { Geometry g = new RectangleGeometry(new Rect(0, 0, w, h), r, r); g.Freeze(); return g; }
            StreamGeometry s = new StreamGeometry();
            using (StreamGeometryContext c = s.Open())
            {
                if (shape == "Arch") // a door or a window with a round top
                {
                    double a = w / 2, up = Math.Min(a, h); c.BeginFigure(new Point(0, h), true, true); c.LineTo(new Point(0, up), true, true); c.ArcTo(new Point(w, up), new Size(a, up), 0, false, SweepDirection.Clockwise, true, true); c.LineTo(new Point(w, h), true, true);
                    goto done;
                }
                double q = Math.Min(h / 2, w / 2);
                if (shape == "Leaf")
                {
                    double k = Math.Min(Math.Max(r, Math.Min(h * 0.42, 34)), q); Size z = new Size(k, k);
                    c.BeginFigure(new Point(k, 0), true, true); c.LineTo(new Point(w, 0), true, true); c.LineTo(new Point(w, h - k), true, true);
                    c.ArcTo(new Point(w - k, h), z, 0, false, SweepDirection.Clockwise, true, true); c.LineTo(new Point(0, h), true, true); c.LineTo(new Point(0, k), true, true);
                    c.ArcTo(new Point(k, 0), z, 0, false, SweepDirection.Clockwise, true, true);
                }
                else if (shape == "Slant")
                {
                    double k = Math.Min(h * .17, w * .45);
                    c.BeginFigure(new Point(k, 0), true, true); c.PolyLineTo(new[] { new Point(w, 0), new Point(w - k, h), new Point(0, h) }, true, true);
                }
                else if (shape == "Barrel")
                {
                    double k = Math.Min(h * .36, w * .3);
                    c.BeginFigure(new Point(k, 0), true, true); c.LineTo(new Point(w - k, 0), true, true); c.BezierTo(new Point(w + k * .33, 0), new Point(w + k * .33, h), new Point(w - k, h), true, true);
                    c.LineTo(new Point(k, h), true, true); c.BezierTo(new Point(-k * .33, h), new Point(-k * .33, 0), new Point(k, 0), true, true);
                }
                else if (shape == "Tab")
                {
                    Size z = new Size(r, r); c.BeginFigure(new Point(0, h), true, true); c.LineTo(new Point(0, r), true, true); c.ArcTo(new Point(r, 0), z, 0, false, SweepDirection.Clockwise, true, true);
                    c.LineTo(new Point(w - r, 0), true, true); c.ArcTo(new Point(w, r), z, 0, false, SweepDirection.Clockwise, true, true); c.LineTo(new Point(w, h), true, true);
                }
                else if (shape == "Flag")
                {
                    double k = Math.Min(h * 0.42, w * 0.3);
                    c.BeginFigure(new Point(0, 0), true, true);
                    c.PolyLineTo(new[] { new Point(w - k, 0), new Point(w, h / 2), new Point(w - k, h), new Point(0, h) }, true, true);
                }
                else if (shape == "Flag left")
                {
                    double k = Math.Min(h * 0.42, w * 0.3);
                    c.BeginFigure(new Point(w, 0), true, true);
                    c.PolyLineTo(new[] { new Point(k, 0), new Point(0, h / 2), new Point(k, h), new Point(w, h) }, true, true);
                }
                else if (shape == "Cut")
                {
                    double k = Math.Min(Math.Max(r, 12), q);
                    c.BeginFigure(new Point(k, 0), true, true);
                    c.PolyLineTo(new[] { new Point(w, 0), new Point(w, h - k), new Point(w - k, h), new Point(0, h), new Point(0, k) }, true, true);
                }
                else { c.BeginFigure(new Point(0, 0), true, true); c.PolyLineTo(new[] { new Point(w, 0), new Point(w, h), new Point(0, h) }, true, true); }
                done: ;
            }
            s.Freeze(); return s;
        }

        /// <summary>Fills a place with a picture so that its important point stays in view.</summary>
        public static ImageBrush Crop(BitmapSource s, double w, double h, double fx, double fy, double zoom)
        {
            double iw = s.PixelWidth, ih = s.PixelHeight, k = Math.Max(w / iw, h / ih) * zoom / 100;
            double vw = Math.Min(1, w / k / iw), vh = Math.Min(1, h / k / ih);
            double x = Math.Max(0, Math.Min(1 - vw, fx / 100 - vw / 2)), y = Math.Max(0, Math.Min(1 - vh, fy / 100 - vh / 2));
            ImageBrush b = new ImageBrush(s) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect(x, y, vw, vh) };
            if (World.Now.Rtl) b.RelativeTransform = new ScaleTransform(-1, 1, .5, .5); // the page is mirrored, a picture never is
            return b;
        }

        public static Brush Edge(double from, double to, bool upright)
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = upright ? new Point(0, 1) : new Point(1, 0) };
            const int n = 8; // a soft curve, a straight one shows its ends
            if (from > 0) for (int i = 0; i <= n; i++) b.GradientStops.Add(new GradientStop(Alpha(i / (double)n), from / 100 * i / n)); else b.GradientStops.Add(new GradientStop(Colors.Black, 0));
            if (to > 0) for (int i = n; i >= 0; i--) b.GradientStops.Add(new GradientStop(Alpha(i / (double)n), 1 - to / 100 * i / n)); else b.GradientStops.Add(new GradientStop(Colors.Black, 1));
            b.Freeze(); return b;
        }
        static Color Alpha(double t) { return Color.FromArgb((byte)(255 * t * t * (3 - 2 * t)), 0, 0, 0); }
    }

    public abstract class View : Grid
    {
        public Block B; public Player P;
        protected Theme T { get { return P.T; } }
        protected Grid In = new Grid();
        protected bool focused;

        public static View For(Block b, Player p)
        {
            View v;
            switch (b.Kind)
            {
                case "Button": v = new ButtonView(); break;
                case "Picture": v = new PictureView(); break;
                case "Logo": v = new LogoView(); break;
                case "Games": v = new GamesView(); break;
                case "Bar": v = new BarView(); break;
                case "Box": v = new BoxView(); break;
                case "Art": v = new ArtView(); break;
                case "Keys": v = new KeysView(); break;
                case "Switch": v = new SwitchView(); break;
                case "Field": v = new FieldView(); break;
                case "Scene": v = new SceneView(); break;
                default: v = new TextView(); break;
            }
            v.B = b; v.P = p;
            v.Width = b.W; v.Height = b.H; Canvas.SetLeft(v, b.X); Canvas.SetTop(v, b.Y);
            v.Opacity = b.Alpha / 100;
            if (b.Turn != 0) { v.RenderTransformOrigin = new Point(.5, .5); v.RenderTransform = new RotateTransform(b.Turn); }
            v.Children.Add(v.In);
            v.Build(); if (b.Mirror > 0 && !(v is GamesView)) v.Children.Insert(0, Still.Under(v.In, b.W, b.H, Still.Deep(b), b.Mirror / 100, p.Live));
            if (p.Live && !p.Calm) v.Enter();
            return v;
        }

        protected abstract void Build();
        public virtual void Changed(int step) { }
        public virtual void Moved() { }
        public virtual void Focus(bool on) { focused = on; }
        public virtual void Press() { P.Do(B.Go, this); }
        public virtual void AddTargets(List<Player.Target> all) { }
        public virtual bool Turnable(Nav n) { return false; }
        public virtual bool Step(int d) { return false; }

        void Enter()
        {
            if (B.Enter == "" || B.Enter == "None") return;
            int ms = 620;
            A.To(In, OpacityProperty, 1, ms, B.Delay, null, 0);
            if (B.Enter == "Fade") return;
            In.RenderTransformOrigin = new Point(.5, .5);
            if (B.Enter == "Zoom")
            {
                ScaleTransform s = new ScaleTransform(1, 1); In.RenderTransform = s;
                A.To(s, ScaleTransform.ScaleXProperty, 1, ms, B.Delay, null, .94); A.To(s, ScaleTransform.ScaleYProperty, 1, ms, B.Delay, null, .94);
                return;
            }
            TranslateTransform t = new TranslateTransform(); In.RenderTransform = t;
            if (B.Enter == "Left" || B.Enter == "Right") A.To(t, TranslateTransform.XProperty, 0, ms, B.Delay, null, B.Enter == "Left" ? -60 : 60);
            else A.To(t, TranslateTransform.YProperty, 0, ms, B.Delay, null, 44);
        }

        protected double Corner { get { return B.Corner >= 0 ? B.Corner : T.Corner; } }
        protected string Shape { get { return B.Shape != "" ? B.Shape : T.Shape; } }
        protected void Under(Panel to, string shape, double w, double h) { Canvas c = Scene.Under(B, T, shape, w, h, Corner); if (c != null) to.Children.Add(c); }
        protected void Over(Panel to, string shape, double w, double h) { Canvas c = Scene.Over(B, T, shape, w, h, Corner); if (c != null) to.Children.Add(c); }

        // ------------------------------------------------------------------ words

        public static readonly string[] Words = { "Game", "About", "Kind", "Maker", "Platform", "Hours", "Last", "Headline", "Price", "Now", "Sale", "Number", "Count", "Clock", "Found", "Letter", "Week", "Streak", "Visited", "Section", "Hint", "Player", "Hello", "Total" };

        protected string Say(string s)
        {
            s = World.Now.T(s);
            if (s.IndexOf('{') < 0) return s;
            Game g = P.ItemOf(B); int i = P.GameOf(B); if (g == null && (s.Contains("{Game}") || s.Contains("{Platform}") || s.Contains("{Hours}") || s.Contains("{Last}"))) return ""; // an empty place says nothing, not even what stands between the words
            return Regex.Replace(s, @"\{(\w+)\}", delegate(Match m)
            {
                switch (m.Groups[1].Value)
                {
                    case "Clock": return World.Now.Clock;
                    case "Hint": return P.Hint;
                    case "Section": List<Game> parts = World.Now.List("Sections"); return P.Section < parts.Count ? parts[P.Section].Title : "";
                    case "Week": case "Streak": case "Visited": case "Player": case "Hello": case "Total": return World.Now.Word(m.Groups[1].Value) ?? "";
                    case "Count": return P.Count.ToString();
                    case "Found": return P.Found.Count.ToString();
                }
                if (g == null) return "";
                switch (m.Groups[1].Value)
                {
                    case "Game": return World.Now.Name(g.Title);
                    case "About": return g.About ?? "";
                    case "Headline": return World.Now.Name(g.Head ?? g.Title);
                    case "Maker": return World.Now.Name(g.Maker ?? g.Kind ?? "");
                    case "Kind": return g.Kind;
                    case "Platform": return g.Platform;
                    case "Hours": return g.Hours;
                    case "Last": return g.Last;
                    case "Price": return Straight(g.Cost);
                    case "Now": return Straight(g.Now);
                    case "Sale": return g.Sale > 0 ? Straight("-" + g.Sale + "%") : "";
                    case "Number": return ((B.Pinned && P.ListOf(B) != "Games" ? (B.Slot < 0 ? P.Aim(P.ListOf(B)) : B.Slot + P.Offset(P.ListOf(B))) : i) + 1).ToString("00");
                    case "Letter": return g.Title.Substring(0, 1).ToUpper();
                }
                return m.Value;
            });
        }

        /// <summary>A price is written from left to right on an Arabic page too: $21.69, not 21.69$.</summary>
        static string Straight(string s) { return World.Now.Rtl && !string.IsNullOrEmpty(s) && s.Any(char.IsDigit) ? "\u202A" + s + "\u202C" : s; }

        protected TextBlock Write(string s, double size, Brush ink, bool title, bool bold = false)
        {
            return new TextBlock { Text = s, FontSize = Math.Max(1, size), Foreground = ink, FontFamily = new FontFamily(title ? T.TitleFont : T.BodyFont), FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        }

        /// <summary>Something without a picture: its sign or its small picture, and its name.</summary>
        protected FrameworkElement Stand(Game g, double w, double h, bool named)
        {
            StackPanel p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false }; double size = Math.Min(w, h) * (named ? .34 : .5); int glyph;
            if (g.Icon != null) { Image i = new Image { Width = size, Height = size }; Pics.Get(g.Icon, 0, null, delegate(BitmapSource s) { i.Source = s; }, 240, 240); p.Children.Add(i); }
            else if (g.Glyph != null && int.TryParse(g.Glyph, System.Globalization.NumberStyles.HexNumber, null, out glyph) && glyph > 32 && glyph < 0xFFFF) p.Children.Add(GStudio.Signs.Of(glyph, size, false));
            else named = true;
            if (named) { TextBlock t = Write(World.Now.Name(g.Title), Math.Max(12, Math.Min(w * .11, h * .16)), T.Paint("Text"), true); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(w * .08, h * .04, w * .08, 0); p.Children.Add(t); }
            return p;
        }

        protected void Clickable(FrameworkElement e, Action act)
        {
            if (!P.Live) return;
            e.Cursor = Cursors.Hand;
            e.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs m) { m.Handled = true; act(); };
        }
    }

    // ---------------------------------------------------------------------- text

    class TextView : View
    {
        TextBlock now; string said;

        protected override void Build() { if (P.Live) IsHitTestVisible = false; Put(false); }

        void Put(bool soft)
        {
            string s = Say(B.Text); if (B.Caps) s = s.ToUpper();
            if (s == said) return;
            said = s;
            TextBlock t = Write(s, B.Size, T.Paint(B.Ink), B.Face == "Title", B.Bold);
            t.FontStyle = B.Italic ? FontStyles.Italic : FontStyles.Normal;
            t.TextWrapping = TextWrapping.Wrap; if (B.Strike) t.TextDecorations = TextDecorations.Strikethrough;
            t.TextAlignment = B.Align == "Right" ? TextAlignment.Right : B.Align == "Center" ? TextAlignment.Center : TextAlignment.Left;
            if (World.Now.Foreign(s)) { t.FlowDirection = FlowDirection.LeftToRight; if (B.Align != "Center") t.TextAlignment = B.Align == "Right" ? TextAlignment.Left : TextAlignment.Right; }
            bool feet = B.Style == "On the line"; t.VerticalAlignment = B.Style == "Bottom" ? VerticalAlignment.Bottom : B.Style == "Middle" ? VerticalAlignment.Center : VerticalAlignment.Top;
            if (B.Lead > 0) t.LineHeight = B.Lead;
            Size room = new Size(B.W, double.PositiveInfinity);
            int steps = B.Text.Contains("{About}") ? 2 : 9; // a description is cut instead
            for (int i = 0; i < steps && B.Text.Contains("{"); i++) // a long name becomes smaller, but never too small to read
            {
                t.Measure(room);
                bool tall = t.DesiredSize.Height > (feet ? t.FontSize * 1.6 : B.H + (B.Style == "Middle" ? 0 : 1)), broken = false;
                foreach (string w in s.Split(' ')) { TextBlock one = Write(w, t.FontSize, Brushes.Black, B.Face == "Title", B.Bold); one.Measure(new Size(9999, 999)); if (one.DesiredSize.Width > B.W) broken = true; if (steps < 9) break; }
                if (!tall && !broken) break;
                t.FontSize *= 0.92; if (B.Lead > 0) t.LineHeight *= 0.92;
            }
            t.Measure(room); // Windows cuts a long text one line too early: the last word that fits is looked for here
            if (!feet && t.DesiredSize.Height > B.H + 6 && s.IndexOf(' ') > 0)
            {
                string[] w = s.Split(' '); int lo = 1, hi = w.Length - 1;
                while (lo < hi) { int mid = (lo + hi + 1) / 2; t.Text = string.Join(" ", w, 0, mid) + "\u2026"; t.Measure(room); if (t.DesiredSize.Height <= B.H + 6) lo = mid; else hi = mid - 1; }
                t.Text = string.Join(" ", w, 0, lo).TrimEnd(' ', ',', '.', ';', ':', '-') + "\u2026";
            }
            if (feet) { t.TextWrapping = TextWrapping.NoWrap; t.Measure(new Size(B.W, 9999)); t.Margin = new Thickness(0, B.H - t.BaselineOffset - (s.Any(q => "gjpqy".IndexOf(q) >= 0 || q > 0x5FF && q < 0x700) ? t.FontSize * .23 : 0) - 2, 0, -t.DesiredSize.Height); } // the letters stand on the foot of their place
            else t.MaxHeight = B.H + 6;
            if (B.Text == "{Clock}" && World.Now.Day != null)
            {
                t.Inlines.Add(new System.Windows.Documents.LineBreak());
                t.Inlines.Add(new System.Windows.Documents.Run(World.Now.Day) { FontSize = Math.Max(14, t.FontSize * .62), FontFamily = new FontFamily(T.BodyFont) });
                t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.None; t.MaxHeight = double.PositiveInfinity;
                t.Margin = new Thickness(0, 0, -160, -60);
            }
            if (B.Shadow) t.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 1, Opacity = .55, Color = T.Ink("Back") };
            TextBlock old = now; now = t;
            In.Children.Add(t);
            if (old == null) return;
            if (!soft) { In.Children.Remove(old); return; }
            A.To(old, OpacityProperty, 0, 140, 0, delegate { In.Children.Remove(old); });
            A.To(t, OpacityProperty, 1, 320, 60, null, 0);
        }
        public override void Changed(int step) { Put(P.Live && !B.Text.Contains("{Clock}")); }
    }

    // ---------------------------------------------------------------------- buttons

    class ButtonView : View
    {
        SolidColorBrush plate, ink; Canvas gold; WPath line, edge, glow; FrameworkElement twin; ScaleTransform wide; TextBlock text; bool over, strong; string drawn;
        /// <summary>It stands for something of a list: an app, a part of the settings.</summary>
        bool Listed { get { return B.Pinned; } }
        string List { get { return P.ListOf(B); } }
        bool Main { get { return Listed && List == "Sections" ? B.Slot + P.Offset("Sections") == P.Section : B.Main; } }
        bool Heart { get { return B.Go == "Like" && B.Style == "EB51"; } } bool Liked { get { return P.Chosen != null && World.Now.Likes(P, P.Chosen); } }
        string Face { get { if (Heart) return Liked ? "liked" : "not"; Game g = Listed ? P.ItemOf(B) : null; return !Listed ? "" : g == null ? "-" : g.Title + "|" + g.Glyph + "|" + g.Icon; } }

        protected override void Build()
        {
            drawn = Face; strong = Main; Visibility = drawn == "-" ? Visibility.Hidden : B.Hidden ? Visibility.Collapsed : Visibility.Visible;
            Game item = Listed ? P.ItemOf(B) : null; if (B.Slot < 0) item = null; bool part = Listed && List == "Sections"; string own = item != null && item.Glyph != null && !part ? item.Glyph : part && B.Style == "Sign" ? ((int)More.Sign(item == null ? "" : item.Tag as string ?? item.Title)[0]).ToString("X4") : B.Style;
            plate = new SolidColorBrush(T.Ink(Rest)); ink = new SolidColorBrush(T.Ink(RestInk));
            text = Write(Label, B.Size, ink, B.Face == "Title", B.Bold);
            bool word = Still.Lined(Shape), glass = Shape == "Glass" && !Rim; gold = null; glow = null; twin = null;
            text.HorizontalAlignment = word || B.Align == "Side" ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            if (word)
            {
                In.Background = Brushes.Transparent;
                WPath under = new WPath { Data = new RectangleGeometry(new Rect(0, B.H - 2, B.W, 1)), Fill = T.Paint("Line") };
                wide = new ScaleTransform(strong ? 1 : 0, 1);
                line = new WPath { Data = new RectangleGeometry(new Rect(0, B.H - 4, B.W, 4)), Fill = T.Paint("Accent"), RenderTransform = wide };
                In.Children.Add(under); In.Children.Add(line); if (Shape == "Water line") { glow = Still.Glow(T.Ink("Accent"), B.W, B.H); glow.Opacity = strong ? 1 : 0; In.Children.Insert(0, glow); ink.Color = T.Ink(strong ? "Accent" : B.Ink); }
            }
            else if (glass)
            {
                if (B.Align == "Side") text.Margin = new Thickness(26, 0, 0, 0); In.Background = Brushes.Transparent; Color dark = T.Ink("Back"); dark.A = (byte)(dark.A * .47); ink.Color = T.Ink(strong ? "Accent" : B.Ink);
                Under(In, Shape, B.W, B.H); In.Children.Add(new WPath { Data = Shapes.Make(Shape, B.W, B.H, Corner), Fill = new SolidColorBrush(dark) }); In.Children.Add(Still.Glass(T.Ink("Text"), B.W, B.H, Corner, false)); In.Children.Add(gold = Still.Glass(T.Ink("Accent"), B.W, B.H, Corner, true)); gold.Opacity = strong ? .62 : 0;
            }
            else
            {
                if (B.Align == "Side") text.Margin = new Thickness(26, 0, 0, 0);
                else if (Shape == "Flag") text.Margin = new Thickness(0, 0, B.H * .28, 0);
                WPath p = new WPath { Data = Shapes.Make(Shape, B.W, B.H, Corner), Fill = plate };
                if (B.Line > 0) { p.Stroke = T.Paint(B.LineInk); p.StrokeThickness = B.Line; }
                Under(In, Shape, B.W, B.H); In.Children.Add(p); edge = null; if (B.Depth > 0) { In.Children.Add(new WPath { Data = p.Data, Fill = Scene.Sheen(), IsHitTestVisible = false }); Over(In, Shape, B.W, B.H); }
                if (T.Mark == "Edge" || Rim) In.Children.Add(edge = new WPath { Data = Shapes.Make(Shape, B.W, B.H, Corner), Stroke = T.Paint("Accent"), StrokeThickness = 3, Opacity = part && Main && Shape == "Leaf" ? 1 : 0 });
            }
            if (item != null && item.Icon != null) { Small(item.Icon); In.Children.Add(text); Mice(); return; }
            int glyph; if (Heart && !Liked) own = "EB52"; if (int.TryParse(own, System.Globalization.NumberStyles.HexNumber, null, out glyph) && glyph > 32 && glyph < 0xFFFF) // a sign from the Windows icon letters, above the word or beside it
            {
                TextBlock sign = Signs.Text(glyph, B.Align == "Side" ? 42 : B.H < B.Size * 4.4 ? 32 : B.W < 120 ? 46 : 68, Own, out twin); if (twin != null && Rest == "Accent") twin.Opacity = 1; sign.VerticalAlignment = VerticalAlignment.Center;
                if (B.Align == "Side") { double off = Shape == "Flag left" ? 70 : 40; sign.Margin = new Thickness(off, 0, 0, 0); text.Margin = new Thickness(off + B.Size * 2.5, 0, 0, 0); }
                else if (B.H < B.Size * 4.4) // a low button: the sign stands before the word
                {
                    sign.FontSize = B.Size; StackPanel both = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = text.Margin };
                    text.Margin = new Thickness(B.Text == "" ? 0 : B.Size * .5, 0, 0, 0); both.Children.Add(sign); both.Children.Add(text); In.Children.Add(both);
                    Mice(); return;
                }
                else { sign.HorizontalAlignment = HorizontalAlignment.Center; sign.Margin = new Thickness(0, 0, 0, B.Size * 1.9); text.Margin = new Thickness(0, B.Size * 2.2, 0, 0); }
                In.Children.Add(sign);
            }
            In.Children.Add(text); Mice();
        }
        /// <summary>The app's own small picture, where the sign would be.</summary>
        void Small(string file)
        {
            bool side = B.Align == "Side", low = B.H < B.Size * 4.4; double size = Math.Min(side || low ? B.H * .56 : B.H * .36, B.Size * 3.2);
            Image i = new Image { Width = size, Height = size, HorizontalAlignment = side || low ? HorizontalAlignment.Left : HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            double off = Shape == "Flag left" ? 64 : 30;
            if (side || low) { i.Margin = new Thickness(off, 0, 0, 0); text.HorizontalAlignment = HorizontalAlignment.Left; text.Margin = new Thickness(off + size + B.Size * .7, 0, 20, 0); }
            else { i.Margin = new Thickness(0, 0, 0, B.Size * 1.9); text.Margin = new Thickness(12, size * .5 + B.Size * 1.6, 12, 0); }
            Pics.Get(file, 0, null, delegate(BitmapSource s) { i.Source = s; }, 200, 200); In.Children.Add(i);
        }
        bool wired;
        void Mice()
        {
            if (wired) return; wired = true; // drawn again: once is enough
            MouseEnter += delegate { over = true; Dress(); }; MouseLeave += delegate { over = false; Dress(); };
            Clickable(this, delegate { if (P.OnlyAim(this)) return; P.FocusOn(this); Press(); });
        }

        string Label { get { return Heart ? "" : B.Go == "Like" ? (P.Chosen != null && World.Now.Likes(P, P.Chosen) ? "♥" : "♡") : B.Go == "Play" && B.Text == "Play" ? World.Now.Word("Play") ?? Say(B.Text) : Say(B.Text); } }
        bool Rim { get { return B.Style == "Row"; } } // a plate with other pieces on it: it only gets an edge, so that they stay readable
        bool Own { get { return B.Main && B.Fill != "Panel" && !(Listed && List == "Sections"); } }
        bool Quiet { get { return T.Mark == "Edge" && !B.Main && Listed && List == "Sections"; } } // the open part of the settings, while its lines have the focus
        string Rest { get { return Main ? (Own ? B.Fill : Quiet ? "Text/26" : "Accent") : B.Fill; } }
        string RestInk { get { return Still.Lined(Shape) || Shape == "Glass" && !Rim ? B.Ink : Main ? (Quiet ? "Text" : Own && Against(T.Ink(B.Fill)) == T.Ink("Text") ? "Text" : "Back") : B.Ink; } }

        void Dress()
        {
            bool lit = focused || over; if (twin != null) A.To(twin, OpacityProperty, lit || Rest == "Accent" ? 1 : 0, P.Ms(180)); if (gold != null) { A.To(gold, OpacityProperty, lit ? 1 : Main ? .62 : 0, P.Ms(180)); A.Tint(ink, T.Ink(lit || Main ? "Accent" : B.Ink), P.Ms(180)); return; } if (glow != null) A.To(glow, OpacityProperty, lit || Main ? 1 : 0, P.Ms(260));
            if (wide != null) { A.To(wide, ScaleTransform.ScaleXProperty, lit || Main ? 1 : 0, P.Ms(320)); A.Tint(ink, T.Ink(lit || glow != null && Main ? "Accent" : B.Ink), P.Ms(180)); return; }
            if (Rim && edge != null) { A.To(edge, OpacityProperty, lit ? 1 : 0, P.Ms(160)); return; }
            if (edge != null)
            {
                A.To(edge, OpacityProperty, lit || (Quiet && Main && Shape == "Leaf") ? 1 : 0, P.Ms(160)); A.Tint(plate, T.Ink(lit ? "Text" : Rest), P.Ms(180)); A.Tint(ink, T.Ink(lit ? "Back" : RestInk), P.Ms(180)); return;
            }
            Color chosen = T.Ink("Accent"); if (T.Ink(B.Fill).A == 0) chosen.A = (byte)(T.Ink("Back").G > 128 ? 236 : 208); // it stands on wood, stone or paper: the colour lies over that like a stain, so one still sees what it is made of
            A.Tint(plate, lit ? chosen : T.Ink(Rest), P.Ms(180));
            A.Tint(ink, lit ? Against(T.Ink("Accent")) : T.Ink(RestInk), P.Ms(180));
        }
        /// <summary>Words on the accent colour take whichever end of the theme is easier to read.</summary>
        Color Against(Color c) { return Check.Contrast(c, T.Ink("Back")) >= Check.Contrast(c, T.Ink("Text")) ? T.Ink("Back") : T.Ink("Text"); }

        public override void Focus(bool on) { if (on != focused) { focused = on; Dress(); } }
        public override void Changed(int step)
        {
            if ((Listed || Heart) && Face != drawn) { In.Children.Clear(); wide = null; gold = null; glow = null; Build(); if (step != 0 && P.Live) A.To(In, OpacityProperty, 1, 300, 0, null, 0); if (Heart && (focused || over)) Dress(); return; }
            text.Text = Label; if (strong != Main) { strong = Main; Dress(); }
        }
        public override void Press()
        {
            if (!Listed || B.Go != "") { base.Press(); return; }
            Game g = P.ItemOf(B); if (g == null) return;
            if (List == "Sections") { World.Now.Sound("Part"); P.GoSection(B.Slot + P.Offset("Sections")); P.Lines(); }
            else if (List == "Games") { P.Pick(P.GameOf(B)); P.Open("Game page"); }
            else World.Now.Do(P, "Item", g);
        }
        public override void AddTargets(List<Player.Target> all) { if (drawn == "-") return; all.Add(new Player.Target { Box = B.Box, Of = this, Item = Listed }); }
    }

    // ---------------------------------------------------------------------- pictures

    /// <summary>A place in which one picture melts into the next.</summary>
    class Melt : Grid
    {
        public Func<BitmapSource, Brush> Look; public Geometry Form; public Player P;
        int asked;
        public void Show(string key, double blur, int wait, double w, double h)
        {
            int mine = ++asked;
            if (key == null) { Drop(null); return; }
            Pics.Get(key, blur, P.T, delegate(BitmapSource s) { if (mine == asked) { if (s == null) Drop(null); else Drop(Look(s), wait); } }, w, h);
        }
        public bool Empty { get { return Children.Count == 0; } }
        new void Drop(Brush b, int wait = 0)
        {
            if (b == null) { foreach (UIElement e in Children.Cast<UIElement>().ToArray()) { UIElement x = e; A.To(x, OpacityProperty, 0, P.Ms(260), 0, delegate { Children.Remove(x); }); } return; }
            WPath p = new WPath { Data = Form, Fill = b };
            Children.Add(p);
            if (Children.Count > 4) Children.RemoveAt(0);
            if (Children.Count == 1 && wait == 0 || !P.Live) { while (Children.Count > 1) Children.RemoveAt(0); return; }
            A.To(p, OpacityProperty, 1, 520, wait, delegate { int at = Children.IndexOf(p); for (int i = 0; i < at; i++) Children.RemoveAt(0); }, 0);
        }
    }

    class PictureView : View
    {
        int first = 1; Melt melt; WPath ring; ScaleTransform big; bool chosen, over; string seen; FrameworkElement name; Grid blank;
        bool Listed { get { return B.Pinned && B.Bind != "" && P.ListOf(B) != "Games"; } }

        protected override void Build()
        {
            Geometry form = Shapes.Make(B.Shape == "" ? "Soft" : B.Shape, B.W, B.H, Corner);
            melt = new Melt { P = P, Form = form };
            melt.Look = delegate(BitmapSource s)
            {
                Game g = Of; double fx = 50, fy = 50;
                if (g != null && B.Bind != "Cover") { fx = g.FocusX; fy = g.FocusY; }
                ImageBrush b = Shapes.Crop(s, B.W, B.H, fx + B.MoveX, fy + B.MoveY, B.Zoom);
                if (P.Live && B.Style == "Drift")
                {
                    ScaleTransform z = new ScaleTransform(1, 1, .5, .5); if (World.Now.Rtl) { TransformGroup both = new TransformGroup(); both.Children.Add(b.RelativeTransform); both.Children.Add(z); b.RelativeTransform = both; } else b.RelativeTransform = z;
                    DoubleAnimation a = new DoubleAnimation(1, 1.07, TimeSpan.FromSeconds(16)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                    z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
                return b;
            };
            Grid soft = new Grid(); if (B.Pinned && B.Slot >= 0) { blank = new Grid(); blank.Children.Add(new WPath { Data = form, Fill = T.Paint("Panel") }); soft.Children.Add(blank); } soft.Children.Add(melt);
            double[] f = Edges(B.Fade);
            if (B.Text == "Clouds" && f.Any(x => x > 0))
            {
                soft.OpacityMask = More.Clouds(B.W, B.H, f);
                for (int i = 0; i < 4; i++) if (f[i] > 0) // the clouds become pale where they end
                    {
                        Color c = T.Ink("Back"), z = c; c.A = 205; z.A = 0; double end = Math.Min(1, f[i] / 100 * 1.15); Point a = i == 0 ? new Point(0, 0) : i == 1 ? new Point(1, 0) : i == 2 ? new Point(0, 0) : new Point(0, 1), b = i == 0 ? new Point(end, 0) : i == 1 ? new Point(1 - end, 0) : i == 2 ? new Point(0, end) : new Point(0, 1 - end);
                        LinearGradientBrush mist = new LinearGradientBrush(c, z, a, b); mist.Freeze(); soft.Children.Add(new Border { Background = mist, IsHitTestVisible = false });
                    }
            }
            else {
            if (f[0] > 0 || f[1] > 0) soft.OpacityMask = Shapes.Edge(f[0], f[1], false);
            if (f[2] > 0 || f[3] > 0) melt.OpacityMask = Shapes.Edge(f[2], f[3], true); }
            string cut = B.Shape == "" ? "Soft" : B.Shape; Under(In, cut, B.W, B.H); In.Children.Add(soft); first = In.Children.Count; Over(In, cut, B.W, B.H);
            if (B.Line > 0) In.Children.Add(new WPath { Data = form, Stroke = T.Paint(B.LineInk), StrokeThickness = B.Line });
            if (B.Still || (B.Pinned && B.Slot < 0)) IsHitTestVisible = !P.Live;
            else if (B.Pinned)
            {
                ring = new WPath { Data = Shapes.Make(B.Shape == "" ? "Soft" : B.Shape, B.W + 16, B.H + 16, Corner + 6), Stroke = T.Paint(B.LineInk == "Line" ? "Accent" : B.LineInk), StrokeThickness = 4, Margin = new Thickness(-8, -8, -8, -8), Opacity = 0 };
                In.Children.Add(ring);
                big = new ScaleTransform(1, 1); RenderTransformOrigin = new Point(.5, .5);
                if (B.Turn == 0) RenderTransform = big;
                if (Listed) { MouseEnter += delegate { over = true; Ring(); }; MouseLeave += delegate { over = false; Ring(); }; }
            }
            if (B.Pinned || B.Slot != 0) Clickable(this, Press); else if (B.Go != "") Clickable(this, Press);
            Show(0);
        }

        Game Of { get { return P.ItemOf(B); } }
        public static double[] Edges(string s)
        {
            double[] f = new double[4]; string[] c = (s ?? "").Split(',');
            for (int i = 0; i < 4 && i < c.Length; i++) { double v; if (double.TryParse(c[i], out v)) f[i] = Math.Max(0, Math.Min(100, v)); }
            return f;
        }

        void Show(int wait)
        {
            Game g = Of; bool gone = B.Pinned && B.Bind != "" && g == null; Visibility = B.Hidden ? Visibility.Collapsed : gone ? Visibility.Hidden : Visibility.Visible;
            string key = B.Bind == "" ? (B.Picture == "" ? null : B.Picture) : g == null ? null : Pics.Key(g, B.Bind);
            if (key != seen || melt.Empty) Named(key == null || !System.IO.File.Exists(key) ? g : null); else if (B.Bind != "") { Ring(); return; } seen = key;
            if (B.Bind == "" && key == null && !P.Live) { Melt m = melt; m.Children.Clear(); m.Children.Add(new WPath { Data = melt.Form, Fill = T.Paint("Panel") }); }
            else melt.Show(key, B.Blur, wait, B.W * B.Zoom / 100, B.H * B.Zoom / 100);
            Ring();
        }
        /// <summary>A cover that does not exist is a plate with the name.</summary>
        void Named(Game g)
        {
            if (name != null) { In.Children.Remove(name); name = null; }
            if (g == null || (B.Bind != "Cover" && g.Icon == null && g.Glyph == null) || B.W < 60 || B.Blur > 0) return;
            name = Stand(g, B.W, B.H, B.Bind == "Cover" && B.Shape != "Round"); In.Children.Insert(first, name);
        }
        public override void Focus(bool on) { focused = on; if (Listed) Ring(); }
        void Ring()
        {
            if (ring == null) return;
            bool on = Listed ? focused || over : P.GameOf(B) == P.Now && P.Count > 0;
            if (on == chosen) return;
            chosen = on;
            A.To(ring, OpacityProperty, on ? 1 : 0, P.Ms(200));
            A.To(big, ScaleTransform.ScaleXProperty, on ? 1.035 : 1, P.Ms(260)); A.To(big, ScaleTransform.ScaleYProperty, on ? 1.035 : 1, P.Ms(260));
            Panel.SetZIndex(this, on && !Written ? 5 : 0);
        }
        /// <summary>Words or a shade lie on it: it must not come up over them.</summary>
        bool Written { get { List<Block> all = P.Current.Blocks; int me = all.IndexOf(B); return me >= 0 && all.Skip(me + 1).Any(b => { if (b.Kind != "Text" && b.Kind != "Box") return false; Rect r = Rect.Intersect(b.Box, B.Box); return !r.IsEmpty && r.Width * r.Height > 400; }); } }
        public override void Changed(int step) { if (B.Bind != "") Show(0); }
        public override void Press() { if (Listed) { Game item = Of; if (item != null) { if (P.OnlyAim(this)) return; P.FocusOn(this); World.Now.Do(P, B.Go == "" ? "Item" : B.Go, item); } return; } int i = P.GameOf(B); if (B.Go != "") { if (i >= 0) P.Pick(i); P.Do(B.Go, this); return; } if (i < 0) return; if (i == P.Now) P.Open("Game page"); else P.Pick(i); }
        public override void AddTargets(List<Player.Target> all) { if (B.Still || (B.Pinned && B.Slot < 0)) return; if (Listed) { if (Of != null) all.Add(new Player.Target { Box = B.Box, Of = this, Item = true }); return; } if (B.Pinned && P.GameOf(B) >= 0) all.Add(new Player.Target { Box = B.Box, Of = this, Game = P.GameOf(B) }); }
    }

    /// <summary>The game's own logo. A game without one shows its name in the theme's title letters.</summary>
    class LogoView : View
    {
        FrameworkElement now; int asked; Game last;
        protected override void Build() { if (P.Live) IsHitTestVisible = false; Show(false); }
        void Show(bool soft)
        {
            int mine = ++asked; Game of = last = P.ItemOf(B); if (of == null) { if (now != null) In.Children.Remove(now); now = null; return; }
            Pics.Get(Pics.Key(of, "Logo"), 0, null, delegate(BitmapSource s)
            {
                if (mine != asked) return;
                FrameworkElement e;
                HorizontalAlignment h = B.Align == "Center" ? HorizontalAlignment.Center : B.Align == "Right" ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                VerticalAlignment v = B.Style == "Top" ? VerticalAlignment.Top : B.Style == "Middle" ? VerticalAlignment.Center : VerticalAlignment.Bottom;
                if (s != null)
                {
                    double k = Math.Min(B.W / s.PixelWidth, B.H / s.PixelHeight), area = Math.Sqrt(B.W * B.H * .62 / (s.PixelWidth * (double)s.PixelHeight));
                    k = Math.Min(k, area);
                    e = new Image { Source = s, Width = s.PixelWidth * k, Height = s.PixelHeight * k };
                }
                else
                {
                    TextBlock t = Write(World.Now.Name(of.Title), B.Size, T.Paint("Text"), true); t.TextWrapping = TextWrapping.Wrap;
                    t.TextAlignment = B.Align == "Center" ? TextAlignment.Center : TextAlignment.Left;
                    for (int n = 0; n < 16; n++) { t.Measure(new Size(B.W, 9999)); if (t.DesiredSize.Height <= B.H) break; t.FontSize *= .92; }
                    e = t;
                }
                e.HorizontalAlignment = h; e.VerticalAlignment = v;
                FrameworkElement old = now; now = e; In.Children.Add(e);
                if (old == null) return;
                if (!soft) { In.Children.Remove(old); return; }
                A.To(old, OpacityProperty, 0, 160, 0, delegate { In.Children.Remove(old); });
                A.To(e, OpacityProperty, 1, 380, 80, null, 0);
            }, B.W, B.H, true);
        }
        public override void Changed(int step) { if (P.ItemOf(B) != last) Show(P.Live && step != 0); }
    }

    // ---------------------------------------------------------------------- games

    class GamesView : View
    {
        public static readonly string[] Styles = { "Row", "Middle", "Fan", "Steps", "Column", "Stack", "Strips", "Wall", "Names", "Slices", "Climb", "Reel", "Around", "Shelves", "Towers", "Mosaic" };
        class Card
        {
            public int Game, At; public Grid El; public ScaleTransform S = new ScaleTransform(1, 1); public RotateTransform R = new RotateTransform(); public TranslateTransform M = new TranslateTransform();
            public WPath Ring; public FrameworkElement Sign, Words; public RectangleGeometry Clip; public SolidColorBrush Ink; public bool Leaving;
        }
        struct Spot { public double X, Y, W, H, Turn, Alpha; }
        readonly Dictionary<int, Card> cards = new Dictionary<int, Card>();
        Canvas c, tags = new Canvas(); string tagged, was; Dictionary<int, More.Spot> plan;

        // Games, or the news, offers or apps: then the one in front is what the page is about.
        bool Mine { get { return B.From == "" || B.From == "Games"; } }
        List<Game> All { get { return Mine ? Game.All : World.Now.List(B.From); } }
        int Cur { get { return Mine ? P.Now : P.Aim(B.From); } }
        int Cnt { get { return All.Count; } }
        int Wrap(int i) { int k = Cnt; return k == 0 ? 0 : ((i % k) + k) % k; }
        void Turn(int i) { if (Mine) P.Pick(i); else P.AimAt(B.From, i); }
        void OpenIt() { if (Mine) { World.Now.Sound("Open"); P.Open("Game page"); } else if (Cur < Cnt) World.Now.Do(P, "Item", All[Cur]); }
        bool Board { get { return B.Style == "Mosaic"; } }
        bool Grown { get { return B.Style == "Wall" && B.Text == "Grown"; } }
        /// <summary>All of them stand on one line: the water shows them together.</summary>
        bool Afoot { get { return B.Style == "Row" && B.Text != "Top" || B.Style == "Middle" && B.Text == "Bottom"; } }
        int grew = -1; string Looks(int i) { return Board ? (Still.Tall(i) ? "Cover" : "Hero") : What; }
        string What { get { return B.Style == "Strips" || B.Style == "Slices" ? "Hero" : B.Bind == "Hero" ? "Hero" : "Cover"; } }
        bool Cut { get { return B.Style == "Strips" || B.Style == "Slices"; } }
        double Lean { get { return B.Style == "Slices" ? B.H * .17 : 0; } }
        bool Planned { get { return B.Style == "Shelves" || B.Style == "Towers"; } }

        bool Fixed { get { return B.Style == "Wall" || B.Style == "Names"; } }
        int Columns { get { return B.Style == "Names" ? 1 : Math.Max(1, B.Slot == 0 ? 6 : B.Slot); } }
        protected override void Build() { c = new Canvas(); In.Children.Add(tags); In.Children.Add(c); if (Cut) c.ClipToBounds = true; if (B.Mirror > 0 && Afoot) In.Children.Insert(0, Still.Under(c, B.W, B.H, Still.Deep(B), B.Mirror / 100, P.Live)); Lay(0); }
        public override void Changed(int step) { Lay(step); }

        double Ratio { get { return B.Lead > 0 ? B.Lead / 100 : B.Shape == "Round" ? 1 : B.Bind == "Hero" ? .5625 : 1.5; } }

        Spot Where(int i, int id, int n)
        {
            Spot s = new Spot { Alpha = 1 };
            double g = B.Gap, grow = B.Grow / 100, w = B.W, h = B.H;
            switch (B.Style)
            {
                case "Row": // the chosen one first and larger, the others follow
                    s.H = i == 0 ? h : h / grow; s.W = s.H / Ratio; s.Y = B.Text == "Top" ? 0 : h - s.H;
                    double front = B.Ahead * (h / grow / Ratio + g); s.X = i == 0 ? front : front + h / Ratio + g + (i - 1) * (h / grow / Ratio + g);
                    if (i < 0 && i >= -B.Ahead) s.X = (i + B.Ahead) * (h / grow / Ratio + g); else if (i < 0) { s.X = -(h / grow / Ratio + g); s.Alpha = 0; }
                    if (B.X + w >= Theme.Wide - 1 ? s.X > w : s.X + s.W > w + 2) s.Alpha = 0; // a row that reaches the edge of the page runs on over it
                    break;
                case "Fan": case "Middle":
                    double full = Afoot ? h : h * .92; s.H = i == 0 ? full : full / grow; s.W = s.H / Ratio;
                    double wide = full / Ratio, small = wide / grow;
                    s.X = w / 2 - s.W / 2 + Math.Sign(i) * (i == 0 ? 0 : (wide + small) / 2 + g + (Math.Abs(i) - 1) * (small + g));
                    s.Y = Afoot ? h - s.H : (h - s.H) / 2;
                    if (B.Style == "Fan") { s.Turn = i * (B.Tilt == 0 ? 5 : B.Tilt); s.Y += i * i * h * .02; }
                    break;
                case "Steps": // a climb from the lower left to the upper right
                    int back = Math.Min(2, (n - 1) / 2), k = i + back; double t = n < 2 ? 0 : k / (double)(n - 1);
                    s.H = h * (i == 0 ? .5 : .5 / grow) * (1 - .06 * Math.Abs(i)); s.W = s.H / Ratio;
                    s.X = (w - h * .5 / Ratio) * t + (h * .5 / Ratio - s.W) / 2; s.Y = (h - h * .5) * (1 - t) + (h * .5 - s.H) / 2;
                    break;
                case "Column":
                    s.W = i == 0 ? w : w / grow; s.H = s.W * Ratio; s.X = 0;
                    s.Y = i == 0 ? 0 : w * Ratio + g + (i - 1) * (w / grow * Ratio + g);
                    if (i < 0) { s.Y = -s.H - g; s.Alpha = 0; }
                    if (s.Y + s.H > h + 2) s.Alpha = 0;
                    break;
                case "Stack":
                    s.H = h * Math.Pow(.86, Math.Max(0, i)); s.W = s.H / Ratio; s.X = i * g * 2.4 + (h - s.H) / Ratio * .5; s.Y = (h - s.H) / 2; s.Alpha = i < 0 ? 0 : 1 - i * .14;
                    if (i < 0) s.X = -g * 3;
                    break;
                case "Strips":
                    double thin = (w - g * (n - 1)) / (n - 1 + grow * 2.2), open = w - (n - 1) * (thin + g);
                    int left = n / 2; s.H = h; s.W = i == 0 ? open : thin;
                    s.X = i <= 0 ? (i + left) * (thin + g) : left * (thin + g) + open + g + (i - 1) * (thin + g);
                    break;
                case "Slices": // the open one at the left, the others cut slantwise beside it
                    double lean = Lean / 2, one = (w - g * (n - 1)) / (n - 1 + grow * 2.2), whole = w - (n - 1) * (one + g);
                    s.H = h; s.X = i <= 0 ? i * (one + g) - lean : whole + g + (i - 1) * (one + g); s.W = i == 0 ? whole + lean : i == n - 1 ? one + lean : one; if (i < 0) s.Alpha = 0;
                    break;
                case "Climb": // from the chosen one at the lower left up to the right, smaller and smaller
                    double[] mx = { .138, .372, .554, .718, .861, .945 }, my = { .785, .685, .559, .422, .262, .11 }, mw = { .276, .178, .176, .167, .153, .11 }; int m = Math.Max(0, Math.Min(5, i));
                    s.W = w * mw[m]; s.H = s.W * Ratio; s.X = w * mx[m] - s.W / 2; s.Y = h * my[m] - s.H / 2; if (i < 0) { s.Y += h * .3; s.Alpha = 0; } if (i > 5) s.Alpha = 0;
                    break;
                case "Reel": // above and below the chosen one
                    s.W = i == 0 ? w : w / grow; s.H = s.W * Ratio; s.X = (w - s.W) / 2; double side = w / grow * Ratio;
                    s.Y = h / 2 - s.H / 2 + Math.Sign(i) * (i == 0 ? 0 : (w * Ratio + side) / 2 + g + (Math.Abs(i) - 1) * (side + g)); s.Alpha = Math.Max(.3, 1 - .16 * Math.Abs(i));
                    break;
                case "Mosaic": // tiles of many sizes
                    Rect tile = Still.Tile(i, w, h, g); s.X = tile.X; s.Y = tile.Y; s.W = tile.Width; s.H = tile.Height; if (i < 0 || i >= Still.Tiles) s.Alpha = 0;
                    break;
                case "Around": // a large one, the others along its sides
                    int[] ax = { 1, 3, 3, 3, 2, 1, 0, 0, 0 }, ay = { 0, 0, 1, 2, 2, 2, 2, 1, 0 }; int z = i < 0 ? i + 9 : i; double uw = (w - 3 * g) / 4, uh = (h - 2 * g) / 3; if (z < 0 || z > 8) { z = 8; s.Alpha = 0; }
                    s.X = ax[z] * (uw + g); s.Y = ay[z] * (uh + g); s.W = z == 0 ? 2 * uw + g : uw; s.H = z == 0 ? 2 * uh + g : uh;
                    break;
                case "Shelves": case "Towers":
                    More.Spot q; if (plan != null && plan.TryGetValue(id, out q)) { s.X = q.X; s.Y = q.Y; s.W = q.W; s.H = q.H; }
                    break;
                case "Wall":
                    if (B.Shape == "Slant") // the slanted sides lie beside each other, so nothing is left between them
                    {
                        int all = (int)Math.Ceiling(n / (double)Columns), down = Math.Max(all, Math.Min(all + 1, 3)); double tall = (h - g * (down - 1)) / down, gap = g - tall * .17, each = (w - gap * (Columns - 1)) / Columns;
                        s.W = each; s.H = tall; s.X = i % Columns * (each + gap); s.Y = i / Columns * (tall + g); break;
                    }
                    if (Grown)
                    {
                        int lie = Math.Max(2, (int)Math.Ceiling((n + 3) / (double)Columns)); double cx = (w - g * (Columns - 1)) / Columns, cy = Math.Min(cx * Ratio, (h - g * (lie - 1)) / lie); int[] at = Still.Grown(i, grew, Columns, lie);
                        s.W = cx * at[2] + g * (at[2] - 1); s.H = cy * at[2] + g * (at[2] - 1); s.X = at[0] * (cx + g); s.Y = at[1] * (cy + g); break;
                    }
                    if (B.Text == "Shifted") // every second row stands between the others
                    {
                        double u = (w - g * (Columns - .5)) / (Columns + .5); int lines = (int)Math.Ceiling(n / (double)Columns); double v = Math.Min(u * Ratio, (h - g * (lines - 1)) / lines), z2 = v / Ratio, first = (w - (Columns + .5) * u - (Columns - .5) * g) / 2;
                        s.W = z2; s.H = v; s.X = first + i % Columns * (u + g) + (u - z2) / 2 + (i / Columns % 2) * (u + g) / 2; s.Y = i / Columns * (v + g); break;
                    }
                    double cw = (w - g * (Columns - 1)) / Columns; int rows = (int)Math.Ceiling(n / (double)Columns);
                    double ch = Math.Min(cw * Ratio, (h - g * (rows - 1)) / rows); double real = Math.Min(cw, ch / Ratio);
                    s.W = real; s.H = real * Ratio; s.X = i % Columns * (cw + g) + (cw - real) / 2; s.Y = i / Columns * (ch + g);
                    break;
                case "Names":
                    s.W = w; s.H = h / n; s.Y = i * s.H; break;
            }
            s.W = Math.Max(1, s.W); s.H = Math.Max(1, s.H); return s;
        }

        void Lay(int step)
        {
            string sig = Mine ? "" : string.Join("|", All.Select(g => g.Title + Pics.Key(g, What))) + World.Now.Rtl; if (sig != was) { was = sig; cards.Clear(); c.Children.Clear(); } // other news, other prices
            List<int> found = Mine ? P.Found : Enumerable.Range(0, Cnt).ToList();
            int n = Math.Min(Board ? Math.Min(B.Count, Still.Tiles) : B.Count, Cnt);
            List<KeyValuePair<int, int>> want = new List<KeyValuePair<int, int>>(); // place, game
            if (Planned)
            {
                List<More.Tag> l = new List<More.Tag>(); plan = Mine ? More.Groups(B.Style, found, Cur, B.W, B.H, B.Gap, B.Slot, B.Grow / 100, l) : new Dictionary<int, More.Spot>(); Label(l);
                foreach (int id in plan.Keys) want.Add(new KeyValuePair<int, int>(want.Count, id)); n = Math.Max(1, want.Count);
            }
            else if (Fixed) { int row = Columns, at = Math.Max(0, found.IndexOf(Cur)), over = Math.Max(0, (int)Math.Ceiling((found.Count - n) / (double)row)); int first = Math.Max(0, Math.Min(over, at / row - n / row / 2)) * row; for (int i = 0; i < n && first + i < found.Count; i++) want.Add(new KeyValuePair<int, int>(i, found[first + i])); grew = Grown ? want.FindIndex(x => x.Value == Cur) : -1; }
            else
            {
                int from = B.Style == "Row" || B.Style == "Column" || B.Style == "Stack" || B.Style == "Slices" || B.Style == "Climb" || Board ? (B.Style == "Row" ? -Math.Min(B.Ahead, n - 1) : 0) + (P.Live && n < Cnt && B.Style != "Slices" && B.Style != "Climb" && !Board ? -1 : 0) : B.Style == "Steps" || B.Style == "Around" ? -Math.Min(2, (n - 1) / 2) : -(n / 2);
                for (int i = from; i < from + n; i++) want.Add(new KeyValuePair<int, int>(i, Wrap(Cur + i)));
            }
            foreach (Card old in cards.Values.Where(x => !want.Any(w => w.Value == x.Game)).ToArray())
            {
                Card o = old; if (o.Leaving) continue;
                o.Leaving = true;
                A.To(o.El, OpacityProperty, 0, P.Ms(240), 0, delegate { if (o.Leaving) { c.Children.Remove(o.El); if (cards.ContainsKey(o.Game) && cards[o.Game] == o) cards.Remove(o.Game); } });
            }
            foreach (KeyValuePair<int, int> w in want)
            {
                int i = w.Key; Spot s = Where(i, w.Value, n); Card k; bool fresh = false;
                if (Board && cards.TryGetValue(w.Value, out k) && k.At != i) { Card gone = k; cards.Remove(w.Value); gone.Leaving = true; A.To(gone.El, OpacityProperty, 0, P.Ms(360), 0, delegate { c.Children.Remove(gone.El); }); } // a tile of another size is cut anew
                if (!cards.TryGetValue(w.Value, out k)) { k = cards[w.Value] = Make(w.Value, n, i); c.Children.Add(k.El); fresh = true; }
                bool far = !fresh && Math.Abs(k.At - i) > Math.Abs(step) + 1; // from one end to the other: not across the page
                k.At = i; k.Leaving = false;
                int ms = P.Ms(fresh || far ? 0 : 460); bool on = w.Value == Cur;
                double bw = k.El.Width, bh = k.El.Height;
                if (Cut)
                {
                    if (ms <= 0) { k.Clip.BeginAnimation(RectangleGeometry.RectProperty, null); k.Clip.Rect = new Rect((bw - s.W) / 2, 0, s.W, bh); }
                    else k.Clip.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(new Rect((bw - s.W) / 2, 0, s.W, bh), TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } });
                    A.To(k.M, TranslateTransform.XProperty, s.X - (bw - s.W) / 2, ms);
                }
                else if (B.Style == "Names")
                {
                    A.To(k.M, TranslateTransform.YProperty, s.Y, ms); A.To(k.M, TranslateTransform.XProperty, on ? 14 : 0, P.Ms(260));
                    A.Tint(k.Ink, T.Ink(on ? "Accent" : B.Ink), P.Ms(180));
                }
                else
                {
                    A.To(k.S, ScaleTransform.ScaleXProperty, s.W / bw, ms); A.To(k.S, ScaleTransform.ScaleYProperty, s.H / bh, ms);
                    A.To(k.R, RotateTransform.AngleProperty, s.Turn, ms);
                    A.To(k.M, TranslateTransform.XProperty, s.X + s.W / 2 - bw / 2, ms); A.To(k.M, TranslateTransform.YProperty, s.Y + s.H / 2 - bh / 2, ms);
                }
                Panel.SetZIndex(k.El, on ? 40 : 20 - Math.Abs(i));
                A.To(k.El, OpacityProperty, s.Alpha, P.Ms(fresh || far ? 420 : 300), 0, null, (fresh || far) && P.Live ? (double?)0 : null);
                if (k.Ring != null) A.To(k.Ring, OpacityProperty, on ? 1 : 0, P.Ms(220)); if (k.Sign != null) A.To(k.Sign, OpacityProperty, on ? 0 : 1, P.Ms(260)); if (k.Words != null) A.To(k.Words, OpacityProperty, on ? 1 : 0, P.Ms(300));
            }
        }

        void Label(List<More.Tag> l)
        {
            string s = string.Join("|", l.Select(t => t.Text + (int)t.X + "," + (int)t.Y + t.On)); if (s == tagged) return; tagged = s; tags.Children.Clear();
            foreach (More.Tag t in l)
            {
                string[] p = t.Text.Split('\n'); StackPanel both = new StackPanel { Width = Math.Max(1, t.W), IsHitTestVisible = false };
                for (int i = 0; i < 2; i++) { TextBlock x = Write(i == 0 ? World.Now.Name(p[0]) : p[1], i == 0 ? B.Size : B.Size * .74, T.Paint(i == 0 && t.On ? "Text" : "Quiet"), i == 0, i == 0 && t.On); x.TextAlignment = t.Middle ? TextAlignment.Center : TextAlignment.Left; both.Children.Add(x); }
                Canvas.SetLeft(both, t.X); Canvas.SetTop(both, t.Y); tags.Children.Add(both);
            }
        }

        Card Make(int id, int n, int at)
        {
            Card k = new Card { Game = id }; Game g = All[id];
            k.El = new Grid { RenderTransformOrigin = new Point(.5, .5) };
            TransformGroup t = new TransformGroup(); t.Children.Add(k.S); t.Children.Add(k.R); t.Children.Add(k.M); k.El.RenderTransform = t;
            if (B.Style == "Names")
            {
                k.El.Width = B.W; k.El.Height = B.H / n; k.El.Background = Brushes.Transparent;
                k.Ink = new SolidColorBrush(T.Ink(B.Ink));
                TextBlock a = Write((id + 1).ToString("00"), B.Size * .62, T.Paint("Quiet"), false), b = Write(World.Now.Name(g.Title), B.Size, k.Ink, true, B.Bold), h = Write(g.Hours, B.Size * .62, T.Paint("Quiet"), false);
                b.Margin = new Thickness(B.Size * 1.9, 0, B.Size * 4.4, 0); h.HorizontalAlignment = HorizontalAlignment.Right; h.Margin = new Thickness(0, 0, 30, 0);
                k.El.Children.Add(a); k.El.Children.Add(b); k.El.Children.Add(h);
                k.El.Children.Add(new Border { Height = 1, Background = T.Paint("Line"), VerticalAlignment = VerticalAlignment.Bottom });
            }
            else
            {
                bool wide = Cut, hero = What == "Hero";
                Spot top = Where(Board ? at : 0, id, n); if (Grown) { int was = grew; grew = 0; top = Where(0, id, n); grew = was; } if (Board) hero = Looks(at) == "Hero"; 
                double w = top.W + Lean, h = top.H; k.El.Width = w; k.El.Height = h;
                string shape = B.Shape == "" ? "Soft" : B.Shape;
                WPath p = new WPath { Data = Shapes.Make(wide ? "Sharp" : shape, w, h, Corner), Fill = T.Paint("Panel") };
                if (!wide) Under(k.El, shape, w, h); k.El.Children.Add(p); int next = k.El.Children.Count; if (!wide) Over(k.El, shape, w, h);
                Pics.Get(Pics.Key(g, Looks(at)), 0, null, delegate(BitmapSource s)
                {
                    if (s != null) { p.Fill = Shapes.Crop(s, w, h, hero ? g.FocusX : 50, hero ? g.FocusY : 50, 100); return; }
                    k.El.Children.Insert(next, Stand(g, wide ? w * .5 : w, h, !wide && B.Shape != "Round"));
                }, w, h);
                if (Board && at > 0) Named(k, g, w, h, false); if (Grown) Named(k, g, w, h, true);
                if (B.Mirror > 0 && !Afoot && !wide && !Board) k.El.Children.Insert(0, Still.Under(p, w, h, Math.Max(4, Fixed ? Math.Min(h * .5, (B.Gap - 2) * (Grown ? 2 : 1)) : h * .4), B.Mirror / 100, false));
                if (B.Style == "Wall" && hero && (shape == "Slant" || B.Text == "Logos")) Foot(k, g, w, h);
                if (wide) { k.Clip = new RectangleGeometry(new Rect(0, 0, w, h), Corner, Corner); k.El.Clip = k.Clip; k.El.RenderTransform = k.M; if (Lean > 0) Slice(k, g, w, h, Where(1, id, n).W, top.W); }
                else if (B.Line > 0)
                {
                    k.Ring = new WPath { Data = Shapes.Make(shape, w + 14, h + 14, Corner + 5), Stroke = T.Paint(B.LineInk == "Line" ? "Accent" : B.LineInk), StrokeThickness = B.Line, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-7, -7, -9, -9), Opacity = 0 }; // a little room to spare: a rounded size would cut its sides off
                    k.El.Children.Add(k.Ring);
                }
            }
            Clickable(k.El, delegate { P.FocusOn(this); if (k.Game == Cur) OpenIt(); else { World.Now.Sound("Move"); Turn(k.Game); } });
            return k;
        }

        /// <summary>The name at the foot of a tile; on a wall that grows, only on the open one and with what one wants to know about it.</summary>
        void Named(Card k, Game g, double w, double h, bool more)
        {
            Color a = T.Ink("Back"), z = a; a.A = 225; z.A = 0; LinearGradientBrush dark = new LinearGradientBrush(z, a, new Point(0, .45), new Point(0, 1)); dark.Freeze(); Grid all = new Grid { IsHitTestVisible = false }; all.Children.Add(new WPath { Data = Shapes.Make(B.Shape == "" ? "Soft" : B.Shape, w, h, Corner), Fill = dark });
            StackPanel two = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(22, 0, 16, 16) }; TextBlock t = Write(World.Now.Name(g.Title), more ? 30 : 21, T.Paint("Text"), true, true); t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = more ? 78 : 54; two.Children.Add(t); if (more) two.Children.Add(Write(string.Join("   \u00B7   ", new[] { World.Now.Name(g.Platform ?? ""), g.Hours }.Where(x => !string.IsNullOrEmpty(x))), 19, T.Paint("Quiet"), false));
            all.Children.Add(two); k.El.Children.Add(all); if (more) { k.Words = all; all.Opacity = 0; }
        }

        /// <summary>The logo of the game at the foot of its tile.</summary>
        void Foot(Card k, Game g, double w, double h)
        {
            Color a = T.Ink("Back"), z = a; a.A = 215; z.A = 0; LinearGradientBrush dark = new LinearGradientBrush(z, a, new Point(0, .35), new Point(0, 1)); dark.Freeze(); k.El.Children.Add(new WPath { Data = Shapes.Make(B.Shape == "" ? "Soft" : B.Shape, w, h, Corner), Fill = dark, IsHitTestVisible = false });
            Grid foot = new Grid { Width = w * (B.Shape == "Slant" ? .52 : .84), Height = h * (B.Shape == "Slant" ? .3 : .38), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, B.Shape == "Slant" ? h * .12 : 0, h * (B.Shape == "Slant" ? .09 : .07)), IsHitTestVisible = false }; k.El.Children.Add(foot);
            Pics.Get(Pics.Key(g, "Logo"), 0, null, delegate(BitmapSource s) { if (s != null) { foot.Children.Add(new Image { Source = s, Stretch = Stretch.Uniform }); return; } TextBlock t = Write(World.Now.Name(g.Title), 20, T.Paint("Text"), true, true); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; foot.Children.Add(t); }, 240, 90, true);
        }

        /// <summary>A slanted slice: dark at its foot, the logo of the game there, and a line of light beside the open one.</summary>
        void Slice(Card k, Game g, double w, double h, double thin, double open)
        {
            k.Clip.RadiusX = k.Clip.RadiusY = 0; k.Clip.Transform = new SkewTransform(-Math.Atan(.17) * 180 / Math.PI, 0, w / 2, h / 2);
            Color a = T.Ink("Back"), z = a; a.A = 225; z.A = 0; LinearGradientBrush dark = new LinearGradientBrush(z, a, new Point(0, .5), new Point(0, 1)); dark.Freeze(); k.El.Children.Add(new Border { Background = dark, IsHitTestVisible = false });
            Grid foot = new Grid { Width = Math.Max(20, thin * .84), Height = h * .13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, h * .11, h * .1), IsHitTestVisible = false }; k.Sign = foot; k.El.Children.Add(foot);
            Pics.Get(Pics.Key(g, "Logo"), 0, null, delegate(BitmapSource s) { if (s != null) { foot.Children.Add(new Image { Source = s, Stretch = Stretch.Uniform }); return; } TextBlock t = Write(World.Now.Name(g.Title), 25, T.Paint("Text"), true, true); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; foot.Children.Add(t); }, 300, 150, true);
            double x = (w + open) / 2 - 3; WPath line = new WPath { Data = new LineGeometry(new Point(x + h * .085, 0), new Point(x - h * .085, h)), Stroke = T.Paint("Accent"), StrokeThickness = 5, Opacity = 0, IsHitTestVisible = false }; k.Ring = line; k.El.Children.Add(line);
        }

        public override void AddTargets(List<Player.Target> all)
        {
            if (Planned) { foreach (Card k in cards.Values.Where(x => !x.Leaving).OrderBy(x => x.At)) { More.Spot q; if (plan != null && plan.TryGetValue(k.Game, out q)) all.Add(new Player.Target { Box = new Rect(B.X + q.X, B.Y + q.Y, q.See, q.H), Of = this, Game = k.Game }); } return; }
            if (B.Style != "Wall" || !Mine) { all.Add(new Player.Target { Box = B.Box, Of = this }); return; }
            int n = Math.Min(B.Count, P.Count);
            foreach (Card k in cards.Values.Where(x => !x.Leaving).OrderBy(x => x.At)) { Spot s = Where(k.At, k.Game, n); all.Add(new Player.Target { Box = new Rect(B.X + s.X, B.Y + s.Y, s.W, s.H), Of = this, Game = k.Game }); }
        }
        public override void Press() { if (Cnt > 0) OpenIt(); }
        bool Upright { get { return B.Style == "Column" || B.Style == "Names" || B.Style == "Reel"; } }
        public override bool Turnable(Nav n) { if (Grown && Mine) return n == Nav.Left || n == Nav.Right; return !Planned && (B.Style != "Wall" || !Mine) && (n == Nav.Up || n == Nav.Down) == Upright; }
        public override bool Step(int d)
        {
            if (Cnt == 0) return false; if (B.Style != "Names" && !Grown || !Mine) { Turn(Cur + d); return true; } // on a wall that opens the places shift: there it goes in the order of the games
            List<int> f = P.Found; int at = f.IndexOf(P.Now) + d;
            if (at < 0 || at >= f.Count) return false; // at the end the focus goes on to the next piece
            P.Pick(f[at]); return true;
        }
    }

    // ---------------------------------------------------------------------- the bar of places

    class BarView : View
    {
        public static readonly string[] Styles = { "Words", "Tabs", "Stops", "Tiles", "Index", "Pills", "Plain", "Icons", "Orbit", "Slants", "Growing", "Brush" };
        class Stop { public string Name; public SolidColorBrush Ink; public TextBlock Text; public Rect Box; public FrameworkElement Dot; }
        readonly List<Stop> stops = new List<Stop>();
        FrameworkElement mark; TranslateTransform move = new TranslateTransform(); ScaleTransform wide = new ScaleTransform(1, 1);
        double markW; bool first = true;

        public static List<string> Stops(Player p, string own)
        {
            if (own != "") { List<string> l = own.Split(',').Select(s => s.Trim()).Where(s => p.T.Pages.Any(x => x.Name == s)).ToList(); if (l.Count > 0) return l; }
            return p.T.Pages.Select(x => x.Name).Where(x => x != "Game page").ToList();
        }

        protected override void Build()
        {
            if (Drawn) { Signs(); return; }
            Canvas c = new Canvas(); In.Children.Add(c);
            List<string> names = Stops(P, B.Text); int n = names.Count; double x = 0, g = B.Gap;
            TextBlock[] made = names.Select(s => World.Now.T(s)).Select(s => Write(B.Caps ? s.ToUpper() : s, B.Size, null, B.Face == "Title", B.Bold)).ToArray();
            foreach (TextBlock t in made) t.Measure(new Size(9999, 999));
            double all = made.Sum(t => t.DesiredSize.Width), pad = B.Style == "Tabs" || B.Style == "Tiles" || B.Style == "Pills" ? B.Size * 1.7 : 0, tall = B.H / n;
            double start = B.Align == "Right" ? B.W - all - (g + pad) * n + g : B.Align == "Center" ? (B.W - all - (g + pad) * n + g) / 2 : 0;
            x = start;
            if (B.Style == "Stops") c.Children.Add(Place(new Border { Height = 2, Background = T.Paint("Line"), Width = B.W }, 0, 14));
            if (B.Style == "Pills") mark = new Border { Height = B.H, Background = T.Paint("Text/18"), CornerRadius = new CornerRadius(B.H / 2), Width = markW = 100 };
            else if (B.Style == "Words" || B.Style == "Plain") mark = new Border { Height = B.Style == "Plain" ? 0 : 4, Background = T.Paint("Accent"), Width = markW = 100 };
            else if (B.Style == "Tabs" || B.Style == "Tiles") mark = new WPath { Data = Shapes.Make(B.Style == "Tiles" ? "Sharp" : Shape, markW = 100, B.H, Corner), Fill = T.Paint("Text"), Stretch = Stretch.Fill, Width = 100, Height = B.H };
            else if (B.Style == "Stops") mark = new WPath { Data = Geometry.Parse("M15,0 L30,15 15,30 0,15 Z"), Fill = T.Paint("Accent"), Width = 30, Height = 30 };
            else mark = new Border { Width = 5, Height = tall * .56, Background = T.Paint("Accent") };
            TransformGroup tg = new TransformGroup(); tg.Children.Add(wide); tg.Children.Add(move); mark.RenderTransform = tg;
            for (int i = 0; i < n; i++)
            {
                Stop s = new Stop { Name = names[i], Ink = new SolidColorBrush(T.Ink("Quiet")), Text = made[i] };
                double w = made[i].DesiredSize.Width, h = made[i].DesiredSize.Height; s.Text.Foreground = s.Ink;
                if (B.Style == "Stops")
                {
                    double each = B.W / n; s.Box = new Rect(i * each, 0, each, B.H);
                    s.Dot = new WPath { Data = Geometry.Parse("M7,0 L14,7 7,14 0,7 Z"), Fill = T.Paint("Back"), Stroke = T.Paint("Quiet"), StrokeThickness = 2 };
                    Place(s.Dot, i * each + each / 2 - 7, 8); Place(s.Text, i * each + (each - w) / 2, 38);
                }
                else if (B.Style == "Index")
                {
                    s.Box = new Rect(0, i * tall, B.W, tall); Place(s.Text, 26, i * tall + (tall - h) / 2);
                }
                else
                {
                    s.Box = new Rect(x, 0, w + pad, B.H); Place(s.Text, x + pad / 2, (B.H - h) / 2); x += w + pad + g;
                    if (B.Style == "Tiles") c.Children.Add(Place(new Border { Width = s.Box.Width, Height = B.H, Background = T.Paint("Panel"), CornerRadius = new CornerRadius(Math.Min(4, Corner)) }, s.Box.X, 0));
                }
                stops.Add(s);
            }
            foreach (Stop s in stops) if (s.Dot != null) c.Children.Add(s.Dot);
            c.Children.Add(mark);
            foreach (Stop s in stops)
            {
                c.Children.Add(s.Text); Stop k = s;
                Border hit = new Border { Background = Brushes.Transparent, Width = s.Box.Width, Height = s.Box.Height };
                hit.MouseEnter += delegate { if (k.Name != P.Place) A.Tint(k.Ink, T.Ink("Text"), P.Ms(140)); }; hit.MouseLeave += delegate { Inks(); };
                Clickable(hit, delegate { World.Now.Sound("Open"); P.Open(k.Name); });
                c.Children.Add(Place(hit, s.Box.X, s.Box.Y));
            }
            Moved(); first = false;
        }
        static FrameworkElement Place(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); return e; }

        // ---------------------------------------------- bars with signs: they are laid out again whenever another page opens

        bool Drawn { get { return B.Style == "Icons" || B.Style == "Orbit" || B.Style == "Slants" || B.Style == "Growing" || B.Style == "Brush"; } }
        class Plate { public string Name; public Border Box; public TextBlock Word, Sign; public SolidColorBrush Ink, Fill; public double Text; public FrameworkElement Under, Dark, Light; public ScaleTransform Grow; }
        readonly List<Plate> plates = new List<Plate>();
        void Signs()
        {
            Canvas c = new Canvas(); In.Children.Add(c); bool orbit = B.Style == "Orbit", icons = B.Style == "Icons"; List<string> names = Stops(P, B.Text); double each = B.W / names.Count, ball = B.H * .46;
            if (orbit) { WPath way = new WPath { Data = new PathGeometry(new[] { new PathFigure(new Point(-each, 0), new PathSegment[] { new QuadraticBezierSegment(new Point(B.W / 2, ball * .72 + ball * .4), new Point(B.W + each, 0), true) }, false) }), Stroke = More.Clear(T.Ink("Accent"), 0, 0, .7, .3, .7, .7, 0, 1), StrokeThickness = 2 }; c.Children.Add(way); }
            for (int i = 0; i < names.Count; i++)
            {
                Plate p = new Plate { Name = names[i], Ink = new SolidColorBrush(T.Ink("Text")), Fill = new SolidColorBrush(Colors.Transparent) }; plates.Add(p);
                p.Word = Write(World.Now.T(names[i]), B.Size, p.Ink, B.Face == "Title", B.Bold); p.Word.TextTrimming = TextTrimming.None; p.Sign = More.Letter(names[i], B.Size * (orbit ? .95 : 1.05), p.Ink); p.Sign.VerticalAlignment = VerticalAlignment.Center;
                p.Word.Measure(new Size(999, 999)); p.Text = p.Word.DesiredSize.Width; Plate k = p;
                if (B.Style == "Brush") // below each other; a stroke of the brush lies under the page one is on
                {
                    double tall = B.H / names.Count, pic = B.Size * 1.7; int sign = More.Sign(names[i])[0]; Canvas one = new Canvas { Width = B.W, Height = tall, Background = Brushes.Transparent };
                    p.Under = new WPath { Data = Shapes.Make("Brush stroke", B.W, tall - 8, 0), Fill = T.Paint("Accent"), RenderTransform = p.Grow = new ScaleTransform(0, 1) }; one.Children.Add(Place(p.Under, 0, 4));
                    p.Dark = GStudio.Signs.Of(sign, pic, false); p.Light = GStudio.Signs.Of(sign, pic, true); p.Light.Opacity = 0; one.Children.Add(Place(p.Dark, 24, (tall - pic) / 2)); one.Children.Add(Place(p.Light, 24, (tall - pic) / 2)); one.Children.Add(Place(p.Word, 24 + pic + B.Size * .75, (tall - p.Word.DesiredSize.Height) / 2));
                    one.MouseEnter += delegate { if (k.Name != at) A.Tint(k.Ink, T.Ink("Accent"), P.Ms(140)); }; one.MouseLeave += delegate { if (k.Name != at) A.Tint(k.Ink, T.Ink("Text"), P.Ms(200)); };
                    Clickable(one, delegate { World.Now.Sound("Open"); P.Open(k.Name); }); c.Children.Add(Place(one, 0, i * tall)); continue;
                }
                if (B.Style == "Growing") // the page one is on is written large
                {
                    double tall = p.Word.DesiredSize.Height; p.Word.RenderTransformOrigin = new Point(0, .78); p.Word.RenderTransform = new ScaleTransform(1, 1); Canvas both = new Canvas { Height = B.H }; both.Children.Add(Place(p.Word, 0, (B.H - tall) / 2)); p.Box = new Border { Height = B.H, Background = p.Fill, Child = both };
                    p.Box.MouseEnter += delegate { if (k.Name != at) A.Tint(k.Ink, T.Ink("Accent"), P.Ms(140)); }; p.Box.MouseLeave += delegate { if (k.Name != at) A.Tint(k.Ink, T.Ink("Quiet"), P.Ms(200)); };
                    Clickable(p.Box, delegate { World.Now.Sound("Open"); P.Open(k.Name); }); c.Children.Add(Place(p.Box, 0, 0)); continue;
                }
                if (orbit)
                {
                    double x = each * (i + .5), t = names.Count < 2 ? 0 : i / (double)(names.Count - 1) * 2 - 1, y = ball * .56 + (1 - t * t) * ball * .16;
                    p.Sign.HorizontalAlignment = HorizontalAlignment.Center; p.Box = new Border { Width = ball, Height = ball, CornerRadius = new CornerRadius(ball / 2), Child = p.Sign, Background = p.Fill, BorderBrush = T.Paint("Accent/60"), BorderThickness = new Thickness(1.5), RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, 1) };
                    Border under = new Border { Width = ball, Height = ball, CornerRadius = new CornerRadius(ball / 2), Background = T.Paint("Back") }; c.Children.Add(Place(under, x - ball / 2, y - ball / 2)); c.Children.Add(Place(p.Box, x - ball / 2, y - ball / 2)); c.Children.Add(Place(p.Word, x - p.Text / 2, y + ball * .62));
                    Border all = new Border { Width = each, Height = B.H, Background = Brushes.Transparent }; Clickable(all, delegate { World.Now.Sound("Open"); P.Open(k.Name); }); c.Children.Add(Place(all, i * each, 0)); continue;
                }
                StackPanel r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = icons ? HorizontalAlignment.Left : HorizontalAlignment.Center }; p.Word.Margin = new Thickness(B.Size * .55, 0, 0, 0); r.Children.Add(p.Sign); r.Children.Add(p.Word); if (icons) p.Sign.Margin = new Thickness(B.H * .675 - B.Size * .92, 0, 0, 0);
                p.Box = new Border { Height = B.H, Background = p.Fill, ClipToBounds = icons };
                if (icons) { p.Box.Child = r; p.Box.CornerRadius = new CornerRadius(B.H * .42); p.Box.BorderBrush = T.Paint("Accent/45"); p.Box.BorderThickness = new Thickness(1.5); }
                else
                {
                    Grid g = new Grid(); g.Children.Add(new Border { BorderBrush = T.Paint("Line"), BorderThickness = new Thickness(0, 0, 1.5, 0) }); Border light = new Border { Height = 4, Background = T.Paint("Accent"), VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0, Tag = "light" }; g.Children.Add(light);
                    r.RenderTransform = new SkewTransform(9.65, 0); r.RenderTransformOrigin = new Point(.5, .5); g.Children.Add(r); p.Box.Child = g; p.Box.RenderTransform = new SkewTransform(-9.65, 0); p.Box.RenderTransformOrigin = new Point(.5, .5);
                }
                Clickable(p.Box, delegate { World.Now.Sound("Open"); P.Open(k.Name); }); c.Children.Add(Place(p.Box, 0, 0));
            }
            Moved(); first = false;
        }
        void Lay2()
        {
            if (plates.Any(k => k.Name == P.Place)) at = P.Place; int ms = first ? 0 : P.Ms(360); double g = B.Style == "Icons" ? B.Gap : 0;
            if (B.Style == "Brush")
            {
                foreach (Plate p in plates) { bool on = p.Name == at; A.To(p.Grow, ScaleTransform.ScaleXProperty, on ? 1 : 0, ms); A.To(p.Light, OpacityProperty, on ? 1 : 0, ms); A.To(p.Dark, OpacityProperty, on ? 0 : 1, ms); A.Tint(p.Ink, T.Ink(on && Check.Contrast(T.Ink("Panel"), T.Ink("Accent")) > Check.Contrast(T.Ink("Text"), T.Ink("Accent")) ? "Panel" : "Text"), ms); }
                return;
            }
            if (B.Style == "Growing")
            {
                const double large = 1.7; Func<Plate, double> room = delegate(Plate p) { return p.Text * (p.Name == at ? large : 1) + B.Gap; }; double sum = plates.Sum(room) - B.Gap, left = B.Align == "Center" ? (B.W - sum) / 2 : B.Align == "Right" ? B.W - sum : 0;
                foreach (Plate p in plates) { bool on = p.Name == at; ScaleTransform s = (ScaleTransform)p.Word.RenderTransform; A.To(s, ScaleTransform.ScaleXProperty, on ? large : 1, ms); A.To(s, ScaleTransform.ScaleYProperty, on ? large : 1, ms); p.Box.Width = room(p); A.To(p.Box, Canvas.LeftProperty, left, ms); left += room(p); A.Tint(p.Ink, T.Ink(on ? "Text" : "Quiet"), ms); }
                return;
            }
            Func<Plate, double> wide = delegate(Plate p) { return B.Style == "Icons" ? (p.Name == at ? B.H * 1.35 + p.Text + B.Size * .8 : B.H * 1.35) : p.Text + B.Size * (p.Name == at ? 4.4 : 3.5); };
            double all = plates.Sum(wide) + g * (plates.Count - 1), x = B.Align == "Center" ? (B.W - all) / 2 : B.Align == "Right" ? B.W - all : 0;
            foreach (Plate p in plates)
            {
                bool on = p.Name == at;
                if (B.Style == "Orbit") { A.Tint(p.Fill, on ? T.Ink("Accent") : T.Ink("Panel/70"), ms); p.Sign.Foreground = T.Paint(on ? "Back" : "Text"); p.Ink.Color = T.Ink(on ? "Text" : "Quiet"); ScaleTransform s = (ScaleTransform)p.Box.RenderTransform; A.To(s, ScaleTransform.ScaleXProperty, on ? 1.15 : .84, ms); A.To(s, ScaleTransform.ScaleYProperty, on ? 1.15 : .84, ms); continue; }
                double w = wide(p); if (ms <= 0) { p.Box.BeginAnimation(WidthProperty, null); p.Box.Width = w; } else A.To(p.Box, WidthProperty, w, ms); A.To(p.Box, Canvas.LeftProperty, x, ms); x += w + g;
                bool icons = B.Style == "Icons"; Color fill = T.Ink(icons ? (on ? "Accent" : "Panel/80") : "Panel"); if (!icons && !on) fill.A = 0; A.Tint(p.Fill, fill, ms); A.Tint(p.Ink, T.Ink(on ? (icons ? "Back" : "Text") : icons ? "Text" : "Quiet"), ms);
                if (icons) A.To(p.Word, OpacityProperty, on ? 1 : 0, ms); else foreach (Border l in ((Grid)p.Box.Child).Children.OfType<Border>().Where(b => "light".Equals(b.Tag))) A.To(l, OpacityProperty, on ? 1 : 0, ms);
            }
        }

        string at;
        void Inks()
        {
            bool filled = B.Style == "Tabs" || B.Style == "Tiles";
            foreach (Stop s in stops) A.Tint(s.Ink, T.Ink(s.Name == at ? (filled ? "Back" : "Text") : "Quiet"), first ? 0 : P.Ms(200));
        }
        public override void Moved()
        {
            if (Drawn) { Lay2(); return; }
            Stop s = stops.FirstOrDefault(k => k.Name == P.Place);
            if (s == null && at == null) { mark.Opacity = 0; Inks(); return; } // the game page keeps the place it was opened from
            if (s == null) return;
            at = s.Name; mark.Opacity = 1;
            int ms = first ? 0 : P.Ms(420);
            double x = s.Box.X, y = 0;
            if (B.Style == "Stops") x = s.Box.X + s.Box.Width / 2 - 15;
            else if (B.Style == "Index") { x = 0; y = s.Box.Y + s.Box.Height * .22; }
            else if (B.Style == "Pills") A.To(mark, WidthProperty, s.Box.Width, ms, 0, null, ms > 0 ? (double?)mark.Width : null);
            else { A.To(wide, ScaleTransform.ScaleXProperty, s.Box.Width / markW, ms); if (B.Style == "Words") y = B.H - 4; }
            A.To(move, TranslateTransform.XProperty, x, ms); A.To(move, TranslateTransform.YProperty, y, ms);
            Inks();
        }
    }

    // ---------------------------------------------------------------------- small pieces

    class BoxView : View
    {
        /// <summary>A plate that belongs to a place in a list is not there when nothing is in that place.</summary>
        void There() { if (B.Pinned && !B.Hidden) Visibility = P.ItemOf(B) == null ? Visibility.Hidden : Visibility.Visible; }
        public override void Changed(int step) { There(); } ScaleTransform zoom; public override void Moved() { if (zoom != null) { A.To(zoom, ScaleTransform.ScaleXProperty, LanternFigure.At(P.Place), P.Ms(900)); A.To(zoom, ScaleTransform.ScaleYProperty, LanternFigure.At(P.Place), P.Ms(900)); } }
        /// <summary>A large soft shade. Drawn by Windows it has fine stripes on a smooth sky; here every step is scattered, so the eye sees none.</summary>
        static Brush Even(Color c, string to, double w, double h)
        {
            const int k = 128; bool across = to == "To right" || to == "To left", back = to == "To left" || to == "To top"; int n = (int)Math.Max(16, Math.Min(4000, across ? w : h)), W = across ? n + 4 : k, H = across ? k : n + 4; double u = (across ? w : h) / n; byte[] px = new byte[W * H * 4];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                double t = Math.Max(0, Math.Min(1, ((across ? x : y) - 1.5) / n)); if (back) t = 1 - t; double v = c.A * (1 - t * t * (3 - 2 * t)); int i = (y * W + x) * 4; px[i] = c.B; px[i + 1] = c.G; px[i + 2] = c.R; px[i + 3] = (byte)(t >= 1 ? 0 : Math.Max(0, Math.Min(255, Math.Floor(v + Scene.Hash(x, y, 77)))));
            }
            ImageBrush b = new ImageBrush(Scene.Done(px, W, H)) { Stretch = Stretch.Fill, TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = across ? new Rect(-2 * u, 0, w + 4 * u, k) : new Rect(0, -2 * u, k, h + 4 * u) }; b.Freeze(); return b;
        }

        protected override void Build()
        {
            if (P.Live) IsHitTestVisible = false; // what lies under a shade can still be clicked
            if (B.Name == "Lantern") { In.Children.Add(LanternFigure.Make(P, out zoom)); return; } There();
            Brush f = T.Paint(B.Fill);
            if (B.Style != "" && B.Style != "Full")
            {
                Color a = T.Ink(B.Fill), z = a; z.A = 0;
                LinearGradientBrush g = new LinearGradientBrush();
                g.StartPoint = B.Style == "To right" ? new Point(0, 0) : B.Style == "To left" ? new Point(1, 0) : B.Style == "To top" ? new Point(0, 1) : new Point(0, 0);
                g.EndPoint = B.Style == "To right" ? new Point(1, 0) : B.Style == "To left" ? new Point(0, 0) : B.Style == "To top" ? new Point(0, 0) : new Point(0, 1);
                for (int i = 0; i <= 8; i++) { double t = i / 8.0; Color m = a; m.A = (byte)(a.A * (1 - t * t * (3 - 2 * t))); g.GradientStops.Add(new GradientStop(m, t)); }
                f = B.W > 300 || B.H > 300 ? Even(a, B.Style, B.W, B.H) : g;
            }
            string cut = B.Shape == "" || B.Shape == "Word" ? "Soft" : B.Shape; Under(In, cut, B.W, B.H);
            WPath p = new WPath { Data = Shapes.Make(cut, B.W, B.H, Corner), Fill = f };
            if (B.Line > 0) { p.Stroke = T.Paint(B.LineInk); p.StrokeThickness = B.Line; }
            In.Children.Add(p); Over(In, cut, B.W, B.H);
        }
    }

    class KeysView : View
    {
        int drawn;
        public override void Changed(int step) { if (drawn != World.Now.Keys) { In.Children.Clear(); Build(); } }
        protected override void Build()
        {
            drawn = World.Now.Keys;
            StackPanel r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = B.Align == "Right" ? HorizontalAlignment.Right : B.Align == "Center" ? HorizontalAlignment.Center : HorizontalAlignment.Left };
            foreach (string pair in (B.Text == "" ? "Enter:Choose|Space:Play|F2:Options|Esc:Back|Tab:Next page" : B.Text).Split('|'))
            {
                string[] k = pair.Split(':'); if (B.Style == "Under") { Below(r, k); continue; }
                FrameworkElement real = World.Now.Key(k[0], B.Size * 1.5);
                if (real != null) // the launcher draws the button of whatever is in use, and it can be clicked
                {
                    string name = k[0]; StackPanel one = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Margin = new Thickness(0, 0, 34, 0) }; real.Margin = new Thickness(0, 0, 10, 0); real.VerticalAlignment = VerticalAlignment.Center;
                    one.Children.Add(real); one.Children.Add(Write(World.Now.T(k.Length > 1 ? k[1] : ""), B.Size, T.Paint("Quiet"), false)); Clickable(one, delegate { World.Now.Pressed(P, name); }); r.Children.Add(one); continue;
                }
                TextBlock cap = Write(k[0], B.Size * .82, T.Paint("Text"), false, true), word = Write(World.Now.T(k.Length > 1 ? k[1] : ""), B.Size, T.Paint("Quiet"), false);
                if (B.Style == "Plain") { cap.Margin = new Thickness(0, 0, 10, 0); r.Children.Add(cap); }
                else if (B.Style == "Solid") { cap.Foreground = T.Paint("Back"); r.Children.Add(new Border { Child = cap, Background = T.Paint("Text"), CornerRadius = new CornerRadius(7), Padding = new Thickness(11, 3, 11, 5), Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center }); }
                else r.Children.Add(new Border { Child = cap, BorderBrush = T.Paint("Quiet"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(Math.Min(8, T.Corner)), Padding = new Thickness(10, 2, 10, 4), Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center });
                word.Margin = new Thickness(0, 0, 34, 0); r.Children.Add(word);
            }
            In.Children.Add(r);
        }
        /// <summary>Every word under its key.</summary>
        void Below(StackPanel r, string[] k)
        {
            StackPanel one = new StackPanel { Background = Brushes.Transparent, Margin = new Thickness(16, 0, 16, 0), MinWidth = 56 }; FrameworkElement cap = World.Now.Key(k[0], B.Size * 1.5); string name = k[0];
            if (cap == null) cap = new Border { Child = Write(k[0], B.Size * .82, T.Paint("Text"), false, true), BorderBrush = T.Paint("Quiet"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(Math.Min(8, T.Corner)), Padding = new Thickness(9, 1, 9, 2) }; else Clickable(one, delegate { World.Now.Pressed(P, name); });
            cap.HorizontalAlignment = HorizontalAlignment.Center; TextBlock word = Write(World.Now.T(k.Length > 1 ? k[1] : ""), B.Size, T.Paint("Quiet"), false); word.HorizontalAlignment = HorizontalAlignment.Center; one.Children.Add(cap); one.Children.Add(word); r.Children.Add(one);
        }
    }

    class SwitchView : View
    {
        SolidColorBrush line, face, knob, name; TranslateTransform slide = new TranslateTransform(); ScaleTransform level = new ScaleTransform(1, 1); TextBlock number; bool on; int value; WPath back;
        Row row; TextBlock says;
        bool Card { get { return B.Style == "Card"; } } // a plate of its own
        bool Told { get { return row != null && (B.Style == "Card" || B.Style == "Told"); } } // what it is about stands under its name
        string Soft { get { return B.Ink == "Text" ? "Quiet" : B.Ink + "/72"; } }
        bool Free { get { return row != null && row.Level == null && row.Is == null; } } // a line with a word at its end
        bool Level { get { return row != null ? row.Level != null : B.Style == "Level"; } }
        void Read() { if (row == null) return; if (row.Level != null) value = Math.Max(0, Math.Min(10, row.Level())); if (row.Is != null) on = row.Is(); }
        protected override void Build()
        {
            row = P.RowOf(B); on = B.On; value = Math.Min(10, B.Count); Read(); says = null; slide = new TranslateTransform(); level = new ScaleTransform(1, 1);
            Visibility = B.Hidden ? Visibility.Collapsed : B.Pinned && row == null ? Visibility.Hidden : Visibility.Visible; if (B.Pinned && row == null) return;
            In.Background = Brushes.Transparent;
            name = new SolidColorBrush(T.Ink(B.Ink));
            if (Card) In.Children.Add(new WPath { Data = Shapes.Make(T.Shape == "Leaf" ? "Leaf" : "Soft", B.W, B.H, Corner), Fill = T.Paint(B.Fill) });
            back = new WPath { Data = Shapes.Make(Card && T.Shape == "Leaf" ? "Leaf" : "Soft", B.W, B.H, Corner), Fill = T.Paint(T.Mark == "Edge" ? "Text" : "Accent"), Opacity = 0 };
            In.Children.Add(back);
            TextBlock t = Write(row != null ? World.Now.Name(row.Name) : World.Now.T(B.Text), B.Size, name, B.Face == "Title"); t.Margin = new Thickness(Card ? 30 : 22, 0, Free ? B.W * .4 : 300, 0);
            if (Told && !string.IsNullOrEmpty(row.About)) { StackPanel two = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = t.Margin }; t.Margin = new Thickness(0); two.Children.Add(t); two.Children.Add(Write(World.Now.Name(row.About), Math.Max(16, B.Size * .68), T.Paint(Soft), false)); In.Children.Add(two); } else In.Children.Add(t);
            line = new SolidColorBrush(T.Ink("Line")); face = new SolidColorBrush(); knob = new SolidColorBrush();
            if (!Card) In.Children.Add(new Border { Height = 1, Background = line, VerticalAlignment = VerticalAlignment.Bottom });
            if (Free)
            {
                says = Write(World.Now.Name(row.Value()), B.Size * .9, T.Paint(Soft), false); says.HorizontalAlignment = HorizontalAlignment.Right; says.Margin = new Thickness(B.W * .5, 0, 22, 0); In.Children.Add(says);
                Wire(); return;
            }
            Canvas c = new Canvas { Width = Level ? 260 : 76, Height = 36, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 22, 0) };
            string sh = T.Shape == "Word" ? "Sharp" : T.Shape == "Flag" ? "Cut" : T.Shape;
            if (Level)
            {
                Border rail = new Border { Width = 200, Height = 6, Background = T.Paint("Line"), CornerRadius = new CornerRadius(3) }, fill = new Border { Width = 200, Height = 6, Background = T.Paint("Accent"), CornerRadius = new CornerRadius(3), RenderTransform = level };
                Canvas.SetTop(rail, 15); Canvas.SetTop(fill, 15); c.Children.Add(rail); c.Children.Add(fill);
                number = Write("", B.Size * .9, T.Paint(B.Ink), false); Canvas.SetLeft(number, 222); c.Children.Add(number);
            }
            else
            {
                c.Children.Add(new WPath { Data = Shapes.Make(sh, 76, 36, Math.Min(Corner, 14)), Fill = face });
                WPath k = new WPath { Data = Shapes.Make(sh, 30, 28, Math.Min(Corner, 10)), Fill = knob, RenderTransform = slide }; Canvas.SetTop(k, 4); c.Children.Add(k);
            }
            In.Children.Add(c);
            Wire(); Show(0);
        }
        bool wired;
        void Wire() { if (wired) return; wired = true; Clickable(this, delegate { P.FocusOn(this); Press(); }); }
        void Show(int ms)
        {
            if (Free) { says.Text = World.Now.Name(row.Value()); return; }
            if (Level) { number.Text = value.ToString(); A.To(level, ScaleTransform.ScaleXProperty, value / 10.0, ms); return; }
            A.To(slide, TranslateTransform.XProperty, on ? 42 : 4, ms); A.Tint(face, T.Ink(on ? "Accent" : "Line"), ms); A.Tint(knob, T.Ink(on ? "Back" : "Quiet"), ms);
        }
        void Put(int d) { World.Now.Sound(d == 0 ? (on && !Free && !Level ? "Switch off" : "Select") : "Move"); Row r = row; r.Change(d); if (row == r && Parent != null) { Read(); Show(P.Ms(220)); } }
        public override void Changed(int step)
        {
            if (!B.Pinned) return;
            if (P.RowOf(B) != row) { bool f = focused; In.Children.Clear(); In.Background = null; focused = false; Build(); if (row != null) { Focus(f); if (step != 0 && P.Live) A.To(In, OpacityProperty, 1, 260, 0, null, 0); } }
            else if (row != null) { Read(); Show(P.Ms(220)); }
        }
        public override void Press() { if (row != null) { Put(0); return; } if (Level) value = value >= 10 ? 0 : value + 1; else on = !on; Show(P.Ms(260)); }
        public override void Focus(bool f) { if (f == focused || back == null || (B.Pinned && row == null)) return; focused = f; A.To(back, OpacityProperty, f ? .16 : 0, P.Ms(180)); A.Tint(line, T.Ink(f ? "Accent" : "Line"), P.Ms(180)); }
        public override bool Turnable(Nav n) { return (row != null ? row.Turns : Level) && (n == Nav.Left || n == Nav.Right); }
        public override bool Step(int d) { if (row != null) { Put(d); return true; } value = Math.Max(0, Math.Min(10, value + d)); Show(P.Ms(200)); return true; }
        public override void AddTargets(List<Player.Target> all) { if (B.Pinned && row == null) return; all.Add(new Player.Target { Box = B.Box, Of = this, Item = B.Pinned }); }
    }

    class FieldView : View
    {
        TextBlock t; Border caret;
        protected override void Build()
        {
            if (B.Style == "Plate") In.Children.Add(new WPath { Data = Shapes.Make(T.Shape == "Word" ? "Sharp" : T.Shape, B.W, B.H, Corner), Fill = T.Paint(B.Fill) });
            else In.Children.Add(new Border { Height = 3, Background = T.Paint("Accent"), VerticalAlignment = VerticalAlignment.Bottom });
            StackPanel r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(B.Style == "Plate" ? 30 : 0, 0, 0, 0) };
            t = Write("", B.Size, null, B.Face == "Title", B.Bold);
            caret = new Border { Width = 3, Height = B.Size, Background = T.Paint("Accent"), Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            r.Children.Add(t); r.Children.Add(caret); In.Children.Add(r);
            if (P.Live) caret.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(620)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            Changed(0);
        }
        public override void Changed(int step) { bool e = P.Query == ""; t.Text = e ? World.Now.T(B.Text) : P.Query; t.Foreground = T.Paint(e ? "Quiet" : "Text"); }
    }

    // ---------------------------------------------------------------------- drawn pieces

    class ArtView : View
    {
        public static readonly string[] Styles = { "Panes", "Contours", "Route", "Threads", "Rules", "Ring", "Globe", "Orbits", "Arc", "Dial", "Strands" };
        public static readonly string[] RingParts = { "Whole", "Behind", "Before", "Mark" };
        public static readonly string[] Patterns = { "Steps", "Window", "Doors", "Mosaic", "Slots", "Arches" };
        readonly List<Melt> panes = new List<Melt>();

        static double[][] Pattern(string name) // left, top, width, height of 1000
        {
            switch (name)
            {
                case "Window": return new[] { new double[] { 0, 0, 620, 600 }, new double[] { 620, 0, 380, 380 }, new double[] { 620, 380, 380, 620 }, new double[] { 0, 600, 300, 400 }, new double[] { 300, 600, 320, 400 } };
                case "Arches": return new[] { new double[] { 0, 120, 285, 880 }, new double[] { 301, 0, 371, 1000 }, new double[] { 688, 108, 312, 892 } };
                case "Doors": return new[] { new double[] { 0, 0, 330, 1000 }, new double[] { 330, 0, 340, 1000 }, new double[] { 670, 0, 330, 1000 } };
                case "Mosaic": return new[] { new double[] { 0, 0, 400, 500 }, new double[] { 400, 0, 250, 300 }, new double[] { 650, 0, 350, 650 }, new double[] { 0, 500, 200, 500 }, new double[] { 200, 500, 200, 500 }, new double[] { 400, 300, 250, 700 }, new double[] { 650, 650, 350, 350 } };
                case "Slots": return Enumerable.Range(0, 9).Select(i => new double[] { i * 1000 / 9.0, 0, 1000 / 9.0, 1000 }).ToArray();
                default: return new[] { new double[] { 0, 190, 170, 620 }, new double[] { 170, 90, 200, 800 }, new double[] { 370, 0, 270, 1000 }, new double[] { 640, 70, 200, 840 }, new double[] { 840, 180, 160, 640 } };
            }
        }

        protected override void Build()
        {
            if (P.Live) IsHitTestVisible = false;
            Canvas c = new Canvas(); In.Children.Add(c);
            if (B.Style == "Ring") // the ring of the G-Port mark; "Mark" with its ball
            {
                double k = B.W / 1210; Canvas m = new Canvas { RenderTransform = new ScaleTransform(k, B.H / 817) }; if (World.Now.Rtl) m.RenderTransform = new MatrixTransform(-k, 0, 0, B.H / 817, B.W, 0); m.Children.Add(new WPath { Data = More.RingPart(B.Text), Fill = More.Metal(T.Ink(B.Ink)) });
                if (B.Text == "Mark") m.Children.Add(new WPath { Data = new EllipseGeometry(new Point(620, 384), 92, 92), Fill = T.Paint(B.Ink) }); c.Children.Add(m);
            }
            else if (B.Style == "Globe") More.Globe(c, B.W, B.H);
            else if (B.Style == "Orbits") for (int i = 0; i < Math.Max(1, B.Count); i++)
                { double t = (i + 1.0) / Math.Max(1, B.Count), w = B.W * t, h = B.H * t; c.Children.Add(new WPath { Data = new EllipseGeometry(new Point(B.W / 2, B.H / 2), w / 2, h / 2), Stroke = T.Paint(B.Ink), StrokeThickness = Math.Max(1, B.Line) }); }
            else if (B.Style == "Strands") c.Children.Add(new WPath { Data = More.Strands(B.W, B.H), Stroke = T.Paint(B.Ink), StrokeThickness = Math.Max(.6, B.Line), CacheMode = new BitmapCache() });
            else if (B.Style == "Arc") // a thin line of light
            {
                bool side = B.Text == "Side"; PathGeometry g = new PathGeometry(new[] { side ? new PathFigure(new Point(0, 0), new PathSegment[] { new QuadraticBezierSegment(new Point(B.W * 2, B.H / 2), new Point(0, B.H), true) }, false) : new PathFigure(new Point(0, B.H), new PathSegment[] { new QuadraticBezierSegment(new Point(B.W / 2, -B.H), new Point(B.W, B.H), true) }, false) }); g.Freeze();
                foreach (double[] a in new[] { new[] { 7.0, .10 }, new[] { 3.4, .22 }, new[] { 1.0, 1 } }) { Brush b = More.Clear(T.Ink(B.Ink), 0, 0, a[1], .4, a[1], .6, 0, 1); if (side) { LinearGradientBrush u = (LinearGradientBrush)b.Clone(); u.EndPoint = new Point(0, 1); b = u; } c.Children.Add(new WPath { Data = g, Stroke = b, StrokeThickness = Math.Max(1, B.Line) * a[0] }); }
            }
            else if (B.Style == "Dial") Dial(c);
            else if (B.Style == "Panes" || B.Style == "")
            {
                foreach (double[] q in Pattern(B.Text))
                {
                    double g = B.Gap / 2, x = q[0] * B.W / 1000, y = q[1] * B.H / 1000, w = q[2] * B.W / 1000, h = q[3] * B.H / 1000;
                    Rect r = new Rect(x + (x > 1 ? g : 0), y + (y > 1 ? g : 0), 1, 1);
                    r.Width = Math.Max(2, x + w - (x + w < B.W - 1 ? g : 0) - r.X); r.Height = Math.Max(2, y + h - (y + h < B.H - 1 ? g : 0) - r.Y);
                    string cut = B.Text == "Arches" ? "Arch" : B.Shape == "" ? "Soft" : B.Shape; Melt m = new Melt { P = P, Form = Shapes.Make(cut, r.Width, r.Height, Corner) };
                    m.Look = delegate(BitmapSource s) // one picture seen through all of them
                    {
                        Game k = P.ItemOf(B) ?? new Game();
                        ImageBrush whole = Shapes.Crop(s, B.W, B.H, k.FocusX + B.MoveX, k.FocusY + B.MoveY, B.Zoom); Rect v = whole.Viewbox; double at = World.Now.Rtl ? B.W - r.X - r.Width : r.X;
                        whole.Viewbox = new Rect(v.X + v.Width * at / B.W, v.Y + v.Height * r.Y / B.H, v.Width * r.Width / B.W, v.Height * r.Height / B.H);
                        return whole;
                    };
                    Canvas.SetLeft(m, r.X); Canvas.SetTop(m, r.Y); Canvas low = new Canvas(), up = new Canvas(); foreach (Canvas z in new[] { low, up }) { Canvas.SetLeft(z, r.X); Canvas.SetTop(z, r.Y); } Under(low, cut, r.Width, r.Height); Over(up, cut, r.Width, r.Height); if (low.Children.Count > 0) c.Children.Add(low); c.Children.Add(m); if (up.Children.Count > 0) c.Children.Add(up); panes.Add(m);
                }
                Show(1);
            }
            else if (B.Style == "Contours")
            {
                c.Children.Add(new WPath { Data = Contours((int)B.Size), Stroke = T.Paint(B.Ink), StrokeThickness = Math.Max(1, B.Line), RenderTransform = new ScaleTransform(B.W / 1920, B.H / 1080), CacheMode = new BitmapCache() });
            }
            else if (B.Style == "Route")
            {
                WPath p = new WPath { Data = B.Text == "Down" ? new LineGeometry(new Point(0, 0), new Point(B.W, B.H)) : new LineGeometry(new Point(0, B.H), new Point(B.W, 0)), Stroke = T.Paint(B.Ink), StrokeThickness = Math.Max(1, B.Line), StrokeDashArray = new DoubleCollection { 5, 5 } };
                if (B.H < 6) p.Data = new LineGeometry(new Point(0, B.H / 2), new Point(B.W, B.H / 2));
                c.Children.Add(p);
            }
            else if (B.Style == "Threads")
            {
                StreamGeometry s = new StreamGeometry();
                using (StreamGeometryContext k = s.Open()) for (int i = 0; i < 46; i++)
                    {
                        double u = i / 45.0; k.BeginFigure(new Point(0, B.H * (.75 + .2 * u)), false, false);
                        k.BezierTo(new Point(B.W * .35, B.H * (1.1 - 1.1 * u)), new Point(B.W * .6, B.H * (.1 + .9 * u)), new Point(B.W, B.H * (.05 + .35 * u)), true, true);
                    }
                s.Freeze(); c.Children.Add(new WPath { Data = s, Stroke = T.Paint(B.Ink), StrokeThickness = Math.Max(.6, B.Line), CacheMode = new BitmapCache() });
            }
            else // Rules: thin lines like in a newspaper
            {
                int n = Math.Max(1, B.Count); bool up = B.Text == "Upright";
                for (int i = 0; i < n; i++)
                {
                    double t = n == 1 ? 0 : i / (double)(n - 1), w = Math.Max(1, B.Line);
                    Border l = new Border { Background = T.Paint(B.Ink), Width = up ? w : B.W, Height = up ? B.H : w };
                    Canvas.SetLeft(l, up ? t * (B.W - w) : 0); Canvas.SetTop(l, up ? 0 : t * (B.H - w)); c.Children.Add(l);
                }
            }
        }

        void Show(int step)
        {
            Game g = P.ItemOf(B); string key = g == null ? null : Pics.Key(g, "Hero"); if (key == null || (key == seen && !panes[0].Empty)) { if (key == null) { foreach (Melt m in panes) m.Show(null, 0, 0, 0, 0); seen = null; } return; } seen = key;
            for (int n = 0; n < panes.Count; n++) panes[n].Show(key, B.Blur, P.Live ? 1 + (step < 0 ? panes.Count - 1 - n : n) * 55 : 0, B.W * B.Zoom / 100, B.H * B.Zoom / 100);
        }
        string seen;
        public override void Changed(int step) { if (panes.Count > 0) Show(step); else if (B.Style == "Dial") { Canvas c = (Canvas)In.Children[0]; c.Children.Clear(); Dial(c); } }
        /// <summary>How much is taken off the price, as a part of a circle.</summary>
        void Dial(Canvas c)
        {
            Game g = P.ItemOf(B); if (B.Pinned && (g == null || g.Sale <= 0)) return; double part = g == null || g.Sale <= 0 ? .35 : Math.Min(.99, g.Sale / 100.0), w = Math.Max(1.5, B.Line), r = Math.Max(1, Math.Min(B.W, B.H) / 2 - w), a = part * Math.PI * 2; Point m = new Point(B.W / 2, B.H / 2);
            c.Children.Add(new WPath { Data = new EllipseGeometry(m, r, r), Stroke = T.Paint("Line"), StrokeThickness = w });
            c.Children.Add(new WPath { Data = new PathGeometry(new[] { new PathFigure(new Point(m.X, m.Y - r), new PathSegment[] { new ArcSegment(new Point(m.X + r * Math.Sin(a), m.Y - r * Math.Cos(a)), new Size(r, r), 0, part > .5, SweepDirection.Clockwise, true) }, false) }), Stroke = T.Paint(B.Ink), StrokeThickness = w * 1.8 });
        }

        static readonly Dictionary<int, Geometry> made = new Dictionary<int, Geometry>();
        /// <summary>Height lines of a quiet landscape that does not exist, worked out once.</summary>
        static Geometry Contours(int seed)
        {
            Geometry have; if (made.TryGetValue(seed, out have)) return have;
            const int nx = 192, ny = 108; double[,] f = new double[nx + 1, ny + 1]; Random r = new Random(seed);
            double[] a = Enumerable.Range(0, 60).Select(i => r.NextDouble()).ToArray();
            for (int x = 0; x <= nx; x++) for (int y = 0; y <= ny; y++)
                {
                    double u = x / 108.0, v = y / 108.0, s = 0;
                    for (int i = 0; i < 9; i++) { double dx = u - a[i] * 1.78, dy = v - a[i + 10], z = .16 + a[i + 20] * .34; s += (a[i + 30] > .3 ? 1 : -.8) * Math.Exp(-(dx * dx + dy * dy) / (z * z)); }
                    f[x, y] = s + .09 * Math.Sin(u * 7 + a[40] * 6 + 2 * Math.Sin(v * 4)) + .05 * Math.Sin(v * 11 + u * 5 + a[41] * 6);
                }
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open()) for (double level = -1; level < 2.2; level += .105)
                    for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++)
                        {
                            double p = f[x, y] - level, q = f[x + 1, y] - level, s = f[x + 1, y + 1] - level, t = f[x, y + 1] - level; List<Point> e = new List<Point>(4);
                            if (p * q < 0) e.Add(new Point(x + p / (p - q), y)); if (q * s < 0) e.Add(new Point(x + 1, y + q / (q - s))); if (t * s < 0) e.Add(new Point(x + t / (t - s), y + 1)); if (p * t < 0) e.Add(new Point(x, y + p / (p - t)));
                            for (int i = 0; i + 1 < e.Count; i += 2) { c.BeginFigure(new Point(e[i].X * 10, e[i].Y * 10), false, false); c.LineTo(new Point(e[i + 1].X * 10, e[i + 1].Y * 10), true, false); }
                        }
            g.Freeze(); return made[seed] = g;
        }
    }
}
