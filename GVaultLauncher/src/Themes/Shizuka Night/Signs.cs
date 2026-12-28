using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace GStudio
{
    /// <summary>Which sign belongs to which button of a Studio theme. They are drawn in InkIcons.</summary>
    public static class Signs
    {
        static readonly Dictionary<int, string> glyphs = new Dictionary<int, string> { { 0xE80F, "Hub" }, { 0xE7FC, "Games" }, { 0xE71D, "Apps" }, { 0xE8F1, "Library" }, { 0xE719, "Store" }, { 0xE721, "Search" }, { 0xE713, "Settings" }, { 0xE77B, "Profile" }, { 0xE790, "Look" }, { 0xE7F4, "Background" }, { 0xE767, "Sound" }, { 0xE950, "Emulators" }, { 0xE7F8, "System" }, { 0xE946, "Credits" }, { 0xE768, "Play" }, { 0xEB51, "Like" }, { 0xEB52, "Unliked" }, { 0xE712, "Options" }, { 0xE72B, "Back" }, { 0xEC4F, "Music" }, { 0xE714, "Videos" }, { 0xE774, "Browser" }, { 0xE8B7, "Files" }, { 0xE7C8, "Recorder" } };
        public static FrameworkElement Of(int glyph, double size, bool onRed) { string n; if (!glyphs.TryGetValue(glyph, out n)) n = "Apps"; return new Image { Source = new DrawingImage(InkIcons.Draw(n, onRed)), Width = size, Height = size, Stretch = Stretch.Uniform }; }
        public static TextBlock Text(int glyph, double size, bool onRed = false) { TextBlock t = new TextBlock(); t.Inlines.Add(new InlineUIContainer(Of(glyph, size, onRed)) { BaselineAlignment = BaselineAlignment.Center }); return t; }
        /// <summary>A sign of ink whose white twin lies over it, for when its button turns red.</summary>
        public static TextBlock Text(int glyph, double size, bool onRed, out FrameworkElement twin)
        {
            twin = null; if (onRed) return Text(glyph, size, onRed);
            Grid both = new Grid(); both.Children.Add(Of(glyph, size, false)); both.Children.Add(twin = Of(glyph, size, true)); twin.Opacity = 0;
            TextBlock t = new TextBlock(); t.Inlines.Add(new InlineUIContainer(both) { BaselineAlignment = BaselineAlignment.Center }); return t;
        }
    }
}