using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GVault
{
    /// <summary>
    /// The list of themes in the look of the theme that is on: its colours, its shapes, its way to show the chosen line.
    /// Here for Classic and Sky; the other themes have menus of their own already, see Sheet.
    /// </summary>
    static class ThemeList
    {
        public static void Dress(Sheet l, string look)
        {
            if (look != "Classic" && look != "Sky") return;
            bool sky = look == "Sky";
            l.Head.Foreground = Ui.White;
            Border p = l.Panel1;
            p.Child = null;
            if (sky)
            {
                // One more slip of the page, larger, free of the edges.
                p.Margin = new Thickness(0, 18, 18, 18); // the clock of the page is under it
                p.CornerRadius = new CornerRadius(34);
                p.BorderThickness = new Thickness(0);
                l.Inside.Margin = new Thickness(22, 44, 22, 70);
                l.Head.FontWeight = FontWeights.Bold;
                p.Child = l.Inside;
            }
            else
            {
                p.Background = Night;
                l.Inside.Margin = new Thickness(34, 70, 34, 80);
                p.Child = new Grid { Children = { new Behind(), l.Inside } };
            }

            List<Line> lines = new List<Line>();
            foreach (Border row in l.Rows)
            {
                Grid words = (Grid)row.Child;
                row.Child = null;
                row.Padding = new Thickness(0);
                row.Background = Ui.Clear; // the mark of the other menus
                row.Margin = new Thickness(sky ? 12 : 0, 0, sky ? 12 : 0, 10);
                words.Margin = new Thickness(26, 0, 26, 0);
                Line one = new Line { Words = words, Look = look, Rest = new Face(look, false), Mark = new Grid { Opacity = 0, IsHitTestVisible = false } };
                if (sky) one.Mark.Children.Add(new Lift(22));
                one.Mark.Children.Add(new Face(look, true));
                row.Child = new Grid { Children = { one.Rest, one.Mark, words } };
                one.Show(false, 0);
                lines.Add(one);
            }
            bool ready = false;
            l.Marks = (i, on) => lines[i].Show(on, ready ? 130 : 0);
            l.Marks(l.At, true);
            ready = true;
        }

        static readonly Brush Night = Ui.Solid(248, 8, 10, 15);

        class Line
        {
            public Grid Words, Mark;
            public Face Rest;
            public string Look;
            public void Show(bool on, int ms)
            {
                if (ms == 0) { Mark.BeginAnimation(UIElement.OpacityProperty, null); Mark.Opacity = on ? 1 : 0; } else Ui.To(Mark, UIElement.OpacityProperty, on ? 1 : 0, ms);
                foreach (TextBlock t in Words.Children) { t.Foreground = Ui.White; t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal; }
            }
        }

        /// <summary>A line of the list: as it lies there, or the chosen one.</summary>
        class Face : FrameworkElement
        {
            readonly string look;
            readonly bool on;
            public Face(string look, bool on) { this.look = look; this.on = on; IsHitTestVisible = false; }

            protected override void OnRender(DrawingContext d)
            {
                double w = ActualWidth, h = ActualHeight, thick = look == "Sky" ? 3 : 2.5;
                if (w < 20 || h < 20) return;
                Rect r = new Rect(0, 0, w, h);
                Brush fill = look == "Sky" ? on ? Ui.Paper : Shade.Slip : on ? Ui.PanelStrong : (Brush)Ui.Panel;
                Pen edge = !on ? null : new Pen(look == "Sky" ? Ui.White : (Brush)Ui.Rim, thick);
                if (on) r.Inflate(-thick / 2, -thick / 2);
                double round = look == "Sky" ? 22 : r.Height / 2;
                d.DrawRoundedRectangle(fill, edge, r, round, round);
            }

        }

        /// <summary>What is behind the list, as behind the settings: waves of light.</summary>
        class Behind : FrameworkElement
        {
            public Behind() { IsHitTestVisible = false; ClipToBounds = true; }

            static Brush Fall(Color c, byte from, byte to, Point a, Point b) { LinearGradientBrush g = new LinearGradientBrush(Ui.Fade(c, from), Ui.Fade(c, to), a, b); g.Freeze(); return g; }
            static Pen Thin(Color c, byte a, double w) { Pen p = new Pen(Ui.Solid(a, c.R, c.G, c.B), w); p.Freeze(); return p; }

            protected override void OnRender(DrawingContext d)
            {
                double w = ActualWidth, h = ActualHeight;
                Color e = Ui.Edge.Color;
                {
                    d.DrawRectangle(Fall(e, 0, 30, new Point(0, 0), new Point(0, 1)), null, new Rect(0, h * 0.55, w, h * 0.45));
                    for (int k = 0; k < 5; k++)
                    {
                        StreamGeometry g = new StreamGeometry();
                        using (StreamGeometryContext c = g.Open())
                        {
                            for (double x = -10; x <= w + 10; x += 10)
                            {
                                Point at = new Point(x, h * 0.83 - k * 14 + 46 * Math.Sin(x / 150 + k * 0.55) + 18 * Math.Sin(x / 71 - k * 0.9));
                                if (x < 0) c.BeginFigure(at, false, false); else c.LineTo(at, true, true);
                            }
                        }
                        g.Freeze();
                        d.DrawGeometry(null, Thin(e, 16, 7), g);
                        d.DrawGeometry(null, Thin(e, (byte)(105 - k * 17), 1.5), g);
                    }
                }
            }
        }
    }
}