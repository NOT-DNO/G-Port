using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GStudio
{
    /// <summary>One piece on a page. Sizes are in the launcher's own 1920 x 1080. Colours are names of the theme's
    /// colours ("Accent", "Text/60" = 60 % strong) so one change in the theme reaches every page.</summary>
    public class Block
    {
        public string Kind = "Text", Name = "", Text = "", Bind = "", Go = "", Style = "";
        public double X, Y, W = 300, H = 60, Size = 26, Turn, Alpha = 100, Blur, Corner = -1, Line, Gap = 24, Grow = 130, Tilt, Lead;
        public int Slot, Count = 7;
        public bool Pinned, Bold, Italic, Caps, Shadow, Hidden, Locked, Main, On, Strike;
        public bool Still; // only to look at: it cannot be chosen
        public string Face = "Body", Ink = "Text", Fill = "Panel", LineInk = "Line", Align = "Left", Shape = "";
        public string Picture = "", Fade = "", Enter = "";
        public int Delay;
        public double Zoom = 100, MoveX, MoveY;
        public double Depth, Rim; public bool Hole, Floor; // its shadow (0 to 100), a rim round it; cut into the wall; standing on the ground
        public int Ahead; // games before the chosen one in a row
        public string From = ""; // which list a pinned piece takes its place from; empty: the one that belongs to the page
        public double Mirror; // 0 to 100: how clearly still water under it shows it once more

        public Block Copy() { return Theme.Json.Deserialize<Block>(Theme.Json.Serialize(Theme.Map(this))); }
        public Rect Box { get { return new Rect(X, Y, W, H); } }
    }

    public class Page
    {
        public string Name = "";
        public bool Plain; // without the pieces that are on every page
        public bool NoBar; // without the bar and the keys, but the room stays
        public List<Block> Blocks = new List<Block>();
    }

    public class Theme
    {
        public const double Wide = 1920, High = 1080;
        public static readonly string[] Places = { "Games", "Hub", "Library", "Store", "Apps", "Search", "Game page", "Settings" };
        public static readonly string[] Inks = { "Back", "Panel", "Text", "Quiet", "Accent", "Line" };
        public static readonly string[] Shapes = new[] { "Round", "Soft", "Sharp", "Leaf", "Flag", "Cut", "Barrel", "Slant", "Tab", "Word", "Glass", "Water line" }.Concat(MoreShapes.Buttons).ToArray();
        public static readonly string[] Suns = { "Left", "Above", "Right" };
        public static readonly string[] Marks = { "Fill", "Edge" };
        public static readonly string[] Moves = { "Fade", "Slide", "Rise", "Zoom", "None" };
        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 50000000 };

        public int Version = 1;
        public string Name = "My theme", About = "";
        public Dictionary<string, string> Colours = new Dictionary<string, string>();
        public string TitleFont = "Segoe UI Semibold", BodyFont = "Segoe UI";
        public string Shape = "Soft", Move = "Fade";
        public string Sun = "Above"; // where the light comes from: every shadow follows it
        public string Mark = "Fill"; // what has the focus: filled with the accent colour, or in the colour of the words with an edge
        public double Corner = 10;
        public int MoveMs = 420;
        public List<Block> Frame = new List<Block>(); // on every page
        public List<Page> Pages = new List<Page>();
        [ScriptIgnore] public Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();

        public static Theme Fresh()
        {
            Theme t = new Theme();
            t.Dress("#141820", "#222936", "#FFFFFF", "#9AA6B8", "#7FB2E5", "#3A4454");
            foreach (string p in Places) t.Pages.Add(new Page { Name = p });
            return t;
        }

        public void Dress(params string[] six) { for (int i = 0; i < 6; i++) Colours[Inks[i]] = six[i]; }

        public string Encode() { return Json.Serialize(Map(this)); }

        /// <summary>.NET does not promise the order in which it lists the fields of a class. Ours is always the order they are written in,
        /// so two equal themes are always the same text: undo and "not saved yet" depend on it.</summary>
        static readonly Dictionary<Type, System.Reflection.FieldInfo[]> order = new Dictionary<Type, System.Reflection.FieldInfo[]>();
        static System.Reflection.FieldInfo[] Parts(Type t)
        {
            System.Reflection.FieldInfo[] f;
            lock (order) if (!order.TryGetValue(t, out f)) order[t] = f = t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Where(x => x.Name != "Files").OrderBy(x => x.MetadataToken).ToArray();
            return f;
        }
        public static Dictionary<string, object> Map(object o)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (System.Reflection.FieldInfo f in Parts(o.GetType()))
            {
                object v = f.GetValue(o);
                if (v is List<Block>) v = ((List<Block>)v).Select(b => Map(b)).ToList(); else if (v is List<Page>) v = ((List<Page>)v).Select(p => Map(p)).ToList();
                else if (v is Dictionary<string, string>) { Dictionary<string, string> c = (Dictionary<string, string>)v; v = c.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value); }
                d[f.Name] = v;
            }
            return d;
        }
        public static Theme Decode(string s, Dictionary<string, byte[]> files)
        {
            Theme t = Json.Deserialize<Theme>(s);
            if (t == null) throw new InvalidDataException(L.T("This is not a Studio theme.")); t.Files = files ?? new Dictionary<string, byte[]>();
            return t;
        }

        public Color Ink(string token)
        {
            if (string.IsNullOrEmpty(token)) return Colors.Transparent;
            string name = token; double strong = 1;
            int cut = token.IndexOf('/');
            if (cut > 0) { double v; if (double.TryParse(token.Substring(cut + 1), out v)) strong = Math.Max(0, Math.Min(100, v)) / 100; name = token.Substring(0, cut); }
            string hex;
            if (!Colours.TryGetValue(name, out hex)) hex = name;
            Color c;
            try { c = (Color)ColorConverter.ConvertFromString(hex); } catch (FormatException) { c = Colors.Gray; }
            c.A = (byte)(c.A * strong);
            return c;
        }
        public SolidColorBrush Paint(string token) { SolidColorBrush b = new SolidColorBrush(Ink(token)); b.Freeze(); return b; }

        // ------------------------------------------------------------------ files

        public void Save(string file)
        {
            string tmp = file + ".new";
            HashSet<string> used = new HashSet<string>(Pages.SelectMany(p => p.Blocks).Concat(Frame).Select(b => b.Picture));
            using (FileStream f = File.Create(tmp))
            using (ZipArchive z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                using (StreamWriter w = new StreamWriter(z.CreateEntry("theme.json").Open())) w.Write(Encode());
                foreach (KeyValuePair<string, byte[]> p in Files.Where(p => used.Contains(p.Key)))
                    using (Stream s = z.CreateEntry("pictures/" + p.Key, CompressionLevel.NoCompression).Open()) s.Write(p.Value, 0, p.Value.Length);
            }
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
        }

        public static Theme Load(string file)
        {
            using (FileStream f = File.OpenRead(file)) return Load(f);
        }

        /// <summary>One that is part of the program.</summary>
        public static Theme Load(Stream f)
        {
            Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
            using (ZipArchive z = new ZipArchive(f, ZipArchiveMode.Read))
            {
                ZipArchiveEntry e = z.GetEntry("theme.json");
                if (e == null || e.Length > 20000000) throw new InvalidDataException(L.T("This is not a Studio theme."));
                string json;
                using (StreamReader r = new StreamReader(e.Open())) json = r.ReadToEnd();
                long total = 0;
                foreach (ZipArchiveEntry p in z.Entries.Where(p => p.FullName.StartsWith("pictures/") && p.Name != ""))
                {
                    if ((total += p.Length) > 300000000) throw new InvalidDataException(L.T("The pictures of this theme are too large."));
                    using (Stream s = p.Open()) using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); files[p.Name] = m.ToArray(); }
                }
                Theme t = Decode(json, files);
                t.Heal();
                return t;
            }
        }

        static double Fit(double v, double min, double max, double other) { return double.IsNaN(v) || double.IsInfinity(v) ? other : Math.Max(min, Math.Min(max, v)); }

        /// <summary>A damaged or foreign file must never stop the Studio: everything is brought into its limits.</summary>
        public void Heal()
        {
            if (Colours == null) Colours = new Dictionary<string, string>();
            Theme fresh = null;
            foreach (string k in Inks) if (!Colours.ContainsKey(k) || Colours[k] == null) { if (fresh == null) fresh = Fresh(); Colours[k] = fresh.Colours[k]; }
            if (Pages == null || Pages.Count == 0) Pages = Fresh().Pages;
            if (Frame == null) Frame = new List<Block>();
            Frame.RemoveAll(b => b == null); Pages.RemoveAll(p => p == null); foreach (Page p in Pages) if (p.Blocks != null) p.Blocks.RemoveAll(b => b == null);
            Pages = Pages.GroupBy(p => p.Name ?? "Page").Select(g => g.First()).ToList(); if (Pages.Count == 0) Pages = Fresh().Pages;
            Name = string.IsNullOrEmpty(Name) ? "Theme" : Name; About = About ?? ""; TitleFont = TitleFont ?? "Segoe UI"; BodyFont = BodyFont ?? "Segoe UI";
            if (!Shapes.Contains(Shape)) Shape = "Soft"; if (!Moves.Contains(Move)) Move = "Fade"; if (!Marks.Contains(Mark)) Mark = "Fill"; if (!Suns.Contains(Sun)) Sun = "Above";
            foreach (Page p in Pages) { if (p.Blocks == null) p.Blocks = new List<Block>(); if (string.IsNullOrEmpty(p.Name)) p.Name = "Page"; }
            MoveMs = (int)Fit(MoveMs, 0, 3000, 420); Corner = Fit(Corner, 0, 200, 10);
            foreach (Block b in Pages.SelectMany(p => p.Blocks).Concat(Frame))
            {
                b.W = Fit(b.W, 4, 3840, 300); b.H = Fit(b.H, 2, 2160, 60);
                b.X = Fit(b.X, -b.W, Wide, 0); b.Y = Fit(b.Y, -b.H, High, 0);
                b.Size = Fit(b.Size, 6, 400, 26); b.Alpha = Fit(b.Alpha, 0, 100, 100); b.Blur = Fit(b.Blur, 0, 60, 0);
                b.Count = (int)Fit(b.Count, 1, 24, 7); b.Zoom = Fit(b.Zoom, 100, 500, 100); b.Delay = (int)Fit(b.Delay, 0, 5000, 0);
                b.Grow = Fit(b.Grow, 50, 300, 130); b.Gap = Fit(b.Gap, -200, 400, 24); b.Turn = Fit(b.Turn, -360, 360, 0); b.Line = Fit(b.Line, 0, 60, 0);
                b.Kind = b.Kind ?? "Text"; b.Text = b.Text ?? ""; b.Bind = b.Bind ?? ""; b.Go = b.Go ?? ""; b.Style = b.Style ?? ""; b.Picture = b.Picture ?? "";
                b.Fade = b.Fade ?? ""; b.Enter = b.Enter ?? ""; b.Shape = b.Shape ?? ""; b.Name = b.Name ?? ""; b.Fill = b.Fill ?? "Panel"; b.Ink = b.Ink ?? "Text"; b.LineInk = b.LineInk ?? "Line"; b.Align = b.Align ?? "Left"; b.Face = b.Face ?? "Body";
                b.MoveX = Fit(b.MoveX, -100, 100, 0); b.MoveY = Fit(b.MoveY, -100, 100, 0); b.Corner = Fit(b.Corner, -1, 400, -1); b.From = b.From ?? ""; b.Lead = Fit(b.Lead, 0, 400, 0); b.Tilt = Fit(b.Tilt, -45, 45, 0); b.Slot = (int)Fit(b.Slot, -24, 24, 0); b.Depth = Fit(b.Depth, 0, 100, 0); b.Rim = Fit(b.Rim, 0, 80, 0); b.Mirror = Fit(b.Mirror, 0, 100, 0); b.Ahead = (int)Fit(b.Ahead, 0, 10, 0);
            }
        }
    }

    /// <summary>The sample games: a folder per game with cover.jpg, hero.jpg and logo.png, and one line in games.txt.</summary>
    public class Game
    {
        public string Folder, Title, Kind, Platform, Hours, Last, About;
        public string Head, Maker;                  // the headline of a piece of news; who made the game
        public string Glyph, Icon;                  // an app: a sign of the Windows icon letters, or a small picture
        public string HeroFile, CoverFile, LogoFile; // where there is no folder with all three
        public string Was, Costs;                   // prices as they are written in the shop
        public object Tag;                          // what it is in the launcher
        public Game Copy() { return (Game)MemberwiseClone(); }
        public double FocusX = 50, FocusY = 50;
        public int Price, Sale;

        static readonly string[] Makers = { "North Room", "Two Lanterns", "Paper Harbour", "Quiet Engine", "Low Sun Games" };
        public static List<Game> All = new List<Game>();
        public static void Read(string root)
        {
            All.Clear();
            string[] lines = File.ReadAllLines(Path.Combine(root, "games.txt"));
            for (int i = 0; i < lines.Length; i++)
            {
                string[] c = lines[i].Split('\t');
                string dir = Path.Combine(root, (i + 1).ToString("00"));
                if (c.Length < 10 || !Directory.Exists(dir)) continue;
                All.Add(new Game { Folder = dir, Title = c[0], Kind = c[1], Platform = c[2], Hours = c[3], Last = c[4], FocusX = double.Parse(c[5]), FocusY = double.Parse(c[6]), Price = int.Parse(c[7]), Sale = int.Parse(c[8]), About = c[9], Maker = Makers[i % Makers.Length] });
            }
            if (All.Count == 0) throw new InvalidDataException("No games in " + root);
        }
        public string Cost { get { return Was != null ? Was : Price == 0 ? L.T("Free") : "$" + Price + ".99"; } }
        public string Now { get { return Costs != null ? Costs : Price == 0 ? L.T("Free") : "$" + ((Price + 0.99) * (100 - Sale) / 100).ToString("0.00"); } }
    }

    /// <summary>Pictures are opened beside the screen, never on it, so nothing stands still.</summary>
    public static class Pics
    {
        class Kept { public BitmapSource Of; public long Bytes, Used; }
        static readonly Dictionary<string, Kept> ready = new Dictionary<string, Kept>();
        static long held, turn;
        public static long Room = 220L * 1024 * 1024; // more than this is not kept for later
        public static long Held { get { lock (ready) return held; } }
        static bool Have(string id, out BitmapSource b) { lock (ready) { Kept k; if (!ready.TryGetValue(id, out k)) { b = null; return false; } k.Used = ++turn; b = k.Of; return true; } }
        static void Keep(string id, BitmapSource b)
        {
            lock (ready)
            {
                Kept was; if (ready.TryGetValue(id, out was)) held -= was.Bytes;
                Kept k = new Kept { Of = b, Bytes = b == null ? 200 : b.PixelWidth * (long)b.PixelHeight * 4, Used = ++turn }; ready[id] = k; held += k.Bytes;
                if (held > Room) foreach (KeyValuePair<string, Kept> old in ready.OrderBy(x => x.Value.Used).ToArray()) { if (held <= Room * 3 / 4 || old.Value == k) break; ready.Remove(old.Key); held -= old.Value.Bytes; }
            }
        }
        /// <summary>Out of the way: only what is on the page stays.</summary>
        public static void Forget() { lock (ready) { ready.Clear(); held = 0; } }
        static readonly Dictionary<string, List<Action<BitmapSource>>> waiting = new Dictionary<string, List<Action<BitmapSource>>>();
        public static bool AtOnce; // tests and pictures of pages wait for every picture

        public static string Key(Game g, string what) { return g.Folder == null ? (what == "Cover" ? g.CoverFile : what == "Logo" ? g.LogoFile : g.HeroFile) : Path.Combine(g.Folder, what == "Cover" ? "cover.jpg" : what == "Logo" ? "logo.png" : "hero.jpg"); }

        /// <param name="wide">The width of its place on the page: it is not opened much larger than that. 0: as it is.</param>
        public static void Get(string key, double blur, Theme theme, Action<BitmapSource> done, double wide = 0, double high = 0, bool logo = false)
        {
            if (string.IsNullOrEmpty(key)) { done(null); return; }
            double see = World.Now.Scale; wide = Math.Ceiling(wide * see / 160) * 160; high = Math.Ceiling(high * see / 120) * 120;
            byte[] own = null;
            bool drawn = Scene.Is(key); if (!drawn && theme != null && !Path.IsPathRooted(key) && !theme.Files.TryGetValue(key, out own)) { done(null); return; }
            string id = key + "|" + (int)blur + (blur > 0 ? "" : "|" + wide + "x" + high) + (drawn ? "" : own == null ? "|" + (Path.IsPathRooted(key) ? File.GetLastWriteTimeUtc(key).Ticks : 0) : "|" + own.Length);
            BitmapSource b;
            if (Have(id, out b)) { done(b); return; }
            if (AtOnce) { b = Open(key, own, blur, wide, high, logo); Keep(id, b); done(b); return; }
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            lock (waiting)
            {
                List<Action<BitmapSource>> list;
                if (waiting.TryGetValue(id, out list)) { list.Add(done); return; }
                waiting[id] = new List<Action<BitmapSource>> { done };
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource made = Open(key, own, blur, wide, high, logo);
                Keep(id, made);
                ui.BeginInvoke(new Action(delegate
                {
                    List<Action<BitmapSource>> list;
                    lock (waiting) { list = waiting[id]; waiting.Remove(id); }
                    foreach (Action<BitmapSource> a in list) a(made);
                }));
            });
        }

        static BitmapSource Open(string key, byte[] own, double blur, double fitW, double fitH, bool logo)
        {
            try
            {
                if (Scene.Is(key)) return Scene.Make(key);
                if (own == null && !File.Exists(key)) return null;
                using (Stream s = own != null ? (Stream)new MemoryStream(own) : File.OpenRead(key))
                {
                    BitmapFrame head = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None); int wide = head.PixelWidth, high = head.PixelHeight; s.Position = 0;
                    double want = logo && fitW > 0 ? Math.Min(wide, Math.Max(900, fitW * 1.5)) : fitW > 0 ? Math.Max(fitW, fitH * wide / high) * 1.08 : wide;
                    BitmapImage i = new BitmapImage();
                    i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = s;
                    if (blur > 0) i.DecodePixelWidth = 320; else if (Math.Min(want, 3840) < wide * .9) i.DecodePixelWidth = (int)Math.Min(want, 3840);
                    i.EndInit(); i.Freeze();
                    if (logo) return Trim(i);
                    if (blur <= 0) return i;
                    return Soften(i, Math.Max(1, (int)Math.Round(blur / 6)));
                }
            }
            catch (Exception) { return null; } // a broken picture is an empty place, not a crash
        }

        /// <summary>Logos come with wide empty edges.</summary>
        static BitmapSource Trim(BitmapSource s)
        {
            FormatConvertedBitmap f = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0);
            int w = f.PixelWidth, h = f.PixelHeight, l = w, t = h, r = -1, b = -1;
            byte[] px = new byte[w * h * 4]; f.CopyPixels(px, w * 4, 0);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[(y * w + x) * 4 + 3] > 20) { if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > b) b = y; }
            if (r < l) return null;
            BitmapSource c = new CroppedBitmap(f, new Int32Rect(l, t, r - l + 1, b - t + 1)); c.Freeze(); return c;
        }

        static BitmapSource Soften(BitmapSource s, int radius)
        {
            FormatConvertedBitmap f = new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0);
            int w = f.PixelWidth, h = f.PixelHeight; byte[] a = new byte[w * h * 4], b = new byte[a.Length];
            f.CopyPixels(a, w * 4, 0);
            for (int turn = 0; turn < 3; turn++) { Pass(a, b, w, h, 4, w * 4, radius); Pass(b, a, h, w, w * 4, 4, radius); }
            BitmapSource o = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, a, w * 4); o.Freeze(); return o;
        }
        static void Pass(byte[] from, byte[] to, int n, int lines, int step, int next, int r)
        {
            for (int y = 0; y < lines; y++) for (int c = 0; c < 3; c++)
                {
                    int o = y * next + c, sum = 0;
                    for (int i = -r; i <= r; i++) sum += from[o + Math.Max(0, Math.Min(n - 1, i)) * step];
                    for (int x = 0; x < n; x++)
                    {
                        to[o + x * step] = (byte)(sum / (2 * r + 1));
                        sum += from[o + Math.Min(n - 1, x + r + 1) * step] - from[o + Math.Max(0, x - r) * step];
                    }
                }
        }
    }
}
