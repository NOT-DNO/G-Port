using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GVault
{
    public static class AppInfo
    {
        public const string Name = "G-Port";
        public const string Version = "4.1.0";
    }

    /// <summary>Everything the launcher writes lives in %LOCALAPPDATA%\G-Port\data, apart from the program. The installer's lang.h knows this place too.</summary>
    public static class Paths
    {
        public static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        /// <summary>GPORT_DATA names another folder, for tests.</summary>
        public static string Data = Environment.GetEnvironmentVariable("GPORT_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "G-Port", "data");
        public static string Art { get { return Path.Combine(Data, "art"); } }
        public static string Music { get { return Path.Combine(Data, "music"); } }
        public static string Cache { get { return Path.Combine(Data, "cache"); } }
        public static string Clips { get { return Path.Combine(Data, "clips"); } }
        public static string Depth { get { return Path.Combine(Data, "depth"); } }
        public static string Upscaled { get { return Path.Combine(Data, "upscaled"); } }
        public static string History { get { return Path.Combine(Data, "history.json"); } }
        public static string Library { get { return Path.Combine(Data, "library.json"); } }
        public static string Settings { get { return Path.Combine(Data, "settings.json"); } }
        public static string CustomEmulators { get { return Path.Combine(Data, "emulators.json"); } }

        static bool Used(string data) { return File.Exists(Path.Combine(data, "library.json")) || File.Exists(Path.Combine(data, "settings.json")); }

        /// <summary>Up to 3.4 the data was kept beside the program. Brings it over once; if that fails, the old place stays in use, untouched.</summary>
        public static void BringOver()
        {
            string old = Path.Combine(Root, "data");
            try { BringOver(old, Data); }
            catch (Exception e)
            {
                Data = old;
                Log.Error("Moving the data folder", e);
            }
        }

        public static bool BringOver(string old, string to)
        {
            if (string.Equals(Path.GetFullPath(old), Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase) || !Used(old) || Used(to)) return false;
            // The library and settings go last: until they are there, the new place does not count as used and this starts over.
            string[] files = Directory.GetFiles(old, "*", SearchOption.AllDirectories).OrderBy(f => Regex.IsMatch(f, @"\\(library|settings)\.json$", RegexOptions.IgnoreCase)).ToArray();
            string was = Quoted(old + "\\"), now = Quoted(to + "\\");
            foreach (string f in files)
            {
                string target = to + f.Substring(old.Length);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (Regex.IsMatch(f, @"\.json(\.bak)?$", RegexOptions.IgnoreCase))
                {
                    // Pictures and music are noted with their whole path.
                    string text = File.ReadAllText(f), moved = Regex.Replace(text, Regex.Escape(was), m => now, RegexOptions.IgnoreCase);
                    if (moved != text)
                    {
                        File.WriteAllText(target + ".tmp", moved, new UTF8Encoding(false));
                        File.Delete(target);
                        File.Move(target + ".tmp", target);
                        continue;
                    }
                }
                File.Copy(f, target, true);
            }
            // All of it is in the new place now. What can't be deleted is only left over.
            try
            {
                foreach (string f in files) File.Delete(f);
                foreach (string d in Directory.GetDirectories(old, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) Directory.Delete(d);
                Directory.Delete(old);
            }
            catch (Exception e) { Log.Error("Removing the old data folder", e); }
            return true;
        }

        /// <summary>As it is written inside a JSON text.</summary>
        static string Quoted(string s) { return Json.New().Serialize(s).Trim('"'); }

        public static void Ensure()
        {
            Directory.CreateDirectory(Data);
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory(Music);
            Directory.CreateDirectory(Cache);
        }
    }

    public static class Log
    {
        static readonly object Gate = new object();

        public static void Write(string text)
        {
            try
            {
                lock (Gate)
                {
                    string file = Path.Combine(Paths.Data, "log.txt");
                    if (File.Exists(file) && new FileInfo(file).Length > 1000000) File.Delete(file);
                    File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + Environment.NewLine);
                }
            }
            catch { }
        }

        public static void Error(string where, Exception e)
        {
            Write("ERROR " + where + ": " + e.GetType().Name + ": " + e.Message);
        }
    }

    public class Game
    {
        // Identity
        public string Id { get; set; }
        public string Title { get; set; }
        public string Source { get; set; }      // Steam, Epic Games, Emulated, Added by you ...
        public string Platform { get; set; }    // PC, PlayStation 2 ...
        public bool IsApp { get; set; }

        // How to start it
        public string Launch { get; set; }      // exe | uri | rom
        public string Target { get; set; }      // exe path, uri or rom path
        public string Args { get; set; }
        public string ExtraArgs { get; set; }
        public string InstallDir { get; set; }
        public string EmulatorId { get; set; }  // user's override; empty = automatic
        public string Serial { get; set; }
        public string SteamId { get; set; }     // owned on Steam
        public string StoreId { get; set; }     // same game's Steam page, used for pictures and trailers
        public string DbId { get; set; }        // its number at TheGamesDB, if the user pointed at it
        public string RealName { get; set; }    // see NameFinder
        public string FileTitle { get; set; }   // what its file is called, when RealName is something else
        public int NameVersion { get; set; }
        public bool Matched { get; set; }       // the user said which game it is

        // Presentation
        public string Cover { get; set; }
        public string Hero { get; set; }
        public string Logo { get; set; }
        public string CustomCover { get; set; }
        public string CustomHero { get; set; }
        public string WideSeen { get; set; } // which found pictures it has had
        public string CustomMusic { get; set; }
        public string CustomClip { get; set; }  // the user's own background video
        public int ClipPart { get; set; }       // which part of the trailer plays
        public bool ClipOff { get; set; }       // picture only
        public string Description { get; set; }
        public string Developer { get; set; }
        public int ArtVersion { get; set; }
        public long ArtLook { get; set; }       // when pictures were last looked for
        public string Music { get; set; }       // address of the track found for it
        public string MusicName { get; set; }
        public int MusicVersion { get; set; }
        public int MusicHalf { get; set; }      // Apple was not asked yet: 2 + how good the track is, 1 for one of the last choices
        public bool MusicPicked { get; set; }   // the user chose it, or chose silence
        public long MusicLook { get; set; }     // when it was last looked for

        // User state
        public bool TitleEdited { get; set; }
        public bool KindEdited { get; set; }
        public bool Favorite { get; set; }
        public bool Hidden { get; set; }
        public bool Installed { get; set; }
        public long Added { get; set; }
        public long LastPlayed { get; set; }
        public long LastSession { get; set; }
        public long PlaySeconds { get; set; }
        public long ImportedSeconds { get; set; }
        public int Launches { get; set; }

        [ScriptIgnore] public string CoverPath { get { return Pick(CustomCover, Cover); } }
        [ScriptIgnore] public string HeroPath { get { return Pick(CustomHero, Hero); } }
        /// <summary>The Steam page to look at. What the user said comes before what the store said.</summary>
        [ScriptIgnore] public string StorePage { get { return Matched ? StoreId : SteamId ?? StoreId; } }
        [ScriptIgnore] public long TotalSeconds { get { return Math.Max(PlaySeconds, ImportedSeconds); } }

        static string Pick(string a, string b)
        {
            if (!string.IsNullOrEmpty(a) && File.Exists(a)) return a;
            if (!string.IsNullOrEmpty(b) && File.Exists(b)) return b;
            return null;
        }

        public string PlayTimeText
        {
            get
            {
                return Lang.PlayTime(TotalSeconds);
            }
        }

        public string LastPlayedText
        {
            get
            {
                if (LastPlayed <= 0) return Lang.T("Never");
                DateTime t = Clock.FromUnix(LastPlayed).ToLocalTime();
                int days = (DateTime.Today - t.Date).Days;
                if (days <= 0) return Lang.T("Today");
                if (days == 1) return Lang.T("Yesterday");
                if (days < 7) return Lang.DaysAgo(days);
                return Lang.Date(t);
            }
        }
    }

    public static class Clock
    {
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static long Now { get { return (long)(DateTime.UtcNow - Epoch).TotalSeconds; } }
        public static DateTime FromUnix(long s) { return Epoch.AddSeconds(s); }
    }

    public class Settings
    {
        public string Language { get; set; }    // see Lang.All
        public string Theme { get; set; }       // see Theme.Looks
        public string Color { get; set; }       // see Theme.Colours; empty: Theme.ColourOf finds it
        public int MusicVolume { get; set; }
        public int EffectsVolume { get; set; }
        public bool GameMusic { get; set; }
        public int GameMusicVolume { get; set; }
        public bool OnlineMusic { get; set; }
        public string PlayerName { get; set; }
        public string Avatar { get; set; }      // a picture file, or the id of a Logo
        public bool SetUp { get; set; }         // the setup at the first opening is done, or skipped
        public string Keys { get; set; }        // see KeyMap; empty: as at first
        public string PadIcons { get; set; }    // Automatic, Xbox or PlayStation
        public string TileSize { get; set; }    // Small, Medium or Large
        public bool RowLimit { get; set; }      // the Games page shows only the first ones
        public bool OnlineArt { get; set; }
        public bool Online { get; set; }        // without it nothing at all comes from the web, see Net.Online
        [ScriptIgnore] public bool ArtOnline { get { return Online && OnlineArt; } }
        [ScriptIgnore] public bool MusicOnline { get { return Online && OnlineMusic; } }
        public string ToldVersion { get; set; } // the new version the user was told of, see Updates
        public bool ScanOnStart { get; set; }
        public bool Fullscreen { get; set; }
        public bool Intro { get; set; }
        public bool Motion { get; set; }
        public bool LivingPictures { get; set; } // the game background: a 3D picture, or else an MP4 video
        public int PictureMovement { get; set; } // 0 to 10
        public int Blur { get; set; }           // 0 to 10, on the game picture and video
        public string Upscaler { get; set; }    // see Upscaler.Choices; empty: what the screen can show
        public bool Clock24 { get; set; }
        public string Sort { get; set; }
        public string MenuMusic { get; set; }
        public List<string> ExtraFolders { get; set; }
        public List<string> EmulatorFiles { get; set; } // emulators the user showed us

        public Settings()
        {
            Language = "English";
            Theme = "Classic";
            Color = "";
            Upscaler = "";
            MusicVolume = 5;
            EffectsVolume = 6;
            GameMusic = true;
            GameMusicVolume = 6;
            TileSize = "Medium";
            RowLimit = false;
            PadIcons = "Automatic";
            OnlineMusic = true;
            PlayerName = AppInfo.Name; // until the user types one
            OnlineArt = true;
            Online = true;
            ScanOnStart = true;
            Fullscreen = true;
            Intro = true;
            Motion = true;
            PictureMovement = 5;
            Clock24 = false;
            Sort = "Recent";
            ExtraFolders = new List<string>();
            EmulatorFiles = new List<string>();
        }
    }

    public static class Json
    {
        public static JavaScriptSerializer New()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 200;
            return s;
        }

        /// <summary>Writes to a temp file then swaps it in, so a crash cannot leave a half-written library.</summary>
        public static void SaveFile(string path, object value)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, New().Serialize(value), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
            else File.Move(tmp, path);
        }

        public static T LoadFile<T>(string path) where T : class
        {
            foreach (string p in new[] { path, path + ".bak" })
            {
                if (!File.Exists(p)) continue;
                try
                {
                    T v = New().Deserialize<T>(File.ReadAllText(p));
                    if (v != null) return v;
                }
                catch (Exception e) { Log.Error("Reading " + p, e); }
            }
            return null;
        }

        /// <summary>Walks nested dictionaries/arrays: Get(o, "a", "b", "0").</summary>
        public static object Get(object o, params string[] keys)
        {
            foreach (string k in keys)
            {
                IDictionary<string, object> d = o as IDictionary<string, object>;
                if (d != null)
                {
                    if (!d.TryGetValue(k, out o)) return null;
                    continue;
                }
                System.Collections.IList l = o as System.Collections.IList;
                int i;
                if (l != null && int.TryParse(k, out i) && i < l.Count) { o = l[i]; continue; }
                return null;
            }
            return o;
        }

        public static string Str(object o, params string[] keys)
        {
            object v = Get(o, keys);
            return v == null ? null : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Reader for Valve's nested "key" "value" text format.</summary>
    public class Vdf
    {
        public string Value;
        public readonly Dictionary<string, Vdf> Items = new Dictionary<string, Vdf>(StringComparer.OrdinalIgnoreCase);

        public Vdf this[string key]
        {
            get { Vdf v; return Items.TryGetValue(key, out v) ? v : new Vdf(); }
        }

        public static Vdf Load(string file)
        {
            string text;
            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader r = new StreamReader(fs, Encoding.UTF8)) text = r.ReadToEnd();
            int pos = 0;
            return Block(text, ref pos);
        }

        static Vdf Block(string s, ref int i)
        {
            Vdf node = new Vdf();
            string key = null;
            while (true)
            {
                bool quoted;
                string t = Token(s, ref i, out quoted);
                if (t == null || (!quoted && t == "}")) return node;
                if (!quoted && t == "{")
                {
                    Vdf child = Block(s, ref i);
                    if (key != null) node.Items[key] = child;
                    key = null;
                }
                else if (key == null) key = t;
                else
                {
                    Vdf leaf = new Vdf();
                    leaf.Value = t;
                    node.Items[key] = leaf;
                    key = null;
                }
            }
        }

        static string Token(string s, ref int i, out bool quoted)
        {
            quoted = false;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    continue;
                }
                break;
            }
            if (i >= s.Length) return null;
            if (s[i] == '{' || s[i] == '}') return s[i++].ToString();

            StringBuilder b = new StringBuilder();
            if (s[i] == '"')
            {
                quoted = true;
                i++;
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length)
                    {
                        i++;
                        b.Append(s[i] == 'n' ? '\n' : s[i] == 't' ? '\t' : s[i]);
                    }
                    else b.Append(s[i]);
                    i++;
                }
                i++;
                return b.ToString();
            }
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}' && s[i] != '"') b.Append(s[i++]);
            return b.ToString();
        }
    }

    public static class Titles
    {
        /// <summary>"Warriors, The (Europe) (En,Fr)" becomes "The Warriors".</summary>
        public static string FromFileName(string name)
        {
            string t = Regex.Replace(name, @"\([^)]*\)|\[[^\]]*\]|\{[^}]*\}", " ");
            t = t.Replace('_', ' ');
            if (!t.Trim().Contains(" ") && t.Contains(".")) t = t.Replace('.', ' ');
            t = Regex.Replace(t, @"^(.*?), (The|A|An)\b(.*)$", "$2 $1$3");
            t = Regex.Replace(t, @"\s+-\s+", ": ");
            t = Regex.Replace(t, @"\s+", " ").Trim(' ', '-', '.', ':');
            return t.Length == 0 ? name : t;
        }

        /// <summary>Loose key for matching the same game across stores.</summary>
        public static string Key(string title)
        {
            string t = (title ?? "").ToLowerInvariant();
            t = Regex.Replace(t, @"[\u2122\u00ae\u00a9]", "");
            t = t.Replace("&", " and ");
            t = Regex.Replace(t, @"[^a-z0-9 ]", " ");
            t = Regex.Replace(t, @"\b(game of the year|goty|deluxe|ultimate|gold|standard|complete) edition\b", " ");
            t = Regex.Replace(t, @"^\s*the\b|\bfor windows\b", " ");
            return Regex.Replace(t, @"\s+", "");
        }

        public static string Safe(string id)
        {
            return Regex.Replace(id, @"[^A-Za-z0-9_-]", "_");
        }
    }

    /// <summary>One finished play session, for the monthly numbers.</summary>
    public class Play
    {
        public string Id { get; set; }
        public long At { get; set; }
        public long Seconds { get; set; }
    }

    public class LibraryStore
    {
        public List<Play> History = new List<Play>();

        public void AddPlay(Game g, long seconds)
        {
            lock (Gate)
            {
                History.Add(new Play { Id = g.Id, At = Clock.Now, Seconds = seconds });
                try { Safe.Save(Paths.History, History); }
                catch (Exception e) { Log.Error("Saving history", e); }
            }
        }

        public readonly List<Game> Games = new List<Game>();
        public Settings Settings = new Settings();
        public readonly object Gate = new object();

        public void Load()
        {
            Paths.Ensure();
            Trouble = null;
            List<string> bad = new List<string>();
            Settings = Load1<Settings>(Paths.Settings, "Your settings", bad) ?? new Settings();
            Net.Online = Settings.Online;
            if (Settings.ExtraFolders == null) Settings.ExtraFolders = new List<string>();
            History = Load1<List<Play>>(Paths.History, "Your play history", bad) ?? new List<Play>();
            List<Game> g = Load1<List<Game>>(Paths.Library, "Your library", bad);
            if (g != null) Games.AddRange(g.Where(x => x != null && !string.IsNullOrEmpty(x.Id) && !string.IsNullOrEmpty(x.Title)));
            if (bad.Count == 0) return;
            Lang.Use(Settings.Language);
            Trouble = string.Join("\n", bad.Select(b => b.StartsWith("|") ? Lang.F("{0}: no good copy was left, so it starts anew.", Lang.T(b.Substring(1)))
                : Lang.F("{0}: G-Port went back to the copy of {1}.", Lang.T(b.Split('|')[0]), Lang.Date(new DateTime(long.Parse(b.Split('|')[1]))))));
        }

        /// <summary>What to tell the user about damaged files, or null.</summary>
        public string Trouble;

        static T Load1<T>(string path, string name, List<string> bad) where T : class
        {
            Safe.Was how;
            DateTime when;
            T v = Safe.Load<T>(path, out how, out when);
            if (how == Safe.Was.Older) bad.Add(name + "|" + when.Ticks);
            if (how == Safe.Was.Lost) bad.Add("|" + name);
            return v;
        }

        public void SaveSettings()
        {
            try { Safe.Save(Paths.Settings, Settings); }
            catch (Exception e) { Log.Error("Saving settings", e); }
        }

        public void SaveLibrary()
        {
            try { lock (Gate) Safe.Save(Paths.Library, Games); }
            catch (Exception e) { Log.Error("Saving library", e); }
        }

        /// <summary>
        /// Folds scan results in. Facts from disk are refreshed; favourites, playtime, custom art and
        /// edited names are kept. Games that vanished are marked uninstalled, never deleted.
        /// </summary>
        /// <summary>
        /// An emulator that was added by hand, as any program, becomes a real one: with its picture, its time and its place among the favorites.
        /// If it is there twice, the two become one.
        /// </summary>
        void Adopt(Game n)
        {
            string app = Scanner.EpicApp(n.Target);
            Game hand = Games.FirstOrDefault(g => g.Source == Scanner.Manual && (g.Launch == "exe" && string.Equals(g.Target, n.Target, StringComparison.OrdinalIgnoreCase)
                || app != null && string.Equals(Scanner.EpicApp(g.Target), app, StringComparison.OrdinalIgnoreCase)
                || n.Id == Scanner.RobloxId && (g.Target ?? "").EndsWith("\\" + Scanner.RobloxExe, StringComparison.OrdinalIgnoreCase)));
            if (hand == null) return;
            Game known = Games.FirstOrDefault(g => string.Equals(g.Id, n.Id, StringComparison.OrdinalIgnoreCase));
            if (known == null) { hand.Id = n.Id; hand.Source = n.Source; return; }
            known.PlaySeconds += hand.PlaySeconds;
            known.Launches += hand.Launches;
            known.LastPlayed = Math.Max(known.LastPlayed, hand.LastPlayed);
            known.Favorite |= hand.Favorite;
            Games.Remove(hand);
        }

        /// <summary>One emulator the user has just shown us.</summary>
        public Game Enroll(Emulator e)
        {
            lock (Gate)
            {
                Game n = GVault.Emulators.Entry(e);
                Adopt(n);
                Game g = Games.FirstOrDefault(x => string.Equals(x.Id, n.Id, StringComparison.OrdinalIgnoreCase));
                if (g == null) { n.Added = Clock.Now; Games.Add(g = n); }
                else { if (!g.TitleEdited) g.Title = n.Title; g.Platform = n.Platform; g.Source = n.Source; g.Launch = n.Launch; g.Target = n.Target; g.InstallDir = n.InstallDir; g.IsApp = true; }
                g.Installed = true;
                g.Hidden = false;
                return g;
            }
        }

        public int Merge(ScanResult scan)
        {
            int added = 0;
            lock (Gate)
            {
                foreach (Game n in scan.Games.Where(x => x.Platform == "Emulator" || x.Id == Scanner.RobloxId || Scanner.EpicApp(x.Target) != null)) Adopt(n);
                Dictionary<string, Game> known = new Dictionary<string, Game>(StringComparer.OrdinalIgnoreCase);
                foreach (Game g in Games) known[g.Id] = g;
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (Game n in scan.Games)
                {
                    if (!seen.Add(n.Id)) continue;
                    Game g;
                    if (!known.TryGetValue(n.Id, out g))
                    {
                        n.Installed = true;
                        n.Added = Clock.Now;
                        Games.Add(n);
                        added++;
                        continue;
                    }
                    g.Installed = true;
                    // These two were in the library under the name of their program, and what was found for that is wrong.
                    if ((n.Title == "Roblox" || n.Title == "Minecraft") && !g.TitleEdited && !g.Matched && Titles.Key(g.Title) != Titles.Key(n.Title)) { NameFinder.Forget(g); g.RealName = null; }
                    if (!g.TitleEdited && !g.Matched) g.Title = g.RealName != null && g.FileTitle == n.Title ? g.RealName : n.Title;
                    if (!g.KindEdited && n.IsApp) g.IsApp = true;
                    g.Source = n.Source;
                    g.Platform = n.Platform;
                    g.Launch = n.Launch;
                    g.Target = n.Target;
                    g.Args = n.Args;
                    g.InstallDir = n.InstallDir;
                    g.Serial = n.Serial ?? g.Serial;
                    g.SteamId = n.SteamId ?? g.SteamId;
                    g.ImportedSeconds = Math.Max(g.ImportedSeconds, n.ImportedSeconds);
                    g.LastPlayed = Math.Max(g.LastPlayed, n.LastPlayed);
                    g.Cover = n.Cover ?? g.Cover;
                    g.Hero = n.Hero ?? g.Hero;
                    g.Logo = n.Logo ?? g.Logo;
                }

                foreach (Game g in Games)
                {
                    if (g.Source == Scanner.Manual)
                        g.Installed = g.Launch == "uri" || File.Exists(g.Target);
                    else if (!seen.Contains(g.Id) && !scan.FailedSources.Contains(g.Source))
                        g.Installed = false;
                }
            }
            return added;
        }
    }
}
