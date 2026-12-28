using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace GVault
{
    public class LaunchException : Exception
    {
        public LaunchException(string message) : base(message) { }
    }

    /// <summary>One running game: from pressing Play until its last process has gone.</summary>
    public class Session
    {
        public Game Game;
        public bool Running;            // a process has been seen
        public long Seconds;            // time played so far
        internal string WatchDir;       // any program under here counts as the game...
        internal string WatchExe;       // ...or, for emulators and loose exes, just this file
        internal Process Direct;
        internal DateTime Started = DateTime.UtcNow, SeenLast, Saved;
        internal volatile bool Cancelled;
        internal List<int> Pids = new List<int>();
    }

    public class SessionManager
    {
        readonly LibraryStore store;
        public Session Current { get; private set; }
        /// <summary>Raised on a worker thread.</summary>
        public event Action<Session> Changed;
        public event Action<Session> Ended;

        public SessionManager(LibraryStore s) { store = s; }

        public Session Start(Game g)
        {
            if (Current != null) throw new LaunchException(Lang.F("{0} is still running. Close it first.", Current.Game.Title));
            Session s = new Session { Game = g };
            ProcessStartInfo p = Prepare(g, s);
            try { s.Direct = Process.Start(p); }
            catch (System.ComponentModel.Win32Exception e)
            {
                if (e.NativeErrorCode == 1223) throw new LaunchException(Lang.T("Start was cancelled."));
                throw new LaunchException(Lang.F("Windows could not start it: {0}", e.Message));
            }
            Log.Write("Launch " + g.Title + " -> " + p.FileName + " " + p.Arguments);

            g.Launches++;
            g.LastPlayed = Clock.Now;
            store.SaveLibrary();
            if (g.IsApp) return null; // apps are opened, not timed

            Current = s;
            Thread t = new Thread(() => Watch(s));
            t.IsBackground = true;
            t.Start();
            return s;
        }

        static ProcessStartInfo Prepare(Game g, Session s)
        {
            ProcessStartInfo p = new ProcessStartInfo();
            string extra = string.IsNullOrEmpty(g.ExtraArgs) ? "" : " " + g.ExtraArgs;
            if (g.Launch == "uri")
            {
                p.UseShellExecute = true;
                if (g.Target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) { p.FileName = "explorer.exe"; p.Arguments = g.Target; }
                else if (g.SteamId != null && extra.Length > 0)
                    p.FileName = "steam://run/" + g.SteamId + "//" + Uri.EscapeDataString(g.ExtraArgs) + "/";
                else p.FileName = g.Target;
                s.WatchDir = g.InstallDir ?? Scanner.PlaceOfAddress(g.Target);
                return p;
            }

            if (!File.Exists(g.Target)) throw new LaunchException(Lang.F("The file is missing: {0}", g.Target));
            if (g.Launch == "rom")
            {
                Emulator e = Emulators.Choose(g);
                if (e == null) throw new LaunchException(Lang.F("No emulator for {0} was found on this PC.", g.Platform));
                p.FileName = e.Exe;
                p.Arguments = Emulators.BuildArgs(e, g) + extra;
                p.WorkingDirectory = e.Folder;
                p.UseShellExecute = false;
                s.WatchExe = e.Exe;
                return p;
            }

            p.FileName = g.Target;
            p.Arguments = (g.Args ?? "") + extra;
            p.WorkingDirectory = Path.GetDirectoryName(g.Target);
            p.UseShellExecute = true; // allows the admin prompt, .lnk and .bat
            string dir = g.InstallDir;
            // A folder that is too general would make unrelated programs count as the game.
            bool general = string.IsNullOrEmpty(dir) || Path.GetPathRoot(dir).TrimEnd('\\') == dir.TrimEnd('\\') ||
                Regex.IsMatch(dir, @"\\(Windows|Program Files|Program Files \(x86\)|Desktop|Downloads|Documents)$", RegexOptions.IgnoreCase) ||
                dir.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);
            if (general) s.WatchExe = g.Target; else s.WatchDir = dir;
            return p;
        }

        void Watch(Session s)
        {
            try
            {
                bool viaStore = s.Game.Launch == "uri" || s.Game.Source == "Battle.net" || s.Game.Source == "EA app" || s.Game.Source == "Riot Games";
                TimeSpan patience = TimeSpan.FromSeconds(viaStore ? 180 : 25);
                DateTime last = DateTime.UtcNow;
                while (!s.Cancelled)
                {
                    Thread.Sleep(1500);
                    DateTime now = DateTime.UtcNow;
                    s.Pids = Find(s);
                    if (s.Pids.Count > 0)
                    {
                        if (!s.Running) { s.Running = true; s.Saved = now; last = now; Raise(Changed, s); }
                        s.SeenLast = now;
                        double step = (now - last).TotalSeconds;
                        if (step < 30) { s.Seconds += (long)Math.Round(step); s.Game.PlaySeconds += (long)Math.Round(step); } // bigger gap = PC slept
                        if ((now - s.Saved).TotalSeconds > 60) { s.Saved = now; store.SaveLibrary(); }
                    }
                    else if (s.Running) { if ((now - s.SeenLast).TotalSeconds > 6) break; }
                    else if (now - s.Started > patience) break;
                    last = now;
                }
            }
            catch (Exception e) { Log.Error("Watching " + s.Game.Title, e); }
            if (s.Running) { s.Game.LastPlayed = Clock.Now; s.Game.LastSession = s.Seconds; store.AddPlay(s.Game, s.Seconds); }
            // Playtime from the store only counts up to our own first measurement.
            if (s.Game.ImportedSeconds > 0 && s.Seconds > 0) s.Game.ImportedSeconds += s.Seconds;
            store.SaveLibrary();
            Current = null;
            Raise(Ended, s);
        }

        static void Raise(Action<Session> a, Session s) { if (a != null) a(s); }

        static readonly int Me = Process.GetCurrentProcess().Id;

        static List<int> Find(Session s)
        {
            List<int> r = new List<int>();
            string dir = s.WatchDir == null ? null : s.WatchDir.TrimEnd('\\') + "\\";
            foreach (Process p in Process.GetProcesses())
            {
                using (p)
                {
                    if (p.Id == Me) continue; // never the launcher itself, should it be in the same folder
                    string path = PathOf(p.Id);
                    if (path == null) continue;
                    if (s.WatchExe != null && string.Equals(path, s.WatchExe, StringComparison.OrdinalIgnoreCase)) r.Add(p.Id);
                    else if (dir != null && path.StartsWith(dir, StringComparison.OrdinalIgnoreCase) &&
                        !Regex.IsMatch(Path.GetFileName(path), "crash|redist|unins|setup|webhelper", RegexOptions.IgnoreCase)) r.Add(p.Id);
                }
            }
            if (dir == null && s.WatchExe == null && s.Game.Launch == "uri") { s.WatchExe = InFront(s.Started); if (s.WatchExe != null) Log.Write("Playing " + s.Game.Title + " in " + Path.GetFileName(s.WatchExe)); }
            if (r.Count == 0 && s.Direct != null)
            {
                try { if (s.WatchDir == null && !s.Direct.HasExited) r.Add(s.Direct.Id); } catch { }
            }
            return r;
        }

        /// <summary>
        /// A game started by an address, and nobody knows its folder: it is the program that was started after that and now fills most of the
        /// screen. The stores themselves and browsers are not it.
        /// </summary>
        static string InFront(DateTime since)
        {
            IntPtr w = GetForegroundWindow();
            uint pid;
            Box b;
            if (w == IntPtr.Zero || GetWindowThreadProcessId(w, out pid) == 0 || pid == Me || !GetWindowRect(w, out b)) return null;
            System.Drawing.Rectangle all = System.Windows.Forms.Screen.FromHandle(w).Bounds;
            if ((double)(b.Right - b.Left) * (b.Bottom - b.Top) < 0.6 * all.Width * all.Height) return null;
            string path = PathOf((int)pid);
            if (path == null || path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase)) return null;
            if (Regex.IsMatch(Path.GetFileName(path), @"^(steam|epic|eadesktop|ealauncher|origin|battle\.net|riot ?client|upc|ubisoft|galaxy|chrome|msedge|firefox|opera|brave|vivaldi|discord)|launcher|webhelper|setup|crash", RegexOptions.IgnoreCase)) return null;
            IntPtr h = OpenProcess(0x1000, false, (int)pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                long made, x, y, z;
                return GetProcessTimes(h, out made, out x, out y, out z) && DateTime.FromFileTimeUtc(made) >= since.AddSeconds(-1) ? path : null;
            }
            finally { CloseHandle(h); }
        }

        static string PathOf(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid); // query limited information
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder b = new StringBuilder(1024);
                int n = b.Capacity;
                return QueryFullProcessImageName(h, 0, b, ref n) ? b.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        /// <summary>Stops waiting for a game that never showed up.</summary>
        public void Forget() { Session s = Current; if (s != null) s.Cancelled = true; }

        public bool Resume()
        {
            Session s = Current;
            if (s == null) return false;
            foreach (int id in s.Pids)
            {
                try
                {
                    using (Process p = Process.GetProcessById(id))
                    {
                        if (p.MainWindowHandle == IntPtr.Zero) continue;
                        Foreground(p.MainWindowHandle);
                        return true;
                    }
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            }
            return false;
        }

        /// <summary>Asks the game to close; if it ignores that for 8 seconds, ends it.</summary>
        public void Close()
        {
            Session s = Current;
            if (s == null) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<int> ids = s.Pids.ToList();
                foreach (int id in ids) Try(id, p => p.CloseMainWindow());
                for (int i = 0; i < 16 && Current == s && s.Pids.Count > 0; i++) Thread.Sleep(500);
                if (Current == s) foreach (int id in Find(s)) Try(id, p => p.Kill());
            });
        }

        static void Try(int id, Action<Process> a)
        {
            try { using (Process p = Process.GetProcessById(id)) a(p); }
            catch (Exception e) { Log.Error("Closing process " + id, e); }
        }

        public static void Foreground(IntPtr window)
        {
            if (IsIconic(window)) ShowWindow(window, 9);
            // Windows only lets the active app hand over focus; joining its input queue makes that valid.
            uint pid;
            uint other = GetWindowThreadProcessId(GetForegroundWindow(), out pid), me = GetCurrentThreadId();
            bool joined = other != me && AttachThreadInput(me, other, true);
            BringWindowToTop(window);
            SetForegroundWindow(window);
            if (joined) AttachThreadInput(me, other, false);
        }

        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder b, ref int size);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long made, out long ended, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Box b);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr w);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int cmd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    }
}
