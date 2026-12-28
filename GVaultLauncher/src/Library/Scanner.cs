using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Win32;

namespace GVault
{
    public class ScanResult
    {
        public readonly List<Game> Games = new List<Game>();
        public readonly List<Emulator> Emulators = new List<Emulator>();
        /// <summary>Sources that errored: their known games keep their state instead of vanishing.</summary>
        public readonly HashSet<string> FailedSources = new HashSet<string>();
    }

    public static partial class Scanner
    {
        public const string Manual = "Added by you";
        public const string Emulated = "Emulated";

        public static ScanResult Run(Settings settings, Action<string> progress)
        {
            ScanResult r = new ScanResult();
            Step(r, "Steam", progress, Steam);
            Step(r, "Epic Games", progress, Epic);
            Step(r, "GOG", progress, Gog);
            Step(r, "Ubisoft Connect", progress, Ubisoft);
            Step(r, "EA app", progress, Ea);
            Step(r, "Battle.net", progress, BattleNet);
            Step(r, "Riot Games", progress, Riot);
            Step(r, "Roblox", progress, Roblox);
            Step(r, "Xbox", progress, Xbox);
            Step(r, Emulated, progress, x => EmulatorsAndRoms(x, settings));
            return r;
        }

        static void Step(ScanResult r, string source, Action<string> progress, Action<ScanResult> scan)
        {
            if (progress != null) progress(source);
            int before = r.Games.Count;
            try
            {
                scan(r);
                foreach (Game g in r.Games.Skip(before)) g.Source = source;
                Log.Write("Scan " + source + ": " + (r.Games.Count - before));
            }
            catch (Exception e)
            {
                r.Games.RemoveRange(before, r.Games.Count - before);
                r.FailedSources.Add(source);
                Log.Error("Scan " + source, e);
            }
        }

        static Game Pc(string id, string title, string launch, string target, string dir)
        {
            return new Game { Id = id, Title = title.Trim(), Platform = "PC", Launch = launch, Target = target, InstallDir = Slashes(dir) };
        }

        /// <summary>A folder as Windows writes it. Some programs note theirs in quotation marks; what is no folder at all is left out.</summary>
        static string Slashes(string p)
        {
            if (p == null) return null;
            p = p.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
            return p.Length == 0 || p.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ? null : p;
        }

        // ---------------------------------------------------------------- Steam

        public static string SteamPath()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                string p = k == null ? null : k.GetValue("SteamPath") as string;
                return p != null && Directory.Exists(p) ? Slashes(p) : null;
            }
        }

        static void Steam(ScanResult r)
        {
            string steam = SteamPath();
            if (steam == null) return;

            HashSet<string> libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steam };
            string list = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(list))
                foreach (Vdf v in Vdf.Load(list)["libraryfolders"].Items.Values)
                    if (v["path"].Value != null) libraries.Add(Slashes(v["path"].Value));

            Dictionary<string, long[]> played = SteamPlaytime(steam);
            foreach (string lib in libraries)
            {
                string apps = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (string file in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    Vdf m = Vdf.Load(file)["AppState"];
                    string id = m["appid"].Value, name = m["name"].Value;
                    if (id == null || string.IsNullOrEmpty(name)) continue;
                    if (id == "228980" || Regex.IsMatch(name, @"^(Proton\b|Steam Linux Runtime|SteamVR$)|Redistributable")) continue;
                    string dir = Path.Combine(apps, "common", m["installdir"].Value ?? "");
                    int flags;
                    int.TryParse(m["StateFlags"].Value, out flags);
                    if ((flags & 4) == 0 || !Directory.Exists(dir)) continue;

                    Game g = Pc("steam_" + id, name, "uri", "steam://rungameid/" + id, dir);
                    g.SteamId = id;
                    long[] p;
                    if (played.TryGetValue(id, out p)) { g.ImportedSeconds = p[0]; g.LastPlayed = p[1]; }
                    r.Games.Add(g);
                }
            }
        }

        static Dictionary<string, long[]> SteamPlaytime(string steam)
        {
            Dictionary<string, long[]> r = new Dictionary<string, long[]>();
            string users = Path.Combine(steam, "userdata");
            if (!Directory.Exists(users)) return r;
            foreach (string u in Directory.GetDirectories(users))
            {
                string f = Path.Combine(u, @"config\localconfig.vdf");
                if (!File.Exists(f)) continue;
                try
                {
                    Vdf apps = Vdf.Load(f)["UserLocalConfigStore"]["Software"]["Valve"]["Steam"]["apps"];
                    foreach (KeyValuePair<string, Vdf> a in apps.Items)
                    {
                        long minutes, last;
                        long.TryParse(a.Value["Playtime"].Value, out minutes);
                        long.TryParse(a.Value["LastPlayed"].Value, out last);
                        long[] old;
                        if (!r.TryGetValue(a.Key, out old)) old = new long[2];
                        r[a.Key] = new[] { Math.Max(old[0], minutes * 60), Math.Max(old[1], last) };
                    }
                }
                catch (Exception e) { Log.Error("Steam playtime", e); }
            }
            return r;
        }

        // ---------------------------------------------------------------- Other stores

        static void Gog(ScanResult r)
        {
            Each(RegistryView.Registry32, @"SOFTWARE\GOG.com\Games", (id, k) =>
            {
                string name = k.GetValue("gameName") as string, exe = k.GetValue("exe") as string, path = k.GetValue("path") as string;
                if (!string.IsNullOrEmpty(k.GetValue("dependsOn") as string)) return; // DLC
                if (name == null || exe == null || !File.Exists(exe)) return;
                Game g = Pc("gog_" + id, name, "exe", exe, path);
                g.Args = k.GetValue("launchParam") as string;
                r.Games.Add(g);
            });
        }

        static void Ubisoft(ScanResult r)
        {
            Each(RegistryView.Registry32, @"SOFTWARE\Ubisoft\Launcher\Installs", (id, k) =>
            {
                string dir = Slashes(k.GetValue("InstallDir") as string);
                if (dir == null || !Directory.Exists(dir)) return;
                string name = null;
                foreach (RegistryView v in new[] { RegistryView.Registry32, RegistryView.Registry64 })
                    using (RegistryKey b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, v))
                    using (RegistryKey u = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install " + id))
                        if (name == null && u != null) name = u.GetValue("DisplayName") as string;
                r.Games.Add(Pc("ubisoft_" + id, name ?? Path.GetFileName(dir), "uri", "uplay://launch/" + id + "/0", dir));
            });
        }

        static void Ea(ScanResult r)
        {
            HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Uninstall((id, k) =>
            {
                string dir = Slashes(k.GetValue("InstallLocation") as string);
                if (string.IsNullOrEmpty(dir)) return;
                string data = Path.Combine(dir, @"__Installer\installerdata.xml");
                if (!File.Exists(data) || !done.Add(dir)) return;
                XmlDocument x = new XmlDocument();
                x.XmlResolver = null;
                x.Load(data);
                XmlNode title = x.SelectSingleNode("//gameTitle[@locale='en_US']") ?? x.SelectSingleNode("//gameTitle");
                foreach (XmlNode l in x.SelectNodes("//runtime/launcher"))
                {
                    XmlNode path = l.SelectSingleNode("filePath"), trial = l.SelectSingleNode("trial");
                    if (path == null || (trial != null && trial.InnerText == "1")) continue;
                    string t = path.InnerText;
                    string exe = Path.Combine(dir, t.Substring(t.LastIndexOf(']') + 1).TrimStart('\\', '/'));
                    if (!File.Exists(exe)) continue;
                    XmlNode cid = x.SelectSingleNode("//contentID");
                    string name = title != null ? title.InnerText : k.GetValue("DisplayName") as string ?? Path.GetFileName(dir);
                    r.Games.Add(Pc("ea_" + (cid != null ? cid.InnerText : id), name, "exe", exe, dir));
                    return;
                }
            });
        }

        static readonly Dictionary<string, string> BlizzardCodes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "wow", "WoW" }, { "wow_classic", "WoWC" }, { "prometheus", "Pro" }, { "fenris", "Fen" }, { "hs_beta", "WTCG" },
            { "heroes", "Hero" }, { "s1", "S1" }, { "s2", "S2" }, { "diablo3", "D3" }, { "osi", "OSI" }, { "w3", "W3" }, { "auks", "AUKS" }
        };

        static void BattleNet(ScanResult r)
        {
            string client = null;
            List<Game> found = new List<Game>();
            Uninstall((id, k) =>
            {
                string name = k.GetValue("DisplayName") as string, dir = Slashes(k.GetValue("InstallLocation") as string);
                string remove = k.GetValue("UninstallString") as string;
                if (name == "Battle.net" && dir != null) client = Path.Combine(dir, "Battle.net.exe");
                if (name == null || dir == null || remove == null || !remove.Contains("Blizzard Uninstaller")) return;
                Match m = Regex.Match(remove, @"--uid=([\w]+)");
                string code;
                if (!m.Success || !BlizzardCodes.TryGetValue(m.Groups[1].Value, out code) || !Directory.Exists(dir)) return;
                Game g = Pc("bnet_" + m.Groups[1].Value, name, "exe", null, dir);
                g.Args = "--exec=\"launch " + code + "\"";
                found.Add(g);
            });
            if (client == null || !File.Exists(client)) return;
            foreach (Game g in found) { g.Target = client; r.Games.Add(g); }
        }

        static void Xbox(ScanResult r)
        {
            List<string[]> all = null;
            try { all = XboxPackages(); } catch (Exception e) { Log.Error("Asking Windows for the Xbox games", e); } // then the slow way
            if (all != null) { foreach (string[] p1 in all) XboxGame(r, p1[0], p1[1]); return; }
            const string script = "$ErrorActionPreference='SilentlyContinue';[Console]::OutputEncoding=[Text.Encoding]::UTF8;" +
                "Get-AppxPackage | Where-Object { $_.InstallLocation -and (Test-Path -LiteralPath (Join-Path $_.InstallLocation 'MicrosoftGame.config')) } | " +
                "ForEach-Object { $_.PackageFamilyName + '|' + $_.InstallLocation }";
            ProcessStartInfo p = new ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
            p.UseShellExecute = false;
            p.CreateNoWindow = true;
            p.RedirectStandardOutput = true;
            p.StandardOutputEncoding = Encoding.UTF8;
            using (Process proc = Process.Start(p))
            {
                System.Threading.Tasks.Task<string> output = proc.StandardOutput.ReadToEndAsync();
                if (!output.Wait(45000)) { proc.Kill(); throw new TimeoutException("Listing Xbox games took too long"); }
                foreach (string line in output.Result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] f = line.Split('|');
                    if (f.Length == 2) XboxGame(r, f[0], f[1]);
                }
            }
        }

        static void XboxGame(ScanResult r, string family, string dir)
        {
            try
            {
                XmlDocument c = new XmlDocument(), m = new XmlDocument();
                c.XmlResolver = null;
                m.XmlResolver = null;
                c.Load(Path.Combine(dir, "MicrosoftGame.config"));
                m.Load(Path.Combine(dir, "AppxManifest.xml"));
                XmlElement look = c.SelectSingleNode("//*[local-name()='ShellVisuals']") as XmlElement;
                XmlElement app = m.SelectSingleNode("//*[local-name()='Applications']/*[local-name()='Application']") as XmlElement;
                if (look == null || app == null) return;
                string name = look.GetAttribute("DefaultDisplayName");
                if (string.IsNullOrEmpty(name) || name.StartsWith("ms-resource")) name = Titles.FromFileName(family.Split('_')[0]);
                if (name == "Minecraft Launcher") name = "Minecraft"; // nothing is to be found under the other name
                Game g = Pc("xbox_" + family, name, "uri", @"shell:AppsFolder\" + family + "!" + app.GetAttribute("Id"), dir);
                string logo = look.GetAttribute("Square480x480Logo");
                if (!string.IsNullOrEmpty(logo) && File.Exists(Path.Combine(dir, logo))) g.Cover = Path.Combine(dir, logo);
                r.Games.Add(g);
            }
            catch (Exception e) { Log.Error("Xbox game " + family, e); }
        }

        static void Uninstall(Action<string, RegistryKey> use)
        {
            const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            Each(RegistryView.Registry64, path, use);
            Each(RegistryView.Registry32, path, use);
        }

        static void Each(RegistryView view, string path, Action<string, RegistryKey> use)
        {
            using (RegistryKey b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
            using (RegistryKey root = b.OpenSubKey(path))
            {
                if (root == null) return;
                foreach (string n in root.GetSubKeyNames())
                {
                    try { using (RegistryKey k = root.OpenSubKey(n)) if (k != null) use(n, k); }
                    catch (Exception e) { Log.Error("Registry " + n, e); }
                }
            }
        }

        // ---------------------------------------------------------------- Emulators and their games

        static readonly Dictionary<string, string> Extensions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".nsp", "Nintendo Switch" }, { ".xci", "Nintendo Switch" }, { ".rvz", "?dolphin" }, { ".wbfs", "Wii" }, { ".gcm", "GameCube" },
            { ".wua", "Wii U" }, { ".wux", "Wii U" }, { ".wud", "Wii U" }, { ".3ds", "Nintendo 3DS" }, { ".cci", "Nintendo 3DS" },
            { ".nds", "Nintendo DS" }, { ".gba", "Game Boy Advance" }, { ".gbc", "Game Boy Color" }, { ".gb", "Game Boy" },
            { ".nes", "NES" }, { ".sfc", "Super Nintendo" }, { ".smc", "Super Nintendo" }, { ".n64", "Nintendo 64" }, { ".z64", "Nintendo 64" },
            { ".v64", "Nintendo 64" }, { ".gen", "Mega Drive" }, { ".sms", "Master System" }, { ".gg", "Game Gear" }, { ".gdi", "Dreamcast" },
            { ".cdi", "Dreamcast" }, { ".chd", "?folder" }, { ".iso", "?disc" }, { ".cso", "?disc" }, { ".bin", "?disc" }, { ".img", "?disc" }, { ".cue", "?cue" }
        };

        static readonly HashSet<string> SkipFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Windows", "Windows.old", "$Recycle.Bin", "System Volume Information", "Recovery", "PerfLogs", "ProgramData", "WindowsApps", "node_modules",
            "steamapps", "SteamLibrary", "XboxGames", "Epic Games", "dev_hdd0", "dev_flash", "Microsoft", "Common Files", "NVIDIA Corporation",
            "Temp", "Packages", "updates", "update", "dlc", "bios", "cache", "shaders", "textures", ".git", "Playnite", "Mozilla Firefox"
        };

        static void EmulatorsAndRoms(ScanResult r, Settings settings)
        {
            Dictionary<string, EmulatorDef> byExe = new Dictionary<string, EmulatorDef>(StringComparer.OrdinalIgnoreCase);
            List<EmulatorDef> defs = GVault.Emulators.Definitions();
            foreach (EmulatorDef d in defs)
                foreach (string e in d.Exes) if (!byExe.ContainsKey(e)) byExe[e] = d;

            List<string> exes = new List<string>(), roms = new List<string>(), others = new List<string>();
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in Roots()) Walk(root, 5, byExe, exes, roms, others, visited);
            // Folders the user picked are searched deeper, and the skip list does not apply to the folder itself.
            foreach (string root in settings.ExtraFolders.Where(Directory.Exists)) Walk(root, 8, byExe, exes, roms, others, visited);
            // The ones the user showed us, wherever they are.
            foreach (string f in settings.EmulatorFiles.Where(File.Exists)) (byExe.ContainsKey(Path.GetFileName(f)) ? exes : others).Insert(0, f);

            foreach (EmulatorDef d in defs)
            {
                string exe = exes.Where(x => byExe[Path.GetFileName(x)] == d)
                    .OrderBy(x => Array.FindIndex(d.Exes, n => string.Equals(n, Path.GetFileName(x), StringComparison.OrdinalIgnoreCase)))
                    .ThenByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (exe != null) r.Emulators.Add(new Emulator { Def = d, Exe = exe });
            }
            Strangers(r, settings, others);

            foreach (Emulator e in r.Emulators)
            {
                r.Games.Add(GVault.Emulators.Entry(e));
                if (e.Def.Id == "rpcs3") InstalledPs3(r, e.Folder);
            }

            // A .cue describes .bin files, so those must not be listed a second time.
            HashSet<string> covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string cue in roms.Where(f => f.EndsWith(".cue", StringComparison.OrdinalIgnoreCase)))
            {
                List<string> bins = CueFiles(cue);
                if (bins.Count == 0) continue;
                DiscInfo d = DiscImage.Probe(bins[0], false);
                if (d == null) continue;
                foreach (string b in bins) covered.Add(b);
                // PCSX2 opens the .bin itself; the others want the .cue.
                AddRom(r, d.Platform == "PlayStation 2" ? bins[0] : cue, d.Platform, d);
            }

            foreach (string f in roms)
            {
                string kind = Extensions[Path.GetExtension(f)];
                if (kind == "?cue" || covered.Contains(f)) continue;
                if (kind == "?disc")
                {
                    DiscInfo d = DiscImage.Probe(f, false);
                    if (d != null) AddRom(r, f, d.Platform, d);
                }
                else if (kind == "?dolphin") AddRom(r, f, "GameCube", null);
                else if (kind == "?folder")
                {
                    string p = PlatformFromFolder(f);
                    if (p != null) AddRom(r, f, p, null);
                }
                else if (kind == "Nintendo Switch")
                {
                    // Title ids of base games end in 000; the rest are updates and DLC.
                    Match id = Regex.Match(Path.GetFileName(f), @"\[(01[0-9A-Fa-f]{14})\]");
                    if (id.Success && !id.Groups[1].Value.EndsWith("000")) continue;
                    AddRom(r, f, kind, id.Success ? new DiscInfo { Serial = id.Groups[1].Value.ToUpperInvariant() } : null);
                }
                else AddRom(r, f, kind, null);
            }
        }

        /// <summary>
        /// New emulators come out all the time, under names no list has. So the larger programs are asked what they are. Reading that takes
        /// a while the first time, and is remembered; what does not fit into a few seconds is asked at the next scan.
        /// </summary>
        static void Strangers(ScanResult r, Settings settings, List<string> others)
        {
            Stopwatch w = Stopwatch.StartNew();
            int asked = 0, left = 0;
            foreach (string f in others.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!GVault.Emulators.MayBe(f)) continue;
                bool mine = settings.EmulatorFiles.Contains(f, StringComparer.OrdinalIgnoreCase);
                if (!mine && !GVault.Emulators.Asked(f)) { if (w.Elapsed.TotalSeconds > 8) { left++; continue; } asked++; }
                EmulatorDef d = GVault.Emulators.Detect(f);
                if (d != null && !r.Emulators.Any(e => e.Def.Id == d.Id)) r.Emulators.Add(new Emulator { Def = d, Exe = f });
            }
            if (asked > 0) { GVault.Emulators.KeepAnswers(); Log.Write("Programs asked what they are: " + asked + ", for the next scan: " + left + ", " + w.ElapsedMilliseconds + " ms"); }
        }

        /// <summary>Installed programs and their data: known emulators are found there too, but nobody is asked.</summary>
        static bool Crowded(string dir) { return Regex.IsMatch(dir, @"\\(Program Files( \(x86\))?|AppData)(\\|$)", RegexOptions.IgnoreCase); }

        static void AddRom(ScanResult r, string file, string platform, DiscInfo d)
        {
            Game g = new Game();
            g.Id = "rom_" + StableHash(file);
            g.Title = Titles.FromFileName(Path.GetFileNameWithoutExtension(file));
            g.Platform = platform;
            g.Launch = "rom";
            g.Target = file;
            if (d != null)
            {
                g.Serial = d.Serial;
                // Names like "BLES00760.iso" say nothing, so use the title stored on the disc.
                if (!string.IsNullOrEmpty(d.Title) && Regex.IsMatch(g.Title, @"^[A-Z]{4}[ -]?\d{5}|^(game|disc|image)\b", RegexOptions.IgnoreCase)) g.Title = d.Title;
            }
            r.Games.Add(g);
        }

        static void InstalledPs3(ScanResult r, string folder)
        {
            string root = Path.Combine(folder, @"dev_hdd0\game");
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root))
            {
                string boot = Path.Combine(dir, @"USRDIR\EBOOT.BIN"), sfo = Path.Combine(dir, "PARAM.SFO");
                if (!File.Exists(boot) || !File.Exists(sfo)) continue;
                Dictionary<string, string> v = Sfo.Parse(File.ReadAllBytes(sfo));
                string title, category;
                v.TryGetValue("CATEGORY", out category);
                if (!v.TryGetValue("TITLE", out title) || category == "GD") continue; // GD = update data for a disc game
                Game g = new Game { Id = "ps3_" + Path.GetFileName(dir), Title = title, Platform = "PlayStation 3", Launch = "rom", Target = boot, Serial = Path.GetFileName(dir) };
                string pic = Path.Combine(dir, "PIC1.PNG"), icon = Path.Combine(dir, "ICON0.PNG");
                if (File.Exists(pic)) g.Hero = pic;
                if (File.Exists(icon)) g.Cover = icon;
                r.Games.Add(g);
            }
        }

        static IEnumerable<string> Roots()
        {
            string system = Path.GetPathRoot(Environment.SystemDirectory);
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                bool ok;
                try { ok = d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable); } catch { ok = false; }
                if (!ok) continue;
                if (!string.Equals(d.Name, system, StringComparison.OrdinalIgnoreCase)) { yield return d.Name; continue; }
                yield return d.Name;
                yield return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                yield return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            }
        }

        static void Walk(string dir, int depth, Dictionary<string, EmulatorDef> byExe, List<string> exes, List<string> roms, List<string> others, HashSet<string> visited)
        {
            if (!visited.Add(dir.TrimEnd('\\'))) return;
            try
            {
                bool crowded = Crowded(dir);
                foreach (string f in Directory.EnumerateFiles(dir))
                {
                    string ext = Path.GetExtension(f);
                    if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        if (byExe.ContainsKey(Path.GetFileName(f))) exes.Add(f); else if (!crowded) others.Add(f);
                    }
                    else if (Extensions.ContainsKey(ext) && BigEnough(f, ext)) roms.Add(f);
                }
                if (depth <= 0) return;
                foreach (string d in Directory.EnumerateDirectories(dir))
                {
                    if (SkipFolders.Contains(Path.GetFileName(d))) continue;
                    if ((File.GetAttributes(d) & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0) continue;
                    Walk(d, depth - 1, byExe, exes, roms, others, visited);
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        /// <summary>Many programs ship small .bin/.img files that are not games.</summary>
        static bool BigEnough(string file, string ext)
        {
            string e = ext.ToLowerInvariant();
            if (e == ".cue" || e == ".gdi") return true;
            long size = new FileInfo(file).Length;
            string kind = Extensions[e];
            if (kind == "?disc") return size > 20000000;
            return size > (kind == "Nintendo Switch" ? 5000000 : 16000);
        }

        static List<string> CueFiles(string cue)
        {
            List<string> r = new List<string>();
            foreach (Match m in Regex.Matches(File.ReadAllText(cue), "^\\s*FILE\\s+\"?(.+?)\"?\\s+\\w+\\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            {
                try
                {
                    string f = Path.Combine(Path.GetDirectoryName(cue), m.Groups[1].Value);
                    if (File.Exists(f)) r.Add(f);
                }
                catch (ArgumentException) { }
            }
            return r;
        }

        /// <summary>CHD contents are compressed in a way we do not read, so the folder name decides.</summary>
        static string PlatformFromFolder(string file)
        {
            string p = Path.GetDirectoryName(file).ToLowerInvariant();
            if (Regex.IsMatch(p, @"ps ?2|playstation ?2|gamesx2")) return "PlayStation 2";
            if (Regex.IsMatch(p, @"psp")) return "PSP";
            if (Regex.IsMatch(p, @"dreamcast|\bdc\b")) return "Dreamcast";
            if (Regex.IsMatch(p, @"saturn")) return "Saturn";
            if (Regex.IsMatch(p, @"ps ?1|psx|playstation")) return "PlayStation";
            return null;
        }

        static string StableHash(string s)
        {
            using (System.Security.Cryptography.MD5 m = System.Security.Cryptography.MD5.Create())
                return BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant()))).Replace("-", "").Substring(0, 16);
        }
    }
}
