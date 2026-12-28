using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>The colours of the starter, the same from the first screen to the last: black with silver and a light blue for what is selected, or the colour that was chosen.</summary>
    static class Tone
    {
        public static readonly Color Deep = Color.FromRgb(8, 9, 11);
        public static Color Glow = Color.FromRgb(101, 111, 126), Shine = Color.FromRgb(221, 226, 234);

        public static void Set(Theme t)
        {
            Glow = t.Silk1;
            Shine = t.Silk2;
            Starter.Accent.Color = t.Accent;
        }
    }

    /// <summary>Glass silk, drawn live by the graphics card: Satin.hlsl.</summary>
    class Satin : ShaderEffect
    {
        static readonly PixelShader Shader = new PixelShader { ShaderRenderMode = ShaderRenderMode.HardwareOnly };
        public static bool Works { get { return RenderCapability.IsPixelShaderVersionSupported(3, 0); } }

        static DependencyProperty Of(string name, int n, object first) { return DependencyProperty.Register(name, first.GetType(), typeof(Satin), new UIPropertyMetadata(first, PixelShaderConstantCallback(n))); }

        public static readonly DependencyProperty TimeProperty = Of("Time", 0, 0.0), ShiftProperty = Of("Shift", 1, 0.0), LevelProperty = Of("Level", 2, 0.72), PowerProperty = Of("Power", 3, 1.0),
            CornerProperty = Of("Corner", 4, 0.0), LightProperty = Of("Light", 5, new Point(0, 0)), DeepProperty = Of("Deep", 6, Colors.Black), GlowProperty = Of("Glow", 7, Colors.Gray), ShineProperty = Of("Shine", 8, Colors.White),
            ClearProperty = Of("Clear", 9, 0.0), TiltProperty = Of("Tilt", 10, 0.0), DustProperty = Of("Dust", 11, 0.0), FloorProperty = Of("Floor", 12, 0.7), ArcProperty = Of("Arc", 13, 0.0);

        static Satin() { using (System.IO.Stream s = typeof(Satin).Assembly.GetManifestResourceStream("Satin.ps")) Shader.SetStreamSource(s); }

        public Satin()
        {
            PixelShader = Shader;
            SetValue(DeepProperty, Tone.Deep);
            Dye();
            foreach (DependencyProperty p in new[] { TimeProperty, ShiftProperty, LevelProperty, PowerProperty, CornerProperty, LightProperty, DeepProperty, GlowProperty, ShineProperty, ClearProperty, TiltProperty, DustProperty, FloorProperty, ArcProperty }) UpdateShaderValue(p);
        }

        public void Dye()
        {
            SetValue(GlowProperty, Tone.Glow);
            SetValue(ShineProperty, Tone.Shine);
        }
    }

    /// <summary>
    /// What is behind the welcome screen and the first setup, the same in every theme. The silk is one long ribbon: each step is
    /// further along it, and the light moves to another corner.
    /// </summary>
    public class SatinSky : Grid
    {
        class Place { public double Shift, Level, Power, Corner, Clear, Tilt, Dust, Floor, Arc; public Point Light; }

        static readonly Place Hello = new Place { Level = 0.715, Power = 0.8, Dust = 1, Floor = 0.70 };
        static readonly Place[] Steps =
        {
            new Place { Shift = 0.55, Level = 0.17, Corner = 0.22, Tilt = -0.10, Floor = 0.95, Arc = 1, Light = new Point(0, 0) },
            new Place { Shift = 1.15, Level = 0.86, Corner = 0.22, Tilt = 0.10, Floor = 0.95, Arc = 1, Light = new Point(1, 0) },
            new Place { Shift = 1.80, Level = 0.19, Corner = 0.22, Tilt = 0.06, Floor = 0.95, Arc = 1, Light = new Point(0, 1) },
            new Place { Shift = 2.45, Level = 0.18, Corner = 0.22, Tilt = -0.06, Floor = 0.95, Arc = 1, Light = new Point(0.5, -0.12) },
            new Place { Shift = 3.10, Level = 0.16, Corner = 0.22, Tilt = 0.08, Floor = 0.95, Arc = 1, Light = new Point(1, 1) },
            new Place { Shift = 3.75, Level = 0.18, Corner = 0.22, Tilt = -0.08, Floor = 0.95, Arc = 1, Light = new Point(0.1, -0.05) }
        };

        readonly Shell S;
        readonly Satin silk;
        readonly Rectangle sheet = new Rectangle { Fill = Brushes.Black };
        bool shown;
        Place at;

        public SatinSky(Shell s)
        {
            S = s;
            Visibility = Visibility.Collapsed;
            IsHitTestVisible = false;
            Children.Add(sheet);
            if (Satin.Works) sheet.Effect = silk = new Satin();
            if (Power.Light) CacheMode = new BitmapCache(0.7); // it is soft: painted smaller and enlarged it looks the same, for half the work
        }

        /// <summary>Which step is behind the screen; -1: the welcome screen, -2: nothing.</summary>
        public int Showing { get { return !shown ? -2 : Array.IndexOf(Steps, at); } }

        public void Follow(View v)
        {
            SetupStep step = v as SetupStep;
            S.Dress(step != null || v is Welcome);
            if (step == null && !(v is Welcome))
            {
                if (!shown) return;
                shown = false;
                S.Audio.SetStarter(false);
                S.Behind(true);
                Ui.To(this, OpacityProperty, 0, 420, 0, () => { if (shown) return; Visibility = Visibility.Collapsed; Run(false); });
                return;
            }
            bool first = !shown;
            shown = true;
            S.Audio.SetStarter(true);
            at = step == null ? Hello : Steps[step.Number];
            Go(first || !S.IsLoaded ? 0 : 1300);
            if (!first) { if (!Moves) Again(); return; }
            Visibility = Visibility.Visible;
            Run(Moves);
            if (Program.SilkFrom != 0) Ui.After(450, () => { Run(Moves); Program.SilkFrom = 0; }); // starting took a while: once more, exactly
            BeginAnimation(OpacityProperty, null);
            Opacity = 0;
            Ui.To(this, OpacityProperty, 1, 500, 0, () => { if (shown) S.Behind(false); }); // nothing moves behind it unseen
        }

        /// <summary>Another colour was chosen.</summary>
        public void Colour()
        {
            if (silk != null) silk.Dye();
            else if (at != null) sheet.Fill = Plain();
        }

        /// <summary>Movement was switched on or off.</summary>
        public void Again() { if (shown) Run(Moves); }

        /// <summary>The welcome screen always moves: "Moving background" is about the pages. In the first setup the choice is seen at once.</summary>
        bool Moves { get { return at == Hello || S.Settings.Motion; } }

        void Run(bool on)
        {
            if (silk == null) return;
            double now = (double)silk.GetValue(Satin.TimeProperty), setup = Program.SilkFrom == 0 ? -1 : (System.Diagnostics.Stopwatch.GetTimestamp() - Program.SilkFrom) / (double)System.Diagnostics.Stopwatch.Frequency;
            if (setup >= 0 && setup < 3600) now = setup; // the setup program was showing it until now
            silk.BeginAnimation(Satin.TimeProperty, null);
            silk.SetValue(Satin.TimeProperty, now);
            if (!on) return;
            DoubleAnimation a = new DoubleAnimation(now, now + 36000, TimeSpan.FromSeconds(36000));
            if (Power.Light) Timeline.SetDesiredFrameRate(a, 30);
            silk.BeginAnimation(Satin.TimeProperty, a);
        }

        void Go(int ms)
        {
            if (silk == null) { sheet.Fill = Plain(); return; }
            Slide(Satin.ShiftProperty, at.Shift, ms);
            Slide(Satin.LevelProperty, at.Level, ms);
            Slide(Satin.PowerProperty, at.Power, ms);
            Slide(Satin.CornerProperty, at.Corner, ms);
            Slide(Satin.ClearProperty, at.Clear, ms);
            Slide(Satin.TiltProperty, at.Tilt, ms);
            Slide(Satin.DustProperty, at.Dust, ms);
            Slide(Satin.FloorProperty, at.Floor, ms);
            Slide(Satin.ArcProperty, at.Arc, ms);
            if (ms == 0) { silk.BeginAnimation(Satin.LightProperty, null); silk.SetValue(Satin.LightProperty, at.Light); }
            else silk.BeginAnimation(Satin.LightProperty, new PointAnimation(at.Light, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        }

        void Slide(DependencyProperty p, double to, int ms)
        {
            if (ms == 0) { silk.BeginAnimation(p, null); silk.SetValue(p, to); } else Ui.Glide(silk, p, to, ms, null);
        }

        /// <summary>For graphics cards that can't draw the silk: only the light.</summary>
        Brush Plain()
        {
            RadialGradientBrush b = new RadialGradientBrush { Center = at.Light, GradientOrigin = at.Light, RadiusX = 0.8, RadiusY = 1 };
            b.GradientStops.Add(new GradientStop(at.Corner > 0 ? Tone.Glow : Tone.Deep, 0));
            b.GradientStops.Add(new GradientStop(Tone.Deep, 0.75));
            b.Freeze();
            return b;
        }
    }

    /// <summary>What the pages of the starter are made of.</summary>
    static class Starter
    {
        public static readonly FontFamily Font = new FontFamily("Segoe UI"), Strong = new FontFamily("Segoe UI Semibold, Segoe UI");
        public static readonly Brush Hair = Ui.Solid(52, 255, 255, 255), Quiet = Ui.Solid(170, 226, 234, 246), Track = Ui.Solid(74, 200, 214, 236), Pale = Ui.Solid(255, 226, 232, 240);

        /// <summary>What is selected. It changes with the chosen colour, so everything using it follows.</summary>
        public static readonly SolidColorBrush Accent = new SolidColorBrush(Color.FromRgb(114, 219, 255));
        public static TextBlock Text(string s, double size, Brush b)
        {
            TextBlock t = Ui.Text(s, size, b, Font);
            t.HorizontalAlignment = HorizontalAlignment.Left;
            return t;
        }

        /// <summary>Keyboard keys are only an outline here; other devices have their usual symbols.</summary>
        public static FrameworkElement Key(Shell s, Nav n, double size)
        {
            if (s.LastInput != PadKind.Keyboard) return s.KeyCap(n, size);
            return Cap(KeyMap.Name(KeyMap.KeyOf(n)), size);
        }

        static FrameworkElement Cap(string s, double size)
        {
            TextBlock t = Text(s, size * 0.56, Pale);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, -size * 0.05, 0, 0);
            return new Border { FlowDirection = FlowDirection.LeftToRight, Child = t, Height = size, MinWidth = size * 1.08, CornerRadius = new CornerRadius(size * 0.2), BorderBrush = Ui.Solid(200, 226, 232, 240), BorderThickness = new Thickness(1.6), Background = Ui.Solid(40, 0, 0, 0), Padding = new Thickness(s.Length > 1 ? size * 0.36 : 0, 0, s.Length > 1 ? size * 0.36 : 0, 0), VerticalAlignment = VerticalAlignment.Center };
        }

        /// <summary>Keys and what they do, which the mouse can click as well.</summary>
        public static FrameworkElement Tip(Shell s, string words, double size, double text, Action click, params Nav[] keys)
        {
            StackPanel p = Ui.Row();
            foreach (Nav n in s.LastInput == PadKind.Keyboard ? keys : keys.Take(1))
            {
                FrameworkElement k = Key(s, n, size);
                k.Margin = new Thickness(0, 0, 14, 0);
                p.Children.Add(k);
            }
            TextBlock t = Text(words, text, Pale);
            t.Margin = new Thickness(8, -3, 0, 0);
            p.Children.Add(t);
            Border b = new Border { Child = p, Background = Ui.Clear, VerticalAlignment = VerticalAlignment.Center };
            if (click != null) { b.Cursor = System.Windows.Input.Cursors.Hand; Ui.OnClick(b, click); }
            return b;
        }
    }

    /// <summary>A part of a page. When it is selected, a pane of glass lies under it.</summary>
    class Band : Grid
    {
        static readonly Brush Glass = Down(30, 12), Edge = Down(92, 26);
        static Brush Down(byte top, byte bottom) { LinearGradientBrush b = new LinearGradientBrush(Color.FromArgb(top, 226, 234, 246), Color.FromArgb(bottom, 226, 234, 246), 90); b.Freeze(); return b; }

        readonly Border light = new Border { Opacity = 0, IsHitTestVisible = false, CornerRadius = new CornerRadius(26), Background = Glass, BorderBrush = Edge, BorderThickness = new Thickness(1.6) };
        bool on;

        public Band() { Background = Ui.Clear; Children.Add(light); }

        public bool On { get { return on; } set { if (value == on) return; on = value; Ui.To(light, OpacityProperty, on ? 1 : 0, on ? 180 : 260); } }
    }

    /// <summary>The filled white button, or only words. With focus it has a ring of light.</summary>
    class StarterButton : Grid
    {
        readonly Border ring, body;
        readonly ScaleTransform size = new ScaleTransform(1, 1);
        readonly TextBlock says;
        public string Words { set { says.Text = value; } }
        bool on;

        public StarterButton(string words, bool full, Action click, Action hover)
        {
            Height = 76;
            VerticalAlignment = VerticalAlignment.Center;
            Cursor = System.Windows.Input.Cursors.Hand;
            RenderTransform = size;
            RenderTransformOrigin = new Point(0.5, 0.5);
            Brush ink = full ? Ui.Solid(255, 14, 20, 32) : Starter.Pale;
            StackPanel p = Ui.Row(says = Starter.Text(words, 33, ink));
            if (full)
            {
                TextBlock arrow = Ui.Icon(Lang.Rtl ? "\uE72B" : "\uE72A", 27, ink);
                arrow.FontWeight = FontWeights.SemiBold;
                arrow.Margin = new Thickness(20, 6, 0, 0);
                arrow.FlowDirection = FlowDirection.LeftToRight;
                p.Children.Add(arrow);
            }
            p.HorizontalAlignment = HorizontalAlignment.Center;
            p.Margin = new Thickness(0, -5, 0, 0);
            ring = new Border { Margin = new Thickness(-8), CornerRadius = new CornerRadius(46), BorderThickness = new Thickness(3), BorderBrush = Starter.Accent, Opacity = 0 };
            body = new Border { Child = p, CornerRadius = new CornerRadius(38), Padding = new Thickness(full ? 56 : 34, 0, full ? 50 : 34, 0), Background = full ? Ui.Solid(255, 250, 252, 255) : Ui.Clear };
            Children.Add(ring);
            Children.Add(body);
            Ui.OnClick(this, click);
            MouseEnter += delegate { if (Shell.MouseMoved) hover(); };
        }

        public bool On
        {
            get { return on; }
            set
            {
                if (value == on) return;
                on = value;
                Ui.To(ring, OpacityProperty, on ? 1 : 0, 160);
                Ui.To(size, ScaleTransform.ScaleXProperty, on ? 1.035 : 1, 200);
                Ui.To(size, ScaleTransform.ScaleYProperty, on ? 1.035 : 1, 200);
            }
        }
    }

    /// <summary>A volume from 0 to 10, drawn as a sound wave: it stands up as far as the volume goes, and lives while it is selected.</summary>
    class Wave : FrameworkElement
    {
        const double Step = 11, High = 76;
        static readonly Pen Lit = Ink(Starter.Accent), Calm = Ink(Ui.Solid(205, 226, 232, 240)), Rest = Ink(Ui.Solid(66, 200, 214, 236)), Mark = Ink(Ui.White);
        static Pen Ink(Brush b) { Pen p = new Pen(b, 4.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; if (b.IsFrozen) p.Freeze(); return p; }

        readonly double[] shape;
        readonly bool moving;
        readonly System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();
        double level = -1, goal, live, kick, last;
        bool on;

        /// <param name="kind">Every number has another wave.</param>
        /// <param name="set">Called with the new value while the mouse points at it.</param>
        public Wave(double wide, int kind, bool moving, Action<int> set)
        {
            this.moving = moving;
            Width = wide;
            Height = High;
            Cursor = System.Windows.Input.Cursors.Hand;
            shape = Enumerable.Range(0, (int)(wide / Step)).Select(i => 0.14 + 0.86 * Math.Abs(Math.Sin(i * (0.11 + 0.035 * kind) + 0.3)) * (0.42 + 0.58 * Math.Abs(Math.Sin(i * (0.97 - 0.13 * kind) + kind)))).ToArray();
            Action<System.Windows.Input.MouseEventArgs> point = e => set((int)Math.Round(Math.Max(0, Math.Min(1, e.GetPosition(this).X / wide)) * 10));
            MouseLeftButtonDown += (o, e) => { CaptureMouse(); point(e); e.Handled = true; };
            MouseMove += (o, e) => { if (IsMouseCaptured) point(e); };
            MouseLeftButtonUp += (o, e) => { ReleaseMouseCapture(); e.Handled = true; };
            Loaded += delegate { CompositionTarget.Rendering += Frame; };
            Unloaded += delegate { CompositionTarget.Rendering -= Frame; };
        }

        public void Show(int v, bool selected)
        {
            goal = v / 10.0;
            on = selected;
            if (level < 0 || !moving) { level = goal; live = on ? 1 : 0; }
            InvalidateVisual();
        }

        /// <summary>A sound was played with it.</summary>
        public void Sound() { if (moving) kick = 1; }

        void Frame(object o, EventArgs e)
        {
            double now = time.Elapsed.TotalSeconds, d = Math.Min(0.05, now - last);
            if (d < 0.004) return;
            last = now;
            if (!moving || (!on && live < 0.002 && kick < 0.002 && Math.Abs(goal - level) < 0.0005)) return;
            level += (goal - level) * (1 - Math.Exp(-d * 14));
            live += ((on ? 1 : 0) - live) * (1 - Math.Exp(-d * 6));
            kick *= Math.Exp(-d * 1.7);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, Width, High)); // for the mouse
            double t = time.Elapsed.TotalSeconds, x = level * Width, mid = High / 2;
            StreamGeometry full = new StreamGeometry(), rest = new StreamGeometry();
            using (StreamGeometryContext f = full.Open())
            using (StreamGeometryContext r = rest.Open())
                for (int i = 0; i < shape.Length; i++)
                {
                    double at = (i + 0.5) * Step, up = Math.Max(0, Math.Min(1, (x - at) / (3 * Step) + 0.5)); // it lies down softly at the end
                    double sway = moving ? 1 + live * (0.20 + 0.25 * kick) * Math.Sin(t * (2.1 + 5 * kick) - i * 0.34) + live * 0.12 * Math.Sin(t * 3.3 + i * 1.7) : 1;
                    double h = 1 + up * shape[i] * sway * (0.70 + 0.16 * live + 0.14 * kick) * (mid - 6);
                    StreamGeometryContext to = at < x ? f : r;
                    h = Math.Min(h, mid - 3);
                    to.BeginFigure(new Point(at, mid - h), false, false);
                    to.LineTo(new Point(at, mid + h), true, false);
                }
            full.Freeze();
            rest.Freeze();
            d.DrawGeometry(null, Rest, rest);
            d.DrawGeometry(null, Calm, full);
            if (live < 0.002) return;
            d.PushOpacity(live);
            d.DrawGeometry(null, Lit, full);
            double end = Math.Max(3, Math.Min(Width - 3, x));
            d.DrawLine(Mark, new Point(end, 5), new Point(end, High - 5)); // where it is now
            d.Pop();
        }
    }
}
