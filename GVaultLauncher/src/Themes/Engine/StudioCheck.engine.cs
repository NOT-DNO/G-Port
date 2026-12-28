using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GStudio
{
    /// <summary>Looks through a theme for the things people only notice after they have shared it.</summary>
    public static class Check
    {
        public class Note { public string Page, Text; public Block Of; public bool Bad; }

        static double Light(Color c)
        {
            Func<byte, double> f = delegate(byte b) { double v = b / 255.0; return v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); };
            return .2126 * f(c.R) + .7152 * f(c.G) + .0722 * f(c.B);
        }
        public static double Contrast(Color a, Color b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }

        public static List<Note> Run(Theme t)
        {
            List<Note> all = new List<Note>();
            Action<string, Block, bool, string> add = delegate(string page, Block b, bool bad, string text) { all.Add(new Note { Page = page, Of = b, Bad = bad, Text = text }); };

            foreach (string p in Theme.Places) if (!t.Pages.Any(x => x.Name == p)) add("", null, false, L.F("The page \"{0}\" is missing.", L.T(p)));
            if (t.Pages.Select(p => p.Name).Distinct().Count() != t.Pages.Count) add("", null, true, L.T("Two pages have the same name."));
            if (Contrast(t.Ink("Text"), t.Ink("Back")) < 7) add("", null, true, L.T("Text and background are too close to read well."));
            if (Contrast(t.Ink("Quiet"), t.Ink("Back")) < 4.5) add("", null, true, L.T("Quiet text and background are too close to read well."));
            if (Contrast(t.Ink("Accent"), t.Ink("Back")) < 3) add("", null, true, L.T("The accent colour is hard to see on the background."));
            foreach (string f in new[] { t.TitleFont, t.BodyFont }.Distinct()) if (!Fonts.SystemFontFamilies.Any(x => x.Source == f || (f.StartsWith(x.Source + " ") && new[] { "Light", "Semilight", "Medium", "Semibold", "Bold", "Black" }.Contains(f.Substring(x.Source.Length + 1))))) // Windows lists "Segoe UI Semibold" under "Segoe UI"
                add("", null, true, L.F("The font \"{0}\" is not on this PC.", f));

            foreach (Page p in t.Pages)
            {
                List<Block> seen = p.Blocks.Where(b => !b.Hidden).ToList();
                if (seen.Count == 0) { add(p.Name, null, true, L.T("This page is empty.")); continue; }
                foreach (Block b in seen) One(t, p, b, add);
                if (p.Name != "Games" && (p.Plain || p.NoBar) && !seen.Any(b => b.Go == "Back" || b.Kind == "Bar")) add(p.Name, null, true, L.T("There is no way back from this page with the mouse."));
                if (p.Name == "Search" && !seen.Any(b => b.Kind == "Field")) add(p.Name, null, true, L.T("The Search page has no search line."));
                List<Block> use = seen.Where(b => b.Kind == "Button" || b.Kind == "Switch").ToList();
                for (int i = 0; i < use.Count; i++) for (int k = i + 1; k < use.Count; k++) { Rect r = Rect.Intersect(use[i].Box, use[k].Box); if (!r.IsEmpty && r.Width * r.Height > 60) add(p.Name, use[k], true, L.F("\"{0}\" lies on \"{1}\".", Called(use[k]), Called(use[i]))); }
            }
            foreach (Block b in t.Frame) One(t, null, b, add);
            if (!t.Frame.Any(b => b.Kind == "Bar") && t.Pages.Any(p => !p.Blocks.Any(b => b.Kind == "Bar"))) add("", null, true, L.T("There is no bar, so the pages cannot be reached with the mouse."));
            return all;
        }

        static void One(Theme t, Page p, Block b, Action<string, Block, bool, string> add)
        {
            string page = p == null ? "" : p.Name;
            Rect r = b.Box;
            if (r.Right < 8 || r.Bottom < 8 || r.Left > Theme.Wide - 8 || r.Top > Theme.High - 8) add(page, b, true, L.F("\"{0}\" is outside the page.", Called(b)));
            else if (b.Kind != "Picture" && b.Kind != "Art" && b.Kind != "Box" && b.Kind != "Scene" && (r.Left < -1 || r.Top < -1 || r.Right > Theme.Wide + 1 || r.Bottom > Theme.High + 1)) add(page, b, true, L.F("\"{0}\" is cut by the edge of the page.", Called(b)));
            if (b.Go != "" && b.Go != "Play" && b.Go != "Back" && b.Go != "Like" && b.Go != "Options" && !t.Pages.Any(x => x.Name == b.Go)) add(page, b, true, L.F("\"{0}\" opens the page \"{1}\", which does not exist.", Called(b), b.Go));
            if ((b.Kind == "Text" || b.Kind == "Button" || b.Kind == "Switch") && b.Size < 18) add(page, b, false, L.F("\"{0}\" is very small on a TV.", Called(b)));
            if (b.Picture != "" && !t.Files.ContainsKey(b.Picture)) add(page, b, true, L.F("The picture of \"{0}\" is missing.", Called(b)));
            if (b.Kind == "Text" && b.Text.IndexOf('{') < 0 && b.Text != "")
            {
                System.Windows.Controls.TextBlock m = new System.Windows.Controls.TextBlock { Text = b.Text, FontSize = b.Size, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily(b.Face == "Title" ? t.TitleFont : t.BodyFont), FontWeight = b.Bold ? FontWeights.Bold : FontWeights.Normal };
                if (b.Lead > 0) m.LineHeight = b.Lead;
                m.Measure(new Size(b.W, 9999));
                if (m.DesiredSize.Height > b.H + 3) add(page, b, true, L.F("\"{0}\" does not fit in its place.", Called(b)));
            }
        }

        public static string Called(Block b)
        {
            string s = b.Name != "" ? b.Name : b.Kind == "Text" || b.Kind == "Button" || b.Kind == "Switch" ? (b.Text != "" ? b.Text : b.Go) : "";
            if (s == "") s = L.T(b.Kind) + (b.Style != "" && b.Kind != "Button" ? "  ·  " + L.T(b.Style) : "");
            return s.Length > 30 ? s.Substring(0, 29) + "\u2026" : s;
        }
    }
}
