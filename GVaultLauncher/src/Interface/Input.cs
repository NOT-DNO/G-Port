using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace GVault
{
    public enum Nav { None, Up, Down, Left, Right, Accept, Back, Play, Options, Search, Filter, Hub, PrevTab, NextTab, Menu, First, Last }
    public enum PadKind { Keyboard, Xbox, PlayStation, Mouse }

    /// <summary>
    /// Polls Xbox pads through XInput and Sony pads (DualShock 4, DualSense) through the Windows
    /// joystick API, and turns both into the same navigation commands.
    /// </summary>
    public class PadInput
    {
        public event Action<Nav> Pressed;
        public event Action GuideHeld;
        public PadKind LastKind = PadKind.Keyboard;
        /// <summary>When false (a game has focus) only the "come back" gesture is reported.</summary>
        public Func<bool> Active = () => true;

        readonly DispatcherTimer timer;
        Nav held;
        DateTime repeatAt, guideSince = DateTime.MaxValue, nextProbe;
        int before;
        int xinputSlot = -1, sonySlot = -1;
        bool wasActive;

        // Internal button bits
        const int BUp = 1, BDown = 2, BLeft = 4, BRight = 8, BAccept = 16, BBack = 32, BOptions = 64, BSearch = 128,
            BPrev = 256, BNext = 512, BMenu = 1024, BGuide = 2048, BSelect = 4096, BPlay = 8192, BFilter = 16384;

        static readonly int[] Bits = { BUp, BDown, BLeft, BRight, BAccept, BBack, BPlay, BOptions, BSearch, BFilter, BSelect, BPrev, BNext, BMenu };
        static readonly Nav[] Navs = { Nav.Up, Nav.Down, Nav.Left, Nav.Right, Nav.Accept, Nav.Back, Nav.Play, Nav.Options, Nav.Search, Nav.Filter, Nav.Hub, Nav.PrevTab, Nav.NextTab, Nav.Menu };

        public PadInput()
        {
            timer = new DispatcherTimer(DispatcherPriority.Input);
            timer.Interval = TimeSpan.FromMilliseconds(12);
            timer.Tick += delegate { Poll(); };
        }

        public void Start() { timer.Start(); }

        void Poll()
        {
            DateTime now = DateTime.UtcNow;
            if (xinputSlot < 0 && sonySlot < 0)
            {
                if (now < nextProbe) return; // asking absent pads is slow, so look once a second
                nextProbe = now.AddSeconds(1);
                Probe();
                if (xinputSlot < 0 && sonySlot < 0) return;
            }

            int b;
            PadKind kind;
            if (xinputSlot >= 0) { kind = PadKind.Xbox; if (!ReadXInput(xinputSlot, out b)) { xinputSlot = -1; b = 0; } }
            else { kind = PadKind.PlayStation; if (!ReadSony(sonySlot, out b)) { sonySlot = -1; b = 0; } }

            // Coming back from a game: hold the guide/PS button, or View+Menu, for a moment.
            bool guide = (b & BGuide) != 0 || ((b & BSelect) != 0 && (b & BMenu) != 0);
            if (!guide) guideSince = DateTime.MaxValue;
            else if (guideSince == DateTime.MaxValue) guideSince = now;
            else if ((now - guideSince).TotalMilliseconds > 700 && guideSince != DateTime.MinValue)
            {
                guideSince = DateTime.MinValue; // fire once per hold
                if (GuideHeld != null) GuideHeld();
            }

            bool active = Active();
            TimeSpan pace = TimeSpan.FromMilliseconds(active ? 12 : 60); // a game in front: only the held button is waited for
            if (timer.Interval != pace) timer.Interval = pace;
            if (!active) { before = b; held = Nav.None; wasActive = false; return; }
            if (!wasActive) { wasActive = true; before = b; return; } // ignore buttons already down on return
            if (guide) { before = b; return; }

            int down = b & ~before;
            before = b;
            if (down != 0) LastKind = kind;
            for (int i = 0; i < Bits.Length; i++)
            {
                if ((down & Bits[i]) == 0) continue;
                if (i < 4) { held = Navs[i]; repeatAt = now.AddMilliseconds(380); }
                Send(Navs[i]);
            }
            if (held == Nav.None) return;
            if ((b & Bits[(int)held - 1]) == 0) held = Nav.None;
            else if (now >= repeatAt) { repeatAt = now.AddMilliseconds(95); Send(held); }
        }

        void Send(Nav n) { if (Pressed != null) Pressed(n); }

        void Probe()
        {
            int b;
            for (int i = 0; i < 4; i++) if (ReadXInput(i, out b)) { xinputSlot = i; return; }
            int count = joyGetNumDevs();
            for (int i = 0; i < Math.Min(count, 16); i++)
            {
                JoyCaps c = new JoyCaps();
                if (joyGetDevCaps((IntPtr)i, ref c, Marshal.SizeOf(typeof(JoyCaps))) == 0 && c.Vendor == 0x054C && ReadSony(i, out b)) { sonySlot = i; return; }
            }
        }

        static int Stick(int x, int y) // both -100..100, y up
        {
            int b = 0;
            if (Math.Abs(x) < 55 && Math.Abs(y) < 55) return 0;
            if (Math.Abs(x) > Math.Abs(y)) b |= x > 0 ? BRight : BLeft;
            else b |= y > 0 ? BUp : BDown;
            return b;
        }

        static bool ReadXInput(int slot, out int b)
        {
            b = 0;
            XState s;
            try { if (XInputGetStateEx(slot, out s) != 0) return false; }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
            int w = s.Buttons;
            if ((w & 0x0001) != 0) b |= BUp;
            if ((w & 0x0002) != 0) b |= BDown;
            if ((w & 0x0004) != 0) b |= BLeft;
            if ((w & 0x0008) != 0) b |= BRight;
            if ((w & 0x0010) != 0) b |= BMenu;
            if ((w & 0x0020) != 0) b |= BSelect;
            if ((w & 0x0100) != 0) b |= BPrev;
            if ((w & 0x0200) != 0) b |= BNext;
            if ((w & 0x0400) != 0) b |= BGuide;
            if ((w & 0x1000) != 0) b |= BAccept;
            if ((w & 0x2000) != 0) b |= BBack;
            if ((w & 0x4000) != 0) b |= BPlay;
            if ((w & 0x8000) != 0) b |= BOptions;
            if ((w & 0x0040) != 0) b |= BSearch;
            if ((w & 0x0080) != 0) b |= BFilter;
            b |= Stick(s.LX * 100 / 32768, s.LY * 100 / 32768);
            return true;
        }

        static bool ReadSony(int slot, out int b)
        {
            b = 0;
            JoyInfo i = new JoyInfo { Size = Marshal.SizeOf(typeof(JoyInfo)), Flags = 0xFF };
            if (joyGetPosEx(slot, ref i) != 0) return false;
            int w = i.Buttons; // Square, Cross, Circle, Triangle, L1, R1, L2, R2, Create, Options, L3, R3, PS
            if ((w & 1) != 0) b |= BPlay;
            if ((w & 2) != 0) b |= BAccept;
            if ((w & 4) != 0) b |= BBack;
            if ((w & 8) != 0) b |= BOptions;
            if ((w & 1024) != 0) b |= BSearch;
            if ((w & 2048) != 0) b |= BFilter;
            if ((w & 16) != 0) b |= BPrev;
            if ((w & 32) != 0) b |= BNext;
            if ((w & 256) != 0) b |= BSelect;
            if ((w & 512) != 0) b |= BMenu;
            if ((w & 4096) != 0) b |= BGuide;
            if (i.Pov >= 0 && i.Pov < 36000)
            {
                int d = i.Pov / 100;
                if (d >= 315 || d < 45) b |= BUp;
                else if (d < 135) b |= BRight;
                else if (d < 225) b |= BDown;
                else b |= BLeft;
            }
            b |= Stick((i.X - 32768) * 100 / 32768, (32768 - i.Y) * 100 / 32768);
            return true;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct XState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; public uint Reserved; }
        // Ordinal 100 is XInputGetState plus the guide button.
        [DllImport("xinput1_4.dll", EntryPoint = "#100")] static extern int XInputGetStateEx(int slot, out XState s);

        [StructLayout(LayoutKind.Sequential)]
        struct JoyInfo { public int Size, Flags, X, Y, Z, R, U, V, Buttons, ButtonNumber, Pov, R1, R2; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct JoyCaps
        {
            public ushort Vendor, Product;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 19)] public uint[] Values;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string RegKey;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Driver;
        }

        [DllImport("winmm.dll")] static extern int joyGetNumDevs();
        [DllImport("winmm.dll")] static extern int joyGetPosEx(int id, ref JoyInfo i);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int joyGetDevCaps(IntPtr id, ref JoyCaps c, int size);
    }
}
