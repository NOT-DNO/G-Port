using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GStudio
{
    /// <summary>More shapes for pictures, plates and buttons.</summary>
    static class MoreShapes
    {
        public static readonly string[] Names = { "Pointed arch", "Horseshoe arch", "Lobed arch", "Low arch", "Oval", "Octagon", "Plaque", "Pebble", "Ticket", "Tag", "Stamp", "Torn paper", "Left page", "Right page", "Brush stroke", "Blade" };   // all of them
        public static readonly string[] Buttons = { "Pebble", "Plaque", "Octagon", "Ticket", "Tag", "Brush stroke", "Blade" }; // those that also make a good button for a whole theme

        /// <summary>A closed, frozen form inside 0,0 - w,h. Null: not one of these.</summary>
        public static Geometry Make(string shape, double w, double h, double corner)
        {
            if (shape == "Oval") { Geometry e = new EllipseGeometry(new Rect(0, 0, w, h)); e.Freeze(); return e; }
            double low = Math.Min(w, h); StreamGeometry s = new StreamGeometry();
            using (StreamGeometryContext c = s.Open()) switch (shape)
                {
                    case "Pointed arch": Pointed(c, w, h); break;
                    case "Horseshoe arch": Horseshoe(c, w, h); break;
                    case "Lobed arch": Lobed(c, w, h); break;
                    case "Low arch":
                        double rise = Math.Min(w * .15, h * .34), big = (w * w / 4 + rise * rise) / (2 * rise);
                        c.BeginFigure(new Point(0, h), true, true); To(c, 0, rise); c.ArcTo(new Point(w, rise), new Size(big, big), 0, false, SweepDirection.Clockwise, true, true); To(c, w, h); break;
                    case "Octagon": Octagon(c, w, h, Math.Min(low * .29, 130)); break;
                    case "Plaque": // the corners are taken away in a round
                        double k = Math.Min(low * .21, 42); Size z = new Size(k, k); c.BeginFigure(new Point(k, 0), true, true);
                        To(c, w - k, 0); c.ArcTo(new Point(w, k), z, 0, false, SweepDirection.Counterclockwise, true, true); To(c, w, h - k); c.ArcTo(new Point(w - k, h), z, 0, false, SweepDirection.Counterclockwise, true, true);
                        To(c, k, h); c.ArcTo(new Point(0, h - k), z, 0, false, SweepDirection.Counterclockwise, true, true); To(c, 0, k); c.ArcTo(new Point(k, 0), z, 0, false, SweepDirection.Counterclockwise, true, true); break;
                    case "Pebble": // no corner anywhere; it lies a little heavier at its foot
                        double a = Math.Min(w / 2, h * .72), m = h * .47; c.BeginFigure(new Point(a, 0), true, true); To(c, w - a, 0);
                        c.BezierTo(new Point(w - a * .30, 0), new Point(w, m * .34), new Point(w, m), true, true); c.BezierTo(new Point(w, m + (h - m) * .74), new Point(w - a * .24, h), new Point(w - a, h), true, true); To(c, a, h);
                        c.BezierTo(new Point(a * .24, h), new Point(0, m + (h - m) * .74), new Point(0, m), true, true); c.BezierTo(new Point(0, m * .34), new Point(a * .30, 0), new Point(a, 0), true, true); break;
                    case "Brush stroke": // it begins round and full, and ends dry
                        double t = Math.Min(h * .5, w * .3); c.BeginFigure(new Point(t * .5, h * .1), true, true);
                        c.BezierTo(new Point(w * .3, -h * .03), new Point(w * .62, h * .09), new Point(w - t * .5, h * .02), true, true);
                        c.BezierTo(new Point(w - t * .1, h * .04), new Point(w, h * .1), new Point(w - t * .12, h * .2), true, true); c.BezierTo(new Point(w - t * .5, h * .27), new Point(w - t * .2, h * .3), new Point(w, h * .38), true, true);
                        c.BezierTo(new Point(w - t * .2, h * .48), new Point(w - t * .6, h * .5), new Point(w - t * .28, h * .6), true, true); c.BezierTo(new Point(w - t * .02, h * .68), new Point(w - t * .1, h * .76), new Point(w - t * .5, h * .8), true, true);
                        c.BezierTo(new Point(w - t * .2, h * .88), new Point(w - t * .5, h * .97), new Point(w - t, h * .96), true, true); c.BezierTo(new Point(w * .6, h * 1.02), new Point(w * .3, h * .93), new Point(t * .6, h * .97), true, true);
                        c.BezierTo(new Point(-t * .1, h * .95), new Point(-t * .12, h * .2), new Point(t * .5, h * .1), true, true); break;
                    case "Blade": // cut on one side, a point on the other
                        double tip = Math.Min(h * .5, w * .3); c.BeginFigure(new Point(0, 0), true, true); To(c, w - tip, 0); To(c, w, h / 2); To(c, w - tip, h); To(c, 0, h); To(c, tip * .45, h / 2); break;
                    case "Ticket": Ticket(c, w, h); break;
                    case "Tag": Tag(c, w, h); break;
                    case "Stamp": Stamp(c, w, h); break;
                    case "Torn paper": Torn(c, w, h); break;
                    case "Left page": Leaf(c, w, h, true); break;
                    case "Right page": Leaf(c, w, h, false); break;
                }
            s.Freeze(); return s;
        }

        static void To(StreamGeometryContext c, double x, double y) { c.LineTo(new Point(x, y), true, true); }

        /// <summary>A Persian arch: it leaves the wall upright, bends soon and runs almost straight to its point.</summary>
        static void Pointed(StreamGeometryContext c, double w, double h)
        {
            double up = Math.Min(w * .60, h * .66); c.BeginFigure(new Point(0, h), true, true); To(c, 0, up);
            c.BezierTo(new Point(0, up * .47), new Point(w * .19, up * .27), new Point(w / 2, 0), true, true); c.BezierTo(new Point(w * .81, up * .27), new Point(w, up * .47), new Point(w, up), true, true); To(c, w, h);
        }
        /// <summary>More than half a circle on a narrower gate.</summary>
        static void Horseshoe(StreamGeometryContext c, double w, double h)
        {
            double r = w / 2, inset = w * .075, dx = r - inset, tall = Math.Min(r, h / 2.1), down = tall + tall * Math.Sqrt(1 - dx * dx / (r * r)); Size z = new Size(r, tall);
            c.BeginFigure(new Point(inset, h), true, true); To(c, inset, down); c.ArcTo(new Point(r, 0), z, 0, false, SweepDirection.Clockwise, true, true); c.ArcTo(new Point(w - inset, down), z, 0, false, SweepDirection.Clockwise, true, true); To(c, w - inset, h);
        }
        /// <summary>An arch made of nine small ones.</summary>
        static void Lobed(StreamGeometryContext c, double w, double h)
        {
            const int n = 9; double step = Math.PI / n, half = Math.Sin(step / 2), bulge = .62, r = half * (1 + bulge * bulge) / (2 * bulge) * 1.0, sag = half * bulge; // on a circle of 1: half of the chord, how far a small arch stands out
            double far = 0; for (int i = 0; i < n; i++) far = Math.Max(far, (Math.Cos(step / 2) - (r - sag)) * Math.Cos((i + .5) * step) + r); // the widest point
            double top = Math.Cos(step / 2) + sag, k = w / 2 / far, v = Math.Min(k, h * .72 / top); Size z = new Size(r * k, r * v); double x = w / 2, y = top * v;
            c.BeginFigure(new Point(x - k, h), true, true); To(c, x - k, y); for (int i = 1; i <= n; i++) c.ArcTo(new Point(x - Math.Cos(i * step) * k, y - Math.Sin(i * step) * v), z, 0, false, SweepDirection.Clockwise, true, true); To(c, x + k, h);
        }
        static void Octagon(StreamGeometryContext c, double w, double h, double k)
        {
            Point[] p = { new Point(k, 0), new Point(w - k, 0), new Point(w, k), new Point(w, h - k), new Point(w - k, h), new Point(k, h), new Point(0, h - k), new Point(0, k) }; Soft(c, p, k * .30);
        }
        /// <summary>Straight lines whose corners are a little round.</summary>
        static void Soft(StreamGeometryContext c, Point[] p, double r)
        {
            for (int i = 0; i < p.Length; i++)
            {
                Point was = p[(i + p.Length - 1) % p.Length], now = p[i], next = p[(i + 1) % p.Length]; Vector a = was - now, b = next - now; double ra = Math.Min(r, a.Length / 2), rb = Math.Min(r, b.Length / 2); a.Normalize(); b.Normalize();
                if (i == 0) c.BeginFigure(now + a * ra, true, true); else c.LineTo(now + a * ra, true, true); c.QuadraticBezierTo(now, now + b * rb, true, true);
            }
        }
        static void Ticket(StreamGeometryContext c, double w, double h)
        {
            double r = Math.Min(Math.Min(w, h) * .13, 26), n = Math.Min(Math.Min(w, h) * .14, 28); Size z = new Size(r, r), q = new Size(n, n); SweepDirection on = SweepDirection.Clockwise, off = SweepDirection.Counterclockwise;
            c.BeginFigure(new Point(r, 0), true, true); To(c, w - r, 0); c.ArcTo(new Point(w, r), z, 0, false, on, true, true); To(c, w, h / 2 - n); c.ArcTo(new Point(w, h / 2 + n), q, 0, false, off, true, true); To(c, w, h - r); c.ArcTo(new Point(w - r, h), z, 0, false, on, true, true);
            To(c, r, h); c.ArcTo(new Point(0, h - r), z, 0, false, on, true, true); To(c, 0, h / 2 + n); c.ArcTo(new Point(0, h / 2 - n), q, 0, false, off, true, true); To(c, 0, r); c.ArcTo(new Point(r, 0), z, 0, false, on, true, true);
        }
        /// <summary>A label with a hole for the string at its left end.</summary>
        static void Tag(StreamGeometryContext c, double w, double h)
        {
            double low = Math.Min(w, h), kx = Math.Min(low * .27, 90), ky = Math.Min(low * .30, 100), r = Math.Min(low * .10, 20), hole = Math.Min(low * .068, 20), at = Math.Min(low * .185, 60);
            Soft(c, new[] { new Point(kx, 0), new Point(w, 0), new Point(w, h), new Point(kx, h), new Point(0, h - ky), new Point(0, ky) }, r);
            Size z = new Size(hole, hole); c.BeginFigure(new Point(at - hole, h / 2), true, true); c.ArcTo(new Point(at + hole, h / 2), z, 0, false, SweepDirection.Clockwise, true, true); c.ArcTo(new Point(at - hole, h / 2), z, 0, false, SweepDirection.Clockwise, true, true);
        }
        /// <summary>The teeth of a stamp: as many as fit exactly, with whole corners.</summary>
        static void Stamp(StreamGeometryContext c, double w, double h)
        {
            double want = Math.Max(8, Math.Min(26, Math.Min(w, h) * .075)); int nx = Math.Max(3, (int)Math.Round(w / want)), ny = Math.Max(3, (int)Math.Round(h / want)); double px = w / nx, py = h / ny, r = Math.Min(px, py) * .29; Size z = new Size(r, r); SweepDirection off = SweepDirection.Counterclockwise;
            c.BeginFigure(new Point(0, 0), true, true);
            for (int i = 0; i < nx; i++) { double x = (i + .5) * px; To(c, x - r, 0); c.ArcTo(new Point(x + r, 0), z, 0, false, off, true, true); } To(c, w, 0);
            for (int i = 0; i < ny; i++) { double y = (i + .5) * py; To(c, w, y - r); c.ArcTo(new Point(w, y + r), z, 0, false, off, true, true); } To(c, w, h);
            for (int i = nx - 1; i >= 0; i--) { double x = (i + .5) * px; To(c, x + r, h); c.ArcTo(new Point(x - r, h), z, 0, false, off, true, true); } To(c, 0, h);
            for (int i = ny - 1; i >= 0; i--) { double y = (i + .5) * py; To(c, 0, y + r); c.ArcTo(new Point(0, y - r), z, 0, false, off, true, true); }
        }
        /// <summary>Whole at three sides, torn off at its foot.</summary>
        static void Torn(StreamGeometryContext c, double w, double h)
        {
            double deep = Math.Min(h * .10, 44); List<Point> p = new List<Point> { new Point(w, 0) };
            for (double x = w; x > 0; x -= 2.5) p.Add(new Point(x, Edge(x, h, deep))); p.Add(new Point(0, Edge(0, h, deep))); c.BeginFigure(new Point(0, 0), true, true); c.PolyLineTo(p, true, true);
        }
        static double Edge(double x, double h, double deep) { double v = .5 + Scene.Rough(x / 260 + 3, 1, 5, 3) * .95 + Scene.Rough(x / 34, 4, 9, 3) * .34 + Scene.Rough(x / 7, 9, 3, 2) * .16; return h - deep * Math.Max(0, Math.Min(1, v)); }
        /// <summary>A page of an open book: it goes down into the fold.</summary>
        static void Leaf(StreamGeometryContext c, double w, double h, bool left)
        {
            double d = Math.Min(h * .045, w * .06), r = Math.Min(Math.Min(w, h) * .02, 8); Func<double, double, Point> at = delegate(double x, double y) { return new Point(left ? w - x : x, y); };
            c.BeginFigure(at(0, d), true, true); c.BezierTo(at(w * .07, d * .1), at(w * .22, 0), at(w * .42, d * .05), true, true); c.BezierTo(at(w * .65, d * .12), at(w * .85, d * .34), at(w - r, d * .42), true, true); c.QuadraticBezierTo(at(w, d * .43), at(w, d * .43 + r), true, true);
            double e = h - d; c.LineTo(at(w, e + d * .43 - r), true, true); c.QuadraticBezierTo(at(w, e + d * .43), at(w - r, e + d * .42), true, true); c.BezierTo(at(w * .85, e + d * .34), at(w * .65, e + d * .12), at(w * .42, e + d * .05), true, true); c.BezierTo(at(w * .22, e), at(w * .07, e + d * .1), at(0, h), true, true);
        }
    }
}
