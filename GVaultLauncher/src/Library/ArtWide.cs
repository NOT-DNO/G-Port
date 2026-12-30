using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace GVault
{
    /// <summary>
    /// The picture finder: no game is left without a wide picture. In order: a new edition's Steam page, TheGamesDB, a picture
    /// search on the web, screenshots from the emulator collections, and at last one made here from the game's own cover or icon.
    /// </summary>
    public partial class ArtService
    {
        static bool Made(string f) { return f != null && f.EndsWith("_made.jpg"); }
        static bool Bare(Game g) { return !Has(g.HeroPath) || (Made(g.HeroPath) && g.Platform != "Emulator"); }

        readonly HashSet<Game> another = new HashSet<Game>();

        /// <summary>The user does not like the picture: the next one that can be found.</summary>
        public void Another(Game g)
        {
            lock (another) another.Add(g);
            Queue(g);
        }

        void Wide(Game g)
        {
            bool next;
            lock (another) next = another.Remove(g);
            if (!next && !Bare(g)) return;
            // An emulator's own icon says more than anything the web has for its name
            if (store.Settings.ArtOnline && (next || g.Platform != "Emulator"))
            {
                List<string> old = (g.WideSeen ?? "").Split('\n').Where(x => x.Length > 0).ToList();
                // What it looks like, since several websites have the same picture. Those from before 3.9.11 have only a name.
                List<bool[]> seen = new List<bool[]>();
                if (next)
                {
                    foreach (string id in old) { string f = FileFor(g, "_wide" + id + ".jpg"); if (Has(f)) seen.Add(Look(f)); }
                    if (Has(g.HeroPath)) seen.Add(Look(g.HeroPath));
                    seen.RemoveAll(x => x == null);
                }
                for (int round = 0; round < 2; round++)
                {
                    string dark = null, darkId = null;
                    int more = 8;
                    foreach (string url in WideUrls(g))
                    {
                        string id = Net.Hash(url).Substring(0, 10);
                        if (next && old.Contains(id)) continue;
                        string f = Fetch(g, url, id);
                        if (f != null && next)
                        {
                            bool[] look = Look(f);
                            if (look != null && seen.Any(x => Alike(x, look))) { old.Add(id); continue; }
                        }
                        if (f != null && Dark(f)) { if (dark == null) { dark = f; darkId = id; } f = null; }
                        if (f == null) { if (dark != null && --more <= 0) break; continue; }
                        Take(g, f, id, old, next);
                        return;
                    }
                    if (dark != null) { Take(g, dark, darkId, old, next); return; }
                    if (!next || old.Count == 0) break;
                    old.Clear(); // all of them were shown: from the first again
                    seen.Clear();
                    bool[] now = Has(g.HeroPath) ? Look(g.HeroPath) : null; // but not the one it has
                    if (now != null) seen.Add(now);
                }
            }
            if (next || Has(g.HeroPath)) return;
            try { g.Hero = Make(g); } catch (Exception e) { Log.Error("Making a picture for " + g.Title, e); }
        }

        static void Take(Game g, string f, string id, List<string> old, bool next)
        {
            old.Add(id);
            g.WideSeen = string.Join("\n", old.ToArray());
            if (next) g.CustomHero = f; else g.Hero = f;
            Log.Write("Picture for " + g.Title + ": " + f);
        }

        /// <summary>Where a small grey copy gets brighter from left to right: the same for the same picture in another size or quality.</summary>
        static bool[] Look(string file)
        {
            try
            {
                using (Image i = Image.FromFile(file))
                using (Bitmap b = new Bitmap(17, 16, PixelFormat.Format24bppRgb))
                {
                    using (Graphics d = Graphics.FromImage(b)) { d.InterpolationMode = InterpolationMode.HighQualityBicubic; d.PixelOffsetMode = PixelOffsetMode.Half; d.DrawImage(i, new Rectangle(0, 0, 17, 16), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel); }
                    bool[] r = new bool[256];
                    for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) r[y * 16 + x] = Grey(b.GetPixel(x + 1, y)) > Grey(b.GetPixel(x, y));
                    return r;
                }
            }
            catch (Exception e) { Log.Error("Comparing " + file, e); return null; }
        }

        static double Grey(Color c) { return 0.3 * c.R + 0.59 * c.G + 0.11 * c.B; }

        /// <summary>Two different pictures differ in about 128 of 256.</summary>
        static bool Alike(bool[] a, bool[] b) { return Enumerable.Range(0, 256).Count(i => a[i] != b[i]) < 56; }

        /// <summary>For the self-test.</summary>
        public static int Apart(string one, string other) { bool[] a = Look(one), b = Look(other); return Enumerable.Range(0, 256).Count(i => a[i] != b[i]); }

        /// <summary>Almost nothing to see where the planet is.</summary>
        static bool Dark(string file)
        {
            using (Bitmap b = new Bitmap(file))
            {
                int dark = 0;
                for (int x = 0; x < 40; x++)
                    for (int y = 0; y < 40; y++)
                    {
                        Color c = b.GetPixel((int)(b.Width * (0.27 + 0.46 * x / 40)), (int)(b.Height * (0.1 + 0.8 * y / 40)));
                        if (0.3 * c.R + 0.59 * c.G + 0.11 * c.B < 26) dark++;
                    }
                return dark > 1100;
            }
        }

        /// <summary>Everything that may be the right picture, the best first. A source that fails is passed over.</summary>
        static IEnumerable<string> WideUrls(Game g)
        {
            var sources = new List<Func<List<string>>>();
            if (g.Platform != "Emulator")
            {
                if (!g.IsApp) sources.Add(() => FromEditions(g));
                sources.Add(() => FromGamesDb(g, "fanart"));
            }
            // A program added by hand that no database knows is perhaps no game at all: whatever the web shows for such a word is not its picture.
            sources.Add(() => g.Source == Scanner.Manual && g.Platform == "PC" && !g.IsApp && g.StorePage == null && GamesDb.Of(g).Count == 0 ? null : FromWeb(g));
            if (g.Platform != "Emulator") { sources.Add(() => FromGamesDb(g, "screenshots?")); sources.Add(() => FromSnaps(g)); }
            foreach (Func<List<string>> s in sources)
            {
                List<string> found = null;
                try { found = s(); }
                catch (Exception e) { Log.Error("Looking for a picture of " + g.Title, e); }
                if (found != null) foreach (string u in found) yield return u;
            }
        }

        static List<string> FromEditions(Game g)
        {
            List<string> r = new List<string>();
            foreach (string id in MusicService.StorePages(g))
            {
                object item = Json.Get(Net.Json("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString("{\"ids\":[{\"appid\":" + id + "}],\"context\":{\"language\":\"english\",\"country_code\":\"US\"},\"data_request\":{\"include_assets\":true}}")), "response", "store_items", "0");
                string format = Json.Str(item, "assets", "asset_url_format"), file = Json.Str(item, "assets", "library_hero_2x") ?? Json.Str(item, "assets", "library_hero");
                if (format != null && file != null) r.Add("https://shared.fastly.steamstatic.com/store_item_assets/" + format.Replace("${FILENAME}", file));
            }
            return r;
        }

        static List<string> FromGamesDb(Game g, string kind)
        {
            List<string> r = new List<string>();
            foreach (KnownGame k in GamesDb.Of(g))
            {
                r.AddRange(GamesDb.PicturesOf(k.DbId, kind));
                if (r.Count > 0) break;
            }
            return r;
        }

        class Found { public string Url; public double Score; }

        /// <summary>A picture search. What the picture is called has to have the words of the title in it; the more, the better.</summary>
        static List<string> FromWeb(Game g)
        {
            bool tool = g.Platform == "Emulator";
            string what = Regex.Replace(g.Title, @"[^\w' ]+", " ") + (tool ? " emulator" : (g.Platform == "PC" || g.Platform == null ? "" : " " + g.Platform) + (g.IsApp ? "" : " game")) + " wallpaper";
            string page = Net.Text("https://www.bing.com/images/search?adlt=strict&qft=+filterui:imagesize-wallpaper+filterui:aspect-wide&q=" + Uri.EscapeDataString(what));
            string[] words = Regex.Split(g.Title.ToLowerInvariant(), @"\W+").Where(w => w.Length > 0 && w != "the" && w != "of" && w != "and" && w != "a").ToArray();
            List<Found> all = new List<Found>();
            foreach (Match m in Regex.Matches(page, "class=\"iusc\"[^>]*? m=\"([^\"]+)\""))
            {
                object o = Json.New().DeserializeObject(WebUtility.HtmlDecode(m.Groups[1].Value));
                string url = Json.Str(o, "murl"), t = ((Json.Str(o, "t") ?? "") + " " + url + " " + Json.Str(o, "purl")).ToLowerInvariant();
                if (url == null || !Regex.IsMatch(url, "^https?://")) continue;
                if (Regex.IsMatch(url + " " + Json.Str(o, "purl"), @"alamy|shutterstock|gettyimages|istockphoto|dreamstime|depositphotos|123rf|bigstock|stock\.adobe|ftcdn|vecteezy|agefotostock|profimedia", RegexOptions.IgnoreCase)) continue; // their name is written across the picture
                double hit = words.Length == 0 ? 1 : words.Count(w => Regex.IsMatch(t, @"(?<![a-z0-9])" + Regex.Escape(w) + "(?![a-z0-9])")) / (double)words.Length;
                if (hit <= 0 || (words.Length > 1 && hit <= 0.5)) continue; // one word of two is something else
                double score = hit * 100 - all.Count * 0.6;
                if (Regex.IsMatch(t, "wallpaper|background|artwork|fanart")) score += 14;
                if (!tool && Regex.IsMatch(t, @"\bgame|ps[1-5]\b|playstation|xbox|nintendo|switch|psp")) score += 12;
                if (!tool && Regex.IsMatch(t, @"\bmovie|\bfilm|\bcast\b|\bactor")) score -= 40;
                if (Regex.IsMatch(t, @"cover|box.?art|\brom\b|\broms\b|iso\b|cheat|install|settings|tutorial|how.to")) score -= 22;
                all.Add(new Found { Url = url, Score = score });
            }
            return all.OrderByDescending(x => x.Score).Take(14).Select(x => x.Url).ToList();
        }

        static List<string> FromSnaps(Game g) { return CoverUrls(g).Where(u => u.Contains("/Named_Boxarts/")).SelectMany(u => new[] { u.Replace("/Named_Boxarts/", "/Named_Titles/"), u.Replace("/Named_Boxarts/", "/Named_Snaps/") }).ToList(); }

        // ---- Covers ----

        static bool MadeCover(string f) { return f != null && f.EndsWith("_madecover.jpg"); }

        /// <summary>When the collections by serial and file name have no cover: TheGamesDB, Wikipedia, then a picture search.</summary>
        string MoreCovers(Game g)
        {
            var sources = new List<Func<IEnumerable<string>>>
            {
                () => GamesDb.Of(g).SelectMany(k => GamesDb.PicturesOf(k.DbId, "boxart/front")),
                () => new[] { NameFinder.WikiCover(g.Title) },
                () => CoversFromWeb(g)
            };
            foreach (Func<IEnumerable<string>> s in sources)
                try
                {
                    foreach (string url in s())
                    {
                        if (url == null) continue;
                        // The original may be fifteen times as much to load, and is made smaller here anyway.
                        string f = (url.Contains("thegamesdb.net/images/original/") ? FetchCover(g, url.Replace("/original/", "/large/")) : null) ?? FetchCover(g, url);
                        if (f == null) continue;
                        Log.Write("Cover for " + g.Title + ": " + url);
                        return f;
                    }
                }
                catch (Exception e) { Log.Error("Looking for a cover of " + g.Title, e); }
            return null;
        }

        /// <summary>What the picture is called must have every word of the title in it: a wrong cover is worse than one made here.</summary>
        static IEnumerable<string> CoversFromWeb(Game g)
        {
            string console = g.Platform == "PC" || g.Platform == null ? "PC" : g.Platform;
            string page = Net.Text("https://www.bing.com/images/search?adlt=strict&qft=+filterui:aspect-tall&q=" + Uri.EscapeDataString(Regex.Replace(g.Title, @"[^\w' ]+", " ") + " " + console + " game box art cover"));
            string[] words = Regex.Split(g.Title.ToLowerInvariant(), @"\W+").Where(w => w.Length > 0 && w != "the" && w != "of" && w != "and" && w != "a").ToArray();
            string part = string.Join(@"\W+", Regex.Split(g.Title.ToLowerInvariant(), @"\W+").Where(w => w.Length > 0).Select(Regex.Escape).ToArray()) + @"\W+([2-9]|1\d|ii|iii|iv|v|vi|vii|viii|ix|x)\b";
            List<Found> all = new List<Found>();
            foreach (Match m in Regex.Matches(page, "class=\"iusc\"[^>]*? m=\"([^\"]+)\""))
            {
                object o = Json.New().DeserializeObject(WebUtility.HtmlDecode(m.Groups[1].Value));
                string url = Json.Str(o, "murl"), t = ((Json.Str(o, "t") ?? "") + " " + url).ToLowerInvariant();
                if (Regex.IsMatch(t, part)) continue; // the next part of the game, not this one
                if (url == null || !Regex.IsMatch(url, "^https?://") || !Regex.IsMatch(t, @"cover|box.?art|front|boxshot")) continue;
                if (words.Any(w => !Regex.IsMatch(t, @"(?<![a-z0-9])" + Regex.Escape(w) + "(?![a-z0-9])"))) continue;
                if (Regex.IsMatch(t, @"ebay|etsy|\blot\b|for sale|custom|fan.?made|\bback\W?cover|\bback\b.{0,12}$|manual|poster|shirt|\bdisc\b|movie|film|dvd")) continue;
                all.Add(new Found { Url = url, Score = (Regex.IsMatch(t, "mobygames|thecoverproject|launchbox|igdb|gamefaqs") ? 20 : 0) + (GamesDb.SamePlatform(Regex.Match(t, "playstation ?[1-5]?|ps[1-5p]|switch|xbox|wii").Value, console) ? 6 : 0) - all.Count });
            }
            return all.OrderByDescending(x => x.Score).Take(6).Select(x => x.Url).ToList();
        }

        /// <summary>Only a tall picture that is not too small. It is saved anew, at most 900 wide.</summary>
        static string FetchCover(Game g, string url)
        {
            try
            {
                using (MemoryStream m = new MemoryStream(Net.Bytes(url)))
                using (Image i = Image.FromStream(m))
                {
                    double shape = i.Height / (double)i.Width;
                    if (i.Width < 220 || shape < 1.1 || shape > 1.95) return null;
                    string file = FileFor(g, "_cover.jpg");
                    double k = Math.Min(1, 900.0 / i.Width);
                    using (Bitmap o = new Bitmap((int)(i.Width * k), (int)(i.Height * k), PixelFormat.Format24bppRgb))
                    {
                        using (Graphics d = Graphics.FromImage(o))
                        {
                            d.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            d.PixelOffsetMode = PixelOffsetMode.Half;
                            d.DrawImage(i, new Rectangle(0, 0, o.Width, o.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel);
                        }
                        SaveJpeg(o, file);
                    }
                    return file;
                }
            }
            catch (WebException) { return null; }
            catch (ArgumentException) { return null; } // not a picture
            catch (System.Runtime.InteropServices.ExternalException) { return null; }
            catch (OutOfMemoryException) { return null; }
        }

        static Color Tint(int hue, double strong, double bright)
        {
            Func<int, int> part = n => { double k = (n + hue % 360 / 60.0) % 6; return (int)(255 * (bright - bright * strong * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))))); };
            return Color.FromArgb(part(5), part(3), part(1));
        }

        /// <summary>No cover anywhere: the best part of the game's wide picture, darker towards the bottom, with the name on it.</summary>
        static string MakeCover(Game g)
        {
            const int W = 600, H = 900;
            string from = g.HeroPath, file = FileFor(g, "_madecover.jpg");
            if (from == null) return null;
            using (Bitmap o = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            using (Graphics d = Graphics.FromImage(o))
            {
                d.InterpolationMode = InterpolationMode.HighQualityBicubic;
                d.SmoothingMode = SmoothingMode.AntiAlias;
                d.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                if (Made(from))
                {
                    // Not even a wide picture: two colours of its own and a soft light, the same every time for the same name.
                    int hue = Titles.Key(g.Title).Aggregate(7, (a, c) => (a * 31 + c) & 0xFFFF) % 360;
                    using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, W, H), Tint(hue, 0.62, 0.72), Tint(hue + 50, 0.7, 0.24), 60f)) d.FillRectangle(b, 0, 0, W, H);
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        p.AddEllipse(-120, -260, 760, 760);
                        using (PathGradientBrush b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(120, 255, 255, 255), SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) } }) d.FillPath(b, p);
                    }
                }
                else using (Image i = Image.FromFile(from))
                {
                    double k = Math.Max(W / (double)i.Width, H / (double)i.Height), w = i.Width * k, h = i.Height * k;
                    using (ImageAttributes a = new ImageAttributes())
                    {
                        a.SetWrapMode(WrapMode.TileFlipXY);
                        d.DrawImage(i, new Rectangle((int)((W - w) / 2), (int)((H - h) / 2), (int)Math.Ceiling(w), (int)Math.Ceiling(h)), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, a);
                    }
                }
                using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 330, W, H - 330 + 1), Color.FromArgb(0, 6, 8, 14), Color.FromArgb(235, 6, 8, 14), 90f)) d.FillRectangle(b, 0, 331, W, H - 331);
                using (StringFormat s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisWord })
                    for (float size = 62; ; size -= 4)
                        using (Font f = new Font("Segoe UI Semibold", size, GraphicsUnit.Pixel))
                        {
                            float widest = g.Title.Split(new[] { (char)32 }).Max(x => d.MeasureString(x, f).Width);
                            if (size > 30 && (widest > W - 80 || d.MeasureString(g.Title, f, W - 80, s).Height > 300)) continue;
                            using (Brush dark = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) d.DrawString(g.Title, f, dark, new RectangleF(40, 433, W - 80, 360), s);
                            using (Brush white = new SolidBrush(Color.White)) d.DrawString(g.Title, f, white, new RectangleF(40, 430, W - 80, 360), s);
                            break;
                        }
                SaveJpeg(o, file);
            }
            return file;
        }

        /// <summary>Only a real picture, and a wide one, is good. It is saved anew, at most 2560 wide.</summary>
        static string Fetch(Game g, string url, string id)
        {
            try
            {
                byte[] b = Net.Bytes(url);
                bool own = url.Contains("thegamesdb") || url.Contains("libretro");
                using (MemoryStream m = new MemoryStream(b))
                using (Image i = Image.FromStream(m))
                {
                    double shape = i.Width / (double)i.Height;
                    if (i.Width < (own ? 300 : 1000) || shape < (own ? 1.1 : 1.4) || shape > 3.6) return null;
                    string file = FileFor(g, "_wide" + id + ".jpg");
                    double k = Math.Min(1, 2560.0 / i.Width);
                    using (Bitmap o = new Bitmap((int)(i.Width * k), (int)(i.Height * k), PixelFormat.Format24bppRgb))
                    {
                        using (Graphics d = Graphics.FromImage(o))
                        {
                            d.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            d.PixelOffsetMode = PixelOffsetMode.Half;
                            d.DrawImage(i, new Rectangle(0, 0, o.Width, o.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel);
                        }
                        SaveJpeg(o, file);
                    }
                    return file;
                }
            }
            catch (WebException) { return null; }
            catch (ArgumentException) { return null; } // not a picture
            catch (System.Runtime.InteropServices.ExternalException) { return null; }
            catch (OutOfMemoryException) { return null; } // what GDI+ says to a broken one
        }

        static void SaveJpeg(Bitmap b, string file)
        {
            using (EncoderParameters p = new EncoderParameters(1))
            {
                p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                b.Save(file, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), p);
            }
        }

        /// <summary>Nothing anywhere, or no internet: the colours of the cover or icon all over, and the thing itself in the middle.</summary>
        static string Make(Game g)
        {
            string from = Has(g.CoverPath) ? g.CoverPath : null, file = FileFor(g, "_made.jpg");
            using (Bitmap o = new Bitmap(1920, 1080, PixelFormat.Format24bppRgb))
            using (Graphics d = Graphics.FromImage(o))
            {
                d.InterpolationMode = InterpolationMode.HighQualityBicubic;
                d.SmoothingMode = SmoothingMode.AntiAlias;
                int hue = Titles.Key(g.Title).Aggregate(7, (a, c) => (a * 31 + c) & 0xFFFF);
                Color one = Color.FromArgb(40 + hue % 60, 48 + hue / 60 % 60, 80 + hue / 3600 % 60);
                using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, 1920, 1080), one, Color.FromArgb(10, 13, 20), 50f)) d.FillRectangle(b, 0, 0, 1920, 1080);
                if (from != null)
                    using (Image i = Image.FromFile(from))
                    {
                        // Tiny and large again makes it soft
                        using (Bitmap small = new Bitmap(12, 7, PixelFormat.Format32bppArgb))
                        {
                            using (Graphics s = Graphics.FromImage(small)) { s.InterpolationMode = InterpolationMode.HighQualityBicubic; double k = Math.Max(12.0 / i.Width, 7.0 / i.Height); s.DrawImage(i, (float)(6 - i.Width * k / 2), (float)(3.5 - i.Height * k / 2), (float)(i.Width * k), (float)(i.Height * k)); }
                            using (ImageAttributes a = new ImageAttributes())
                            {
                                a.SetWrapMode(WrapMode.TileFlipXY);
                                a.SetColorMatrix(new ColorMatrix { Matrix00 = 0.6f, Matrix11 = 0.6f, Matrix22 = 0.6f });
                                d.DrawImage(small, new Rectangle(-80, -45, 2080, 1170), 0, 0, 12, 7, GraphicsUnit.Pixel, a);
                            }
                        }
                        double z = Math.Min(560.0 / i.Width, 640.0 / i.Height);
                        d.DrawImage(i, (float)(960 - i.Width * z / 2), (float)(540 - i.Height * z / 2), (float)(i.Width * z), (float)(i.Height * z));
                    }
                SaveJpeg(o, file);
            }
            return file;
        }
    }
}