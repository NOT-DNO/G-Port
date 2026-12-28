using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>
    /// The mark of the welcome screen, alive: the ball runs around and draws the orbit behind it, then falls to its place in the
    /// middle. From then on light rolls slowly over the metal and the ball floats a little.
    /// </summary>
    class LiveMark : Grid
    {
        /// <summary>How long the ball runs, and when the letters begin, in ms. The sound of it is made to fit.</summary>
        public const int Runs = 2600, Letters = 1050;
        const double Turn = 360, Fall = 235, First = -109; // degrees: once around, then inwards, from the gap in the orbit
        static readonly Point Middle = new Point(592, 396), Home = new Point(620, 384);
        static readonly double Cos = Math.Cos(-28.5 * Math.PI / 180), Sin = Math.Sin(-28.5 * Math.PI / 180);

        static readonly DependencyProperty GoProperty = DependencyProperty.Register("Go", typeof(double), typeof(LiveMark), new PropertyMetadata(0.0, (o, e) => ((LiveMark)o).Draw()));
        static readonly DependencyProperty DriftProperty = DependencyProperty.Register("Drift", typeof(double), typeof(LiveMark), new PropertyMetadata(0.0, (o, e) => ((LiveMark)o).Draw()));

        readonly Path orbit;
        readonly Canvas ball = new Canvas();
        readonly Ellipse halo;
        readonly TranslateTransform place = new TranslateTransform(), roll = new TranslateTransform();
        readonly ScaleTransform size = new ScaleTransform();

        public LiveMark(double height)
        {
            double k = height / Emblem.High;
            Width = Emblem.Wide * k;
            Height = height;
            LinearGradientBrush metal = Emblem.Metal();
            metal.SpreadMethod = GradientSpreadMethod.Repeat;
            metal.GradientStops[metal.GradientStops.Count - 1].Color = metal.GradientStops[0].Color; // it goes around without a seam
            metal.Transform = roll;
            orbit = new Path { Data = Geometry.Parse(Emblem.Orbit), Fill = metal };

            RadialGradientBrush light = new RadialGradientBrush(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
            light.Freeze();
            halo = new Ellipse { Width = 420, Height = 420, Fill = light };
            Canvas.SetLeft(halo, -210);
            Canvas.SetTop(halo, -210);
            ball.Children.Add(halo);
            ball.Children.Add(new Path { Data = new EllipseGeometry(new Point(0, 0), 87, 87), Fill = Emblem.Ball() });
            TransformGroup g = new TransformGroup();
            g.Children.Add(size);
            g.Children.Add(place);
            ball.RenderTransform = g;

            Canvas ink = new Canvas { RenderTransform = new MatrixTransform(k, 0, 0, k, -Emblem.Left * k, -Emblem.Top * k) };
            ink.Children.Add(orbit);
            ink.Children.Add(ball);
            Children.Add(new Canvas { Children = { ink } });
            Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 24, ShadowDepth = 0, Opacity = 0.28 };
            Draw();
        }

        /// <summary>Starts it. Without movement it is there at once.</summary>
        public void Play(bool moving, int ms)
        {
            if (!moving) { SetValue(GoProperty, 1.0); return; }
            DoubleAnimation go = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms));
            go.Completed += delegate { BeginAnimation(DriftProperty, new DoubleAnimation(0, 7200, TimeSpan.FromSeconds(7200))); };
            BeginAnimation(GoProperty, go);
            Duration once = TimeSpan.FromSeconds(11);
            roll.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, 1000, once) { RepeatBehavior = RepeatBehavior.Forever });
            roll.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -590, once) { RepeatBehavior = RepeatBehavior.Forever });
        }

        public void Stop()
        {
            BeginAnimation(GoProperty, null);
            BeginAnimation(DriftProperty, null);
            roll.BeginAnimation(TranslateTransform.XProperty, null);
            roll.BeginAnimation(TranslateTransform.YProperty, null);
        }

        static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

        /// <summary>From the middle of the orbit to a point on it.</summary>
        static Vector Arm(double degrees, double far)
        {
            double a = degrees * Math.PI / 180, x = 514 * far * Math.Cos(a), y = 165 * far * Math.Sin(a);
            return new Vector(x * Cos - y * Sin, x * Sin + y * Cos);
        }

        /// <summary>How much of its way the ball has run: slow away, steady around, slow into the middle.</summary>
        static double Way(double u)
        {
            const double a = 0.22, b = 0.5; // shares of the time for the start and the end
            double speed = 1 / (1 - a / 2 - b / 2);
            return u < a ? speed * u * u / (2 * a) : u < 1 - b ? speed * (u - a / 2) : 1 - speed * (1 - u) * (1 - u) / (2 * b);
        }

        /// <summary>For its sound: how fast the ball is, 0 to 1, and how far to the side, -1 to 1.</summary>
        public static double[] Heard(double u)
        {
            double angle = Way(u) * (Turn + Fall), fast = (Way(Math.Min(1, u + 0.01)) - Way(Math.Max(0, u - 0.01))) / 0.02 * 0.64;
            return new[] { Math.Min(1, fast), Arm(First + angle, 1 - Smooth((angle - Turn) / Fall)).X / 514 * 0.7 };
        }

        void Draw()
        {
            double u = (double)GetValue(GoProperty), t = (double)GetValue(DriftProperty);
            double angle = Way(u) * (Turn + Fall);

            if (angle >= Turn) orbit.Clip = null;
            else
            {
                StreamGeometry s = new StreamGeometry();
                using (StreamGeometryContext c = s.Open())
                {
                    c.BeginFigure(Middle, true, true);
                    int parts = 1 + (int)(angle / 6);
                    for (int i = 0; i <= parts; i++) c.LineTo(Middle + Arm(First + angle * i / parts, 2.2), false, false);
                }
                s.Freeze();
                orbit.Clip = s;
            }

            double fall = Smooth((angle - Turn) / Fall);
            Vector arm = Arm(First + angle, 1 - fall);
            Point m = Middle + (Home - Middle) * fall + arm;
            double soft = Smooth(t / 3);
            place.X = m.X + 15 * soft * Math.Sin(t * 0.9);
            place.Y = m.Y + 11 * soft * Math.Sin(t * 1.27);
            size.ScaleX = size.ScaleY = 0.42 + 0.58 * fall;
            ball.Opacity = Smooth(u / 0.08);
            halo.Opacity = 1 - fall;
        }
    }

    /// <summary>The name in silver. Its letters rise one after another, and now and then light passes over them.</summary>
    class LiveName : Canvas
    {
        readonly double tall;
        readonly Path[] letters;
        readonly Path glint;
        readonly TranslateTransform pass = new TranslateTransform();

        public LiveName(string text, double size)
        {
            Typeface face = new Typeface(Starter.Strong, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            Func<string, FormattedText> words = s => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White, 1);
            FormattedText all = words(text);
            Width = all.WidthIncludingTrailingWhitespace;
            Height = tall = all.Height;
            double top = all.Baseline - size * 0.72;
            LinearGradientBrush silver = new LinearGradientBrush(Color.FromRgb(255, 255, 255), Color.FromRgb(156, 160, 168), new Point(0, top), new Point(0, all.Baseline)) { MappingMode = BrushMappingMode.Absolute };
            silver.Freeze();
            GeometryGroup whole = new GeometryGroup { FillRule = FillRule.Nonzero };
            letters = new Path[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                Geometry g = words(text.Substring(i, 1)).BuildGeometry(new Point(words(text.Substring(0, i + 1)).WidthIncludingTrailingWhitespace - words(text.Substring(i, 1)).WidthIncludingTrailingWhitespace, 0)); // as close to the one before as in the whole word
                g.Freeze();
                whole.Children.Add(g);
                Children.Add(letters[i] = new Path { Data = g, Fill = silver });
            }
            LinearGradientBrush light = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(-150, 0), EndPoint = new Point(0, 46), Transform = pass };
            light.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
            light.GradientStops.Add(new GradientStop(Colors.White, 0.5));
            light.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            whole.Freeze();
            Children.Add(glint = new Path { Data = whole, Fill = light, Visibility = Visibility.Hidden });
        }

        public void Play(bool moving, int delay)
        {
            if (!moving) return;
            for (int i = 0; i < letters.Length; i++)
            {
                Path p = letters[i];
                int wait = delay + i * 85;
                TranslateTransform up = new TranslateTransform(0, 46);
                BlurEffect blur = new BlurEffect { Radius = 16 };
                p.RenderTransform = up;
                p.Effect = blur;
                p.Opacity = 0;
                Ui.To(p, OpacityProperty, 1, 620, wait, null);
                Ui.To(up, TranslateTransform.YProperty, 0, 900, wait, null);
                Ui.To(blur, BlurEffect.RadiusProperty, 0, 700, wait, () => p.Effect = null);
            }
            // Across in under two seconds, then a rest
            DoubleAnimationUsingKeyFrames go = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(6.5), BeginTime = TimeSpan.FromMilliseconds(delay + 1500) };
            go.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            go.KeyFrames.Add(new SplineDoubleKeyFrame(Width + 190, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.8)), new KeySpline(0.4, 0, 0.6, 1)));
            glint.Visibility = Visibility.Visible;
            pass.BeginAnimation(TranslateTransform.XProperty, go);
        }

        public void Stop() { pass.BeginAnimation(TranslateTransform.XProperty, null); }
    }
}
