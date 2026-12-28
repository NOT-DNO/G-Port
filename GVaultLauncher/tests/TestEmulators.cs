using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--launch emulators": emulators that no list has, and those that were added by hand. Nothing is started.</summary>
    static partial class SelfTest
    {
        static int RunEmulators(LibraryStore store, string launch)
        {
            string real = Environment.GetEnvironmentVariable("GPORT_TEST_EMULATOR"); // a real emulator that no list has: lichii.exe
            if (real == null || !File.Exists(real)) { Check("GPORT_TEST_EMULATOR names an emulator to test with", false); return Finish(); }
            store.Load();
            store.Settings.Language = launch.EndsWith("Arabic") ? "Arabic" : "English";
            store.Settings.Theme = "Classic";
            store.Settings.SetUp = true;
            store.Settings.EmulatorFiles.Clear();
            Lang.Use(store.Settings.Language);
            string dir = Path.Combine(Paths.Data, "emus"), odd = Path.Combine(dir, "mystery.exe");
            Directory.CreateDirectory(dir);
            File.Copy(real, odd, true);
            EmulatorDef e = Emulators.Detect(odd);
            Check("an unknown one is an emulator by what it says: " + (e == null ? "no" : e.Name), e != null && e.Platforms.Length == 0);
            File.WriteAllText(Path.Combine(dir, "eden-cli.exe"), "");
            File.SetLastWriteTimeUtc(odd, DateTime.UtcNow);
            e = Emulators.Detect(odd);
            Check("and for the Switch, by what lies beside it", e != null && e.Platforms.SequenceEqual(new[] { "Nintendo Switch" }) && e.Args.Contains("-g"));
            Check("its helpers are none", !Emulators.MayBe(Path.Combine(Path.GetDirectoryName(real), "lichii-updater.exe")) && !Emulators.MayBe(Path.Combine(Path.GetDirectoryName(real), "eden-cli.exe")));
            Check("this program is none", Emulators.Recognise(System.Reflection.Assembly.GetExecutingAssembly().Location) == null);
            Check("Windows' own are none", Emulators.Recognise(Path.Combine(Environment.SystemDirectory, "notepad.exe")) == null);

            // As the user has it: added by hand, before this version.
            store.Games.RemoveAll(g => string.Equals(g.Target, real, StringComparison.OrdinalIgnoreCase));
            store.Games.Add(new Game { Id = "user_f4c696a0b5fa", Title = "lichii", Platform = "PC", Source = Scanner.Manual, IsApp = true, Launch = "exe", Target = real, InstallDir = Path.GetDirectoryName(real), Installed = true, Favorite = true, PlaySeconds = 77, Added = Clock.Now });
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            ScanResult r = Scanner.Run(store.Settings, null);
            report.AppendLine("note  first scan " + w.ElapsedMilliseconds + " ms");
            foreach (Emulator x in r.Emulators) report.AppendLine("note  " + x.Def.Name + " [" + string.Join(", ", x.Def.Platforms) + "] " + x.Exe);
            Check("the scan finds it", r.Emulators.Any(x => x.Def.Id == "lichii" && string.Equals(x.Exe, real, StringComparison.OrdinalIgnoreCase)));
            store.Merge(r);
            Func<List<Game>> mine = () => store.Games.Where(g => string.Equals(g.Target, real, StringComparison.OrdinalIgnoreCase)).ToList();
            Check("the entry added by hand is it now, once, with its time and its star", mine().Count == 1 && mine()[0].Id == "emu_lichii" && mine()[0].Favorite && mine()[0].PlaySeconds == 77 && mine()[0].Platform == "Emulator" && mine()[0].IsApp);
            int count = store.Games.Count;
            w.Restart();
            r = Scanner.Run(store.Settings, null);
            report.AppendLine("note  second scan " + w.ElapsedMilliseconds + " ms");
            store.Merge(r);
            Check("a second scan changes nothing", store.Games.Count == count && mine().Count == 1 && mine()[0].PlaySeconds == 77);
            Emulators.Found = r.Emulators;
            Game sw = new Game { Id = "rom_x", Title = "x", Platform = "Nintendo Switch", Launch = "rom", Target = @"C:\a b.nsp" };
            Emulator plays = Emulators.For("Nintendo Switch").FirstOrDefault(x => x.Def.Id == "lichii");
            Check("it can open Switch games: " + (plays == null ? "no" : Emulators.BuildArgs(plays, sw)), plays != null && Emulators.BuildArgs(plays, sw) == "-f -g \"C:\\a b.nsp\"");

            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, x) => { Check("no UI exception: " + x.Exception, false); x.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            Emulators.Found = Emulators.Found.Where(x => x.Def.Id != "lichii").ToList();
            Func<SettingsScreen> page = () => (SettingsScreen)shell.Front;
            Func<string, bool> has = name => page().Every.First(p => p.Key == "Emulators").Value.Any(x => x.Name == name);
            shell.Loaded += delegate
            {
                shell.Send(Nav.Accept);
                InTurn(0,
                    1500, (Action)(() => { shell.Push(new SettingsScreen(shell, "Emulators", 0)); Check("before: not in the list, and one can be added", !has("Lichii") && has(Lang.T("Add an emulator"))); }),
                    500, (Action)(() => shell.Enroll(Emulators.Recognise(real), real)),
                    700, (Action)(() => { Check("added: in the list at once", has("Lichii")); Check("remembered for the next scan", shell.Settings.EmulatorFiles.Contains(real) && mine().Count == 1); Screen("e-1-list"); }),
                    100, (Action)(() => { EmulatorDef t = Emulators.Teach(odd, "PlayStation 2"); Game g = shell.Enroll(t, odd); Check("told by hand what it plays", Emulators.Recognise(odd).Platforms[0] == "PlayStation 2" && Emulators.For("PlayStation 2").Any(x => x.Exe == odd) && g.Platform == "Emulator"); }),
                    700, (Action)(() => { Screen("e-2-list"); shell.Go("Apps"); }),
                    1500, (Action)(() => { Screen("e-3-apps"); shell.Close(); }));
            };
            app.Run(shell);
            Check("every text was translated: " + string.Join(" | ", Lang.Missing), !launch.EndsWith("Arabic") || Lang.Missing.Count == 0);
            File.Delete(odd);
            return Finish();
        }
    }
}