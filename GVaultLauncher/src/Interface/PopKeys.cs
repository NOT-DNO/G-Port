using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>The keyboard of the search in Tiles and in Still water. It is not there until it is wanted: then it jumps out of the lower edge, and its keys pop up one after the other.</summary>
    public class PopKeys : Canvas
    {
        public const string Signs = "abcdefghijklmnopqrstuvwxyz1234567890";
        public const int Space = 36, Delete = 37, Clear = 38, Done = 39;
        public const double Wide = 1130, High = 272;
        const double Side = 82, Tall = 54, Next1 = 90, Row = 61;
        class Key { public Border All; public FrameworkElement Face; public ScaleTransform Size = new ScaleTransform(1, 1); public bool Off; }

        readonly List<Key> keys = new List<Key>();
        readonly Action<int> press;
        readonly bool calm;
        readonly TranslateTransform place = new TranslateTransform(0, 0);
        readonly Brush rest, lit;
        int at, over = -1, turn;

        public bool Open { get; private set; }
        public int At { get { return at; } }
        /// <summary>It was opened or closed.</summary>
        public Action Changed;
        /// <summary>The pointer is on another key, or one was clicked: the keyboard has the selection.</summary>
        public Action Taken;

        /// <param name="calm">For Still water: no rounded tiles, but the plain keys of that theme.</param>
        public PopKeys(bool calm, Action<int> press)
        {
            this.press = press;
            this.calm = calm;
            Width = Wide;
            Height = High;
            Visibility = Visibility.Hidden;
            RenderTransform = place;
            rest = calm ? Shoreline.Key : (Brush)Tints.Dark;
            lit = calm ? Shoreline.KeyLit : (Brush)Tints.Light;
            Children.Add(new Border { Width = Wide, Height = High, CornerRadius = new CornerRadius(calm ? 18 : 28), Background = calm ? Ui.Solid(225, 9, 12, 16) : Ui.Solid(236, 17, 21, 25), BorderBrush = calm ? Shoreline.Fine : Tints.Rim, BorderThickness = new Thickness(1.2) });
            double full = 11 * Next1 + Side, x0 = (Wide - full) / 2;
            for (int i = 0; i < 40; i++)
            {
                int n = i;
                bool last = i >= 36;
                double wide = last ? (full - 24) / 4 : Side;
                FrameworkElement t = Ui.Text(last ? Lang.T(new[] { "Space", "Delete", "Clear", "Done" }[i - 36]) : Signs.Substring(i, 1), last ? 20 : 25, Ui.White, Ui.Semi);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                t.VerticalAlignment = VerticalAlignment.Center;
                t.Margin = new Thickness(0, 0, 0, 3);
                Key k = new Key { Face = t };
                k.All = new Border { Width = wide, Height = Tall, CornerRadius = new CornerRadius(calm ? 11 : 16), Background = rest, Child = t, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = k.Size };
                int col = last ? i - 36 : Lang.Rtl ? 11 - i % 12 : i % 12; // the Latin letters go from left to right in Arabic too
                SetLeft(k.All, x0 + col * (last ? wide + 8 : Next1));
                SetTop(k.All, 18 + i / 12 * Row);
                Children.Add(k.All);
                keys.Add(k);
                k.All.MouseEnter += delegate { if (!Shell.MouseMoved) return; over = n; Paint(true); };
                k.All.MouseLeave += delegate { if (over == n) over = -1; Paint(true); };
                Ui.OnClick(k.All, () => { at = n; if (Taken != null) Taken(); Press(); });
            }
            Ui.OnClick(this, () => { }); // beside the keys: nothing, but not what is behind it either
        }

        /// <summary>Jumps out, or drops back.</summary>
        public void Pop(bool open, bool moves)
        {
            if (open == Open) return;
            Open = open;
            int mine = ++turn;
            IsHitTestVisible = open;
            if (open)
            {
                Visibility = Visibility.Visible;
                at = 0;
                Paint(true);
                BeginAnimation(OpacityProperty, null);
                Opacity = 1;
                if (moves)
                {
                    place.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(High + 90, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = new BackEase { Amplitude = 0.42, EasingMode = EasingMode.EaseOut } });
                    for (int i = 0; i < keys.Count; i++)
                    {
                        double away = Math.Abs((i < 36 ? i % 12 : (i - 36) * 3.5 + 0.5) - 5.5); // from the middle outwards
                        TimeSpan wait = TimeSpan.FromMilliseconds(110 + away * 24 + i / 12 * 26);
                        foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
                        {
                            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
                            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.Zero));
                            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, wait));
                            a.KeyFrames.Add(new EasingDoubleKeyFrame(1, wait + TimeSpan.FromMilliseconds(300), new BackEase { Amplitude = 0.85, EasingMode = EasingMode.EaseOut }));
                            keys[i].Size.BeginAnimation(p, a);
                        }
                    }
                }
                else Still();
            }
            else if (!moves) { Visibility = Visibility.Hidden; Still(); }
            else
            {
                DoubleAnimation a = new DoubleAnimation(High + 90, TimeSpan.FromMilliseconds(230)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
                a.Completed += delegate { if (mine == turn) Visibility = Visibility.Hidden; };
                place.BeginAnimation(TranslateTransform.YProperty, a);
                Ui.To(this, OpacityProperty, 0, 220);
            }
            if (Changed != null) Changed();
        }

        void Still()
        {
            place.BeginAnimation(TranslateTransform.YProperty, null);
            place.Y = 0;
            foreach (Key k in keys) { k.Size.BeginAnimation(ScaleTransform.ScaleXProperty, null); k.Size.BeginAnimation(ScaleTransform.ScaleYProperty, null); }
        }

        /// <summary>The chosen key is pressed: it gives way for a moment.</summary>
        public void Press()
        {
            Key k = keys[at];
            foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) k.Size.BeginAnimation(p, new DoubleAnimation(0.84, 1, TimeSpan.FromMilliseconds(190)) { EasingFunction = new BackEase { Amplitude = 0.7, EasingMode = EasingMode.EaseOut } });
            press(at);
        }

        /// <summary>No game goes on with these.</summary>
        public void Quiet(Func<char, bool> useful)
        {
            for (int i = 0; i < 36; i++) { keys[i].Off = !useful(Signs[i]); keys[i].Face.Opacity = keys[i].Off ? 0.32 : 1; }
        }

        public void Paint(bool here)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                bool now = here && i == at;
                keys[i].All.Background = now ? (Brush)Ui.Ring : i == over ? lit : rest;
                ((TextBlock)keys[i].Face).Foreground = now ? Ui.Dark : Ui.White;
                keys[i].Face.Opacity = !keys[i].Off ? 1 : now ? 0.6 : 0.32;
            }
        }

        /// <summary>False if there is no key that way.</summary>
        public bool Step(Nav n)
        {
            int row = at / 12, col = at % 12;
            if (row == 3) col = col * 3 + 1;
            if (Lang.Rtl && row < 3) col = 11 - col; // the letters are not mirrored, the way of the keys is
            int part = row == 3 ? 3 : 1;
            if (n == Nav.Left) col -= part;
            else if (n == Nav.Right) col += part;
            else if (n == Nav.Up) row--;
            else if (n == Nav.Down) row++;
            else return false;
            if (col < 0 || col > 11) col = (col + 12) % 12; // round to the other end
            if (row < 0 || row > 3) return false;
            at = row == 3 ? 36 + col / 3 : row * 12 + (Lang.Rtl ? 11 - col : col);
            return true;
        }
    }

    /// <summary>What was typed, and what the keys do to it. For the two searches above.</summary>
    static class Typing
    {
        /// <summary>A key of the keyboard on the screen.</summary>
        public static string Pressed(string text, int n)
        {
            if (n < 36) return text.Length < 60 ? text + PopKeys.Signs[n] : text;
            if (n == PopKeys.Space) return text.Length == 0 || text.EndsWith(" ") ? text : text + " ";
            if (n == PopKeys.Delete) return text.Length > 0 ? text.Substring(0, text.Length - 1) : text;
            return n == PopKeys.Clear ? "" : text;
        }

        /// <summary>A key of a real one.</summary>
        public static string Typed(string text, string s)
        {
            if (s == "\0") return "";
            if (s == "\b") return text.Length > 0 ? text.Substring(0, text.Length - 1) : text;
            return text.Length < 60 ? (text + s).TrimStart() : text;
        }

        public static List<Game> Find(List<Game> all, string s, int latest, out bool plain)
        {
            List<Game> found = s.Length == 0 ? new List<Game>() : LibraryScreen.Find(all, s).OrderByDescending(g => g.Title.StartsWith(s, StringComparison.CurrentCultureIgnoreCase)).ThenByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
            plain = found.Count == 0;
            return plain ? all.Where(g => !g.IsApp).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).Take(latest).ToList() : found;
        }

        public static void Quiet(PopKeys keys, List<Game> all, string s)
        {
            List<string> pool = all.Select(g => Titles.Key(g.Title)).ToList();
            bool latin = !s.Any(c => c > 0x24F && char.IsLetter(c));
            keys.Quiet(c => { string want = Titles.Key(s + c); return latin && want.Length > 0 && pool.Any(p => p.Contains(want)); });
        }

        /// <summary>The small arrow that says that there is a keyboard, or that it can go.</summary>
        public static Path Arrow(Brush b, out RotateTransform turn)
        {
            turn = new RotateTransform(0);
            return new Path { Data = Geometry.Parse("M0,11 L11,0 L22,11"), Stroke = b, StrokeThickness = 3.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 24, Height = 13, Stretch = Stretch.None, RenderTransformOrigin = new Point(0.46, 0.45), RenderTransform = turn, IsHitTestVisible = false };
        }
    }
}
