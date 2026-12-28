using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GStudio
{
    /// <summary>The icons of Shizuka Night: strokes of a brush that begin wet and end dry, and one touch of red.</summary>
    static class InkIcons
    {
        static string Dot(double x, double y, double r) { return string.Format(CultureInfo.InvariantCulture, "M{0},{1} A{2},{3} 8 1 1 {4},{1} A{2},{3} 8 1 1 {0},{1} Z ", x - r, y, r, r * .94, x + r); }
        // s6=path: a stroke, 6 wide. f=path: filled. An r in front: red.
        static readonly Dictionary<string, string[]> all = new Dictionary<string, string[]>
        {
            { "Hub", new[] { "s6=M2,21 C13,18 21,11 24,4", "s6=M46,21 C35,18 27,11 24,4", "s5=M10,20 L10,42", "s5=M38,20 L38,42", "s4.5=M6,43 L42,43", "rf=M19,42 L19,32 C19,26 29,26 29,32 L29,42 Z" } },
            { "Games", new[] { "s5.5=M16,14 L33,13 C44,13 48,38 41,40 C36,40 35,32 31,31 L17,31 C13,32 12,40 7,40 C0,38 4,14 16,14", "s4.5=M11,22 L20,22", "s4.5=M15.500,17.500 L15.500,27", "rf=" + Dot(33, 21, 4) } },
            { "Apps", new[] { "f=M4,6 C10,4 16,5 21,4 C22,10 20,16 21,21 C15,22 9,20 5,21 C4,16 5,11 4,6 Z", "f=M4,28 C10,26 16,28 21,27 C22,33 20,39 21,44 C15,45 9,43 5,44 C4,39 5,33 4,28 Z", "f=M27,28 C33,26 38,28 44,27 C45,33 43,39 44,44 C38,45 32,43 28,44 C27,39 28,33 27,28 Z", "rf=" + Dot(35.5, 13, 8.6) } },
            { "Library", new[] { "s6.5=M4,7 L44,7", "s4=M11,8 L11,38", "s4=M37,8 L37,38", "s6.5=M7,40 L41,40", "s3.5=M18,31 L30,31", "rf=" + Dot(24, 19, 5.4) } },
            { "Store", new[] { "s5.5=M9,17 C18,16 30,18 39,17 C40,26 42,35 43,43 C30,45 18,42 5,43 C6,34 8,26 9,17", "s4.5=M16,20 C14,1 34,1 32,20", "rf=" + Dot(24, 31, 5) } },
            { "Search", new[] { "s6.5=M31,9 C18,-1 1,14 7,28 C13,39 34,36 35,21 C35,16 34,13 32,11", "s7.5=M31,32 L45,46", "rf=" + Dot(20.5, 20, 4.6) } },
            { "Settings", new[] { "s4.5=M3,11 L45,11", "s4.5=M3,24 L45,24", "s4.5=M3,37 L45,37", "f=" + Dot(15, 11, 6), "rf=" + Dot(33, 24, 6.4), "f=" + Dot(20, 37, 6) } },
            { "Profile", new[] { "f=M1,24 C13,20 20,11 24,4 C28,11 35,20 47,24 C35,29 13,29 1,24 Z", "s4.5=M14,28 C14,39 34,39 34,28", "rs6.5=M11,40 C20,46 31,45 37,38" } },
            { "Look", new[] { "s6.5=M45,3 L27,23", "f=M23,20 L30,27 C27,38 17,43 3,45 C9,36 12,26 23,20 Z", "rf=" + Dot(39, 39, 5) } },
            { "Background", new[] { "s6=M2,38 C9,30 14,22 18,14 C22,22 25,27 28,33", "s5=M25,29 C28,25 30,22 33,20 C37,27 41,33 46,38", "s4=M3,44 L45,44", "rf=" + Dot(36, 9, 5.6) } },
            { "Sound", new[] { "f=M3,18 C7,17 10,18 13,17 L25,7 C26,18 26,30 25,41 L13,31 C10,30 7,31 3,30 Z", "rs4.5=M31,17 C36,21 36,27 31,31", "rs4.5=M37,10 C47,18 47,30 37,38" } },
            { "Emulators", new[] { "s5=M10,4 C20,3 29,5 38,4 C39,18 37,31 38,44 C29,45 19,43 10,44 C9,31 11,18 10,4", "rf=M16,10 L32,10 L32,23 L16,23 Z", "s4=M14,34 L23,34", "s4=M18.500,29.500 L18.500,38.500", "f=" + Dot(31, 34, 3.4) } },
            { "System", new[] { "s5=M4,6 C17,5 31,7 44,6 C45,16 43,25 44,34 C31,35 17,33 4,34 C3,25 5,16 4,6", "s5=M24,35 L24,43", "s5.5=M13,43 L35,43", "rs4.5=M13,14 L20,20 L13,27" } },
            { "Credits", new[] { "f=" + Dot(24, 10, 7.4), "f=" + Dot(37.3, 19.7, 7.4), "f=" + Dot(32.2, 35.3, 7.4), "f=" + Dot(15.8, 35.3, 7.4), "f=" + Dot(10.7, 19.7, 7.4), "rf=" + Dot(24, 24, 5.4) } },
            { "Play", new[] { "f=M11,4 C22,12 34,19 45,24 C34,30 22,37 11,44 C14,31 14,17 11,4 Z" } },
            { "Like", new[] { "rf=M24,43 C5,31 1,20 4,13 C8,3 21,5 24,14 C28,4 41,4 44,14 C47,22 41,32 24,43 Z" } },
            { "Unliked", new[] { "rs5=M24,42 C5,31 2,20 5,13 C9,4 21,6 24,15", "rs5=M24,15 C28,5 40,5 43,14 C46,22 40,32 25,42" } },
            { "Options", new[] { "f=" + Dot(7, 24, 5.4), "rf=" + Dot(24, 24, 5.8), "f=" + Dot(41, 24, 5.4) } },
            { "Back", new[] { "s7=M45,24 L8,24", "s6.5=M21,8 C16,15 10,20 4,24 C10,28 16,33 21,40" } },
            { "Music", new[] { "s5=M18,37 L18,9", "s7=M17,11 L41,5", "s5=M39,6 L39,31", "f=" + Dot(13, 38, 6.6), "rf=" + Dot(34, 33, 6.6) } },
            { "Videos", new[] { "s5=M4,9 C17,8 31,10 44,9 C45,19 43,29 44,39 C31,40 17,38 4,39 C3,29 5,19 4,9", "rf=M18,15 C24,19 29,22 34,24 C29,27 24,30 18,34 Z" } },
            { "Browser", new[] { "s6=M34,7 C18,-2 1,12 5,28 C10,46 38,47 43,27 C45,18 41,11 36,8", "s3.5=M6,24 L42,24", "s3.5=M24,5 C14,15 14,33 24,43 C34,33 34,15 26,6", "rf=" + Dot(24, 24, 4.6) } },
            { "Files", new[] { "s5=M4,41 C4,30 3,19 4,8 L18,8 L22,14 L44,14 C45,23 43,32 44,41 C31,42 17,40 4,41", "rs5=M12,26 L36,26" } },
            { "Recorder", new[] { "s6=M33,7 C17,-1 1,12 5,28 C10,46 38,46 43,27 C45,18 41,11 35,8", "rf=" + Dot(24, 25, 8.4) } },
        };
        static Brush B(string c) { Brush b = (Brush)new BrushConverter().ConvertFromString(c); b.Freeze(); return b; }
        static readonly Brush paper = B("#FAF7EF"), snow = B("#F0F3F7"), lantern = B("#EA3A2C");
        /// <summary>A stroke of a brush along a line: it opens quickly, then thins out.</summary>
        internal static Geometry Stroke(string way, double wide)
        {
            PathGeometry p = PathGeometry.CreateFromGeometry(Geometry.Parse(way)); const int n = 48; Point[] a = new Point[n + 1], b = new Point[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double t = i / (double)n; Point at, to; p.GetPointAtFractionLength(t, out at, out to); Vector v = new Vector(-to.Y, to.X); if (v.Length > 0) v.Normalize();
                double w = wide / 2 * Math.Min(1, .62 + t * 4) * (1 - .52 * t * t * t); a[i] = at + v * w; b[i] = at - v * w;
            }
            GeometryGroup all = new GeometryGroup { FillRule = FillRule.Nonzero }; StreamGeometry s = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (StreamGeometryContext c = s.Open()) { c.BeginFigure(a[0], true, true); c.PolyLineTo(a.Skip(1).Concat(b.Reverse()).ToArray(), true, true); }
            all.Children.Add(s); Point first, last, x; p.GetPointAtFractionLength(0, out first, out x); p.GetPointAtFractionLength(1, out last, out x); all.Children.Add(new EllipseGeometry(first, wide * .31, wide * .31)); all.Children.Add(new EllipseGeometry(last, wide * .24, wide * .24)); all.Freeze(); return all;
        }
        static readonly Dictionary<string, Drawing> made = new Dictionary<string, Drawing>();
        public static Drawing Draw(string name, bool onRed)
        {
            Drawing have; if (made.TryGetValue(name + onRed, out have)) return have; DrawingGroup d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(Brushes.Transparent, null, Geometry.Parse("M-1,-1 L49,-1 L49,49 L-1,49 Z")));
            foreach (string s in all[name]) { int at = s.IndexOf('='); string how = s.Substring(0, at), way = s.Substring(at + 1); bool r = how[0] == 'r'; if (r) how = how.Substring(1); d.Children.Add(new GeometryDrawing(onRed ? paper : r ? lantern : snow, null, how[0] == 's' ? Stroke(way, double.Parse(how.Substring(1), CultureInfo.InvariantCulture)) : Geometry.Parse(way))); }
            d.Freeze(); made[name + onRed] = d; return d;
        }
    }
}