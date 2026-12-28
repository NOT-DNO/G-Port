using System.Linq;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>Pictures of keys, mouse buttons and controller buttons, all drawn here so they stay sharp.</summary>
    public static class Prompts
    {
        static readonly Brush Dark = Ui.Solid(235, 16, 19, 27), Line = Ui.Solid(215, 255, 255, 255), Cap = Ui.Solid(255, 236, 233, 240);

        /// <summary>The button for an action on one device, or null if that device has none.</summary>
        public static FrameworkElement For(Nav n, PadKind k, double size)
        {
            switch (k)
            {
                case PadKind.Mouse: return ForMouse(n, size);
                case PadKind.Xbox: case PadKind.PlayStation: return ForPad(n, k, size);
                default: return ForKeyboard(n, size);
            }
        }

        static FrameworkElement ForKeyboard(Nav n, double size)
        {
            switch (n)
            {
                case Nav.PrevTab: case Nav.NextTab: return Key(KeyMap.Name(KeyMap.KeyOf(Nav.NextTab)), size);
                case Nav.First: return Key("Home", size);
                case Nav.Last: return Key("End", size);
                case Nav.Up: case Nav.Down: case Nav.Left: case Nav.Right:
                    return Group(size, new[] { Nav.Left, Nav.Up, Nav.Down, Nav.Right }.Select(x => Key(KeyMap.Name(KeyMap.KeyOf(x)), size)).ToArray());
            }
            return KeyMap.KeyOf(n) == System.Windows.Input.Key.None ? null : Key(KeyMap.Name(KeyMap.KeyOf(n)), size);
        }

        /// <summary>One button of a controller, by what it does at first.</summary>
        public static FrameworkElement Button(Nav button, PadKind k, double size)
        {
            bool sony = k == PadKind.PlayStation;
            if (button == Nav.PrevTab) return Shoulder(sony ? "L1" : "LB", size);
            if (button == Nav.NextTab) return Shoulder(sony ? "R1" : "RB", size);
            return sony ? ForSony(button, size) : ForXbox(button, size);
        }

        static FrameworkElement ForPad(Nav n, PadKind k, double size)
        {
            if (n == Nav.PrevTab || n == Nav.NextTab) return Group(size, Button(KeyMap.PadOf(Nav.PrevTab), k, size), Button(KeyMap.PadOf(Nav.NextTab), k, size));
            return Button(KeyMap.PadOf(n), k, size);
        }
        static FrameworkElement ForMouse(Nav n, double size)
        {
            switch (n)
            {
                case Nav.Accept: return Mouse("left", size);
                case Nav.Options: return Mouse("right", size);
                case Nav.Play: return Mouse("middle", size);
                case Nav.Back: return Mouse("back", size);
                case Nav.NextTab: return Mouse("forward", size);
                case Nav.Up: case Nav.Down: case Nav.Left: case Nav.Right: return Group(size, Pointer(size), Mouse("scroll", size));
            }
            return null;
        }

        static FrameworkElement ForXbox(Nav n, double size)
        {
            switch (n)
            {
                case Nav.Accept: return Letter("A", Color.FromRgb(118, 205, 84), size);
                case Nav.Back: return Letter("B", Color.FromRgb(240, 88, 80), size);
                case Nav.Play: return Letter("X", Color.FromRgb(84, 160, 246), size);
                case Nav.Options: return Letter("Y", Color.FromRgb(246, 200, 70), size);
                case Nav.Search: return Stick("LS", size);
                case Nav.Filter: return Stick("RS", size);
                case Nav.Hub: return Round(size, Shape("M8.5,8 H16 V15.5 H8.5 Z M12.5,15.5 V19.5 H20 V12 H16", Brushes.White, null, 1.7));
                case Nav.Menu: return Round(size, Shape("M8.5,10 H19.5 M8.5,14 H19.5 M8.5,18 H19.5", Brushes.White, null, 1.9));
                case Nav.PrevTab: case Nav.NextTab: return Group(size, Shoulder("LB", size), Shoulder("RB", size));
                case Nav.Up: case Nav.Down: case Nav.Left: case Nav.Right: return Cross(size);
            }
            return null;
        }

        static FrameworkElement ForSony(Nav n, double size)
        {
            switch (n)
            {
                case Nav.Accept: return Round(size, Shape("M9.2,9.2 L18.8,18.8 M18.8,9.2 L9.2,18.8", Of(132, 172, 246), null, 2.2));
                case Nav.Back: return Round(size, Shape("M14,8.2 A5.8,5.8 0 1 1 13.99,8.2 Z", Of(244, 110, 104), null, 2.2));
                case Nav.Play: return Round(size, Shape("M9.2,9.2 H18.8 V18.8 H9.2 Z", Of(228, 146, 206), null, 2.2));
                case Nav.Options: return Round(size, Shape("M14,7.6 L20,18 H8 Z", Of(86, 206, 172), null, 2.2));
                case Nav.Search: return Stick("L3", size);
                case Nav.Filter: return Stick("R3", size);
                case Nav.Hub: return Round(size, Shape("M9.8,17.5 L7.4,12 M14,16 V9 M18.2,17.5 L20.6,12", Brushes.White, null, 1.9));
                case Nav.Menu: return Round(size, Shape("M8.5,10 H19.5 M8.5,14 H19.5 M8.5,18 H19.5", Brushes.White, null, 1.9));
                case Nav.PrevTab: case Nav.NextTab: return Group(size, Shoulder("L1", size), Shoulder("R1", size));
                case Nav.Up: case Nav.Down: case Nav.Left: case Nav.Right: return Cross(size);
            }
            return null;
        }

        static Brush Of(byte r, byte g, byte b) { return Ui.Solid(255, r, g, b); }

        /// <summary>A keyboard key with a lit top and a darker front edge.</summary>
        public static FrameworkElement Key(string text, double size)
        {
            double k = size / 28;
            TextBlock t = Ui.Text(text, size * 0.54, !Ui.Airy && Ui.Dark.Color.G > 128 ? Ui.Solid(255, 16, 19, 27) : (Brush)Ui.Dark, Ui.Semi); // on a light page the ink of the theme is light too, the key stays white
            t.HorizontalAlignment = HorizontalAlignment.Center;
            if (Ui.Dusk) // a flat cap in soft evening white
            {
                t.FontSize = size * 0.57;
                t.Margin = new Thickness(0, -1 * k, 0, 0);
                return new Border { FlowDirection = FlowDirection.LeftToRight, Child = t, Height = size * 0.94, MinWidth = size * 0.94, CornerRadius = new CornerRadius((Ui.Tiled ? 6.5 : 7) * k), Background = Cap, Padding = new Thickness(text.Length > 1 ? 11 * k : 0, 0, text.Length > 1 ? 11 * k : 0, 0), VerticalAlignment = VerticalAlignment.Center };
            }
            LinearGradientBrush face = new LinearGradientBrush(Colors.White, Color.FromRgb(214, 218, 226), 90);
            face.Freeze();
            Border top = new Border { Child = t, Background = Ui.Airy ? (Brush)Ui.White : face, CornerRadius = new CornerRadius(6 * k), Padding = new Thickness(text.Length > 1 ? 9 * k : 0, 0, text.Length > 1 ? 9 * k : 0, 0) };
            return new Border { FlowDirection = FlowDirection.LeftToRight, Child = top, Height = size, MinWidth = size, CornerRadius = new CornerRadius(7 * k), Background = Ui.Airy ? (Brush)Ui.White : Ui.Solid(255, 138, 145, 160), Padding = new Thickness(0, 0, 0, Ui.Airy ? 0 : 3 * k), VerticalAlignment = VerticalAlignment.Center };
        }

        /// <summary>part: left, right, middle, scroll, back or forward. That part is lit.</summary>
        public static FrameworkElement Mouse(string part, double size)
        {
            Canvas c = new Canvas { Width = part == "scroll" ? 34 : 25, Height = 28 };
            Action<string, Brush, Brush, double> add = (data, stroke, fill, width) => c.Children.Add(Shape(data, stroke, fill, width));
            add("M14,1.2 C8,1.2 5,5 5,10.5 V17.5 C5,23.5 9,26.8 14,26.8 C19,26.8 23,23.5 23,17.5 V10.5 C23,5 20,1.2 14,1.2 Z", Line, Dark, 1.7);
            if (part == "left") add("M13.2,2.4 C8.5,2.4 6.2,5.6 6.2,10.5 V12 H13.2 Z", null, Brushes.White, 0);
            if (part == "right") add("M14.8,2.4 C19.5,2.4 21.8,5.6 21.8,10.5 V12 H14.8 Z", null, Brushes.White, 0);
            add("M5,12.6 H23 M14,1.2 V12.6", Line, null, 1.3);
            bool back = part == "back", forward = part == "forward", wheel = part == "middle" || part == "scroll";
            if (!back && !forward) add("M12,5.6 A2,2 0 0 1 16,5.6 V8.8 A2,2 0 0 1 12,8.8 Z", wheel ? Brushes.White : Line, wheel ? Brushes.White : Dark, wheel ? 1.6 : 1.1);
            if (back || forward)
            {
                add("M0.8,6.6 H5 V13 H0.8 Z", Line, forward ? Brushes.White : Dark, 1.3);
                add("M0.8,15 H5 V21.4 H0.8 Z", Line, back ? Brushes.White : Dark, 1.3);
                add(back ? "M17.4,14.8 L9.6,19.2 L17.4,23.6 Z" : "M10.6,14.8 L18.4,19.2 L10.6,23.6 Z", null, Brushes.White, 0);
            }
            if (part == "scroll") add("M26,10.5 L29.5,5.5 L33,10.5 Z M26,16.5 L29.5,21.5 L33,16.5 Z", null, Brushes.White, 0);
            return Sized(c, size);
        }

        static FrameworkElement Pointer(double size)
        {
            Canvas c = new Canvas { Width = 22, Height = 28 };
            c.Children.Add(Shape("M3,2.5 V22 L8,17.6 L11.4,25 L15.2,23.3 L11.9,16.2 L18.4,15.9 Z", Dark, Brushes.White, 1.6));
            return Sized(c, size);
        }

        static FrameworkElement Cross(double size)
        {
            Canvas c = new Canvas { Width = 28, Height = 28 };
            c.Children.Add(Shape("M10,2 H18 V10 H26 V18 H18 V26 H10 V18 H2 V10 H10 Z", Line, Dark, 1.7));
            c.Children.Add(Shape("M14,4.6 L16.4,8 H11.6 Z M14,23.4 L16.4,20 H11.6 Z M4.6,14 L8,11.6 V16.4 Z M23.4,14 L20,11.6 V16.4 Z", null, Brushes.White, 0));
            return Sized(c, size);
        }

        static FrameworkElement Letter(string s, Color c, double size)
        {
            Brush b = Of(c.R, c.G, c.B);
            TextBlock t = Ui.Text(s, 17, b, Ui.Semi);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return Round(size, t);
        }

        static FrameworkElement Stick(string s, double size)
        {
            TextBlock t = Ui.Text(s, 11, Brushes.White, Ui.Semi);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            Ellipse ring = new Ellipse { Width = 21, Height = 21, Stroke = Line, StrokeThickness = 1.1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid g = new Grid();
            g.Children.Add(ring);
            g.Children.Add(t);
            return Round(size, g);
        }

        static FrameworkElement Shoulder(string s, double size)
        {
            TextBlock t = Ui.Text(s, 14, Brushes.White, Ui.Semi);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return Sized(new Border { Child = t, Width = 34, Height = 24, CornerRadius = new CornerRadius(9, 9, 4, 4), Background = Dark, BorderBrush = Line, BorderThickness = new Thickness(1.6) }, size);
        }

        /// <summary>The button in the middle of a controller.</summary>
        public static FrameworkElement Guide(PadKind k, double size)
        {
            if (k == PadKind.PlayStation) return Stickless("PS", size);
            return Round(size, Shape("M7.5,14 L14,8 L20.5,14 M9.6,13 V19.5 H18.4 V13", Brushes.White, null, 1.8));
        }

        static FrameworkElement Stickless(string s, double size)
        {
            TextBlock t = Ui.Text(s, 12, Brushes.White, Ui.Semi);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return Round(size, t);
        }

        static FrameworkElement Round(double size, UIElement inside)
        {
            Grid g = new Grid { Width = 28, Height = 28 };
            g.Children.Add(new Ellipse { Fill = Dark, Stroke = Line, StrokeThickness = 1.6 });
            g.Children.Add(inside);
            return Sized(g, size);
        }

        static Path Shape(string data, Brush stroke, Brush fill, double width)
        {
            Geometry g = Geometry.Parse(data);
            g.Freeze();
            return new Path { Data = g, Stroke = stroke, Fill = fill, StrokeThickness = width, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        }

        static FrameworkElement Sized(FrameworkElement e, double size)
        {
            e.LayoutTransform = new ScaleTransform(size / 28, size / 28);
            e.VerticalAlignment = VerticalAlignment.Center;
            return Ui.Unmirrored(e);
        }

        /// <summary>Symbols side by side stay in their order. With words between them they follow the language.</summary>
        public static StackPanel Group(double size, params FrameworkElement[] parts)
        {
            StackPanel p = Ui.Row();
            p.VerticalAlignment = VerticalAlignment.Center;
            bool words = false;
            foreach (FrameworkElement e in parts) words |= e is TextBlock;
            if (!words) Ui.Unmirrored(p);
            foreach (FrameworkElement e in parts)
            {
                if (p.Children.Count > 0) e.Margin = new Thickness(size * 0.18, 0, 0, 0);
                p.Children.Add(e);
            }
            return p;
        }
    }

    /// <summary>What every control is on the keyboard, the mouse and both controllers, in this order. Null: there is none.</summary>
    static class ControlsList
    {
        public static readonly PadKind[] Kinds = { PadKind.Keyboard, PadKind.Mouse, PadKind.Xbox, PadKind.PlayStation };
        public static string NameOf(PadKind k) { return k == PadKind.Keyboard ? Lang.T("Keyboard") : k == PadKind.Mouse ? Lang.T("Mouse") : k.ToString(); }

        public static List<KeyValuePair<string, FrameworkElement[]>> Make(double size, Brush words)
        {
            List<KeyValuePair<string, FrameworkElement[]>> all = new List<KeyValuePair<string, FrameworkElement[]>>();
            Action<string, FrameworkElement[]> add = (name, cells) => all.Add(new KeyValuePair<string, FrameworkElement[]>(name, cells));
            Func<string, FrameworkElement> key = s => Prompts.Key(s, size);
            Func<string, FrameworkElement> word = s => Ui.Text(s, size * 0.68, words, Ui.Normal);
            Func<FrameworkElement[], FrameworkElement> group = p => Prompts.Group(size, p);
            Func<FrameworkElement> click = () => group(new[] { Prompts.Mouse("left", size), word(Lang.T("on its name")) });
            Action<string, Nav> same = (name, n) => add(name, Kinds.Select(k => Prompts.For(n, k, size)).ToArray());
            Action<string, FrameworkElement, Nav> page = (name, k, n) => add(name, new[] { k, click(), Prompts.For(n, PadKind.Xbox, size), Prompts.For(n, PadKind.PlayStation, size) });
            Action<string, FrameworkElement> only = (name, k) => add(name, new[] { k, null, null, null });
            same(Lang.T("Move"), Nav.Up);
            same(Lang.T("Select, open details"), Nav.Accept);
            same(Lang.T("Play right away"), Nav.Play);
            same(Lang.T("Game options"), Nav.Options);
            same(Lang.T("Back"), Nav.Back);
            same(Lang.T("Switch section or filter"), Nav.NextTab);
            page(Lang.T("Search"), group(new[] { Prompts.For(Nav.Search, PadKind.Keyboard, size), word(Lang.T("or just type")) }), Nav.Search);
            page(Lang.T("Library, next filter"), Prompts.For(Nav.Filter, PadKind.Keyboard, size), Nav.Filter);
            page(Lang.T("Hub"), Prompts.For(Nav.Hub, PadKind.Keyboard, size), Nav.Hub);
            page(Lang.T("Menu"), Prompts.For(Nav.Menu, PadKind.Keyboard, size), Nav.Menu);
            add(Lang.T("Return from a game"), new[] { group(new[] { key("Ctrl"), key("Alt"), key("Home") }), null, group(new[] { word(Lang.T("Hold")), Prompts.Guide(PadKind.Xbox, size) }), group(new[] { word(Lang.T("Hold")), Prompts.Guide(PadKind.PlayStation, size) }) });
            only(Lang.T("Add or remove favorite"), group(new[] { key("Ctrl"), key("D") }));
            add(Lang.T("Go to a page in the top bar"), new[] { group(new[] { key("Ctrl"), key("1"), word(Lang.T("to")), key("6") }), click(), null, null });
            only(Lang.T("First or last game"), group(new[] { key("Home"), key("End") }));
            only(Lang.T("Full screen"), group(new[] { key("F11"), word(Lang.T("or")), key("Alt"), key("Enter") }));
            only(Lang.T("This page"), key("F1"));
            return all;
        }
    }

    /// <summary>Every control on every device, for the Controls page in Settings.</summary>
    public class ControlsTable : Grid
    {
        const double RowH = 37, Icon = 24;
        static readonly double[] Lefts = { 24, 330, 640, 850, 1050 };

        public ControlsTable(PadKind now)
        {
            Width = 1240;
            string[] heads = { "", Lang.T("Keyboard"), Lang.T("Mouse"), "Xbox", "PlayStation" };
            PadKind[] kinds = { PadKind.Keyboard, PadKind.Keyboard, PadKind.Mouse, PadKind.Xbox, PadKind.PlayStation };
            for (int i = 1; i < 5; i++) Put(Ui.Text(heads[i], 19, kinds[i] == now ? (Brush)Ui.Rim : Ui.Soft, Ui.Semi), i, 0);

            foreach (KeyValuePair<string, FrameworkElement[]> x in ControlsList.Make(Icon, Ui.Soft)) Row(x.Key, x.Value);
        }

        int row;

        void Row(string name, params FrameworkElement[] cells)
        {
            row++;
            double y = row * RowH - 8;
            if (row % 2 == 1) Children.Add(new Border { Background = Ui.Panel, CornerRadius = new CornerRadius(10), Height = RowH, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, y, 0, 0) });
            Put(Ui.Text(name, 20, Ui.White, Ui.Normal), 0, y);
            for (int i = 0; i < 4; i++) Put(cells[i] ?? Ui.Text("\u2013", 20, Ui.Dim, Ui.Normal), i + 1, y);
        }

        void Put(FrameworkElement e, int column, double y)
        {
            e.VerticalAlignment = VerticalAlignment.Center;
            Grid cell = new Grid { Height = RowH };
            cell.Children.Add(e);
            Children.Add(Ui.At(cell, HorizontalAlignment.Left, VerticalAlignment.Top, Lefts[column], y, 0, 0));
        }
    }
}
