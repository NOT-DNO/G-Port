using System;
using System.IO;

namespace GVault
{
    /// <summary>
    /// The menu music: every theme has a song of its own. Near its end it blends into its beginning, and with another theme into that theme's song.
    /// The songs are in the folder "music" beside the program.
    /// </summary>
    sealed class ThemeSongs
    {
        /// <summary>Theme, song, seconds. All are equally loud, -20 LUFS.</summary>
        static readonly string[,] Songs =
        {
            { "Classic", "Home Screen", "80.0" }, { "Shizuka Night", "Lantern Road", "128.0" },
            { "Horizon", "First Light", "102.9" }, { "Sky", "Above the Clouds", "90.0" },
            { "Tiles", "Glass Window", "91.4" }, { "Still water", "Silver Wave", "96.0" }
        };

        /// <summary>Seconds: a blend into its own beginning, one into another theme's song, and how long before its end a song is gone.</summary>
        internal const double Slow = 7, Quick = 3, Tail = 1;

        static readonly string Folder = Path.Combine(Paths.Root, "music");
        static string FileOf(int i) { return Path.Combine(Folder, Songs[i, 1] + ".m4a"); }

        static double SecondsOf(int i) { return double.Parse(Songs[i, 2], System.Globalization.CultureInfo.InvariantCulture); }

        volatile int wanted = -1; // the theme's row, -1: none yet
        int which, nextWhich;
        Song song, next;
        double blend, x, calm;
        int asked = -1;
        bool blending;

        /// <summary>One of them can not be played: the music is generated instead.</summary>
        public volatile bool Dead;
        /// <summary>For tests.</summary>
        internal string Now { get { return song == null ? null : Songs[which, 1]; } }
        internal double At { get { return song == null ? 0 : song.Position; } }
        internal bool Blending { get { return blending; } }

        public ThemeSongs() { for (int i = 0; i < Songs.GetLength(0); i++) if (!File.Exists(FileOf(i))) Dead = true; }

        /// <summary>The song of this theme. Asked for again it simply goes on.</summary>
        public void Use(string theme)
        {
            int to = 0;
            for (int i = 0; i < Songs.GetLength(0); i++) if (Songs[i, 0] == theme) to = i;
            wanted = to;
        }

        static Song Open(int i, bool paused) { return new Song(FileOf(i), 0, paused, 1); }

        /// <summary>Nobody hears it: it waits where it is, or at the beginning of the song that is wanted now.</summary>
        public void Rest()
        {
            if (wanted < 0 || Dead) return;
            if (next != null) { if (blending || nextWhich == wanted) Over(); else { next.Close(); next = null; } }
            if (song != null && which != wanted) { song.Paused = true; song.Close(); song = null; }
            Begin();
        }

        void Begin()
        {
            if (song != null) { Failed(song); return; }
            which = wanted;
            song = Open(which, false);
            song.Volume = 1;
        }

        bool Failed(Song s)
        {
            if (!s.Failed) return false;
            if (!Dead) Log.Error("Playing the menu music", s.Why);
            return Dead = true;
        }

        void Over()
        {
            song.Paused = true;
            song.Close();
            song = next;
            which = nextWhich;
            next = null;
            blending = false;
            song.Paused = false;
            song.Volume = 1;
        }

        /// <summary>The next moment of it. Only the thread of the sound calls this.</summary>
        public void Mix(float[] o, int frames)
        {
            if (wanted < 0 || Dead) return;
            Begin();
            if (next != null && Failed(next)) return;
            int want = wanted;
            calm = want == asked ? calm + frames / (double)SongFile.Rate : 0; // someone who goes through the themes hears none of the songs on the way
            asked = want;
            double at = song.Position, leave = SecondsOf(which) - Tail - Slow;
            if (!blending)
            {
                if (next != null && nextWhich != want) { next.Close(); next = null; } // another theme again, before it was heard
                if (next == null && (want != which || at > leave - 3)) { nextWhich = want; next = Open(want, true); }
                if (next != null && next.Ready && (want != which ? calm > 0.4 : at >= leave)) { blending = true; x = 0; blend = want != which ? Quick : Slow; next.Paused = false; }
            }
            if (blending)
            {
                x = Math.Min(1, x + frames / (SongFile.Rate * blend));
                double way = x * x * (3 - 2 * x) * Math.PI / 2; // together they stay equally loud
                song.Volume = (float)Math.Cos(way);
                next.Volume = (float)Math.Sin(way);
                next.Mix(o, frames);
            }
            song.Mix(o, frames);
            if (blending && x >= 1) Over();
        }

        public void Close() { foreach (Song s in new[] { song, next }) if (s != null) { s.Paused = true; s.Close(); } }
    }
}