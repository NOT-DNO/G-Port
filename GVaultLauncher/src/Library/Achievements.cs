using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;
using Microsoft.Win32;

namespace GVault
{
    public class Achievement
    {
        public string Name, Text, Icon, Grade; // Grade: PlayStation only
        public bool Done, Secret;
        public DateTime When; // local time, MinValue when unknown
    }

    public class AchievementSet
    {
        public List<Achievement> All = new List<Achievement>();
        public int Done { get { return All.Count(a => a.Done); } }
        public string Stamp; // changes when the files behind it do
    }

    /// <summary>Reads what Steam and RPCS3 already keep on this PC. Nothing is written, and no account is needed.</summary>
    public static class Achievements
    {
        static readonly Dictionary<string, AchievementSet> Kept = new Dictionary<string, AchievementSet>();
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>();

        static string KeyOf(Game g) { return g.Id + "|" + g.Title + (Lang.Rtl ? "|ar" : ""); }

        public static AchievementSet Known(Game g)
        {
            AchievementSet s;
            lock (Kept) return Kept.TryGetValue(KeyOf(g), out s) ? s : null;
        }

        /// <summary>Hands over what is known at once, then again if the files say something newer. Never called for games without any.</summary>
        public static void Get(Game g, Action<AchievementSet> done)
        {
            AchievementSet old = Known(g);
            if (old != null) done(old);
            if (g.IsApp && g.SteamId == null) return;
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                AchievementSet now = null;
                try { now = Read(g, old == null ? null : old.Stamp); }
                catch (Exception e) { Log.Error("Achievements of " + g.Title, e); }
                if (now == null || now == old) return;
                lock (Kept) Kept[KeyOf(g)] = now;
                ui.BeginInvoke(new Action(() => done(now)));
            });
        }

        /// <summary>Null when there are none, or when nothing changed since <paramref name="stamp"/>.</summary>
        public static AchievementSet Read(Game g, string stamp)
        {
            AchievementSet s = g.SteamId != null ? Steam(g.SteamId, stamp) : g.Platform == "PlayStation 3" ? Ps3(g, stamp) : null;
            return s == null || s.All.Count == 0 ? null : s;
        }

        static byte[] Bytes(string file)
        {
            using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (MemoryStream m = new MemoryStream()) { f.CopyTo(m); return m.ToArray(); }
        }

        static string StampOf(params string[] files)
        {
            return string.Join("|", files.Select(f => f == null ? "" : f + File.GetLastWriteTimeUtc(f).Ticks));
        }

        // ------------------------------------------------------------ Steam

        static AchievementSet Steam(string app, string stamp)
        {
            string steam = Scanner.SteamPath();
            if (steam == null) return null;
            string dir = Path.Combine(steam, @"appcache\stats"), schema = Path.Combine(dir, "UserGameStatsSchema_" + app + ".bin");
            if (!File.Exists(schema)) return null;
            string user = null;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess"))
            {
                object id = k == null ? null : k.GetValue("ActiveUser");
                if (id is int && (int)id != 0) user = Path.Combine(dir, "UserGameStats_" + unchecked((uint)(int)id) + "_" + app + ".bin");
            }
            // Steam is closed: whoever played this last.
            if (user == null) user = Directory.GetFiles(dir, "UserGameStats_*_" + app + ".bin").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            else if (!File.Exists(user)) user = null;
            string now = StampOf(schema, user);
            if (now == stamp) return null;
            AchievementSet s = FromSteam(app, Bytes(schema), user == null ? null : Bytes(user));
            s.Stamp = now;
            return s;
        }

        /// <summary>The first file describes the achievements, the second says which are done.</summary>
        public static AchievementSet FromSteam(string app, byte[] schema, byte[] user)
        {
            AchievementSet s = new AchievementSet();
            Vdf root = Binary(schema).Items.Values.FirstOrDefault() ?? new Vdf(), mine = user == null ? new Vdf() : Binary(user)["cache"];
            foreach (KeyValuePair<string, Vdf> group in root["stats"].Items)
            {
                Vdf have = mine[group.Key];
                int bits;
                int.TryParse(have["data"].Value, out bits);
                foreach (KeyValuePair<string, Vdf> b in group.Value["bits"].Items)
                {
                    Vdf look = b.Value["display"];
                    string time = have["AchievementTimes"][b.Key].Value;
                    int bit;
                    long at;
                    long.TryParse(time, out at);
                    string icon = look[time != null ? "icon" : "icon_gray"].Value;
                    Achievement a = new Achievement
                    {
                        Name = Words(look["name"]) ?? b.Value["name"].Value ?? "Achievement",
                        Text = Words(look["desc"]) ?? "",
                        Secret = look["hidden"].Value == "1",
                        Done = time != null || (int.TryParse(b.Key, out bit) && bit >= 0 && bit < 32 && (bits & (1 << bit)) != 0)
                    };
                    if (at > 0) a.When = Clock.FromUnix(at).ToLocalTime();
                    if (a.Done) icon = look["icon"].Value;
                    if (!string.IsNullOrEmpty(icon)) a.Icon = Main + app + "/" + icon;
                    s.All.Add(a);
                }
            }
            return s;
        }

        const string Main = "https://cdn.cloudflare.steamstatic.com/steamcommunity/public/images/apps/", Spare = "https://shared.fastly.steamstatic.com/community_assets/images/apps/";

        /// <summary>One server sometimes says "not found" for a picture the other has.</summary>
        public static string Picture(string icon)
        {
            try { return Net.Picture(icon); }
            catch (System.Net.WebException) { if (!icon.StartsWith(Main)) throw; }
            return Net.Picture(icon.Replace(Main, Spare));
        }

        /// <summary>Many games come with their achievements in several languages.</summary>
        static string Words(Vdf v)
        {
            return v.Value ?? (Lang.Rtl && !string.IsNullOrEmpty(v["arabic"].Value) ? v["arabic"].Value : null) ?? v["english"].Value ?? v.Items.Values.Select(x => x.Value).FirstOrDefault();
        }

        /// <summary>Valve's binary form of the same nested format that Vdf reads as text.</summary>
        static Vdf Binary(byte[] b)
        {
            int at = 0;
            return Block(b, ref at);
        }

        static Vdf Block(byte[] b, ref int at)
        {
            Vdf node = new Vdf();
            while (at < b.Length)
            {
                byte kind = b[at++];
                if (kind == 8 || kind == 11) break;
                string key = Word(b, ref at);
                Vdf v = new Vdf();
                switch (kind)
                {
                    case 0: v = Block(b, ref at); break;
                    case 1: v.Value = Word(b, ref at); break;
                    case 2: case 4: case 6: v.Value = BitConverter.ToInt32(b, at).ToString(); at += 4; break;
                    case 3: v.Value = BitConverter.ToSingle(b, at).ToString(System.Globalization.CultureInfo.InvariantCulture); at += 4; break;
                    case 7: case 10: v.Value = BitConverter.ToInt64(b, at).ToString(); at += 8; break;
                    default: throw new InvalidDataException("Unknown value type " + kind);
                }
                node.Items[key] = v;
            }
            return node;
        }

        static string Word(byte[] b, ref int at)
        {
            int end = Array.IndexOf(b, (byte)0, at);
            if (end < 0) throw new InvalidDataException("Text without an end");
            string s = Encoding.UTF8.GetString(b, at, end - at);
            at = end + 1;
            return s;
        }

        // ------------------------------------------------------------ PlayStation 3

        static AchievementSet Ps3(Game g, string stamp)
        {
            string key = Titles.Key(g.Title);
            List<string> sets = new List<string>();
            foreach (Emulator e in Emulators.Found.Where(x => x.Def.Id == "rpcs3").ToList())
            {
                string home = Path.Combine(e.Folder, @"dev_hdd0\home");
                if (!Directory.Exists(home)) continue;
                foreach (string user in Directory.GetDirectories(home))
                {
                    string all = Path.Combine(user, "trophy");
                    if (Directory.Exists(all)) sets.AddRange(Directory.GetDirectories(all).Where(d => File.Exists(Path.Combine(d, "TROPCONF.SFM")) && File.Exists(Path.Combine(d, "TROPUSR.DAT"))));
                }
            }
            if (sets.Count == 0) return null;
            Func<string, string> find = k => sets.Where(d => Titles.Key(NameOf(d)) == k).OrderByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d, "TROPUSR.DAT"))).FirstOrDefault();
            string set = find(key);
            if (set == null && g.TitleEdited) set = find(Titles.Key(DiscName(g.Target))); // renamed here: ask the disc
            if (set == null) return null;
            string conf = Path.Combine(set, "TROPCONF.SFM"), state = Path.Combine(set, "TROPUSR.DAT"), now = StampOf(conf, state);
            if (now == stamp) return null;
            AchievementSet s = FromPs3(Bytes(conf), Bytes(state), set);
            s.Stamp = now;
            return s;
        }

        static string Once(string key, Func<string> make)
        {
            lock (Names)
            {
                string v;
                if (!Names.TryGetValue(key, out v)) Names[key] = v = make() ?? "";
                return v;
            }
        }

        static string NameOf(string set)
        {
            return Once(set, () => { XmlNode n = Conf(Bytes(Path.Combine(set, "TROPCONF.SFM"))).SelectSingleNode("//title-name"); return n == null ? null : n.InnerText; });
        }

        static string DiscName(string rom)
        {
            return Once(rom, () => { DiscInfo d = File.Exists(rom) ? DiscImage.Probe(rom, false) : null; return d == null ? null : d.Title; });
        }

        static XmlDocument Conf(byte[] b)
        {
            string t = Encoding.UTF8.GetString(b);
            const string last = "</trophyconf>";
            int from = t.IndexOf("<trophyconf"), to = t.IndexOf(last);
            if (from < 0 || to < from) throw new InvalidDataException("Not a trophy list");
            XmlDocument x = new XmlDocument { XmlResolver = null };
            x.LoadXml(t.Substring(from, to + last.Length - from));
            return x;
        }

        static long Big(byte[] b, int at, int size)
        {
            long v = 0;
            for (int i = 0; i < size; i++) v = (v << 8) | b[at + i];
            return v;
        }

        public static AchievementSet FromPs3(byte[] conf, byte[] state, string folder)
        {
            // The state file starts with a list of tables. Table 6 has one row per trophy: number, done, and when.
            Dictionary<int, long> done = new Dictionary<int, long>();
            for (int t = 0; t < Big(state, 8, 4); t++)
            {
                int head = 0x30 + t * 0x20;
                if (Big(state, head, 4) != 6) continue;
                int size = (int)Big(state, head + 4, 4) + 16, count = (int)Big(state, head + 12, 4), start = (int)Big(state, head + 16, 8);
                for (int i = 0; i < count; i++)
                {
                    int row = start + i * size;
                    if (Big(state, row + 20, 4) != 0) done[(int)Big(state, row + 16, 4)] = Big(state, row + 40, 8);
                }
            }
            AchievementSet s = new AchievementSet();
            foreach (XmlElement e in Conf(conf).SelectNodes("//trophy"))
            {
                int id;
                if (!int.TryParse(e.GetAttribute("id"), out id)) continue;
                XmlNode name = e.SelectSingleNode("name"), text = e.SelectSingleNode("detail");
                string kind = e.GetAttribute("ttype"), icon = Path.Combine(folder, "TROP" + id.ToString("000") + ".PNG");
                Achievement a = new Achievement
                {
                    Name = name == null ? "Trophy" : name.InnerText,
                    Text = text == null ? "" : text.InnerText,
                    Icon = icon,
                    Secret = e.GetAttribute("hidden") == "yes",
                    Grade = kind == "P" ? "Platinum" : kind == "G" ? "Gold" : kind == "S" ? "Silver" : "Bronze"
                };
                long at;
                a.Done = done.TryGetValue(id, out at);
                // Millionths of a second since the year 1.
                if (at > 0 && at < DateTime.MaxValue.Ticks / 10) a.When = new DateTime(at * 10, DateTimeKind.Utc).ToLocalTime();
                s.All.Add(a);
            }
            return s;
        }
    }

    /// <summary>A trophy cup drawn in lines, to sit beside the other icons.</summary>
    public static class Cup
    {
        static readonly Geometry Lines = Make();

        static Geometry Make()
        {
            Geometry g = Geometry.Parse("M7,3.5 H17 V9.5 A5,5 0 0 1 7,9.5 Z M7,5.5 H3.4 V7 A4,4 0 0 0 7.4,11 M17,5.5 H20.6 V7 A4,4 0 0 1 16.6,11 M12,14.6 V18.6 M8,20.4 H16 M9.8,18.6 H14.2");
            g.Freeze();
            return g;
        }

        public static System.Windows.Shapes.Path Draw(double size, Brush b)
        {
            return new System.Windows.Shapes.Path { FlowDirection = FlowDirection.LeftToRight, Data = Lines, Stroke = b, StrokeThickness = 1.8 * size / 24, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }
    }

    /// <summary>A thin line that fills up.</summary>
    public class Meter : Grid
    {
        public Meter(double width, double height, double part)
        {
            Width = width;
            Height = height;
            Children.Add(new Border { Background = Ui.Line, CornerRadius = new CornerRadius(height / 2) });
            if (part > 0) Children.Add(new Border { Background = Ui.Rim, CornerRadius = new CornerRadius(height / 2), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(height, width * Math.Min(1, part)) });
        }
    }

    /// <summary>Playtime, last played, platform and achievements of one game, side by side.</summary>
    public class StatsRow : StackPanel
    {
        readonly Shell S;
        int ticket;
        public bool NoCount;       // the owner shows the achievements itself
        public bool Brief;         // without the platform
        public Action<bool> Found; // tells the owner whether there are achievements

        public StatsRow(Shell s)
        {
            S = s;
            Orientation = Orientation.Horizontal;

        }

        public void Show(Game g)
        {
            int mine = ++ticket;
            Fill(g, Achievements.Known(g));
            Achievements.Get(g, a => { if (mine == ticket) Fill(g, a); });
        }

        void Fill(Game g, AchievementSet a)
        {
            Children.Clear();
            Effect = Ui.Halo(12, 0.85);
            if (S.IsRunning(g)) Add(Lang.T("Status"), Word(Lang.T("Running now")));
            // Steam knows when a game was last opened, but not always for how long.
            if (!g.IsApp && (g.TotalSeconds > 0 || g.LastPlayed <= 0)) Add(Lang.T("Playtime"), Word(g.TotalSeconds > 0 ? g.PlayTimeText : Lang.T("None yet")));
            Add(g.IsApp ? Lang.T("Last opened") : Lang.T("Last played"), Word(g.LastPlayedText));
            bool pc = g.Platform == "PC";
            TextBlock icon = Ui.Icon(pc ? Glyph.Screen : Glyph.Game, 18, Ui.White), name = Word(pc && g.Source != Scanner.Manual ? "PC  \u00B7  " + g.Source : Lang.Maybe(g.Platform));
            name.Margin = new Thickness(9, 0, 0, 0);
            if (!Brief) Add(Lang.T("Platform"), Ui.Row(icon, name));
            if (a != null && !NoCount) Add(g.Platform == "PlayStation 3" ? Lang.T("Trophies") : Lang.T("Achievements"), Count(g, a));
            if (Found != null) Found(a != null);
        }

        FrameworkElement Count(Game g, AchievementSet a)
        {
            TextBlock t = Ui.Unmirrored(Word(""));
            t.Margin = new Thickness(9, 0, 0, 0);
            t.Inlines.Add(new Run(a.Done.ToString()));
            Run all = new Run(" / " + a.All.Count) { Foreground = Ui.Soft };
            t.Inlines.Add(all);
            StackPanel p = new StackPanel { Background = Ui.Clear, Cursor = System.Windows.Input.Cursors.Hand };
            p.Children.Add(Ui.Row(Cup.Draw(19, Ui.Rim), t));
            p.Children.Add(new Meter(150, 4, (double)a.Done / a.All.Count) { Margin = new Thickness(0, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
            Ui.OnClick(p, () => S.OpenAchievements(g));
            Ui.OnHover(p, on => all.Foreground = on ? Ui.White : Ui.Soft);
            return p;
        }

        static TextBlock Word(string s) { return Ui.Text(s, 20, Ui.White, Ui.Semi); }

        void Add(string label, FrameworkElement value)
        {
            if (Children.Count > 0 && !S.Horizon) Children.Add(new Border { Width = 1.5, Height = 44, Background = Ui.Line, Margin = new Thickness(26, 2, 26, 0), VerticalAlignment = VerticalAlignment.Top });
            StackPanel p = new StackPanel();
            if (S.Horizon && Children.Count > 0) p.Margin = new Thickness(46, 0, 0, 0);
            TextBlock head = S.Horizon ? Ui.Text(label.ToUpperInvariant(), 15, Ui.Soft, Ui.Normal) : Ui.Text(label.ToUpperInvariant(), 13.5, Ui.Soft, Ui.Semi);
            head.Margin = new Thickness(0, 0, 0, S.Horizon ? 7 : 5);
            p.Children.Add(head);
            p.Children.Add(value);
            Children.Add(p);
        }
    }

    /// <summary>Every achievement of one game. Only the rows on screen exist, since some games have hundreds.</summary>
    public class AchievementsScreen : View
    {
        const double CellW = 856, CellH = 112, Gap = 12, GridTop = 236;
        const int Rows = 6;
        static readonly string[] Filters = { "All", "Unlocked", "Locked" };

        readonly Game game;
        readonly Canvas canvas = new Canvas();
        readonly TranslateTransform offset = new TranslateTransform();
        readonly Dictionary<int, Border> live = new Dictionary<int, Border>();
        readonly List<Pill> chips = new List<Pill>();
        readonly StackPanel total = new StackPanel();
        readonly TextBlock empty;
        AchievementSet set;
        List<Achievement> shown = new List<Achievement>();
        int filter, index, firstRow, ticket;

        public AchievementsScreen(Shell s, Game g) : base(s)
        {
            game = g;
            Background = s.Tiled || s.Calm ? Ui.Solid(150, 5, 8, 11) : s.Airy || s.Evened ? Ui.Clear : Ui.Solid(165, 4, 6, 12);
            Children.Add(Ui.At(Ui.Text(g.Platform == "PlayStation 3" ? Lang.T("Trophies") : Lang.T("Achievements"), 46, Ui.White, Ui.Light), HorizontalAlignment.Left, VerticalAlignment.Top, 96, 32, 0, 0));
            TextBlock name = Ui.Text(g.Title, 22, Ui.Soft, Ui.Normal);
            name.MaxWidth = 1000;
            Children.Add(Ui.At(name, HorizontalAlignment.Left, VerticalAlignment.Top, 98, 92, 0, 0));
            Children.Add(Ui.At(total, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 44, 100, 0));

            StackPanel row = Ui.Row();
            for (int i = 0; i < Filters.Length; i++)
            {
                int n = i;
                Pill p = new Pill(null, Lang.T(Filters[i]), () => SetFilter(n)) { Tab = true, Height = 54, MinWidth = 90, Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(24, 0, 24, 2) };
                chips.Add(p);
                row.Children.Add(p);
            }
            Children.Add(Ui.At(row, HorizontalAlignment.Left, VerticalAlignment.Top, 96, 150, 0, 0));

            canvas.RenderTransform = offset;
            canvas.HorizontalAlignment = HorizontalAlignment.Left;
            canvas.VerticalAlignment = VerticalAlignment.Top;
            canvas.Margin = new Thickness(6);
            Grid window = new Grid { ClipToBounds = true, Height = Rows * (CellH + Gap) };
            window.Children.Add(canvas);
            Children.Add(Ui.At(window, HorizontalAlignment.Stretch, VerticalAlignment.Top, 90, GridTop - 6, 90, 0));
            empty = Ui.Text("", 28, Ui.Soft, Ui.Normal);
            Children.Add(Ui.At(empty, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0));
            Refresh();
        }

        int RowCount { get { return (shown.Count + 1) / 2; } }

        public override void Shown() { S.Focus(game); }

        public override void Refresh()
        {
            int mine = ++ticket;
            Fill(Achievements.Known(game));
            Achievements.Get(game, a => { if (mine == ticket && a != set) Fill(a); });
        }

        void Fill(AchievementSet a)
        {
            set = a;
            List<Achievement> all = a == null ? new List<Achievement>() : a.All;
            int done = all.Count(x => x.Done);
            chips[0].Caption = Lang.T("All") + "  " + all.Count;
            chips[1].Caption = Lang.T("Unlocked") + "  " + done;
            chips[2].Caption = Lang.T("Locked") + "  " + (all.Count - done);
            total.Children.Clear();
            if (all.Count > 0)
            {
                TextBlock t = Ui.Text("", 30, Ui.White, Ui.Semi);
                t.Margin = new Thickness(12, -2, 0, 0);
                t.Inlines.Add(new Run(Lang.F("{0} of {1}", done, all.Count)));
                // Rounded down, so 100% means all of them.
                t.Inlines.Add(new Run("   " + Lang.Number(done * 100 / all.Count + "%")) { Foreground = Ui.Soft });
                StackPanel r = Ui.Row(Cup.Draw(30, Ui.Rim), t);
                r.HorizontalAlignment = HorizontalAlignment.Right;
                total.Children.Add(r);
                total.Children.Add(new Meter(420, 7, (double)done / all.Count) { Margin = new Thickness(0, 14, 0, 0) });
            }
            Select();
        }

        void SetFilter(int n)
        {
            if (n < 0 || n >= Filters.Length || n == filter) return;
            filter = n;
            index = 0;
            S.Audio.Play(Sfx.Tab);
            Select();
        }

        void Select()
        {
            for (int i = 0; i < chips.Count; i++) chips[i].Strong = i == filter;
            shown = set == null ? new List<Achievement>() : set.All.Where(a => filter == 0 || a.Done == (filter == 1)).OrderByDescending(a => a.Done).ThenByDescending(a => a.When).ToList();
            empty.Text = shown.Count > 0 ? "" : set == null ? Lang.T("No achievements found on this PC for this game.") : filter == 1 ? Lang.T("Nothing unlocked yet.") : Lang.T("You have unlocked everything.");
            index = Math.Max(0, Math.Min(index, shown.Count - 1));
            canvas.Children.Clear();
            live.Clear();
            Place(false);
        }

        void Place(bool animate)
        {
            int row = index / 2;
            if (row < firstRow) firstRow = row;
            if (row > firstRow + Rows - 1) firstRow = row - Rows + 1;
            firstRow = Math.Max(0, Math.Min(firstRow, RowCount - Rows));
            double y = -firstRow * (CellH + Gap);
            if (animate) Ui.To(offset, TranslateTransform.YProperty, y, 200);
            else { offset.BeginAnimation(TranslateTransform.YProperty, null); offset.Y = y; }
            int from = Math.Max(0, (firstRow - 2) * 2), to = Math.Min(shown.Count, (firstRow + Rows + 2) * 2);
            foreach (int k in live.Keys.Where(k => k < from || k >= to).ToList()) { canvas.Children.Remove(live[k]); live.Remove(k); }
            for (int i = from; i < to; i++)
            {
                if (live.ContainsKey(i)) continue;
                Border c = Cell(shown[i], i);
                Canvas.SetLeft(c, i % 2 * (CellW + Gap));
                Canvas.SetTop(c, i / 2 * (CellH + Gap));
                live[i] = c;
                canvas.Children.Add(c);
            }
            Paint();
        }

        void Paint()
        {
            foreach (KeyValuePair<int, Border> c in live)
            {
                c.Value.BorderBrush = c.Key == index ? (Brush)Ui.Rim : Ui.Clear;
                c.Value.Background = c.Key == index ? Ui.PanelStrong : Ui.Panel;
            }
        }

        Border Cell(Achievement a, int n)
        {
            bool secret = a.Secret && !a.Done;
            Grid g = new Grid();
            Border pic = new Border { Width = 78, Height = 78, CornerRadius = new CornerRadius(12), Background = Ui.Panel, Child = Cup.Draw(34, Ui.Dim), Opacity = a.Done ? 1 : 0.6 };
            Ui.Unmirrored(pic);
            RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            g.Children.Add(Ui.At(pic, HorizontalAlignment.Left, VerticalAlignment.Center, 14, 0, 0, 0));
            if (!secret && a.Icon != null && (S.Settings.OnlineArt || a.Icon[1] == ':'))
                Net.Later("Achievement picture", () => Achievements.Picture(a.Icon), file => Images.Load(file, 128, b =>
                {
                    if (b == null) return;
                    pic.Child = null;
                    pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                }));

            TextBlock name = Ui.Quote(Ui.Text(secret ? Lang.T("Hidden") : a.Name, 22, a.Done ? Ui.White : Ui.Soft, Ui.Semi));
            TextBlock text = Ui.Quote(Ui.Text(secret ? Lang.T("Unlock it to see what it is.") : a.Text, 17, Ui.Soft, Ui.Normal));
            text.TextWrapping = TextWrapping.Wrap;
            text.MaxHeight = 44;
            text.Margin = new Thickness(0, 4, 0, 0);
            StackPanel words = new StackPanel();
            words.Children.Add(name);
            words.Children.Add(text);
            g.Children.Add(Ui.At(words, HorizontalAlignment.Left, VerticalAlignment.Center, 110, 0, 170, 0));

            StackPanel side = new StackPanel();
            if (a.Grade != null)
            {
                Brush metal = Ui.Airy ? Ui.White : a.Grade == "Platinum" ? Ui.Solid(255, 190, 220, 240) : a.Grade == "Gold" ? Ui.Solid(255, 240, 200, 90) : a.Grade == "Silver" ? Ui.Solid(255, 200, 205, 214) : Ui.Solid(255, 214, 146, 98);
                TextBlock m = Ui.Text(Lang.T(a.Grade), 17, metal, Ui.Semi);
                m.HorizontalAlignment = HorizontalAlignment.Right;
                side.Children.Add(m);
            }
            TextBlock when = Ui.Text(!a.Done ? Lang.T("Locked") : a.When == DateTime.MinValue ? Lang.T("Unlocked") : Lang.Date(a.When), 16, a.Done ? Ui.White : Ui.Dim, Ui.Normal);
            when.HorizontalAlignment = HorizontalAlignment.Right;
            when.Margin = new Thickness(0, 3, 0, 0);
            side.Children.Add(when);
            g.Children.Add(Ui.At(side, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 22, 0));

            Border box = new Border { Child = g, Width = CellW, Height = CellH, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2.5) };
            box.MouseEnter += delegate { if (Shell.MouseMoved && n / 2 >= firstRow && n / 2 < firstRow + Rows) { index = n; Paint(); } };
            return box;
        }

        void Move(int to)
        {
            to = Math.Max(0, Math.Min(shown.Count - 1, to));
            if (to == index || shown.Count == 0) return;
            index = to;
            S.Audio.Play(Sfx.Move);
            Place(true);
        }

        public override void OnWheel(int d)
        {
            int to = Math.Max(0, Math.Min(RowCount - Rows, firstRow - d));
            if (to == firstRow) return;
            firstRow = to;
            index = Math.Max(firstRow * 2, Math.Min(Math.Min(shown.Count, (firstRow + Rows) * 2) - 1, index));
            Place(true);
        }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Back) S.GoBack();
            else if (n == Nav.Play) S.Launch(game);
            else if (n == Nav.Options) S.GameMenu(game);
            else if (n == Nav.PrevTab) SetFilter(filter - 1);
            else if (n == Nav.NextTab) SetFilter(filter + 1);
            else if (n == Nav.First) Move(0);
            else if (n == Nav.Last) Move(shown.Count - 1);
            else if (n == Nav.Left && index % 2 == 1) Move(index - 1);
            else if (n == Nav.Right && index % 2 == 0) Move(index + 1);
            else if (n == Nav.Up && index >= 2) Move(index - 2);
            else if (n == Nav.Down && index / 2 < RowCount - 1) Move(index + 2);
        }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.NextTab, Lang.T("Filter")), new Hint(Nav.Play, S.IsRunning(game) ? Lang.T("Resume") : Lang.T("Play")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Back, Lang.T("Back")) }; } }
    }
}
