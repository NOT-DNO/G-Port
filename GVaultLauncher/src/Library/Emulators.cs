using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace GVault
{
    public class EmulatorDef
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string[] Exes { get; set; }       // file names, best first
        public string[] Platforms { get; set; }
        public string Args { get; set; }         // {rom} = game path, {core} = RetroArch core
    }

    public class Emulator
    {
        public EmulatorDef Def;
        public string Exe;
        public string Folder { get { return Path.GetDirectoryName(Exe); } }
    }

    public static class Emulators
    {
        static EmulatorDef Def(string id, string name, string exes, string platforms, string args)
        {
            return new EmulatorDef { Id = id, Name = name, Exes = exes.Split('|'), Platforms = platforms.Split('|'), Args = args };
        }

        // Order matters: the first installed emulator that supports a platform is the default for it.
        static readonly List<EmulatorDef> BuiltIn = new List<EmulatorDef>
        {
            Def("pcsx2", "PCSX2", "pcsx2-qt.exe|pcsx2-qtx64.exe|pcsx2-qtx64-avx2.exe", "PlayStation 2", "-batch -fullscreen -- \"{rom}\""),
            Def("rpcs3", "RPCS3", "rpcs3.exe", "PlayStation 3", "--no-gui --fullscreen \"{rom}\""),
            Def("ppsspp", "PPSSPP", "PPSSPPWindows64.exe|PPSSPPWindows.exe", "PSP", "--fullscreen --escape-exit \"{rom}\""),
            Def("duckstation", "DuckStation", "duckstation-qt-x64-ReleaseLTCG.exe|duckstation-qt.exe", "PlayStation", "-batch -fullscreen -- \"{rom}\""),
            Def("eden", "Eden", "eden.exe", "Nintendo Switch", "-f -g \"{rom}\""),
            Def("lichii", "Lichii", "lichii.exe", "Nintendo Switch", "-f -g \"{rom}\""),
            Def("citron", "Citron", "citron.exe", "Nintendo Switch", "-f -g \"{rom}\""),
            Def("sudachi", "Sudachi", "sudachi.exe", "Nintendo Switch", "-f -g \"{rom}\""),
            Def("suyu", "suyu", "suyu.exe", "Nintendo Switch", "-f -g \"{rom}\""),
            Def("yuzu", "yuzu", "yuzu.exe", "Nintendo Switch", "-f -g \"{rom}\""),
            Def("ryujinx", "Ryujinx", "Ryujinx.exe", "Nintendo Switch", "--fullscreen \"{rom}\""),
            Def("dolphin", "Dolphin", "Dolphin.exe", "GameCube|Wii", "-b -e \"{rom}\""),
            Def("cemu", "Cemu", "Cemu.exe", "Wii U", "-f -g \"{rom}\""),
            Def("azahar", "Azahar", "azahar.exe", "Nintendo 3DS", "-f \"{rom}\""),
            Def("citra", "Citra", "citra-qt.exe|lime3ds.exe", "Nintendo 3DS", "-f \"{rom}\""),
            Def("melonds", "melonDS", "melonDS.exe", "Nintendo DS", "-f \"{rom}\""),
            Def("mgba", "mGBA", "mGBA.exe", "Game Boy Advance|Game Boy|Game Boy Color", "-f \"{rom}\""),
            Def("xemu", "xemu", "xemu.exe", "Xbox", "-full-screen -dvd_path \"{rom}\""),
            Def("xenia", "Xenia", "xenia_canary.exe|xenia.exe", "Xbox 360", "--fullscreen \"{rom}\""),
            Def("vita3k", "Vita3K", "Vita3K.exe", "PS Vita", "\"{rom}\""),
            Def("shadps4", "shadPS4", "shadPS4.exe|shadps4-qt.exe", "PlayStation 4", "\"{rom}\""),
            Def("project64", "Project64", "Project64.exe", "Nintendo 64", "\"{rom}\""),
            Def("mesen", "Mesen", "Mesen.exe", "NES", "\"{rom}\""),
            Def("flycast", "Flycast", "flycast.exe", "Dreamcast", "\"{rom}\""),
            Def("snes9x", "Snes9x", "snes9x-x64.exe|snes9x.exe", "Super Nintendo", "-fullscreen \"{rom}\""),
            Def("retroarch", "RetroArch", "retroarch.exe", string.Join("|", Cores.Keys), "-L \"{core}\" -f \"{rom}\"")
        };

        static Dictionary<string, string[]> cores;
        static Dictionary<string, string[]> Cores
        {
            get
            {
                if (cores == null)
                {
                    cores = new Dictionary<string, string[]>
                    {
                        { "NES", new[] { "mesen", "nestopia", "fceumm" } },
                        { "Super Nintendo", new[] { "snes9x", "bsnes" } },
                        { "Nintendo 64", new[] { "mupen64plus_next", "parallel_n64" } },
                        { "Game Boy Advance", new[] { "mgba", "vbam" } },
                        { "Game Boy", new[] { "gambatte", "mgba" } },
                        { "Game Boy Color", new[] { "gambatte", "mgba" } },
                        { "Nintendo DS", new[] { "melondsds", "melonds", "desmume" } },
                        { "Mega Drive", new[] { "genesis_plus_gx", "picodrive" } },
                        { "Master System", new[] { "genesis_plus_gx" } },
                        { "Game Gear", new[] { "genesis_plus_gx" } },
                        { "Saturn", new[] { "mednafen_saturn", "kronos" } },
                        { "Dreamcast", new[] { "flycast" } },
                        { "PlayStation", new[] { "mednafen_psx_hw", "swanstation", "pcsx_rearmed" } },
                        { "PSP", new[] { "ppsspp" } }
                    };
                }
                return cores;
            }
        }

        public static List<Emulator> Found = new List<Emulator>();

        /// <summary>data\emulators.json can add emulators or replace a built-in with the same Id.</summary>
        public static List<EmulatorDef> Definitions()
        {
            List<EmulatorDef> all = new List<EmulatorDef>();
            List<EmulatorDef> custom = Json.LoadFile<List<EmulatorDef>>(Paths.CustomEmulators);
            if (custom != null)
                all.AddRange(custom.Where(c => c.Id != null && c.Exes != null && c.Platforms != null && c.Args != null));
            all.AddRange(BuiltIn.Where(b => !all.Any(c => c.Id == b.Id)));
            return all;
        }

        // ---- Emulators that are not in the list ----

        /// <summary>What an emulator can be for, to choose from when its file does not say.</summary>
        public static IEnumerable<string> Consoles { get { return BuiltIn.SelectMany(d => d.Platforms).Distinct(); } }

        /// <summary>The emulator this library entry stands for, or null.</summary>
        public static EmulatorDef Of(Game app)
        {
            if (app == null || app.Id == null || !app.Id.StartsWith("emu_")) return null;
            Emulator e = Found.FirstOrDefault(x => "emu_" + x.Def.Id == app.Id);
            return e != null ? e.Def : Definitions().FirstOrDefault(d => "emu_" + d.Id == app.Id);
        }

        /// <summary>One of the list, by the name of its file.</summary>
        public static EmulatorDef Named(string exe) { return Definitions().FirstOrDefault(d => d.Exes.Contains(Path.GetFileName(exe), StringComparer.OrdinalIgnoreCase)); }

        /// <summary>Which emulator this program is, or null if it is none that can be told.</summary>
        public static EmulatorDef Recognise(string exe) { return Named(exe) ?? Detect(exe); }

        static readonly Regex Helper = new Regex(@"unins|setup|install|updat|crash|report|redist|helper|benchmark|(-|_)(cli|cmd|room|tool)\b", RegexOptions.IgnoreCase);

        /// <summary>Worth reading what it says about itself: that takes a moment for each program, so not every one is asked.</summary>
        public static bool MayBe(string exe)
        {
            if (Helper.IsMatch(Path.GetFileNameWithoutExtension(exe))) return false;
            try { return new FileInfo(exe).Length > 3000000; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }

        static readonly string[] Machines =
        {
            @"switch|\bnx2?\b", "Nintendo Switch", @"ps ?2\b|playstation ?2", "PlayStation 2", @"ps ?3\b|playstation ?3", "PlayStation 3", @"ps ?4\b|playstation ?4", "PlayStation 4", @"\bpsp\b", "PSP", @"vita", "PS Vita",
            @"ps ?1\b|\bpsx\b|playstation", "PlayStation", @"\b3ds\b", "Nintendo 3DS", @"\bn?ds\b", "Nintendo DS", @"wii ?u", "Wii U", @"wii", "Wii", @"gamecube", "GameCube", @"\bn64\b|nintendo 64", "Nintendo 64",
            @"\bgba\b|game ?boy advance", "Game Boy Advance", @"game ?boy", "Game Boy", @"xbox ?360", "Xbox 360", @"xbox", "Xbox", @"dreamcast", "Dreamcast", @"saturn", "Saturn", @"\bsnes\b|super nintendo|super famicom", "Super Nintendo", @"\bnes\b|famicom", "NES", @"genesis|mega ?drive", "Mega Drive"
        };
        /// <summary>Beside the many children of one Switch emulator lies its small twin for the command line. All of them start a game the same way.</summary>
        static readonly string[] Twins = { "eden-cli.exe", "yuzu-cmd.exe", "citron-cmd.exe", "suyu-cmd.exe", "sudachi-cmd.exe", "torzu-cmd.exe" };

        static readonly object told = new object();
        static Dictionary<string, EmulatorDef> answers;
        static string Answers { get { return Path.Combine(Paths.Cache, "programs.json"); } }
        static bool news;

        /// <summary>Whether it was asked before, and has not changed since.</summary>
        public static bool Asked(string exe) { lock (told) { Recall(); return answers.ContainsKey(Mark(exe)); } }

        static string Mark(string exe) { FileInfo f = new FileInfo(exe); return exe.ToLowerInvariant() + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks; }
        static void Recall() { if (answers == null) answers = Json.LoadFile<Dictionary<string, EmulatorDef>>(Answers) ?? new Dictionary<string, EmulatorDef>(); }

        /// <summary>Reads what a program says about itself: "... Emulator", and for which console. The answer is kept, so each is read once.</summary>
        public static EmulatorDef Detect(string exe)
        {
            try
            {
                string mark = Mark(exe);
                lock (told)
                {
                    Recall();
                    EmulatorDef known;
                    if (answers.TryGetValue(mark, out known)) return known == null || known.Id == null ? null : known;
                }
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(exe);
                string dir = Path.GetDirectoryName(exe), says = v.ProductName + " | " + v.FileDescription + " | " + v.CompanyName;
                bool twin = Twins.Any(t => File.Exists(Path.Combine(dir, t)));
                EmulatorDef d = null;
                if ((twin || Regex.IsMatch(says, @"emulat(or|ion)", RegexOptions.IgnoreCase)) && !Regex.IsMatch(says, @"android|terminal|console host|bluestacks|qemu", RegexOptions.IgnoreCase))
                {
                    string name = string.IsNullOrWhiteSpace(v.ProductName) ? Titles.FromFileName(Path.GetFileNameWithoutExtension(exe)) : v.ProductName.Trim(), all = says + " | " + Path.GetFileName(dir), console = twin ? Machines[1] : null;
                    for (int i = 0; i < Machines.Length && console == null; i += 2) if (Regex.IsMatch(all, Machines[i], RegexOptions.IgnoreCase)) console = Machines[i + 1];
                    d = Make(exe, name, console, twin ? "-f -g \"{rom}\"" : null);
                }
                lock (told) { answers[mark] = d ?? new EmulatorDef(); news = true; }
                return d;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static void KeepAnswers()
        {
            lock (told)
            {
                if (!news) return;
                news = false;
                try { Directory.CreateDirectory(Paths.Cache); File.WriteAllText(Answers, Json.New().Serialize(answers)); }
                catch (IOException e) { Log.Error("Keeping what programs are", e); }
            }
        }

        static EmulatorDef Make(string exe, string name, string console, string args)
        {
            return new EmulatorDef { Id = "x_" + Titles.Safe(Path.GetFileNameWithoutExtension(exe).ToLowerInvariant()), Name = name, Exes = new[] { Path.GetFileName(exe) }, Platforms = console == null ? new string[0] : new[] { console }, Args = args ?? "\"{rom}\"" };
        }

        /// <summary>The user says what it is. That is kept in data\emulators.json, and goes before everything else.</summary>
        public static EmulatorDef Teach(string exe, string console)
        {
            EmulatorDef d = Recognise(exe) ?? Make(exe, Titles.FromFileName(Path.GetFileNameWithoutExtension(exe)), console, null);
            d = new EmulatorDef { Id = d.Id, Name = d.Name, Exes = d.Exes, Platforms = new[] { console }, Args = d.Args };
            List<EmulatorDef> own = Json.LoadFile<List<EmulatorDef>>(Paths.CustomEmulators) ?? new List<EmulatorDef>();
            own.RemoveAll(x => x.Id == d.Id);
            own.Add(d);
            File.WriteAllText(Paths.CustomEmulators, Json.New().Serialize(own));
            return d;
        }

        /// <summary>One that G-Port knows by itself, so nobody need say what it plays.</summary>
        public static bool Sure(EmulatorDef d) { return BuiltIn.Any(b => b.Id == d.Id); }

        /// <summary>As it stands in the library.</summary>
        public static Game Entry(Emulator e)
        {
            return new Game { Id = "emu_" + e.Def.Id, Title = e.Def.Name, Platform = "Emulator", Source = Scanner.Emulated, IsApp = true, Launch = "exe", Target = e.Exe, InstallDir = e.Folder };
        }

        public static IEnumerable<Emulator> For(string platform)
        {
            return Found.Where(e => e.Def.Platforms.Contains(platform) && (e.Def.Id != "retroarch" || Core(e, platform) != null));
        }

        public static Emulator Choose(Game g)
        {
            List<Emulator> l = For(g.Platform).ToList();
            return l.FirstOrDefault(e => e.Def.Id == g.EmulatorId) ?? l.FirstOrDefault();
        }

        static string Core(Emulator e, string platform)
        {
            string[] names;
            if (!Cores.TryGetValue(platform, out names)) return null;
            return names.Select(n => Path.Combine(e.Folder, "cores", n + "_libretro.dll")).FirstOrDefault(File.Exists);
        }

        public static string BuildArgs(Emulator e, Game g)
        {
            string a = e.Def.Args.Replace("{rom}", g.Target);
            return a.Replace("{core}", Core(e, g.Platform) ?? "");
        }
    }
}
