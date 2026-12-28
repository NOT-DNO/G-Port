using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>A look, its colour, and the music that belongs to it. The look (the pages) and the colour are chosen apart from each other.</summary>
    public class Theme
    {
        public string Name;
        public Color Top, Bottom, Glow1, Glow2, Accent;
        public Color Rim1, Rim2;    // the metal edge of panels, and the light streaks
        public int Root;            // MIDI note
        public int[][] Chords;      // semitones above the root
        public float Brightness;    // 0..1, how open the sound is

        public Color Silk1 = Color.FromRgb(101, 111, 126), Silk2 = Color.FromRgb(221, 226, 234); // the waves of the welcome screen; the setup program has the same: COLOURS in its gfx.h
        public Color Edge = Colors.White;   // around what is selected
        public Color Air = Color.FromRgb(140, 199, 234), Ink = Color.FromRgb(16, 37, 43); // the sky of the Sky theme, and what is written on it
        public Color Sun = Color.FromRgb(255, 183, 101); // the arc of light of the Horizon theme
        public string Colour;               // which of the Colours it has
        public Theme Song;                  // whose music it plays

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

        public static readonly Theme[] All =
        {
            new Theme { Name = "Midnight", Top = C("#131A2E"), Bottom = C("#07090F"), Glow1 = C("#1450E6"), Glow2 = C("#12A5D8"), Rim1 = C("#F6E7C8"), Rim2 = C("#8F7346"), Accent = C("#4C9BFF"), Root = 50, Brightness = 0.34f,
                Chords = new[] { new[] { 0, 7, 14, 16 }, new[] { -3, 4, 12, 19 }, new[] { 5, 12, 16, 21 }, new[] { -5, 7, 11, 14 }, new[] { 0, 4, 11, 19 }, new[] { -7, 5, 9, 16 } } },
            new Theme { Name = "Ember", Top = C("#33140F"), Bottom = C("#0C0504"), Glow1 = C("#FF6A2B"), Glow2 = C("#D92C4E"), Rim1 = C("#FFE0C2"), Rim2 = C("#A5512F"), Accent = C("#FF8A4C"), Root = 48, Brightness = 0.26f,
                Chords = new[] { new[] { 0, 7, 10, 15 }, new[] { -4, 8, 12, 15 }, new[] { 3, 10, 14, 19 }, new[] { -2, 5, 10, 14 }, new[] { 0, 3, 14, 19 }, new[] { -5, 7, 10, 17 } } },
            new Theme { Name = "Aurora", Top = C("#06302E"), Bottom = C("#030B0D"), Glow1 = C("#1FE0A0"), Glow2 = C("#2B8CFF"), Rim1 = C("#D6FFEF"), Rim2 = C("#2F8C74"), Accent = C("#35D6A4"), Root = 53, Brightness = 0.42f,
                Chords = new[] { new[] { 0, 7, 16, 18 }, new[] { 2, 9, 14, 18 }, new[] { -3, 4, 11, 19 }, new[] { 0, 11, 14, 19 }, new[] { 2, 6, 14, 21 }, new[] { -5, 7, 14, 16 } } },
            new Theme { Name = "Violet", Top = C("#24114A"), Bottom = C("#08040F"), Glow1 = C("#9B4DFF"), Glow2 = C("#FF4FA3"), Rim1 = C("#F1DDFF"), Rim2 = C("#8455B8"), Accent = C("#B07CFF"), Root = 49, Brightness = 0.32f,
                Chords = new[] { new[] { 0, 7, 11, 16 }, new[] { -4, 3, 12, 16 }, new[] { 5, 8, 15, 19 }, new[] { -2, 7, 10, 17 }, new[] { 0, 4, 14, 19 }, new[] { -7, 5, 12, 15 } } },
            new Theme { Name = "Graphite", Top = C("#2A2E36"), Bottom = C("#0A0B0D"), Glow1 = C("#8A95A8"), Glow2 = C("#5B6678"), Rim1 = C("#FFFFFF"), Rim2 = C("#76808F"), Accent = C("#D5DCE8"), Root = 46, Brightness = 0.22f,
                Chords = new[] { new[] { 0, 7, 12, 14 }, new[] { -5, 7, 14, 17 }, new[] { 3, 10, 12, 19 }, new[] { -2, 5, 12, 14 } } },
            // The only light one: see SkyPaint and Ui.Dress.
            new Theme { Name = "Sky", Top = C("#1C2A33"), Bottom = C("#06090C"), Glow1 = C("#7FA6C4"), Glow2 = C("#D8C49A"), Rim1 = C("#FFFFFF"), Rim2 = C("#8D99AB"), Accent = C("#C9D6E8"), Root = 50, Brightness = 0.46f,
                Chords = new[] { new[] { 0, 7, 14, 16 }, new[] { 5, 12, 16, 21 }, new[] { -3, 7, 12, 16 }, new[] { 5, 9, 16, 19 }, new[] { -5, 7, 11, 19 }, new[] { 0, 7, 11, 16 } } },
            // Evening: pictures in the last light, and one arc of light that goes along from page to page. See Evening.
            new Theme { Name = "Horizon", Top = C("#251B30"), Bottom = C("#0F0B14"), Glow1 = C("#C4603A"), Glow2 = C("#8A5AA8"), Rim1 = C("#FFFFFF"), Rim2 = C("#CFC8D6"), Accent = C("#FFB765"), Root = 51, Brightness = 0.3f,
                Chords = new[] { new[] { 0, 7, 11, 14 }, new[] { -3, 7, 12, 16 }, new[] { 5, 12, 16, 19 }, new[] { -5, 7, 14, 17 }, new[] { 2, 9, 12, 17 }, new[] { -7, 5, 12, 16 } } },
            // Everything is a tile, over the picture of the chosen game far out of focus. See Pane and Mist.
            new Theme { Name = "Tiles", Top = C("#14302F"), Bottom = C("#070B0C"), Glow1 = C("#3E9C90"), Glow2 = C("#7EE2D4"), Rim1 = C("#FFFFFF"), Rim2 = C("#B0BCBE"), Accent = C("#7EE2D4"), Root = 49, Brightness = 0.4f,
                Chords = new[] { new[] { 0, 7, 14, 16 }, new[] { -5, 7, 11, 16 }, new[] { -3, 4, 12, 19 }, new[] { 5, 12, 16, 19 }, new[] { 2, 9, 14, 17 }, new[] { -7, 5, 9, 19 } } },
            // Everything stands at the water and is seen in it once more. See Water and Shore.
            new Theme { Name = "Still water", Top = C("#1B1A18"), Bottom = C("#05070A"), Glow1 = C("#B9945A"), Glow2 = C("#5A7C8C"), Rim1 = C("#FFFFFF"), Rim2 = C("#BAB7B0"), Accent = C("#FFD98A"), Root = 48, Brightness = 0.3f,
                Chords = new[] { new[] { 0, 7, 12, 16 }, new[] { -3, 7, 12, 16 }, new[] { 5, 12, 16, 19 }, new[] { 0, 7, 14, 16 }, new[] { -5, 7, 11, 14 }, new[] { 5, 9, 16, 19 } } },
            // Ink at night, with a character of our own who carries a lantern. Its pages, pictures and effects are in the folder "themes": see StudioThemes and LanternFigure.
            new Theme { Name = "Shizuka Night", Top = C("#1B2532"), Bottom = C("#0A0D13"), Glow1 = C("#5E80A8"), Glow2 = C("#DB3226"), Rim1 = C("#F0F3F7"), Rim2 = C("#8FB0D6"), Accent = C("#DB3226"), Root = 45, Brightness = 0.3f,
                Chords = new[] { new[] { 0, 7, 12, 15 }, new[] { -4, 8, 12, 15 }, new[] { 3, 10, 15, 19 }, new[] { -2, 5, 10, 14 } } }
        };

        /// <summary>What can be chosen. A new user has Classic: see Settings.</summary>
        public static readonly string[] Looks = new[] { "Classic", StudioThemes.Night, "Still water", "Tiles", "Sky", "Horizon" }.Where(x => !StudioThemes.Is(x) || StudioThemes.There).ToArray();

        public static readonly Theme[] Colours =
        {
            new Theme { Name = "White", Top = C("#182436"), Bottom = C("#05080D"), Glow1 = C("#5C8FC7"), Glow2 = C("#C79A6B"), Rim1 = C("#FFFFFF"), Rim2 = C("#8FA3B8"), Accent = C("#72DBFF"), Song = Old("Graphite") },
            new Theme { Name = "Red", Top = C("#2E1216"), Bottom = C("#0A0506"), Glow1 = C("#E6323C"), Glow2 = C("#FF6A5A"), Rim1 = C("#FF7A7E"), Rim2 = C("#A3242C"), Accent = C("#FF5C62"), Edge = C("#FF4A50"), Silk1 = C("#961A22"), Silk2 = C("#FF3A40"), Song = Old("Ember") },
            new Theme { Name = "Pink", Top = C("#33142A"), Bottom = C("#0B050A"), Glow1 = C("#E64AA0"), Glow2 = C("#FF8CC8"), Rim1 = C("#FFA0C8"), Rim2 = C("#B84078"), Accent = C("#FF80B8"), Edge = C("#FF70AC"), Silk1 = C("#AC345E"), Silk2 = C("#FF6CA6"), Song = Old("Violet") },
            new Theme { Name = "Gold", Top = C("#2B220F"), Bottom = C("#0A0804"), Glow1 = C("#E0A83A"), Glow2 = C("#FFDC8A"), Rim1 = C("#FFDE94"), Rim2 = C("#A67C28"), Accent = C("#FFD166"), Edge = C("#FFCB52"), Silk1 = C("#8A641E"), Silk2 = C("#FFCE5C"), Song = Old("Midnight") },
            new Theme { Name = "Green", Top = C("#16290D"), Bottom = C("#060A04"), Glow1 = C("#5FC02E"), Glow2 = C("#B4F07A"), Rim1 = C("#C2F59A"), Rim2 = C("#4F8F2C"), Accent = C("#8FE85A"), Edge = C("#7EE04A"), Silk1 = C("#2F7A1C"), Silk2 = C("#7EE04A"), Song = Old("Aurora") },
            Dyed("Midnight", "#244A92", "#5C9EFF"), Dyed("Ember", "#964820", "#FF9250"), Dyed("Aurora", "#167058", "#42E2AC"), Dyed("Violet", "#583698", "#B880FF"), Dyed("Graphite", "#3E444E", "#848C98")
        };

        static Theme Old(string name) { return All.First(t => t.Name == name); }
        static Theme Dyed(string name, string silk1, string silk2)
        {
            Theme t = (Theme)Old(name).MemberwiseClone();
            t.Silk1 = C(silk1);
            t.Silk2 = C(silk2);
            t.Edge = t.Accent;
            t.Song = Old(name);
            return t;
        }

        public static string LookOf(string name) { return Looks.Contains(name) ? name : "Classic"; }

        /// <summary>Up to 3.9.2 a colour was a theme of its own, so its name can still be there.</summary>
        public static string ColourOf(Settings o)
        {
            Theme c = Colours.FirstOrDefault(t => t.Name == o.Color) ?? Colours.FirstOrDefault(t => t.Name == o.Theme);
            return c != null ? c.Name : o.Theme == "Tiles" ? "Aurora" : o.Theme == "Still water" ? "Gold" : "White"; // the tiles were made in mint, the water in gold
        }

        static Theme last;

        /// <summary>The chosen look in the chosen colour.</summary>
        public static Theme Get(Settings o)
        {
            string look = LookOf(o.Theme), colour = ColourOf(o);
            if (last != null && last.Name == look && last.Colour == colour) return last;
            Theme c = Colours.First(t => t.Name == colour), t2 = (Theme)c.MemberwiseClone();
            if (look != "Classic")
            {
                Theme own = Old(look);
                t2.Song = own;
                if (colour == "White") { t2.Top = own.Top; t2.Bottom = own.Bottom; t2.Glow1 = own.Glow1; t2.Glow2 = own.Glow2; t2.Rim1 = own.Rim1; t2.Rim2 = own.Rim2; }
            }
            t2.Name = look;
            t2.Colour = colour;
            int air = Array.IndexOf(airs, colour);
            if (air >= 0) { t2.Air = C(airs[air + 1]); t2.Ink = C(airs[air + 2]); }
            t2.Sun = look == "Still water" ? GlintOf(colour) : look == "Tiles" ? FrameOf(colour) : SunOf(colour);
            return last = t2;
        }

        static readonly string[] airs = { "White", "#8CC7EA", "#10252B", "Red", "#EBA79D", "#2F1215", "Pink", "#EDABC8", "#2F1424", "Gold", "#E7C473", "#2C220C", "Green", "#A6D68A", "#13260B", "Midnight", "#8FB1E8", "#111D38", "Ember", "#EEB084", "#30170A", "Aurora", "#8AD2B6", "#0B2A22", "Violet", "#B9A1E8", "#21143A", "Graphite", "#AEB9C6", "#1A1F26" };
        /// <summary>The sky in this colour.</summary>
        public static Color AirOf(string colour) { return C(airs[Array.IndexOf(airs, colour) + 1]); }

        static readonly string[] suns = { "White", "#E8E6EC", "Red", "#FF6B5E", "Pink", "#F36FAE", "Gold", "#FFB765", "Green", "#7ED957", "Midnight", "#5CA8FF", "Ember", "#FF8B4A", "Aurora", "#4FD6A5", "Violet", "#B18AFF", "Graphite", "#8B93A5" };
        static readonly string[] frames = { "White", "#F0F0F0", "Red", "#FF6B63", "Pink", "#FA7EB4", "Gold", "#FFC456", "Green", "#8CE05E", "Midnight", "#68A4FF", "Ember", "#FF9254", "Aurora", "#7EE2D4", "Violet", "#B68CFF", "Graphite", "#96A2B2" };
        /// <summary>The frame round the chosen tile in this colour.</summary>
        public static Color FrameOf(string colour) { return C(frames[Array.IndexOf(frames, colour) + 1]); }
        /// <summary>The line at the water in this colour.</summary>
        public static Color GlintOf(string colour) { return colour == "Gold" ? Color.FromRgb(255, 217, 138) : FrameOf(colour); }
        /// <summary>The light on the horizon in this colour.</summary>
        public static Color SunOf(string colour) { return C(suns[Array.IndexOf(suns, colour) + 1]); }
    }

    public static class Glyph // Segoe MDL2 Assets, part of Windows
    {
        public const string Search = "\uE721", Settings = "\uE713", Power = "\uE7E8", Heart = "\uEB51", HeartFull = "\uEB52", More = "\uE712",
            Library = "\uE8F1", Add = "\uE710", Play = "\uE768", Close = "\uE711", Folder = "\uE8B7", Picture = "\uE8B9", Music = "\uE8D6",
            Edit = "\uE70F", Hide = "\uED1A", Show = "\uE7B3", Refresh = "\uE72C", Sort = "\uE8CB", Apps = "\uE71D", Game = "\uE7FC",
            Moon = "\uE708", Delete = "\uE74D", Check = "\uE73E", Minimize = "\uE921", Code = "\uE943", Paint = "\uE790", Sound = "\uE767",
            Info = "\uE946", Switch = "\uE8AB", Back = "\uE72B", Backspace = "\uE750", Screen = "\uE7F4", Home = "\uE80F";
    }

    public static class Ui
    {
        /// <summary>Edge colour of panels and focus rings. Its stops change with the theme, so everything using it follows.</summary>
        public static readonly LinearGradientBrush Rim = new LinearGradientBrush(Colors.White, Colors.Gray, 35);
        public static readonly SolidColorBrush RimDark = new SolidColorBrush(Colors.Gray), RimLight = new SolidColorBrush(Colors.White),
            Edge = new SolidColorBrush(Colors.White); // around what is selected

        public static void SetRim(Theme t)
        {
            Rim.GradientStops[0].Color = t.Rim1;
            Rim.GradientStops[1].Color = t.Rim2;
            RimLight.Color = t.Rim1;
            Edge.Color = t.Edge;
            foreach (Action d in dyes) d();
            RimDark.Color = Color.FromRgb((byte)(t.Rim2.R * 0.7), (byte)(t.Rim2.G * 0.7), (byte)(t.Rim2.B * 0.7));
        }

        /// <summary>The pages are light, with dark words: the Sky theme, except over its dark starter.</summary>
        public static bool Airy { get; private set; }

        /// <summary>The pages lie in the evening: the Horizon theme, except over its starter.</summary>
        public static bool Dusk { get; private set; }

        /// <summary>The Tiles theme, except over its starter. It is a dark one too, so Dusk is on as well.</summary>
        public static bool Tiled { get; private set; }

        /// <summary>The Still water theme, except over its starter. Dusk is on as well.</summary>
        public static bool Calm { get; private set; }

        /// <summary>Text over more than one line, up to this height.</summary>
        public static TextBlock Lines(string s, double size, double high, Brush b, FontFamily f)
        {
            TextBlock t = Quote(Text(s, size, b, f));
            t.TextWrapping = TextWrapping.Wrap;
            t.LineHeight = Math.Round(size * 1.3);
            t.MaxHeight = high;
            return t;
        }

        /// <summary>Gives every shared brush its colour. They are never frozen, so whatever uses one changes with it.</summary>
        public static void Dress(Theme t, bool airy, bool dusk = false, bool tiled = false, bool calm = false)
        {
            Airy = airy;
            Dusk = dusk || tiled || calm;
            Calm = calm;
            Tiled = tiled;
            Color w = airy ? t.Ink : Colors.White;
            White.Color = w;
            Soft.Color = Fade(w, (byte)(airy ? 205 : 190));
            Dim.Color = Fade(w, (byte)(airy ? 165 : 125));
            Panel.Color = Color.FromArgb((byte)(airy ? 150 : 28), 255, 255, 255);
            PanelStrong.Color = Color.FromArgb((byte)(airy ? 238 : 62), 255, 255, 255);
            Dark.Color = airy ? Colors.White : Color.FromRgb(12, 15, 22);
            Line.Color = Fade(w, (byte)(airy ? 44 : 62));
            Plate.Color = airy ? Color.FromArgb(252, (byte)((t.Air.R + 255) / 2), (byte)((t.Air.G + 255) / 2), (byte)((t.Air.B + 255) / 2)) : Color.FromArgb(248, 13, 17, 27);
            Veil.Color = airy ? Fade(t.Air, 120) : Color.FromArgb(120, 0, 0, 0);
            Fog.Color = airy ? Color.FromArgb(165, 255, 255, 255) : Color.FromArgb(110, 0, 0, 0);
            Rim.GradientStops[0].Color = airy ? t.Ink : t.Rim1;
            Rim.GradientStops[1].Color = airy ? t.Ink : t.Rim2;
            RimLight.Color = airy ? t.Ink : t.Rim1;
            Edge.Color = airy ? t.Ink : t.Edge;
            if (tiled)
            {
                White.Color = Color.FromRgb(246, 248, 248);
                Soft.Color = Color.FromRgb(176, 188, 190);
                Dim.Color = Color.FromRgb(140, 152, 155);
                Panel.Color = Color.FromArgb(205, 48, 57, 61);
                PanelStrong.Color = Color.FromArgb(240, 78, 91, 96);
                Dark.Color = Color.FromRgb(10, 20, 22);
                Line.Color = Color.FromArgb(38, 255, 255, 255);
                Plate.Color = Color.FromArgb(250, 15, 21, 24);
                Veil.Color = Color.FromArgb(150, 5, 8, 9);
                Fog.Color = Color.FromArgb(168, 8, 12, 13);
                Rim.GradientStops[0].Color = RimLight.Color = Colors.White;
                Rim.GradientStops[1].Color = Color.FromRgb(176, 188, 190);
                Edge.Color = Ring.Color = t.Sun;
                Tints.Dye(t.Sun);
            }
            if (calm)
            {
                White.Color = Color.FromRgb(250, 247, 240);
                Soft.Color = Color.FromRgb(186, 183, 176);
                Dim.Color = Color.FromRgb(150, 147, 141);
                Panel.Color = Color.FromArgb(70, 200, 196, 188);
                PanelStrong.Color = Color.FromArgb(110, 216, 212, 204);
                Dark.Color = Color.FromRgb(20, 18, 14);
                Line.Color = Color.FromArgb(38, 255, 250, 240);
                Plate.Color = Color.FromArgb(250, 12, 15, 19);
                Veil.Color = Color.FromArgb(160, 5, 7, 10);
                Fog.Color = Color.FromArgb(172, 5, 7, 10);
                Rim.GradientStops[0].Color = RimLight.Color = Colors.White;
                Rim.GradientStops[1].Color = Color.FromRgb(186, 183, 176);
                Edge.Color = Ring.Color = t.Sun;
                Tints.Dye(t.Sun);
                Shoreline.Dye(t.Sun);
            }
            if (!dusk) return;
            // The same evening in every colour: only the light itself takes the chosen one.
            Soft.Color = Color.FromRgb(180, 184, 192);
            Dim.Color = Color.FromRgb(138, 142, 151);
            Panel.Color = Color.FromArgb(204, 37, 40, 47);
            PanelStrong.Color = Color.FromArgb(240, 62, 66, 76);
            Dark.Color = Color.FromRgb(16, 18, 23);
            Line.Color = Color.FromArgb(38, 255, 255, 255);
            Plate.Color = Color.FromArgb(251, 21, 23, 29);
            Veil.Color = Color.FromArgb(150, 7, 8, 11);
            Fog.Color = Color.FromArgb(168, 11, 12, 16);
            Rim.GradientStops[0].Color = RimLight.Color = Colors.White;
            Rim.GradientStops[1].Color = Color.FromRgb(203, 206, 213);
            Edge.Color = t.Sun;
            Ring.Color = t.Colour == "White" ? Colors.White : t.Sun;
        }

        /// <summary>Menus, questions and messages over a page made with the Studio, in its colours.</summary>
        public static void Dress(GStudio.Theme t)
        {
            Color text = t.Ink("Text"), back = t.Ink("Back"), panel = t.Ink("Panel"), accent = t.Ink("Accent");
            White.Color = text;
            Soft.Color = Fade(text, 205);
            Dim.Color = t.Ink("Quiet");
            Panel.Color = Fade(text, 26);
            PanelStrong.Color = Fade(accent, 84);
            Dark.Color = back;
            Line.Color = Fade(t.Ink("Line"), 150);
            Plate.Color = Fade(panel, 252);
            Veil.Color = Fade(back, 160);
            Fog.Color = Fade(back, 150);
            Rim.GradientStops[0].Color = RimLight.Color = accent;
            Rim.GradientStops[1].Color = t.Ink("Line");
            Edge.Color = Ring.Color = accent;
        }

        static readonly List<Action> dyes = new List<Action>();

        /// <summary>Done now, and again whenever the chosen colour changes.</summary>
        public static void Follow(Action d) { dyes.Add(d); d(); }

        /// <summary>Something light, seen in the chosen colour. White leaves it as it is.</summary>
        public static Color Dye(Color c)
        {
            Color e = Edge.Color;
            return Color.FromArgb(c.A, (byte)(c.R * e.R / 255), (byte)(c.G * e.G / 255), (byte)(c.B * e.B / 255));
        }

        /// <summary>A brush for good that follows the chosen colour from now on. Not for ones made again and again.</summary>
        public static T Dyed<T>(T brush) where T : Brush
        {
            SolidColorBrush solid = brush as SolidColorBrush;
            GradientBrush g = brush as GradientBrush;
            Action d;
            if (solid != null) { Color c = solid.Color; d = () => solid.Color = Dye(c); }
            else { Color[] c = g.GradientStops.Select(x => x.Color).ToArray(); d = () => { for (int i = 0; i < c.Length; i++) g.GradientStops[i].Color = Dye(c[i]); }; }
            dyes.Add(d);
            d();
            return brush;
        }

        public static readonly FontFamily Light = new FontFamily("Bahnschrift Light, Segoe UI Light"), Normal = new FontFamily("Bahnschrift, Segoe UI"),
            Semi = new FontFamily("Bahnschrift, Segoe UI Semibold"), Icons = new FontFamily("Segoe MDL2 Assets");
        /// <summary>White is what is written with, and Dark what is written on White: in the Sky theme they change places. See Dress.</summary>
        public static readonly SolidColorBrush White = Live(255, 255, 255, 255), Soft = Live(190, 255, 255, 255), Dim = Live(125, 255, 255, 255),
            Panel = Live(28, 255, 255, 255), PanelStrong = Live(62, 255, 255, 255), Dark = Live(255, 12, 15, 22),
            Line = Live(62, 255, 255, 255), Plate = Live(248, 13, 17, 27), Fog = Live(110, 0, 0, 0), Veil = Live(120, 0, 0, 0); // between things; menus; over the page while a game starts
        /// <summary>Around the chosen game in Horizon: white, or the chosen colour.</summary>
        public static readonly SolidColorBrush Ring = new SolidColorBrush(Colors.White);
        public static readonly Brush Clear = Solid(0, 0, 0, 0), Paper = Solid(255, 255, 255, 255); // Paper is white in every theme

        static SolidColorBrush Live(byte a, byte r, byte g, byte b) { return new SolidColorBrush(Color.FromArgb(a, r, g, b)); }

        /// <summary>Dark light around words over a picture. Dark words need none.</summary>
        public static Effect Halo(double wide, double strong) { return Airy || Dusk ? null : new DropShadowEffect { BlurRadius = wide, ShadowDepth = 0, Opacity = strong }; }

        public static SolidColorBrush Solid(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush x = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            x.Freeze();
            return x;
        }

        public static Color Fade(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        public static TextBlock Text(string s, double size, Brush b, FontFamily f)
        {
            TextBlock t = new TextBlock();
            t.Text = Lang.Name(s ?? "");
            t.FontSize = size;
            t.Foreground = b == Rim && Lang.Rtl ? RimLight : b; // Arabic is drawn word by word, and the gradient would start anew on each
            t.FontFamily = f;
            if (f == Semi) t.FontWeight = FontWeights.SemiBold;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        /// <summary>Longer text from elsewhere: on an Arabic page, Latin text is still laid out left to right, along the right edge.</summary>
        public static TextBlock Quote(TextBlock t)
        {
            bool foreign = Lang.Foreign(t.Text);
            if (foreign) t.FlowDirection = FlowDirection.LeftToRight; else t.ClearValue(FrameworkElement.FlowDirectionProperty);
            t.TextAlignment = foreign ? TextAlignment.Right : TextAlignment.Left;
            return t;
        }

        public static TextBlock Icon(string glyph, double size, Brush b)
        {
            TextBlock t = Text(glyph, size, b, Icons);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.TextTrimming = TextTrimming.None;
            return t;
        }

        public static T At<T>(T e, HorizontalAlignment h, VerticalAlignment v, double l, double t, double r, double b) where T : FrameworkElement
        {
            e.HorizontalAlignment = h;
            e.VerticalAlignment = v;
            e.Margin = new Thickness(l, t, r, b);
            return e;
        }

        /// <summary>Pictures, key symbols and the like look the same in every language, while the page around them is mirrored.</summary>
        public static T Unmirrored<T>(T e) where T : FrameworkElement { e.FlowDirection = FlowDirection.LeftToRight; return e; }

        public static StackPanel Row(params UIElement[] items)
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (UIElement i in items) p.Children.Add(i);
            return p;
        }

        static readonly IEasingFunction Ease = MakeEase();
        static IEasingFunction MakeEase() { CubicEase e = new CubicEase { EasingMode = EasingMode.EaseOut }; e.Freeze(); return e; }

        public static void To(IAnimatable e, DependencyProperty p, double to, int ms) { To(e, p, to, ms, 0, null); }

        public static void To(IAnimatable e, DependencyProperty p, double to, int ms, int delay, Action done)
        {
            DoubleAnimation a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms));
            a.EasingFunction = Ease;
            a.BeginTime = TimeSpan.FromMilliseconds(delay);
            if (done != null) a.Completed += delegate { done(); };
            e.BeginAnimation(p, a);
        }

        public static void Loop(IAnimatable e, DependencyProperty p, double from, double to, double seconds) { e.BeginAnimation(p, Swing(from, to, seconds)); }

        /// <summary>The same, but it can be held still and set going again.</summary>
        public static AnimationClock LoopClock(IAnimatable e, DependencyProperty p, double from, double to, double seconds)
        {
            AnimationClock c = Swing(from, to, seconds).CreateClock();
            e.ApplyAnimationClock(p, c);
            return c;
        }

        /// <summary>Moves on and on, without turning round. It can be held still and set going again.</summary>
        public static AnimationClock RollClock(IAnimatable e, DependencyProperty p, double from, double to, double seconds, int? frames = null)
        {
            DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { RepeatBehavior = RepeatBehavior.Forever };
            if (frames != null) Timeline.SetDesiredFrameRate(a, frames);
            AnimationClock c = a.CreateClock();
            e.ApplyAnimationClock(p, c);
            return c;
        }

        static DoubleAnimation Swing(double from, double to, double seconds)
        {
            DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds));
            a.AutoReverse = true;
            a.RepeatBehavior = RepeatBehavior.Forever;
            a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            Timeline.SetDesiredFrameRate(a, 30);
            return a;
        }

        /// <summary>From where it is now to another value, starting and stopping softly.</summary>
        public static void Glide(IAnimatable e, DependencyProperty p, double to, int ms, Action done)
        {
            DoubleAnimation a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            if (done != null) a.Completed += delegate { done(); };
            e.BeginAnimation(p, a);
        }

        public static void After(int ms, Action a)
        {
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        /// <summary>Calls <paramref name="click"/> when the element is left-clicked.</summary>
        /// <summary>Tells when the pointer comes and goes. A page that opens under a pointer that lies still is left alone.</summary>
        public static void OnHover(FrameworkElement e, Action<bool> over)
        {
            e.MouseEnter += delegate { if (Shell.MouseMoved) over(true); };
            e.MouseLeave += delegate { over(false); };
        }

        public static void OnClick(FrameworkElement e, Action click)
        {
            e.MouseLeftButtonUp += delegate(object o, System.Windows.Input.MouseButtonEventArgs a) { a.Handled = true; click(); };
        }
    }

    /// <summary>Decodes pictures off the UI thread and keeps recent ones.</summary>
    public static class Images
    {
        const long Limit = 96L * 1024 * 1024; // enough for every cover on a few pages
        static readonly Dictionary<string, BitmapSource> Cache = new Dictionary<string, BitmapSource>();
        static readonly LinkedList<string> Order = new LinkedList<string>(); // least recently used first
        static long held;
        public static long Held { get { return held; } }

        static long Size(BitmapSource b) { return (long)b.PixelWidth * b.PixelHeight * 4; }

        static void Keep(string key, BitmapSource b)
        {
            if (Cache.ContainsKey(key)) return;
            Cache[key] = b;
            Order.AddLast(key);
            held += Size(b);
            Trim(Limit);
        }

        /// <summary>Lets go of the oldest ones. What is on a page stays there.</summary>
        public static void Trim(long to)
        {
            while (held > to && Order.Count > 1)
            {
                string old = Order.First.Value;
                Order.RemoveFirst();
                held -= Size(Cache[old]);
                Cache.Remove(old);
            }
        }

        public static void Load(string path, int width, Action<BitmapSource> done)
        {
            if (path == null) { done(null); return; }
            if (width >= 900) path = Upscaler.Better(path);
            string key;
            try { key = path + "|" + width + "|" + File.GetLastWriteTimeUtc(path).Ticks; }
            catch (Exception) { done(null); return; }
            BitmapSource hit;
            if (Cache.TryGetValue(key, out hit)) { Order.Remove(key); Order.AddLast(key); done(hit); return; }

            Dispatcher ui = Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource b = null;
                try
                {
                    BitmapImage i = new BitmapImage();
                    using (MemoryStream m = new MemoryStream(File.ReadAllBytes(path)))
                    {
                        // Never larger than the file: that would only fill memory.
                        int real = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0].PixelWidth;
                        m.Position = 0;
                        i.BeginInit();
                        i.CacheOption = BitmapCacheOption.OnLoad;
                        i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                        if (width < real) i.DecodePixelWidth = width;
                        i.StreamSource = m;
                        i.EndInit();
                    }
                    i.Freeze();
                    b = i;
                }
                catch (Exception e) { Log.Error("Decoding " + path, e); }
                ui.BeginInvoke(new Action(delegate
                {
                    if (b != null) Keep(key, b);
                    done(b);
                }));
            });
        }
    }

    /// <summary>A rounded game picture. Falls back to a coloured card with the title when there is no art.</summary>
    public class Card : Grid
    {
        readonly Border art = new Border(), ring = new Border();
        readonly TextBlock label, glyph, badge;
        readonly Border badgeBox;
        readonly Image icon = new Image();
        readonly ScaleTransform scale = new ScaleTransform(1, 1);
        readonly double radius;
        int ticket;
        /// <summary>How much of the cover does not fit on the card, 0 to 1.</summary>
        public double Cut { get; private set; }
        public Game Game;
        /// <summary>Crops tall covers from the bottom, where the title rarely is.</summary>
        public bool KeepTop;

        public Card(double cornerRadius)
        {
            radius = cornerRadius;
            art.CornerRadius = new CornerRadius(radius);
            Ui.Unmirrored(art);
            ring.CornerRadius = new CornerRadius(radius + 2);
            ring.BorderThickness = new Thickness(3);
            ring.BorderBrush = Ui.Rim;
            ring.Margin = new Thickness(-3);
            ring.Opacity = 0;
            if (Ui.Airy) { ring.BorderBrush = Ui.Paper; ring.BorderThickness = new Thickness(6); ring.Margin = new Thickness(-6); ring.CornerRadius = new CornerRadius(radius + 5); Children.Add(Shade.Under()); }
            if (Ui.Tiled || Ui.Calm) { ring.BorderBrush = Ui.Ring; ring.BorderThickness = new Thickness(4); ring.Margin = new Thickness(-6); ring.CornerRadius = new CornerRadius(radius + 6); }
            else if (Ui.Dusk) { ring.BorderBrush = Ui.Ring; ring.BorderThickness = new Thickness(5); ring.Margin = new Thickness(-5); ring.CornerRadius = new CornerRadius(radius + 4); }
            label = Ui.Text("", 21, Ui.Paper, Ui.Semi);
            label.TextWrapping = TextWrapping.Wrap;
            label.TextAlignment = TextAlignment.Center;
            label.Margin = new Thickness(12);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            glyph = Ui.Icon("", 48, Ui.White);
            icon.Stretch = Stretch.Uniform;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            badge = Ui.Text("", 15, Ui.Paper, Ui.Semi);
            badgeBox = new Border { CornerRadius = new CornerRadius(8), Background = Ui.Solid(190, 8, 10, 16), Padding = new Thickness(9, 3, 9, 5), Child = badge };
            Ui.At(badgeBox, HorizontalAlignment.Left, VerticalAlignment.Bottom, 10, 0, 10, 10);
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = scale;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            foreach (UIElement e in new UIElement[] { art, icon, label, glyph, badgeBox, ring }) Children.Add(e);
            Background = Ui.Clear;
            Cursor = System.Windows.Input.Cursors.Hand;
        }

        public void ShowGame(Game g, int decode, string badgeText)
        {
            Game = g;
            int mine = ++ticket;
            glyph.Text = "";
            icon.Source = null;
            Cut = 0;
            art.Child = null;
            label.Text = Lang.Name(g.Title);
            badge.Text = Lang.Name(badgeText ?? "");
            badgeBox.Visibility = string.IsNullOrEmpty(badgeText) ? Visibility.Collapsed : Visibility.Visible;
            art.Background = Plain(g.Title);
            string path = g.CoverPath;
            bool small = path != null && path.EndsWith("_icon.png");
            Images.Load(path, small ? 256 : decode, b =>
            {
                if (mine != ticket || b == null) return;
                if (small)
                {
                    icon.Source = b;
                    bool wide = b.PixelWidth > b.PixelHeight * 1.3;
                    icon.Margin = new Thickness(wide ? 8 : KeepTop ? Width * 0.23 : 24);
                    label.Text = "";
                    return;
                }
                label.Text = "";
                double shape = (double)b.PixelHeight / b.PixelWidth, want = Height / Width;
                double cut = 1 - Math.Min(shape / want, want / shape);
                if (cut > (Ui.Dusk ? 0.2 : 0.06))
                {
                    // Another shape than the card: the whole cover, on a wash of its own colours.
                    double k = 48.0 / b.PixelWidth;
                    ImageBrush wash = new ImageBrush(Backdrop.Soften(new TransformedBitmap(b, new ScaleTransform(k, k)))) { Stretch = Stretch.Fill };
                    wash.Freeze();
                    art.Background = wash;
                    art.Child = new Border { CornerRadius = art.CornerRadius, Background = Ui.Solid(135, 6, 9, 15) }; // so the cover stands out
                    icon.Margin = new Thickness(0);
                    icon.Source = b;
                    return;
                }
                Cut = cut;
                ImageBrush brush = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = KeepTop ? AlignmentY.Top : AlignmentY.Center };
                brush.Freeze();
                art.Background = brush;
            });
        }

        public void ShowAction(string glyphText, string text)
        {
            Game = null;
            ticket++;
            art.Child = null;
            icon.Source = null;
            label.Text = "";
            badgeBox.Visibility = Visibility.Collapsed;
            glyph.Text = glyphText;
            art.Background = Ui.PanelStrong;
            ToolTip = null;
        }

        internal static Brush Plain(string title)
        {
            int h = 17;
            foreach (char c in title ?? "") h = unchecked(h * 31 + c);
            Color a = Hue((h & 0x7fffffff) % 360, 0.42, 0.42), b = Hue(((h & 0x7fffffff) + 45) % 360, 0.5, 0.2);
            LinearGradientBrush g = new LinearGradientBrush(a, b, 55);
            g.Freeze();
            return g;
        }

        static Color Hue(double h, double s, double v)
        {
            double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c, r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
        }

        public void Focused(bool on, double grow)
        {
            Ui.To(ring, OpacityProperty, on ? 1 : 0, 160);
            Ui.To(scale, ScaleTransform.ScaleXProperty, on ? grow : 1, 200);
            Ui.To(scale, ScaleTransform.ScaleYProperty, on ? grow : 1, 200);
            Panel.SetZIndex(this, on ? 5 : 0);
        }
    }

    /// <summary>A pill or round button that shows controller focus.</summary>
    public class Pill : Border
    {
        readonly TextBlock icon, text;
        public Action Click;
        public Action Hover;
        bool focused, strong;
        System.Windows.Shapes.Path art;

        /// <summary>The corners of every button and settings row; a resource, so they follow the theme at once.</summary>
        public const string Corner = "PillCorner", RowCorner = "RowCorner";
        static Pill() { if (!Application.Current.Resources.Contains(Corner)) Shape("Classic"); }
        static bool airy;
        static readonly Effect Shadow = MakeShadow();
        static Effect MakeShadow() { DropShadowEffect e = new DropShadowEffect { Color = Color.FromRgb(43, 95, 117), BlurRadius = 22, ShadowDepth = 7, Direction = 270, Opacity = 0.3, RenderingBias = RenderingBias.Performance }; e.Freeze(); return e; }
        /// <summary>Marks the buttons that have the shape of the theme, and not one of their own.</summary>
        public const string TagCorner = "TagCorner";
        /// <summary>Every theme has buttons of its own shape.</summary>
        public static void Shape(string theme)
        {
            airy = theme == "Sky";
            bool ink = StudioThemes.Is(theme);
            ResourceDictionary r = Application.Current.Resources;
            r[TagCorner] = new CornerRadius(6);
            r[Corner] = new CornerRadius(theme == "Tiles" ? 20 : theme == "Still water" ? 12 : ink ? 6 : 34);
            r[RowCorner] = new CornerRadius(theme == "Tiles" ? 24 : theme == "Still water" ? 12 : ink ? 6 : 18);
        }
        /// <summary>Another theme, another shape: the edge goes with it.</summary>
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == CornerRadiusProperty && text != null) Paint();
        }

        public Pill(string glyph, string caption, Action click)
        {
            Click = click;
            Height = 68;
            MinWidth = 68;
            SetResourceReference(CornerRadiusProperty, Corner);
            BorderThickness = new Thickness(3);
            Padding = caption == null ? new Thickness(0) : new Thickness(30, 0, 34, 0);
            Cursor = System.Windows.Input.Cursors.Hand;
            icon = Ui.Icon(glyph ?? "", 25, Ui.White);
            text = Ui.Text(caption, 25, Ui.White, Ui.Semi);
            if (glyph == null) icon.Visibility = Visibility.Collapsed;
            if (caption == null) text.Visibility = Visibility.Collapsed;
            else if (glyph != null) text.Margin = new Thickness(15, -3, 0, 0);
            StackPanel r = Ui.Row(icon, text);
            r.HorizontalAlignment = HorizontalAlignment.Center;
            Child = r;
            Ui.OnClick(this, () => { if (Click != null) Click(); });
            MouseEnter += delegate { if (Shell.MouseMoved && Hover != null) Hover(); };
            Ui.OnHover(this, on => Over = on);
            if (Ui.Dusk) Evening(); else Paint();
        }

        /// <summary>The size and shape it has in the Horizon theme.</summary>
        public Pill Evening(double high = 56, double size = 21, double side = 31)
        {
            Height = MinWidth = high;
            CornerRadius = new CornerRadius(Ui.Tiled ? Math.Round(high * 0.3) : high / 2);
            evening = true;
            icon.FontSize = size - 2;
            text.FontSize = size;
            if (text.Visibility == Visibility.Visible)
            {
                Padding = new Thickness(side, 0, side, 0);
                text.Margin = new Thickness(icon.Visibility == Visibility.Visible ? 15 : 0, -2, 0, 0);
            }
            Paint();
            return this;
        }

        bool evening;
        /// <summary>Back to the size and shape of the other themes, for a button that stays when the theme changes.</summary>
        public void Plain()
        {
            if (!evening) return;
            evening = false;
            Height = MinWidth = 68;
            SetResourceReference(CornerRadiusProperty, Corner);
            icon.FontSize = text.FontSize = 25;
            if (text.Visibility == Visibility.Visible)
            {
                Padding = new Thickness(30, 0, 34, 0);
                text.Margin = icon.Visibility == Visibility.Visible ? new Thickness(15, -3, 0, 0) : new Thickness(0);
            }
            Paint();
        }

        static readonly Pen Fine = MakeFine(), Glowing = new Pen(Ui.Edge, 3), Frame = new Pen(Ui.Ring, 3.5);
        static Pen MakeFine() { Pen p = new Pen(Ui.Solid(38, 255, 255, 255), 1.5); p.Freeze(); return p; }

        /// <summary>Horizon: evening glass with a very fine edge. The one that matters is white, and so is the one with the focus, with the light round it.</summary>
        protected override void OnRender(DrawingContext d)
        {
            if (!Ui.Dusk || dress != null) { base.OnRender(d); return; }
            if (Ui.Calm)
            {
                // No box: a word with the line of the water under it.
                bool gold = focused || first;
                d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight));
                Shoreline.Draw(d, ActualWidth, Math.Round(ActualHeight * 0.834), gold ? 2 : strong ? 1 : 0, over, Math.Min(24, ActualHeight * 0.34));
                return;
            }
            if (Ui.Tiled)
            {
                double rw = ActualWidth, rh = ActualHeight, rr = Math.Min(CornerRadius.TopLeft, rh / 2);
                d.DrawRoundedRectangle(Background, null, new Rect(0, 0, rw, rh), rr, rr);
                if (focused) d.DrawRoundedRectangle(null, Frame, new Rect(-5, -5, rw + 10, rh + 10), rr + 5, rr + 5);
                return;
            }
            double w = ActualWidth, h = ActualHeight, r = Math.Min(CornerRadius.TopLeft, h / 2), t = focused ? 1.5 : 0.75;
            d.DrawRoundedRectangle(Background, null, new Rect(0, 0, w, h), r, r);
            if (focused || !first) d.DrawRoundedRectangle(null, focused || over ? Glowing : Fine, new Rect(t, t, Math.Max(0, w - 2 * t), Math.Max(0, h - 2 * t)), r - t, r - t);
        }

        public string Caption { set { text.Text = Lang.Name(value); } }
        public string Icon { set { icon.Text = value; } }
        /// <summary>A drawn icon in place of a letter from the icon font.</summary>
        public System.Windows.Shapes.Path Art
        {
            set { art = value; icon.Visibility = Visibility.Collapsed; ((StackPanel)Child).Children.Insert(0, value); Paint(); }
        }
        Brush[] dress;
        /// <summary>Its own colours: filled, filled with focus, words, edge, edge with focus.</summary>
        public void Dress(params Brush[] colours) { dress = colours; Paint(); }
        /// <summary>One of several to choose from: the open one can have an edge.</summary>
        public bool Tab;
        bool first;
        /// <summary>The one that matters most is dark in the Sky theme, also without the focus.</summary>
        public bool First { get { return first; } set { if (value == first) return; first = value; Paint(); } }
        public bool Strong { get { return strong; } set { strong = value; Paint(); } }
        public bool HasFocus { get { return focused; } set { focused = value; Paint(); } }

        bool over;
        /// <summary>The pointer is on it.</summary>
        internal bool Over { get { return over; } set { if (value == over) return; over = value; Paint(); } }

        void Paint()
        {
            Background = focused ? Ui.White : strong ? Ui.PanelStrong : Ui.Panel;
            BorderBrush = focused ? (Brush)Ui.Rim : Ui.Clear;
            icon.Foreground = text.Foreground = focused ? Ui.Dark : Ui.White;
            Effect = airy && Ui.Airy && (strong || focused) && dress == null ? Shadow : null;
            if (airy && Ui.Airy)
            {
                bool dark = focused || first;
                Background = dark ? Ui.White : strong ? Ui.PanelStrong : Ui.Panel;
                BorderBrush = focused ? Ui.Paper : Ui.Clear;
                icon.Foreground = text.Foreground = dark ? Ui.Dark : Ui.White;
            }
            if (Ui.Dusk)
            {
                bool white = focused || first || (Ui.Tiled && strong && Tab);
                Background = white ? Ui.White : strong && Tab ? Ui.PanelStrong : Ui.Panel;
                BorderBrush = focused ? (Brush)Ui.Edge : Ui.Clear;
                icon.Foreground = text.Foreground = Ui.Calm ? (Brush)(focused || first || (strong && Tab) ? Ui.Ring : Ui.White) : white ? Ui.Dark : Ui.White;
                InvalidateVisual();
            }
            if (dress != null)
            {
                Background = dress[focused ? 1 : 0];
                BorderBrush = dress[focused ? 4 : 3];
                icon.Foreground = text.Foreground = dress[2];
            }
            if (over && !focused) Lighten();
            if (art != null) art.Stroke = icon.Foreground;
        }

        static readonly Brush Glass = Ui.Solid(72, 255, 255, 255);

        /// <summary>The pointer is on it, but it is not the chosen one: lighter, with an edge.</summary>
        void Lighten()
        {
            if (dress != null) { BorderBrush = dress[4]; return; }
            if (airy && Ui.Airy)
            {
                if (!first) { Background = Ui.Paper; BorderBrush = Ui.Line; }
                Effect = Shadow;
                return;
            }
            if (Ui.Calm) return; // see OnRender
            if (Ui.Tiled) { if (!first && !(strong && Tab)) Background = Ui.PanelStrong; return; }
            if (Ui.Dusk) { if (!first) Background = Glass; return; } // see OnRender
            Background = Glass;
            BorderBrush = Ui.Rim;
        }
    }

}
