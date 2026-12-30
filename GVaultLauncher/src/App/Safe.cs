using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace GVault
{
    /// <summary>
    /// The files that can't be made again: library, settings and play history. A good copy of each is kept for every day it was used, in
    /// data\backups. A damaged one is never written over: it goes to data\damaged, and the newest good copy takes its place.
    /// </summary>
    public static class Safe
    {
        const int Days = 7;
        public enum Was { Fine, Older, Lost }

        static string Backups { get { return Path.Combine(Paths.Data, "backups"); } }
        static string Damaged { get { return Path.Combine(Paths.Data, "damaged"); } }

        /// <param name="how">Fine also if there is no file yet.</param>
        /// <param name="when">Older: from when the copy is.</param>
        public static T Load<T>(string path, out Was how, out DateTime when) where T : class
        {
            how = Was.Fine;
            when = DateTime.Now;
            bool broken = false;
            foreach (string p in new[] { path, path + ".bak" })
            {
                if (!File.Exists(p)) continue;
                T v = Read<T>(p);
                if (v == null) { broken = true; SetAside(p); continue; }
                if (broken) { how = Was.Older; when = File.GetLastWriteTime(p); PutBack(p, path); }
                KeepCopy(p, path);
                return v;
            }
            if (!broken) return null; // new, or the user took the files away: the copies are not brought back unasked
            foreach (string p in Copies(path))
            {
                T v = Read<T>(p);
                if (v == null) continue;
                how = Was.Older;
                when = File.GetLastWriteTime(p);
                PutBack(p, path);
                return v;
            }
            how = Was.Lost;
            return null;
        }

        static T Read<T>(string p) where T : class
        {
            for (int n = 0; ; n++)
                try { return Json.New().Deserialize<T>(File.ReadAllText(p)); }
                catch (Exception e)
                {
                    if (e is IOException && n < 5) { Thread.Sleep(200); continue; } // another program, such as a virus scanner, has it open
                    Log.Error("Reading " + p, e);
                    return null;
                }
        }

        static void SetAside(string p)
        {
            try
            {
                Directory.CreateDirectory(Damaged);
                string to, at = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
                for (int n = 1; File.Exists(to = Path.Combine(Damaged, at + (n == 1 ? " " : " (" + n + ") ") + Path.GetFileName(p))); n++) { }
                File.Move(p, to);
                Log.Write("Damaged, now in " + to);
            }
            catch (Exception e) { Log.Error("Setting aside " + p, e); }
        }

        static void PutBack(string from, string path)
        {
            try { File.Copy(from, path, true); Log.Write("Went back to " + from); }
            catch (Exception e) { Log.Error("Putting back " + path, e); }
        }

        /// <summary>The newest first.</summary>
        static List<string> Copies(string path)
        {
            if (!Directory.Exists(Backups)) return new List<string>();
            return Directory.GetFiles(Backups, Path.GetFileNameWithoutExtension(path) + " ????-??-??.json").OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>One for each day, and only of a file that could just be read.</summary>
        static void KeepCopy(string from, string path)
        {
            try
            {
                if (new FileInfo(from).Length < 5) return; // an empty list
                string to = Path.Combine(Backups, Path.GetFileNameWithoutExtension(path) + " " + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ".json");
                if (File.Exists(to)) return;
                Directory.CreateDirectory(Backups);
                File.Copy(from, to + ".tmp", true);
                File.Move(to + ".tmp", to);
                foreach (string old in Copies(path).Skip(Days)) File.Delete(old);
            }
            catch (Exception e) { Log.Error("Keeping a copy of " + path, e); }
        }

        /// <summary>As Json.SaveFile, and it is really on the disk before it takes the old one's place: else a power cut can leave it empty.</summary>
        public static void Save(string path, object value)
        {
            string tmp = path + ".tmp";
            byte[] b = new UTF8Encoding(false).GetBytes(Json.New().Serialize(value));
            using (FileStream f = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { f.Write(b, 0, b.Length); f.Flush(true); }
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
            else File.Move(tmp, path);
        }
    }
}
