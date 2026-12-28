using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GVault
{
    /// <summary>
    /// How much this PC can carry. A weak one gets the same pages, but smaller pictures and videos behind them, and less work beside them.
    /// What the user chose in the settings is never changed. It is judged by what is in the PC, and later by how smoothly G-Port really runs.
    /// </summary>
    public static class Power
    {
        public class Verdict { public string Card { get; set; } public bool Slow { get; set; } public string Why { get; set; } }

        static bool light, looked;
        static string card = "unknown";
        static int hertz = 60;
        static string Kept { get { return Path.Combine(Paths.Cache, "pace.json"); } }

        /// <summary>This PC is spared.</summary>
        public static bool Light { get { return light; } }

        /// <summary>Points against it; two are enough.</summary>
        internal static int Points(int tier, long cardMB, int threads, long memoryMB, long dots)
        {
            int p = 0;
            if (tier < 2) p += 2;
            if (threads <= 4) p += 2;
            if (memoryMB > 0 && memoryMB < 5000) p += 2; else if (memoryMB > 0 && memoryMB < 7000) p++;
            if (cardMB > 0 && cardMB < 1500) p++; // mostly one that is part of the processor
            if (cardMB > 0 && cardMB < 4500 && dots > 5000000) p += 2; // a 4K screen is four times the work
            return p;
        }

        /// <summary>Once, at the start, on the thread of the window.</summary>
        public static void Look()
        {
            if (looked) return;
            looked = true;
            try
            {
                long cardMB = 0, memoryMB = 0;
                int wide = 1920, high = 1080, tier = RenderCapability.Tier >> 16, threads = Environment.ProcessorCount;
                Card(ref cardMB);
                MemoryStatus m = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
                if (GlobalMemoryStatusEx(ref m)) memoryMB = (long)(m.Total / 1048576);
                DevMode d = new DevMode { Size = (short)Marshal.SizeOf(typeof(DevMode)) };
                if (EnumDisplaySettings(null, -1, ref d)) { wide = d.Wide; high = d.High; if (d.Hertz > 20) hertz = d.Hertz; }
                int points = Points(tier, cardMB, threads, memoryMB, (long)wide * high);
                Verdict v = Json.LoadFile<Verdict>(Kept);
                bool learned = v != null && v.Slow && v.Card == card;
                light = points >= 2 || learned;
                string forced = Environment.GetEnvironmentVariable("GPORT_LIGHT"); // for tests
                if (forced == "0" || forced == "1") light = forced == "1";
                // No names in it: only what a slow PC can be recognised by, for whoever reads the log later.
                Log.Write("G-Port " + AppInfo.Version + " on: " + card + ", " + cardMB + " MB; tier " + tier + "; " + threads + " threads; " + memoryMB + " MB memory; screen " + wide + "x" + high + ", " + hertz + " Hz; " + (light ? "light work" + (learned ? " (" + v.Why + ")" : "") : "full work"));
            }
            catch (Exception e) { Log.Error("Looking at this PC", e); }
        }

        /// <summary>It turned out to be too much. Kept for this graphics card.</summary>
        static void Heavy(string why)
        {
            if (light || Environment.GetEnvironmentVariable("GPORT_LIGHT") == "0") return;
            light = true;
            Log.Write("Light work from now on: " + why);
            try { Directory.CreateDirectory(Paths.Cache); Json.SaveFile(Kept, new Verdict { Card = card, Slow = true, Why = why }); }
            catch (Exception e) { Log.Error("Keeping how fast this PC is", e); }
        }

        static int slowPictures;
        /// <summary>How long one picture took to be made sharp. Three slow ones say enough. True if that has just changed the judgement.</summary>
        public static bool Took(double ms)
        {
            if (light) return false;
            slowPictures = ms > 2500 ? slowPictures + 1 : 0;
            if (slowPictures < 3) return false;
            Heavy("a picture takes " + (int)ms + " ms");
            return light;
        }

        /// <summary>
        /// Counts the pictures a second for a moment while the user is on a page and nothing else is going on. One good count ends it, two bad
        /// ones mean light work.
        /// </summary>
        public static void Watch(Func<bool> calm, Action changed)
        {
            int bad = 0, tries = 0;
            DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(12) };
            t.Tick += delegate
            {
                if (++tries > 60) { t.Stop(); return; }
                if (!calm()) return;
                Count(3, fps =>
                {
                    if (!calm()) return; // something began in the middle of it
                    int goal = Math.Min(60, hertz);
                    bool slow = fps < goal * 0.65;
                    Log.Write("Runs at " + fps.ToString("0") + " pictures a second" + (slow ? ", too few" : ""));
                    if (!slow) { t.Stop(); return; }
                    if (++bad < 2) return;
                    t.Stop();
                    if (light) return;
                    Heavy(fps.ToString("0") + " pictures a second");
                    if (light) changed();
                });
            };
            t.Start();
        }

        internal static void Count(double seconds, Action<double> done)
        {
            TimeSpan first = TimeSpan.MinValue, last = TimeSpan.MinValue;
            int n = 0;
            EventHandler h = null;
            h = delegate(object o, EventArgs e)
            {
                TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
                if (first == TimeSpan.MinValue) { first = last = now; return; }
                if (now == last) return; // told twice about the same one
                last = now;
                n++;
                double s = (now - first).TotalSeconds;
                if (s < seconds) return;
                CompositionTarget.Rendering -= h;
                done(n / s);
            };
            CompositionTarget.Rendering += h;
        }

        /// <summary>The graphics card the main screen hangs on: that is the one that draws the window.</summary>
        static void Card(ref long mb)
        {
            DisplayDevice d = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
            for (uint i = 0; EnumDisplayDevices(null, i, ref d, 0); i++)
            {
                if ((d.Flags & 4) == 0) continue;
                card = d.Text;
                const string root = @"\Registry\Machine\";
                if (d.Key == null || !d.Key.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(d.Key.Substring(root.Length)))
                {
                    if (k == null) return;
                    object v = k.GetValue("HardwareInformation.qwMemorySize") ?? k.GetValue("HardwareInformation.MemorySize");
                    byte[] b = v as byte[];
                    if (v is long) mb = (long)v / 1048576;
                    else if (v is int) mb = (uint)(int)v / 1048576;
                    else if (b != null && b.Length >= 8) mb = BitConverter.ToInt64(b, 0) / 1048576;
                    else if (b != null && b.Length >= 4) mb = BitConverter.ToUInt32(b, 0) / 1048576;
                }
                return;
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
            public short Spec, Driver, Size, Extra;
            public int Fields, X, Y, Turn, Fixed;
            public short Color, Duplex, YDots, True, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form;
            public short LogDots;
            public int Bits, Wide, High, Flags, Hertz, A, B, C, D, E, F, G, H;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus { public uint Length, Load; public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint n, ref DisplayDevice d, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DevMode d);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    }
}
