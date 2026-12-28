using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>
    /// Ready-made pictures for a profile. build.ps1 puts every picture of the folder "logos" into the program, and those are offered.
    /// Without any, there are the shapes below, drawn in a box of 100 by 100.
    /// </summary>
    public class Logo
    {
        public string Id;
        public Color Light, Dark;
        public string Shape;
        public bool HasPicture;
        BitmapSource big, small;

        /// <summary>Read when it is first shown: there are many.</summary>
        public BitmapSource Picture(bool large) { return large ? big ?? (big = Read(420)) : small ?? (small = Read(200)); }

        BitmapSource Read(int width)
        {
            try
            {
                BitmapImage b = new BitmapImage();
                using (System.IO.Stream s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(Id))
                {
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    b.DecodePixelWidth = width;
                    b.StreamSource = s;
                    b.EndInit();
                }
                b.Freeze();
                return b;
            }
            catch (Exception e) { Log.Error("Reading " + Id, e); return null; }
        }

        static Logo L(string id, string light, string dark, string shape) { return new Logo { Id = Prefix + id, Light = (Color)ColorConverter.ConvertFromString(light), Dark = (Color)ColorConverter.ConvertFromString(dark), Shape = shape }; }

        /// <summary>Settings.Avatar holds one of these ids, or else the path of the user's own picture.</summary>
        public const string Prefix = "logo:";

        static readonly Logo[] Drawn =
        {
            L("pad", "#3E8BFF", "#0B2A78", "M30,30 H70 C84,30 90,48 90,62 C90,74 78,78 72,68 L66,60 H34 L28,68 C22,78 10,74 10,62 C10,48 16,30 30,30 Z M28,38 V43 H23 V48 H28 V53 H33 V48 H38 V43 H33 V38 Z M63,48 A4,4 0 1 0 71,48 A4,4 0 1 0 63,48 Z M71,41 A4,4 0 1 0 79,41 A4,4 0 1 0 71,41 Z"),
            L("crown", "#F2C14E", "#7A4A08", "M18,68 L13,32 L34,50 L50,22 L66,50 L87,32 L82,68 Z M19,74 H81 V82 H19 Z"),
            L("bolt", "#B07CFF", "#35107A", "M56,12 L24,56 H46 L40,88 L76,40 H53 Z"),
            L("flame", "#FF7A3C", "#7A1608", "M52,10 C56,28 78,38 78,62 C78,80 65,90 50,90 C35,90 22,80 22,62 C22,50 30,42 34,32 C38,40 40,44 44,46 C48,34 46,22 52,10 Z M50,54 C54,63 62,67 62,75 C62,81 57,85 50,85 C43,85 38,81 38,75 C38,67 46,63 50,54 Z"),
            L("star", "#FF5C8A", "#6E0F3C", "M50,12 L61,38 L89,40 L67,58 L75,86 L50,70 L25,86 L33,58 L11,40 L39,38 Z"),
            L("ghost", "#35D6A4", "#07493F", "M50,14 C30,14 20,30 20,48 V86 L31,77 L40,86 L50,77 L60,86 L69,77 L80,86 V48 C80,30 70,14 50,14 Z M31,44 A7,8 0 1 0 45,44 A7,8 0 1 0 31,44 Z M55,44 A7,8 0 1 0 69,44 A7,8 0 1 0 55,44 Z"),
            L("gem", "#35C8F0", "#0A3F73", "M30,20 H46 L35,39 H14 Z M54,20 H70 L86,39 H65 Z M50,22 L60,39 H40 Z M14,44 H35 L46,78 Z M86,44 H65 L54,78 Z M40,44 H60 L50,82 Z"),
            L("cat", "#FF9F6B", "#6B2A4F", "M18,16 L38,28 C46,25 54,25 62,28 L82,16 V54 C82,74 68,86 50,86 C32,86 18,74 18,54 Z M30,50 A6,7 0 1 0 42,50 A6,7 0 1 0 30,50 Z M58,50 A6,7 0 1 0 70,50 A6,7 0 1 0 58,50 Z M44,64 H56 L50,71 Z"),
            L("rocket", "#E8505B", "#3A1050", "M50,10 C66,22 70,40 68,60 H32 C30,40 34,22 50,10 Z M43,38 A7,7 0 1 0 57,38 A7,7 0 1 0 43,38 Z M27,50 L15,70 V81 L31,69 Z M73,50 L85,70 V81 L69,69 Z M42,66 H58 L50,90 Z"),
            L("moon", "#7C8CFF", "#171C55", "M60,13 A38,38 0 1 0 87,60 A31,31 0 0 1 60,13 Z"),
            L("shield", "#8FA3BF", "#26334A", "M50,12 L82,24 V48 C82,68 68,82 50,90 C32,82 18,68 18,48 V24 Z M50,24 L30,32 V48 C30,61 38,71 50,77 Z"),
            L("robot", "#6FD04B", "#154A1E", "M47,12 H53 V24 H72 C78,24 82,28 82,34 V70 C82,76 78,80 72,80 H28 C22,80 18,76 18,70 V34 C18,28 22,24 28,24 H47 Z M30,40 H44 V52 H30 Z M56,40 H70 V52 H56 Z M34,62 H66 V68 H34 Z")
        };

        public static readonly Logo[] All = Choose();

        static Logo[] Choose()
        {
            Logo[] p = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(x => x.StartsWith(Prefix)).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Select(x => new Logo { Id = x, HasPicture = true }).ToArray();
            return p.Length > 0 ? p : Drawn;
        }

        /// <summary>Also finds a drawn one that was chosen before there were pictures.</summary>
        public static Logo Find(string id) { return All.Concat(Drawn).FirstOrDefault(l => l.Id == id); }
    }

    /// <summary>The pictures to choose from: the G-Port mark, the ready-made ones and one from this PC.</summary>
    public class LogoGrid : Grid
    {
        static readonly int Count = Logo.All.Length + 2; // with the G-Port mark and the plus
        static readonly bool Many = Count > 28;
        readonly double Gap = Many ? 22 : 26, Tile;
        readonly int Columns = Many ? Math.Max(14, (Count + 2) / 3) : Math.Max(7, (Count + 1) / 2), Rows; // three rows at most

        class Item { public string Id; public Grid Box; public System.Windows.Shapes.Ellipse Ring; public Border Tick; public Avatar Face; }

        readonly Shell S;
        readonly List<Item> items = new List<Item>();
        int index;
        bool active;
        /// <summary>The pointer moved onto a picture.</summary>
        public Action Hover;

        public LogoGrid(Shell s) : this(s, 0, 0) { }

        /// <summary>As large as fits in this space; 0: a few long rows.</summary>
        public LogoGrid(Shell s, double wide, double high)
        {
            S = s;
            if (wide > 0)
            {
                Gap = 20;
                for (int c = 1; c <= Count; c++)
                {
                    int r = (Count + c - 1) / c;
                    double size = Math.Floor(Math.Min(120, Math.Min((wide - (c - 1) * Gap) / c, (high - (r - 1) * Gap) / r)));
                    if (size > Tile) { Tile = size; Columns = c; }
                }
            }
            else Tile = Math.Min(Many ? 84 : 100, Math.Floor(1700.0 / Columns - Gap));
            Rows = (Count + Columns - 1) / Columns;
            Width = Columns * Tile + (Columns - 1) * Gap;
            Height = Rows * Tile + (Rows - 1) * Gap;
            foreach (string id in new[] { "" }.Concat(Logo.All.Select(l => l.Id)).Concat(new string[] { null })) Add(id);
            index = Math.Max(0, items.FindIndex(Chosen));
            Update();
        }

        void Add(string id)
        {
            int n = items.Count;
            Item t = new Item { Id = id, Box = new Grid { Width = Tile, Height = Tile, Background = Ui.Clear, Cursor = Cursors.Hand } };
            if (id == null)
            {
                Border own = new Border { CornerRadius = new CornerRadius(Tile / 2), Background = Ui.PanelStrong, BorderBrush = Ui.Rim, BorderThickness = new Thickness(2), Child = Ui.Icon(Glyph.Add, 34, Ui.White) };
                t.Box.Children.Add(own);
                t.Box.ToolTip = Lang.T("Your own picture");
                t.Face = new Avatar(S, Tile) { Visibility = Visibility.Hidden };
                t.Box.Children.Add(t.Face);
            }
            else t.Box.Children.Add(new Avatar(S, Tile, id));
            t.Ring = new System.Windows.Shapes.Ellipse { Margin = new Thickness(Many ? -7 : -8), Stroke = Ui.White, StrokeThickness = 4, Opacity = 0 };
            t.Box.Children.Add(t.Ring);
            t.Tick = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = Ui.White, Child = Ui.Icon(Glyph.Check, 16, Ui.Dark) };
            t.Box.Children.Add(Ui.At(t.Tick, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, -4, -4));
            t.Box.MouseEnter += delegate { if (!Shell.MouseMoved) return; index = n; if (Hover != null) Hover(); Paint(); };
            Ui.OnClick(t.Box, () => { index = n; if (Hover != null) Hover(); Choose(); });
            items.Add(t);
            Children.Add(Ui.At(t.Box, HorizontalAlignment.Left, VerticalAlignment.Top, n % Columns * (Tile + Gap), n / Columns * (Tile + Gap), 0, 0));
        }

        bool Chosen(Item t)
        {
            string a = S.Settings.Avatar ?? "";
            return t.Id == null ? a.Length > 0 && Logo.Find(a) == null : t.Id == a;
        }

        /// <summary>Marks the one in use.</summary>
        public void Update()
        {
            foreach (Item t in items)
            {
                t.Tick.Visibility = Chosen(t) ? Visibility.Visible : Visibility.Collapsed;
                if (t.Face == null) continue;
                t.Face.Visibility = Chosen(t) ? Visibility.Visible : Visibility.Hidden;
                if (Chosen(t)) t.Face.Update();
            }
            Paint();
        }

        public bool Active { set { active = value; Paint(); } }

        /// <summary>The one under the pointer also grows, and its ring takes the colour of a Studio theme.</summary>
        public bool Lifts
        {
            set
            {
                lifts = value;
                foreach (Item t in items)
                {
                    t.Box.RenderTransformOrigin = new Point(0.5, 0.5);
                    t.Box.RenderTransform = new ScaleTransform(1, 1);
                    t.Ring.StrokeThickness = 5;
                    if (S.Made != null) t.Ring.Stroke = Ui.RimLight;
                }
                Paint();
            }
        }
        bool lifts;

        void Paint()
        {
            for (int i = 0; i < items.Count; i++)
            {
                bool on = active && i == index;
                items[i].Ring.Opacity = on ? 1 : 0;
                if (!lifts) continue;
                Panel.SetZIndex(items[i].Box, on ? 1 : 0);
                ScaleTransform s = (ScaleTransform)items[i].Box.RenderTransform;
                System.Windows.Media.Animation.DoubleAnimation a = new System.Windows.Media.Animation.DoubleAnimation(on ? 1.16 : 1, TimeSpan.FromMilliseconds(140));
                s.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        }

        public void Choose()
        {
            S.Audio.Play(Sfx.Select);
            if (items[index].Id == null) S.PickAvatar(); else S.SetAvatar(items[index].Id);
            Update();
        }

        /// <summary>False if there is nothing that way.</summary>
        public bool Move(Nav n)
        {
            int to = n == Nav.Left ? index - 1 : n == Nav.Right ? index + 1 : n == Nav.Up ? index - Columns : index + Columns;
            if (n == Nav.Left && index % Columns == 0) return false;
            if (n == Nav.Right && index % Columns == Columns - 1) return true;
            if (to < 0 || to >= items.Count) return false;
            index = to;
            S.Audio.Play(Sfx.Move);
            Paint();
            return true;
        }
    }

    /// <summary>Changing the profile picture later, from the profile menu or the settings.</summary>
    public class PickLogo : View
    {
        readonly LogoGrid grid;

        public PickLogo(Shell s) : base(s)
        {
            Background = s.Made != null || Ui.Airy ? (Brush)Ui.Veil : Ui.Solid(170, 0, 0, 0);
            Ui.OnClick(this, () => S.CloseModal(this));
            grid = new LogoGrid(s) { Active = true, Lifts = true };
            StackPanel p = new StackPanel();
            TextBlock h = Ui.Text(Lang.T("Choose your logo"), 34, Ui.White, Ui.Semi);
            h.Margin = new Thickness(0, 0, 0, 8);
            TextBlock t = Ui.Text(Lang.T("The plus opens a picture from this PC."), 21, Ui.Soft, Ui.Normal);
            t.Margin = new Thickness(0, 0, 0, 36);
            foreach (UIElement e in new UIElement[] { h, t, grid }) p.Children.Add(e);
            Border box = new Border { Child = p, Background = Ui.Plate, BorderBrush = Ui.Rim, BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(28), Padding = new Thickness(56, 44, 56, 56), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Ui.OnClick(box, () => { });
            Children.Add(box);
        }

        public override void OnWheel(int d) { }
        public override void OnNav(Nav n)
        {
            if (n == Nav.Back) { S.Audio.Play(Sfx.Back); S.CloseModal(this); }
            else if (n == Nav.Accept) grid.Choose();
            else if (n >= Nav.Up && n <= Nav.Right) grid.Move(n);
        }
        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, Lang.T("Select")), new Hint(Nav.Back, Lang.T("Close")) }; } }
    }

    /// <summary>The first time G-Port opens: a name and a logo.</summary>
    public class FirstTime : SetupStep
    {
        const int Typing = 0, Bottom = 1, Logos = 2;
        readonly Avatar face;
        readonly TextBlock name, asks;
        readonly System.Windows.Shapes.Rectangle under, lit;
        readonly LogoGrid logos;
        string text;
        int zone;
        bool fromLogos;

        public FirstTime(Shell s) : base(s, 1, "Create your profile", "You can change both later in Settings.")
        {
            text = s.Settings.PlayerName ?? "";
            if (text == AppInfo.Name || string.Equals(text, Environment.UserName, StringComparison.OrdinalIgnoreCase)) text = ""; // nobody typed these: before 3.6 the name of the Windows account was a first guess
            Put(face = new Avatar(s, 250), Left + 48, 424);

            Grid field = new Grid { Width = 490, Height = 156, Background = Ui.Clear, Cursor = Cursors.IBeam };
            field.Children.Add(Ui.At(asks = Starter.Text(Lang.T("What's your name?"), 26, Starter.Quiet), HorizontalAlignment.Left, VerticalAlignment.Top, 0, 0, 0, 0));
            field.Children.Add(Ui.At(name = Starter.Text("", 52, Ui.White), HorizontalAlignment.Left, VerticalAlignment.Bottom, 0, 0, 0, 14));
            field.Children.Add(under = new System.Windows.Shapes.Rectangle { Height = 2, Fill = Starter.Track, VerticalAlignment = VerticalAlignment.Bottom });
            field.Children.Add(lit = new System.Windows.Shapes.Rectangle { Height = 4, RadiusX = 2, RadiusY = 2, Fill = Starter.Accent, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -1), Opacity = 0 });
            field.MouseEnter += delegate { if (Shell.MouseMoved) Zone(Typing); };
            Ui.OnClick(field, () => Zone(Typing));
            Put(field, Left + 352, 466);

            logos = new LogoGrid(s, 800, 640);
            logos.Hover = () => Zone(Logos);
            Page.Children.Add(Ui.At(logos, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 142, 1920 - Left - Wide, 0));
        }

        void Zone(int z)
        {
            zone = z;
            if (z == Logos) fromLogos = true; else if (z != Bottom) fromLogos = false;
            logos.Active = z == Logos;
            PaintButtons();
            Ui.To(lit, OpacityProperty, z == Typing ? 1 : 0, 160);
            asks.Foreground = z == Typing ? (Brush)Starter.Accent : Starter.Quiet;
            name.Foreground = text.Length > 0 ? Ui.White : Ui.Dim;
            name.Text = text.Length > 0 ? text + (z == Typing ? "|" : "") : Lang.T("Type your name");
            name.FontSize = text.Length > 16 ? 38 : 52;
        }

        public string Typed { get { return text; } }

        void Write(string t) { text = t.Length > 24 ? t.Substring(0, 24) : t; Zone(Typing); }

        protected override bool AtButtons { get { return zone == Bottom; } }
        protected override void ToButtons() { Zone(Bottom); }
        /// <summary>What was typed and chosen here stays, even if the rest is skipped.</summary>
        protected override void Leave(bool keep) { S.Settings.PlayerName = text.Trim().Length > 0 ? text.Trim() : AppInfo.Name; }

        public override void Refresh() { face.Update(); logos.Update(); Zone(zone); }
        public override bool TextMode { get { return true; } } // wherever the pointer is, typing goes to the name

        public override bool OnText(string s)
        {
            Write(s == "\0" ? "" : s == "\b" ? text.Substring(0, Math.Max(0, text.Length - 1)) : text + s);
            return true;
        }

        public override void OnNav(Nav n)
        {
            if (Common(n)) return;
            if (n == Nav.Accept)
            {
                if (zone == Logos) { logos.Choose(); face.Update(); }
                else if (zone == Typing && S.UsingPad) S.ShowModal(new TextPrompt(S, Lang.T("Your name"), text, Write, null));
                else { S.Audio.Play(Sfx.Select); Zone(zone == Typing ? Logos : Bottom); }
                return;
            }
            if (n < Nav.Up || n > Nav.Right || (zone == Logos && logos.Move(n))) return;
            int to = zone;
            if (zone == Typing) to = n == Nav.Right ? Logos : n == Nav.Down ? Bottom : zone;
            else if (zone == Bottom) to = n == Nav.Up ? (fromLogos ? Logos : Typing) : zone;
            else to = n == Nav.Left ? Typing : n == Nav.Down ? Bottom : zone;
            if (to == zone) return;
            S.Audio.Play(Sfx.Move);
            Zone(to);
        }

        protected override IEnumerable<FrameworkElement> Tips() { return new[] { Tip("Select", Nav.Up, Nav.Down, Nav.Left, Nav.Right), Tip("OK", Nav.Accept) }; }
    }
}
