using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GVault
{
    /// <summary>"--selftest folder --launch move": data from beside the program arrives whole in its new place.</summary>
    static partial class SelfTest
    {
        static int RunMove()
        {
            string a = Path.Combine(dir, "Sam's \u0623\u0644\u0639\u0627\u0628 & more", "data"), b = Path.Combine(dir, "new $1", "G-Port", "data");
            if (Directory.Exists(b)) Directory.Delete(b, true);
            Directory.CreateDirectory(Path.Combine(a, "art"));
            Directory.CreateDirectory(Path.Combine(a, "music", "deep"));
            File.WriteAllText(Path.Combine(a, "art", "x.jpg"), "picture");
            File.WriteAllText(Path.Combine(a, "music", "deep", "song.mp3"), "song");
            File.WriteAllText(Path.Combine(a, "log.txt"), "log");
            Json.SaveFile(Path.Combine(a, "library.json"), new List<Game> { new Game { Id = "1", Title = "One", Cover = Path.Combine(a.ToUpperInvariant(), "art", "x.jpg"), Target = "D:\\Games\\one.iso", PlaySeconds = 77 } });
            Json.SaveFile(Path.Combine(a, "settings.json"), new Settings { PlayerName = "Sam", Avatar = Path.Combine(a, "avatar.png") });

            // First a copy that fails half-way: a file in use
            bool failed = false;
            using (new FileStream(Path.Combine(a, "music", "deep", "song.mp3"), FileMode.Open, FileAccess.Read, FileShare.None))
                try { Paths.BringOver(a, b); } catch (IOException) { failed = true; }
            Check("a file in use stops it, and nothing old is lost", failed && File.Exists(Path.Combine(a, "library.json")) && File.Exists(Path.Combine(a, "art", "x.jpg")) && !File.Exists(Path.Combine(b, "library.json")));

            Check("the next try brings it over", Paths.BringOver(a, b));
            List<Game> g = Json.LoadFile<List<Game>>(Path.Combine(b, "library.json"));
            Settings s = Json.LoadFile<Settings>(Path.Combine(b, "settings.json"));
            Check("the library and playtime are there", g != null && g.Count == 1 && g[0].PlaySeconds == 77 && g[0].Target == "D:\\Games\\one.iso");
            Check("its pictures are found: " + g[0].Cover, g[0].CoverPath == Path.Combine(b, "art", "x.jpg"));
            Check("settings too", s != null && s.PlayerName == "Sam" && s.Avatar == Path.Combine(b, "avatar.png"));
            Check("and every other file", File.ReadAllText(Path.Combine(b, "music", "deep", "song.mp3")) == "song" && File.Exists(Path.Combine(b, "log.txt")));
            Check("the old folder is gone", !Directory.Exists(a));

            Directory.CreateDirectory(a);
            File.WriteAllText(Path.Combine(a, "library.json"), "[]");
            Check("newer data is never replaced", !Paths.BringOver(a, b) && File.Exists(Path.Combine(a, "library.json")) && new FileInfo(Path.Combine(b, "library.json")).Length > 10);
            Check("the same folder is left alone", !Paths.BringOver(b, b) && File.Exists(Path.Combine(b, "library.json")));
            return Finish();
        }
    }
}