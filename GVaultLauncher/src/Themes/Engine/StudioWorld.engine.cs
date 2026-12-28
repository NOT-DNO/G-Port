using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace GStudio
{
    /// <summary>One line of the settings, whatever it does.</summary>
    public class Row
    {
        public string Name = "", About = "";
        public Func<string> Value;     // what stands at the end of the line
        public Func<bool> Is;          // on or off only
        public Func<int> Level;        // 0 to 10 only
        public bool Turns;             // one of several: left and right go through them
        public Action<int> Change;     // -1, +1, or 0 for Enter
    }

    /// <summary>Everything a theme shows and does. A theme only says where things stand; what they are comes from here:
    /// the Studio has samples, the launcher has the real games, news, offers, apps and settings.</summary>
    public class World
    {
        public static World Now = new World();
        public static readonly string[] Lists = { "Games", "News", "Offers", "Apps", "Played" };
        static readonly List<Game> none = new List<Game>();
        static readonly List<Row> bare = new List<Row>();

        /// <summary>One of the Lists, or "Sections": the parts of the settings.</summary>
        public virtual List<Game> List(string name) { return name == "Games" ? Game.All : none; }
        public virtual List<Row> Rows(int section) { return bare; }

        /// <summary>Words about the player: Week, Streak, Visited. Null: not known here.</summary>
        public virtual string Word(string name) { return null; }
        public virtual string Clock { get { return DateTime.Now.ToString("HH:mm"); } }
        /// <summary>What stands small under the time, or null.</summary>
        public virtual string Day { get { return null; } }

        /// <summary>A word written in a theme, in the language of the player.</summary>
        public virtual string T(string s) { return s; }
        /// <summary>A name or a text from elsewhere.</summary>
        public virtual string Name(string s) { return s; }
        public virtual bool Rtl { get { return false; } }
        /// <summary>Letters of another language on a page that runs from right to left.</summary>
        public virtual bool Foreign(string s) { return false; }
        /// <summary>How much larger than 1920 x 1080 the page is seen.</summary>
        public virtual double Scale { get { return 1; } }

        /// <summary>The drawn key or button of a controller for "Enter", "Esc", "Tab", "Space", "F2"; null: written as a word.</summary>
        public virtual FrameworkElement Key(string name, double size) { return null; }
        /// <summary>Changes when the drawn keys do, so that they are drawn again.</summary>
        public virtual int Keys { get { return 0; } }
        public virtual void Pressed(Player p, string key) { }

        /// <summary>Move, Open, Back, Tab, Select.</summary>
        public virtual void Sound(string what) { }

        public virtual bool Likes(Player p, Game g) { return p.Liked; }

        /// <summary>what: Play, Like, Options, Item (something of a list other than the games was chosen).</summary>
        public virtual void Do(Player p, string what, Game g)
        {
            if (what == "Like") { p.Liked = !p.Liked; return; }
            p.Say(L.T("Only a preview") + (g == null ? "" : "   \u00B7   " + g.Title));
        }
    }
}
