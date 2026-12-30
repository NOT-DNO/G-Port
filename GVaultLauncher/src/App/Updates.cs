using System;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>Asks GitHub which version is the newest. It only tells: nothing is downloaded or installed by itself.</summary>
    public static class Updates
    {
        const string Ask = "https://api.github.com/repos/NOT-DNO/G-Port/releases/latest";
        public const string Page = "https://github.com/NOT-DNO/G-Port/releases/latest";

        /// <summary>The version that is waiting, or null.</summary>
        public static string Newer { get; internal set; }

        /// <summary>The number in the tag of a release if it is above mine, else an empty text.</summary>
        internal static string Above(string tag, string mine)
        {
            Match m = Regex.Match(tag ?? "", @"^v?(\d{1,5}(\.\d{1,5}){1,3})$", RegexOptions.IgnoreCase);
            return m.Success && Full(m.Groups[1].Value) > Full(mine) ? m.Groups[1].Value : "";
        }

        /// <summary>4.1 is 4.1.0.0, or 4.1.0 would count as newer.</summary>
        static Version Full(string v)
        {
            Version x = new Version(v);
            return new Version(x.Major, x.Minor, Math.Max(0, x.Build), Math.Max(0, x.Revision));
        }

        /// <summary>then: the newer version, an empty text if there is none, or null if GitHub could not be asked.</summary>
        public static void Look(Action<string> then)
        {
            Net.Later("Looking for a new version", () => Above(Json.Str(Net.Json(Ask), "tag_name"), AppInfo.Version), r =>
            {
                if (r != null) Newer = r == "" ? null : r;
                then(r);
            });
        }
    }

    public partial class Shell
    {
        readonly DispatcherTimer daily = new DispatcherTimer { Interval = TimeSpan.FromHours(24) };

        /// <summary>What G-Port has to say after the start: about damaged files, and about a new version.</summary>
        void News()
        {
            if (Store.Trouble != null) WhenFree(TellTrouble);
            Ui.After(6000, () => LookForUpdate(false));
            daily.Tick += delegate { LookForUpdate(false); };
            daily.Start();
        }

        /// <summary>Not over the welcome screen, the first setup, a question or a game.</summary>
        void WhenFree(Action a)
        {
            if ((IsActive || testing) && sky.Showing == -2 && Sessions.Current == null && modals.Children.Count == 0) a();
            else Ui.After(2000, () => WhenFree(a));
        }

        internal void TellTrouble()
        {
            string text = Store.Trouble;
            Store.Trouble = null;
            if (text == null) return;
            ShowModal(new Ask(this, Lang.T("Some of your data was damaged"), text + "\n\n" + Lang.T("The damaged files are kept in the folder \"damaged\", beside your library."),
                Lang.T("Open data folder"), () => OpenPath(Paths.Data), Lang.T("OK")));
        }

        /// <param name="asked">The user wants to know, so there is an answer in any case.</param>
        public void LookForUpdate(bool asked)
        {
            if (!Net.Online) { if (asked) Toast(Lang.T(Net.Off)); return; }
            if (asked) Toast(Lang.T("Looking for a new version..."));
            Updates.Look(r =>
            {
                if (r == null) { if (asked) Toast(Lang.T("The search did not work. Check your connection.")); return; }
                if (r == "") { if (asked) Toast(Lang.T("You have the newest version.")); return; }
                RefreshAll();
                if (asked) AskUpdate(); else TellUpdate(r);
            });
        }

        /// <summary>Once for each version. After that it is only in the menu and in the settings.</summary>
        internal void TellUpdate(string version)
        {
            if (Settings.ToldVersion == version) return;
            WhenFree(() =>
            {
                if (Settings.ToldVersion == version) return;
                Settings.ToldVersion = version;
                Store.SaveSettings();
                Toast(Lang.F("G-Port {0} is out. You find it in the menu.", version));
            });
        }

        public void AskUpdate()
        {
            if (Updates.Newer == null) return;
            ShowModal(new Ask(this, Lang.F("G-Port {0} is out", Updates.Newer), Lang.F("You have {0}. The download page opens in your browser. Your games, playtime and settings stay.", AppInfo.Version),
                Lang.T("Open the page"), () => OpenWeb(Updates.Page), Lang.T("Not now")));
        }

        /// <summary>The one switch for everything that comes from the web.</summary>
        public void GoOnline(bool on)
        {
            Settings.Online = Net.Online = on;
            if (on) { Art.QueueMissing(); Music.QueueMissing(); LookForUpdate(false); }
            RestartMusic();
        }
    }
}
