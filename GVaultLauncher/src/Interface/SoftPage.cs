using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>
    /// The page behind everything in the Sky theme: the game's own picture, out of focus and light enough for dark words. A new one
    /// comes softly over the last. Up to three are on their way at once; whoever moves faster gets the last one asked for.
    /// </summary>
    public class SoftPage : Grid
    {
        readonly Image[] sheets = { new Image(), new Image(), new Image() };
        BitmapSource waiting;
        int top;
        /// <summary>The one that is there or on its way, for the self-test.</summary>
        public BitmapSource Last { get; private set; }

        public SoftPage()
        {
            Opacity = 0;
            foreach (Image i in sheets) { i.Stretch = Stretch.UniformToFill; i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; i.Visibility = Visibility.Collapsed; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.Linear); Children.Add(i); }
        }

        /// <summary>Back to the plain sky.</summary>
        public void Leave() { waiting = null; Last = null; Ui.To(this, OpacityProperty, 0, 400); }

        public void Clear() { BeginAnimation(OpacityProperty, null); Opacity = 0; waiting = Last = null; foreach (Image i in sheets) { i.Source = null; i.Visibility = Visibility.Collapsed; } }

        public void Show(BitmapSource b, int ms)
        {
            Ui.To(this, OpacityProperty, 1, 400);
            if (b == Last) return;
            Last = b;
            int n = Array.FindIndex(sheets, x => x.Source == null);
            if (n < 0) { waiting = b; return; }
            waiting = null;
            Image s = sheets[n];
            bool first = sheets.All(x => x.Source == null);
            s.Source = b;
            s.Visibility = Visibility.Visible;
            Panel.SetZIndex(s, ++top);
            s.BeginAnimation(OpacityProperty, null);
            s.Opacity = 1;
            if (first) return; // the whole page comes softly
            s.Opacity = 0;
            Ui.To(s, OpacityProperty, 1, ms, 0, () => Done(n, b));
        }

        void Done(int n, BitmapSource b)
        {
            Image s = sheets[n];
            if (s.Source != b) return;
            foreach (Image i in sheets) if (i != s && Panel.GetZIndex(i) < Panel.GetZIndex(s)) { i.Source = null; i.Visibility = Visibility.Collapsed; }
            if (waiting != null) { BitmapSource w = waiting; Last = null; Show(w, 700); }
        }

        /// <summary>Makes such a page of a picture. It takes a moment, so never on the thread of the window.</summary>
        public static BitmapSource Blur(string path)
        {
            const int W = 480, H = 270, R = 6;
            BitmapSource f;
            using (FileStream m = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                BitmapFrame one = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                double k = Math.Max((double)W / one.PixelWidth, (double)H / one.PixelHeight);
                int fw = Math.Max(W, (int)Math.Ceiling(one.PixelWidth * k)), fh = Math.Max(H, (int)Math.Ceiling(one.PixelHeight * k));
                m.Position = 0;
                BitmapImage i = new BitmapImage();
                i.BeginInit();
                i.CacheOption = BitmapCacheOption.OnLoad;
                i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                i.DecodePixelWidth = fw;
                i.DecodePixelHeight = fh;
                i.StreamSource = m;
                i.EndInit();
                f = new FormatConvertedBitmap(new CroppedBitmap(i, new Int32Rect((fw - W) / 2, (int)((fh - H) * 0.4), W, H)), PixelFormats.Bgr32, null, 0);
            }
            byte[] a = new byte[W * H * 4];
            f.CopyPixels(a, W * 4, 0);
            float[][] c = new float[3][];
            Parallel.For(0, 3, n =>
            {
                float[] v = new float[W * H], u = new float[W * H];
                for (int i = 0; i < v.Length; i++) v[i] = a[i * 4 + n] / 255f;
                for (int pass = 0; pass < 3; pass++) { Box(v, u, W, H, 1, W, R); Box(u, v, H, W, W, 1, R); }
                c[n] = v;
            });
            Random dust = new Random(1); // finer than the eye sees; without it soft colours show steps
            double mb = c[0].Average(), mg = c[1].Average(), mr = c[2].Average(), ml = mb * 0.11 + mg * 0.59 + mr * 0.3, mk = Math.Min(1.5, 0.75 / Math.Max(0.02, ml));
            for (int i = 0; i < W * H; i++)
            {
                double b = c[0][i], g = c[1][i], r = c[2][i], l = Math.Max(0.02, b * 0.11 + g * 0.59 + r * 0.3);
                // Every picture is brought to the same lightness, so words are always easy to read. Its colours stay, and what is light and dark in it a little.
                // Colours in dark corners are not made strong, and all lean to the middle colour of the picture: one mood, no rainbow.
                double to = 0.63 + 0.25 * Math.Pow(l, 0.6), k = Math.Min(1.15, to / l) * 0.62, m = 0.3 * mk;
                a[i * 4] = To(to + (b - l) * k + (mb - ml) * m, dust);
                a[i * 4 + 1] = To(to + (g - l) * k + (mg - ml) * m, dust);
                a[i * 4 + 2] = To(to + (r - l) * k + (mr - ml) * m, dust);
                a[i * 4 + 3] = 255;
            }
            BitmapSource s = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, a, W * 4);
            s.Freeze();
            return s;
        }

        static byte To(double v, Random dust) { return (byte)(Math.Max(0, Math.Min(0.998, v)) * 255 + dust.NextDouble()); }

        /// <summary>The middle of 2r + 1 neighbours, line by line.</summary>
        internal static void Box(float[] from, float[] to, int along, int lines, int step, int line, int r)
        {
            for (int y = 0; y < lines; y++)
            {
                int o = y * line;
                float sum = 0;
                for (int i = -r; i <= r; i++) sum += from[o + Math.Max(0, Math.Min(along - 1, i)) * step];
                for (int x = 0; x < along; x++)
                {
                    to[o + x * step] = sum / (2 * r + 1);
                    sum += from[o + Math.Min(along - 1, x + r + 1) * step] - from[o + Math.Max(0, x - r) * step];
                }
            }
        }
    }
}
