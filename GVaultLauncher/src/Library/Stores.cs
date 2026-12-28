using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GVault
{
    /// <summary>Epic, Riot and Roblox: they note their games in files of their own, and not always in the same place.</summary>
    public static partial class Scanner
    {
        // Other places for the self-test.
        internal static string Common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        internal static string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static string[] ShortcutFolders =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
        };

        const string EpicStart = "com.epicgames.launcher://apps/";

        /// <summary>What Epic calls the game an address starts, or null if it is no address of Epic. Old addresses have only this name in them, new ones two numbers before it.</summary>
        internal static string EpicApp(string address)
        {
            if (address == null || !address.StartsWith(EpicStart, StringComparison.OrdinalIgnoreCase)) return null;
            string s = Uri.UnescapeDataString(address.Substring(EpicStart.Length).Split('?')[0]).TrimEnd('/');
            s = s.Substring(s.LastIndexOf(':') + 1);
            return s.Length == 0 ? null : s;
        }

        static string EpicAddress(string space, string item, string app)
        {
            string full = string.IsNullOrEmpty(space) || string.IsNullOrEmpty(item) ? app : space + "%3A" + item + "%3A" + app;
            return EpicStart + full + "?action=launch&silent=true";
        }

        /// <summary>A shortcut to an address, as the stores put them on the desktop. Its picture is mostly the game's own program.</summary>
        internal class Shortcut { public string Name, Address, Program; }

        internal static Shortcut ReadShortcut(string file)
        {
            Shortcut s = new Shortcut { Name = Path.GetFileNameWithoutExtension(file) };
            foreach (string l in File.ReadAllLines(file))
            {
                if (l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) s.Address = l.Substring(4).Trim();
                else if (l.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase)) s.Program = l.Substring(9).Trim().Trim('"');
            }
            if (s.Program != null && (!s.Program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(s.Program))) s.Program = null;
            return s;
        }

        static IEnumerable<Shortcut> Shortcuts()
        {
            foreach (string root in ShortcutFolders.Where(d => !string.IsNullOrEmpty(d)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                List<string> files = new List<string>();
                try
                {
                    if (!Directory.Exists(root)) continue;
                    files.AddRange(Directory.GetFiles(root, "*.url"));
                    foreach (string d in Directory.GetDirectories(root)) try { files.AddRange(Directory.GetFiles(d, "*.url")); } catch (UnauthorizedAccessException) { }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                foreach (string f in files)
                {
                    Shortcut s = null;
                    try { s = ReadShortcut(f); } catch (Exception e) { Log.Error("Reading a shortcut", e); }
                    if (s != null && s.Address != null) yield return s;
                }
            }
        }

        /// <summary>The folder of the whole game: "Binaries\Win64" is only a part of it. Null if it would be too general.</summary>
        internal static string PlaceOf(string program)
        {
            if (program == null) return null;
            string dir = Path.GetDirectoryName(program), up = Regex.Replace(dir, @"\\(Binaries|Bin|Win64|Win32|x64|x86)(\\[^\\]+)?$", "", RegexOptions.IgnoreCase);
            return up.Length > 3 && !Regex.IsMatch(up, @"\\(Windows|Program Files|Program Files \(x86\)|Epic Games|Games|Desktop|Downloads)$", RegexOptions.IgnoreCase) ? up : dir.Length > 3 ? dir : null;
        }

        static void Epic(ScanResult r)
        {
            HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase), places = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string, string, string, string> add = (app, name, address, at) =>
            {
                if (have.Contains(app) || (at != null && places.Contains(at))) return; // additions lie in the folder of their game
                have.Add(app);
                if (at != null) places.Add(at);
                r.Games.Add(Pc("epic_" + app, name, "uri", address, at));
            };

            int notes = 0;
            foreach (string dir in EpicNotes())
                foreach (string f in Directory.GetFiles(dir, "*.item"))
                    try
                    {
                        notes++;
                        object m = Json.New().DeserializeObject(File.ReadAllText(f));
                        string app = Json.Str(m, "AppName"), name = Json.Str(m, "DisplayName"), at = Slashes(Json.Str(m, "InstallLocation"));
                        if (app == null || name == null || at == null || app.StartsWith("UE_") || !Directory.Exists(at)) continue;
                        System.Collections.IList cats = Json.Get(m, "AppCategories") as System.Collections.IList;
                        if (cats != null && cats.Count > 0 && !cats.Cast<object>().Any(c => Convert.ToString(c) == "games")) { have.Add(app); places.Add(at); continue; }
                        add(app, name, EpicAddress(Json.Str(m, "CatalogNamespace"), Json.Str(m, "CatalogItemId"), app), at);
                    }
                    catch (Exception e) { Log.Error("An Epic game", e); } // one damaged note must not hide all the others

            // After a move or a repair of the store the notes can be gone while the games are still there. Its shortcuts know their right name,
            int before = r.Games.Count;
            foreach (Shortcut s in Shortcuts())
            {
                string app = EpicApp(s.Address);
                if (app != null && s.Program != null) add(app, s.Name, s.Address, PlaceOf(s.Program));
            }
            // and its second list at least their folder.
            string list = Path.Combine(Common, @"Epic\UnrealEngineLauncher\LauncherInstalled.dat");
            try
            {
                System.Collections.IList all = !File.Exists(list) ? null : Json.Get(Json.New().DeserializeObject(File.ReadAllText(list)), "InstallationList") as System.Collections.IList;
                if (all != null)
                    foreach (object o in all)
                    {
                        string app = Json.Str(o, "AppName"), at = Slashes(Json.Str(o, "InstallLocation"));
                        if (app == null || at == null || app.StartsWith("UE_") || !Directory.Exists(at) || places.Any(p => Within(p, at) || Within(at, p))) continue;
                        if (Directory.Exists(Path.Combine(at, @"Engine\Build")) || !Directory.EnumerateFileSystemEntries(at).Any()) continue; // the engine itself, or nothing left
                        add(app, Titles.FromFileName(Path.GetFileName(at)), EpicAddress(Json.Str(o, "NamespaceId"), Json.Str(o, "ItemId"), app), at);
                    }
            }
            catch (Exception e) { Log.Error("The list of Epic games", e); }
            if (notes == 0 || r.Games.Count > before) Log.Write("Epic: " + notes + " notes, " + (r.Games.Count - before) + " games found without one");
        }

        static bool Within(string inner, string outer) { return (inner + "\\").StartsWith(outer + "\\", StringComparison.OrdinalIgnoreCase); }

        static List<string> EpicNotes()
        {
            List<string> dirs = new List<string> { Path.Combine(Common, @"Epic\EpicGamesLauncher\Data\Manifests") };
            using (RegistryKey b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
            using (RegistryKey k = b.OpenSubKey(@"SOFTWARE\Epic Games\EpicGamesLauncher"))
            {
                string data = k == null ? null : Slashes(k.GetValue("AppDataPath") as string);
                if (data != null) dirs.Add(Path.Combine(data, "Manifests"));
            }
            return dirs.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToList();
        }

        /// <summary>Where a game lies that is started by an address, for its playing time. Null if nobody knows.</summary>
        internal static string PlaceOfAddress(string address)
        {
            string app = EpicApp(address);
            if (app == null) return null;
            try
            {
                ScanResult r = new ScanResult();
                Epic(r);
                return r.Games.Where(g => string.Equals(g.Id, "epic_" + app, StringComparison.OrdinalIgnoreCase)).Select(g => g.InstallDir).FirstOrDefault();
            }
            catch (Exception e) { Log.Error("Looking for the folder of a game", e); return null; }
        }

        static readonly Dictionary<string, string> RiotNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "valorant", "VALORANT" }, { "league_of_legends", "League of Legends" }, { "bacon", "Legends of Runeterra" }, { "lion", "2XKO" }
        };

        static void Riot(ScanResult r)
        {
            string root = Path.Combine(Common, "Riot Games"), installs = Path.Combine(root, "RiotClientInstalls.json"), about = Path.Combine(root, "Metadata");
            if (!File.Exists(installs) || !Directory.Exists(about)) return;
            object o = Json.New().DeserializeObject(File.ReadAllText(installs));
            string client = new[] { "rc_default", "rc_live" }.Select(k => Slashes(Json.Str(o, k))).FirstOrDefault(f => f != null && File.Exists(f));
            if (client == null) return;
            foreach (string dir in Directory.GetDirectories(about))
            {
                // "valorant.live": the game, and which edition of it
                string[] part = Path.GetFileName(dir).Split('.');
                string name, file = Path.Combine(dir, Path.GetFileName(dir) + ".product_settings.yaml");
                if (part.Length != 2 || !RiotNames.TryGetValue(part[0], out name) || !File.Exists(file)) continue;
                Match m = Regex.Match(File.ReadAllText(file), "^\\s*product_install_full_path:\\s*\"?([^\"\\r\\n]+)", RegexOptions.Multiline);
                string at = m.Success ? Slashes(m.Groups[1].Value) : null;
                if (at == null || !Directory.Exists(at)) continue;
                Game g = Pc("riot_" + part[0] + (part[1] == "live" ? "" : "_" + part[1]), name + (part[1] == "live" ? "" : " " + part[1].ToUpperInvariant()), "exe", client, at);
                g.Args = "--launch-product=" + part[0] + " --launch-patchline=" + part[1];
                r.Games.Add(g);
            }
        }

        internal const string RobloxId = "roblox_player", RobloxExe = "RobloxPlayerBeta.exe";

        /// <summary>Every update lies in a new folder, so a shortcut to its program is dead soon. The newest is taken.</summary>
        static void Roblox(ScanResult r)
        {
            string exe = new[] { Local, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }.Select(d => Path.Combine(d, @"Roblox\Versions")).Where(Directory.Exists)
                .SelectMany(Directory.GetDirectories).Select(d => Path.Combine(d, RobloxExe)).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (exe != null) r.Games.Add(Pc(RobloxId, "Roblox", "exe", exe, Path.GetDirectoryName(exe)));
        }

        /// <summary>The Xbox app's games, asked of Windows directly. Starting PowerShell for it took four seconds on a slow PC.</summary>
        static List<string[]> XboxPackages()
        {
            List<string[]> all = new List<string[]>();
            foreach (global::Windows.ApplicationModel.Package p in new global::Windows.Management.Deployment.PackageManager().FindPackagesForUser(""))
            {
                try
                {
                    if (p.IsFramework) continue;
                    string dir = p.InstalledLocation.Path;
                    if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "MicrosoftGame.config"))) all.Add(new[] { p.Id.FamilyName, dir });
                }
                catch (Exception) { } // half removed, or on a drive that is away
            }
            return all;
        }
    }
}
