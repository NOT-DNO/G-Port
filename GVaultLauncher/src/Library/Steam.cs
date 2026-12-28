using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace GVault
{
    /// <summary>
    /// Is the player signed in to Steam, and online? Asked on this PC only: Steam itself notes who is signed in.
    /// The note stays behind when Steam is closed or crashes, so its program must be running too.
    /// </summary>
    static class SteamStatus
    {
        static int asking;
        public static volatile bool Online;

        /// <summary>Looks in the background. "changed" is called there too, only when it is not as it was.</summary>
        public static void Look(Action changed)
        {
            if (Interlocked.Exchange(ref asking, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    bool now = Now();
                    if (now == Online) return;
                    Online = now;
                    changed();
                }
                catch (Exception e) { Log.Error("Steam status", e); }
                finally { asking = 0; }
            });
        }

        static bool Now()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess"))
            {
                if (k == null) return false;
                object user = k.GetValue("ActiveUser"), pid = k.GetValue("pid");
                return user is int && pid is int && Is((int)user, (int)pid, Scanner.SteamPath()) && NetworkInterface.GetIsNetworkAvailable();
            }
        }

        /// <param name="user">The number of who is signed in; 0: nobody.</param>
        /// <param name="folder">Steam's own, or null.</param>
        internal static bool Is(int user, int pid, string folder)
        {
            return user != 0 && pid != 0 && Runs(pid) && !Offline(user, folder);
        }

        static bool Runs(int pid)
        {
            try { using (Process p = Process.GetProcessById(pid)) return string.Equals(p.ProcessName, "steam", StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { return false; } // closed
            catch (InvalidOperationException) { return false; } // closing just now
        }

        /// <summary>Signed in, but in Steam's offline mode.</summary>
        static bool Offline(int user, string folder)
        {
            string f = folder == null ? null : System.IO.Path.Combine(folder, "config", "loginusers.vdf");
            if (f == null || !File.Exists(f)) return false;
            try { return Vdf.Load(f)["users"][(76561197960265728L + unchecked((uint)user)).ToString()]["WantsOfflineMode"].Value == "1"; }
            catch (IOException) { return false; } // Steam is writing it
        }
    }

    /// <summary>The player's name, with a green light and "Online" under it while Steam is online.</summary>
    class PlayerTag : StackPanel
    {
        public static readonly Brush Green = Ui.Solid(255, 92, 214, 84);
        readonly Ellipse light = new Ellipse { Width = 10, Height = 10, Fill = Green, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 5, 0, 0) };
        readonly TextBlock under;

        public PlayerTag(TextBlock name, double small)
        {
            VerticalAlignment = VerticalAlignment.Center;
            under = Ui.Text("", small, Ui.Soft, Ui.Normal);
            under.Margin = new Thickness(0, -1, 0, 0);
            Children.Add(Ui.Row(name, light));
            Children.Add(under);
            Tick(null, null);
        }

        /// <param name="first">Something that matters more now, such as a scan, or null.</param>
        /// <param name="rest">What is there when the player is not online, or null for nothing.</param>
        public void Tick(string first, string rest)
        {
            bool on = SteamStatus.Online;
            string s = first ?? (on ? Lang.T("Online") : rest);
            light.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            under.Visibility = s == null ? Visibility.Collapsed : Visibility.Visible;
            under.Text = s ?? "";
        }
    }

    /// <summary>The time, and under it the day of the week and the date.</summary>
    class DayClock : StackPanel
    {
        readonly Shell S;
        public readonly TextBlock Time, Day;

        /// <param name="side">Which edge both lines share: the one of the screen they stand at.</param>
        public DayClock(Shell s, double size, FontFamily f, double small, HorizontalAlignment side = HorizontalAlignment.Right)
        {
            S = s;
            VerticalAlignment = VerticalAlignment.Center;
            Time = Ui.Text("", size, Ui.White, f);
            Day = Ui.Text("", small, Ui.Soft, Ui.Normal);
            Day.Margin = new Thickness(0, -1, 0, 0);
            Time.HorizontalAlignment = Day.HorizontalAlignment = side;
            Children.Add(Time);
            Children.Add(Day);
            Tick();
        }

        public void Tick()
        {
            Time.Text = S.ClockText;
            Day.Text = Lang.LongDate(DateTime.Now);
        }
    }
}
