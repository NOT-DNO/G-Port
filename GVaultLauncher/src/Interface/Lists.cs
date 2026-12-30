using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Media;

namespace GVault
{
    /// <summary>Choices in a list over the page: the themes, and everything else with several answers.</summary>
    public partial class Shell
    {
        /// <summary>How much larger or smaller than 1920 x 1080 the pages are seen.</summary>
        public double Zoom { get { ScaleTransform s = root.LayoutTransform as ScaleTransform; return s == null ? 1 : s.ScaleX; } }

        /// <summary>All themes in a list, over the page.</summary>
        /// <param name="to">Goes that many themes further.</param>
        internal void PickTheme(Action<int> to)
        {
            int now = Array.IndexOf(Theme.Looks, Theme.LookOf(Settings.Theme));
            List<MenuItemDef> all = new List<MenuItemDef>();
            for (int i = 0; i < Theme.Looks.Length; i++)
            {
                int n = i;
                all.Add(new MenuItemDef(i == now ? Glyph.Check : Glyph.Paint, Lang.T(Theme.Looks[i]), () =>
                {
                    if (n != now) to(n - now);
                }));
            }
            Listed(Lang.T("Theme"), all, now);
        }

        void Listed(string title, List<MenuItemDef> all, int now)
        {
            Sheet list = new Sheet(this, title, null, all, Math.Max(0, now));
            ThemeList.Dress(list, Theme.LookOf(Settings.Theme));
            ShowModal(list);
        }

        /// <summary>One of several, in the same list as the themes. The one that is on now has a tick.</summary>
        /// <param name="now">Which that is, or -1.</param>
        /// <param name="dots">The colour of each, or null.</param>
        internal void PickOne(string title, IList<string> words, int now, Color[] dots, Action<int> to)
        {
            List<MenuItemDef> all = new List<MenuItemDef>();
            for (int i = 0; i < words.Count; i++)
            {
                int n = i;
                all.Add(new MenuItemDef(i == now && dots == null ? Glyph.Check : "", words[i], () => { if (n != now) to(n); }) { Dot = dots == null ? (Color?)null : dots[i], Value = i == now && dots != null ? "\u2713" : null });
            }
            Listed(title, all, now);
        }
    }
}
