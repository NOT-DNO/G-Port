using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GVault
{
    /// <summary>Which key and which controller button does what. The user may change both, in Settings under Controls.</summary>
    public static class KeyMap
    {
        /// <summary>What can be changed on the keyboard; the last four only there. A controller always moves with its cross and stick.</summary>
        public static readonly Nav[] All = { Nav.Accept, Nav.Back, Nav.Play, Nav.Options, Nav.Search, Nav.Filter, Nav.Hub, Nav.Menu, Nav.PrevTab, Nav.NextTab, Nav.Up, Nav.Down, Nav.Left, Nav.Right };
        public const int OnPad = 10;
        static readonly Key[] first = { Key.Enter, Key.Escape, Key.Space, Key.F2, Key.F3, Key.F5, Key.F4, Key.F10, Key.PageUp, Key.Tab, Key.Up, Key.Down, Key.Left, Key.Right };
        static readonly Key[] keys = (Key[])first.Clone();
        static readonly Nav[] pads = All.Take(OnPad).ToArray(); // for every action the button it has; a button is called by what it does at first

        public static bool Changed { get { return !keys.SequenceEqual(first) || !pads.SequenceEqual(All.Take(OnPad)); } }

        /// <summary>From the settings: "Accept=Enter/Accept;Back=...". What makes no sense there is as at first.</summary>
        public static void Load(Settings o)
        {
            Reset();
            foreach (string part in (o.Keys ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] a = part.Split('=', '/');
                Nav n, b;
                Key k;
                int i;
                if (a.Length != 3 || !Enum.TryParse(a[0], out n) || (i = Array.IndexOf(All, n)) < 0) continue;
                if (Enum.TryParse(a[1], out k) && Free(k)) keys[i] = k;
                if (i < OnPad && Enum.TryParse(a[2], out b) && Array.IndexOf(All, b) >= 0 && Array.IndexOf(All, b) < OnPad) pads[i] = b;
            }
            if (keys.Distinct().Count() != keys.Length || pads.Distinct().Count() != pads.Length) Reset(); // two would do the same, and another nothing
        }

        public static void Save(Settings o) { o.Keys = !Changed ? "" : string.Join(";", All.Select((n, i) => n + "=" + keys[i] + "/" + (i < OnPad ? pads[i] : n)).ToArray()); }
        public static void Reset() { first.CopyTo(keys, 0); Array.Copy(All, pads, OnPad); }

        /// <summary>The others belong to Windows, or do something of their own in G-Port.</summary>
        public static bool Free(Key k)
        {
            switch (k)
            {
                case Key.None: case Key.LeftCtrl: case Key.RightCtrl: case Key.LeftAlt: case Key.RightAlt: case Key.LeftShift: case Key.RightShift: case Key.LWin: case Key.RWin: case Key.System:
                case Key.F1: case Key.F11: case Key.CapsLock: case Key.NumLock: case Key.Scroll: case Key.PrintScreen: case Key.ImeProcessed: case Key.DeadCharProcessed: case Key.Sleep: return false;
                default: return true;
            }
        }

        /// <summary>Gives an action another key. Whoever had it gets the old one, so nothing is ever without a key.</summary>
        public static void Give(Nav n, Key k) { Swap(keys, Array.IndexOf(All, n), k); }
        public static void Give(Nav n, Nav button) { int i = Array.IndexOf(All, n); if (i < OnPad && Array.IndexOf(pads, button) >= 0) Swap(pads, i, button); }

        static void Swap<T>(T[] all, int i, T to)
        {
            int had = Array.IndexOf(all, to);
            if (had >= 0) all[had] = all[i];
            all[i] = to;
        }

        public static Key KeyOf(Nav n) { int i = Array.IndexOf(All, n); return i < 0 ? Key.None : keys[i]; }
        /// <summary>The button an action has.</summary>
        public static Nav PadOf(Nav n) { int i = Array.IndexOf(All, n); return i < 0 || i >= OnPad ? n : pads[i]; }
        /// <summary>What a button does.</summary>
        public static Nav FromPad(Nav button) { int i = Array.IndexOf(pads, button); return i < 0 ? button : All[i]; }
        /// <summary>What a key was given to; None: to nothing.</summary>
        public static Nav FromKey(Key k) { int i = Array.IndexOf(keys, k); return i < 0 ? Nav.None : All[i]; }
        /// <summary>It was the key of something that has another now.</summary>
        public static bool Moved(Key k) { int i = Array.IndexOf(first, k); return i >= 0 && keys[i] != k; }
        /// <summary>It writes something, so it does nothing else where one types.</summary>
        public static bool Writes(Key k) { return (k >= Key.A && k <= Key.Z) || (k >= Key.D0 && k <= Key.D9) || (k >= Key.NumPad0 && k <= Key.Divide) || k == Key.Space || k == Key.Back || (k >= Key.Oem1 && k <= Key.OemBackslash); }

        public static string Name(Key k)
        {
            switch (k)
            {
                case Key.Escape: return "Esc";
                case Key.Enter: return "Enter";
                case Key.Back: return "Backspace";
                case Key.PageUp: return "PgUp";
                case Key.PageDown: return "PgDn";
                case Key.Delete: return "Del";
                case Key.Insert: return "Ins";
                case Key.Up: return "\u2191";
                case Key.Down: return "\u2193";
                case Key.Left: return "\u2190";
                case Key.Right: return "\u2192";
                case Key.Multiply: return "Num *";
                case Key.Add: return "Num +";
                case Key.Subtract: return "Num -";
                case Key.Divide: return "Num /";
                case Key.Decimal: return "Num .";
                case Key.Apps: return "Menu";
            }
            if (k >= Key.D0 && k <= Key.D9) return ((int)(k - Key.D0)).ToString();
            if (k >= Key.NumPad0 && k <= Key.NumPad9) return "Num " + (int)(k - Key.NumPad0);
            if (k >= Key.Oem1 && k <= Key.OemBackslash)
            {
                uint c = MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(k), 2) & 0x7FFF; // as it is written on this keyboard
                if (c > 32) return ((char)c).ToString().ToUpper();
            }
            return k.ToString();
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern uint MapVirtualKey(uint code, uint type);

        public static string Says(Nav n)
        {
            switch (n)
            {
                case Nav.Accept: return Lang.T("Select, open details");
                case Nav.Back: return Lang.T("Back");
                case Nav.Play: return Lang.T("Play right away");
                case Nav.Options: return Lang.T("Game options");
                case Nav.Search: return Lang.T("Search");
                case Nav.Filter: return Lang.T("Library, next filter");
                case Nav.Hub: return Lang.T("Hub");
                case Nav.Menu: return Lang.T("Menu");
                case Nav.PrevTab: return Lang.T("Section before");
                case Nav.NextTab: return Lang.T("Next section");
                case Nav.Up: return Lang.T("Up");
                case Nav.Down: return Lang.T("Down");
                case Nav.Left: return Lang.T("Left");
                default: return Lang.T("Right");
            }
        }
    }

    /// <summary>Every action with its key and its button. One is chosen, and the next thing that is pressed is the new one.</summary>
    public class KeyChanger : View
    {
        const double W = 1120, RowH = 47, C1 = 470, C2 = 800, CellW = 290;
        const int Wait = 7; // seconds
        readonly Border[,] cells = new Border[KeyMap.All.Length, 2];
        readonly Pill reset, done;
        readonly TextBlock tip;
        readonly Action changed;
        readonly string before;
        int row, col, asked;
        bool waits;

        public KeyChanger(Shell s, Action onChange) : base(s)
        {
            changed = onChange;
            before = s.Settings.Keys ?? "";
            col = s.UsingPad ? 1 : 0;
            Background = Ui.Airy ? (Brush)Ui.Veil : Ui.Solid(190, 0, 0, 0);
            Ui.OnClick(this, () => { if (waits) Stop(); else Close(); });
            StackPanel p = new StackPanel { Width = W };
            p.Children.Add(Ui.Text(Lang.T("Change the keys"), 34, Ui.White, Ui.Semi));
            tip = Ui.Text("", 19, Ui.Soft, Ui.Normal);
            tip.Margin = new Thickness(0, 4, 0, 14);
            p.Children.Add(tip);
            Canvas head = new Canvas { Height = 34 };
            Eve.Set(head, Ui.Text(Lang.T("Keyboard"), 18, Ui.Soft, Ui.Semi), C1 + 14, 2);
            Eve.Set(head, Ui.Text(Lang.T("Controller"), 18, Ui.Soft, Ui.Semi), C2 + 14, 2);
            p.Children.Add(head);
            for (int i = 0; i < KeyMap.All.Length; i++)
            {
                Canvas c = new Canvas { Width = W, Height = RowH };
                TextBlock name = Ui.Text(KeyMap.Says(KeyMap.All[i]), 20, Ui.White, Ui.Normal);
                Eve.Set(c, new Grid { Height = RowH, Children = { name } }, 20, -1);
                for (int j = 0; j < 2; j++)
                {
                    int r = i, k = j;
                    bool none = j == 1 && i >= KeyMap.OnPad;
                    Border b = cells[i, j] = new Border { Width = CellW, Height = RowH - 6, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2), BorderBrush = Ui.Clear, Background = Ui.Clear, Padding = new Thickness(12, 0, 12, 0), Cursor = none ? Cursors.Arrow : Cursors.Hand };
                    Eve.Set(c, b, j == 0 ? C1 : C2, 3);
                    if (none)
                    {
                        if (i == KeyMap.OnPad) b.Child = Ui.At(Prompts.For(Nav.Up, Pad, 27), HorizontalAlignment.Left, VerticalAlignment.Center, 0, 0, 0, 0);
                        b.Opacity = 0.5;
                        continue;
                    }
                    b.MouseEnter += delegate { if (Shell.MouseMoved && !waits) { row = r; col = k; Paint(); } };
                    Ui.OnClick(b, () => { if (waits) { Stop(); return; } row = r; col = k; Ask1(); });
                }
                p.Children.Add(new Border { Child = c, Height = RowH, CornerRadius = new CornerRadius(12), Background = i % 2 == 0 ? (Brush)Ui.Panel : Ui.Clear });
            }
            reset = new Pill(null, Lang.T("Back to the first keys"), () => { S.Audio.Play(Sfx.Select); KeyMap.Reset(); Kept(); }) { Margin = new Thickness(0, 0, 18, 0) };
            done = new Pill(null, Lang.T("Done"), () => { S.Audio.Play(Sfx.Select); Close(); });
            reset.Hover = () => { if (waits) return; row = KeyMap.All.Length; col = 0; Paint(); };
            done.Hover = () => { if (waits) return; row = KeyMap.All.Length; col = 1; Paint(); };
            StackPanel foot = Ui.Row(reset, done);
            foot.Margin = new Thickness(0, 20, 0, 0);
            p.Children.Add(foot);
            Border box = new Border { Child = p, Background = Ui.Plate, BorderBrush = Ui.Rim, BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(28), Padding = new Thickness(48, 28, 48, 28), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 60) };
            Ui.OnClick(box, () => { if (waits) Stop(); });
            Children.Add(box);
            Unloaded += delegate { if (S.Catch == Caught) S.Catch = null; };
            Paint();
        }

        /// <summary>For the self-test.</summary>
        public bool Waits { get { return waits; } }

        PadKind Pad { get { return S.LastInput == PadKind.PlayStation || (S.LastInput != PadKind.Xbox && S.Settings.PadIcons == "PlayStation") ? PadKind.PlayStation : PadKind.Xbox; } }

        void Paint()
        {
            tip.Text = !waits ? Lang.T("Choose one, then press the new key. If it is taken, the two change places.") : col == 0 ? Lang.T("Now press the new key on the keyboard.") : Lang.T("Now press the new button on the controller.");
            for (int i = 0; i < KeyMap.All.Length; i++)
                for (int j = 0; j < 2; j++)
                {
                    if (j == 1 && i >= KeyMap.OnPad) continue;
                    Border b = cells[i, j];
                    bool on = i == row && j == col, open = on && waits;
                    b.BorderBrush = on ? (Brush)Ui.Ring : Ui.Clear;
                    b.Background = open ? (Brush)Ui.PanelStrong : Ui.Clear;
                    FrameworkElement e = open ? Ui.Text(j == 0 ? Lang.T("Press a key...") : Lang.T("Press a button..."), 19, Ui.White, Ui.Semi) : j == 0 ? Prompts.Key(KeyMap.Name(KeyMap.KeyOf(KeyMap.All[i])), 27) : Prompts.Button(KeyMap.PadOf(KeyMap.All[i]), Pad, 27);
                    b.Child = Ui.At(e, HorizontalAlignment.Left, VerticalAlignment.Center, 0, 0, 0, 0);
                }
            reset.HasFocus = row == KeyMap.All.Length && col == 0;
            done.HasFocus = row == KeyMap.All.Length && col == 1;
        }

        void Ask1()
        {
            if (row >= KeyMap.All.Length || (col == 1 && row >= KeyMap.OnPad)) return;
            waits = true;
            int mine = ++asked;
            S.Audio.Play(Sfx.Select);
            S.Catch = Caught;
            Ui.After(Wait * 1000, () => { if (waits && mine == asked) Stop(); });
            Paint();
            S.UpdateHints();
        }

        void Stop()
        {
            waits = false;
            S.Catch = null;
            Paint();
            S.UpdateHints();
        }

        /// <summary>Something was pressed: a key, or a button by its first meaning.</summary>
        void Caught(Key k, Nav button)
        {
            Nav n = KeyMap.All[row];
            if (k == Key.Escape && (col == 1 || n != Nav.Back)) { S.Audio.Play(Sfx.Back); Stop(); return; } // never mind
            if (col == 0)
            {
                if (!KeyMap.Free(k)) return;
                KeyMap.Give(n, k);
            }
            else
            {
                if (button == Nav.None || button == Nav.Up || button == Nav.Down || button == Nav.Left || button == Nav.Right) return;
                KeyMap.Give(n, button);
            }
            S.Audio.Play(Sfx.Done);
            Stop();
            Kept();
        }

        void Kept()
        {
            KeyMap.Save(S.Settings);
            S.Store.SaveSettings();
            Paint();
            S.UpdateHints();
        }

        void Close()
        {
            S.Catch = null;
            S.CloseModal(this);
            if ((S.Settings.Keys ?? "") != before) changed();
        }

        public override void OnNav(Nav n)
        {
            int all = KeyMap.All.Length, was = row * 2 + col;
            if (n == Nav.Back) { S.Audio.Play(Sfx.Back); Close(); return; }
            if (n == Nav.Accept) { if (row < all) Ask1(); else if (col == 0) reset.Click(); else done.Click(); return; }
            if (n == Nav.Up) row = Math.Max(0, row - 1);
            else if (n == Nav.Down) row = Math.Min(all, row + 1);
            else if (n == Nav.Left) col = 0;
            else if (n == Nav.Right) col = 1;
            if (row >= KeyMap.OnPad && row < all) col = 0;
            if (was == row * 2 + col) return;
            S.Audio.Play(Sfx.Move);
            Paint();
        }

        public override Hint[] Hints { get { return waits ? new Hint[0] : new[] { new Hint(Nav.Accept, Lang.T("Change")), new Hint(Nav.Back, Lang.T("Close")) }; } }
    }
}
