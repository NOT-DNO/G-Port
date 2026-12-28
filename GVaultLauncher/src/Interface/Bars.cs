using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>
    /// Profile, places, menu and clock, shared by the main pages. Every theme has its own.
    /// The bar at the bottom is Shell.UpdateHints.
    /// </summary>
    public class TopBar : Grid
    {
        class Item { public Ellipse Dot; public bool Soft; public double Big; public Border Box; public TextBlock Text, Sign; public Action Run; public bool Here; public ScaleTransform Size; }

        static readonly string[] Places = { "Hub", "Games", "Apps", "Library", "Store", "Search" };
        static readonly string[] Signs = { Glyph.Home, Glyph.Game, Glyph.Apps, Glyph.Library, "\uE719", Glyph.Search };

        readonly Shell S;
        readonly string here;
        readonly List<Item> items = new List<Item>();
        Avatar avatar;
        TextBlock name, status;
        DayClock clock;
        PlayerTag tag; // the name with the Steam status, in the themes that have it
        FrameworkElement ring; // the light at the bell
        string look;
        int index, over = -1; // chosen with the keys; under the pointer
        public bool Active { get; private set; }

        public TopBar(Shell s, string here)
        {
            S = s;
            this.here = here;
            VerticalAlignment = VerticalAlignment.Top;
            Build();
        }

        void Build()
        {
            look = Theme.LookOf(S.Settings.Theme);
            Children.Clear();
            items.Clear();
            over = -1;
            avatar = new Avatar(S, look == "Classic" ? 46 : 52);
            name = Ui.Text("", 21, Ui.White, Ui.Semi);
            name.MaxWidth = 300;
            status = Ui.Text("", 15, Ui.Soft, Ui.Normal);
            tag = Notices.In(look) ? new PlayerTag(name, 15) : null;
            ring = null;
            if (look == "Sky") Sky(); else if (look == "Horizon") Horizon(); else if (look == "Tiles") Mosaic(); else if (look == "Still water") Calm(); else Classic();
            Tick();
            Paint();
        }

        /// <summary>Only words on the open sky. The place you are in is written stronger, and the one with the focus lies on white.</summary>
        void Sky()
        {
            Height = 88;
            avatar.Width = avatar.Height = 60;
            avatar.CornerRadius = new CornerRadius(30);
            avatar.BorderThickness = new Thickness(0);
            name.FontSize = 23;
            status.FontSize = 18;
            StackPanel words = new StackPanel { Margin = new Thickness(16, -3, 0, 0), VerticalAlignment = VerticalAlignment.Center }, places = Ui.Row();
            words.Children.Add(name);
            words.Children.Add(status);
            Children.Add(Ui.At(Who(Ui.Row(avatar, words), new Thickness(5, 4, 28, 4)), HorizontalAlignment.Left, VerticalAlignment.Center, 16, 0, 0, 0));
            foreach (string p in Places)
            {
                string place = p;
                TextBlock t = Ui.Text(Lang.T(p), 24, Ui.White, p == here ? Ui.Semi : Ui.Normal);
                if (p == here) t.FontWeight = FontWeights.Bold;
                Border b = Add(t, t, () => S.Go(place), p == here);
                b.Padding = new Thickness(21, 5, 21, 9);
                b.Margin = new Thickness(3, 0, 3, 0);
                places.Children.Add(b);
            }
            Children.Add(Ui.At(places, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0));
            clock = new DayClock(S, 24, Ui.Normal, 16);
            clock.Margin = new Thickness(14, -3, 0, 0);
            Children.Add(Ui.At(Ui.Row(More(), clock), HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 28, 0));
        }

        /// <summary>A plate in the middle with all the places, and the open one a light tile on it.</summary>
        void Mosaic()
        {
            Height = 96;
            avatar.Width = avatar.Height = 44;
            avatar.CornerRadius = new CornerRadius(14);
            avatar.BorderThickness = new Thickness(0);
            name.FontSize = 23;
            name.FontWeight = FontWeights.Bold;
            status.FontSize = 15;
            StackPanel places = Ui.Row();
            tag.Margin = new Thickness(14, -3, 0, 0);
            Border who = Who(Ui.Row(avatar, tag), new Thickness(3, 3, 16, 3));
            who.CornerRadius = new CornerRadius(17);
            Children.Add(Ui.At(who, HorizontalAlignment.Left, VerticalAlignment.Top, 58.5, 28.5, 0, 0));
            foreach (string p in Places)
            {
                string place = p;
                TextBlock t = Ui.Text(Lang.T(p), 19, Ui.White, Ui.Semi);
                t.FontWeight = p == here ? FontWeights.Bold : FontWeights.Normal;
                Border b = Add(t, t, () => S.Go(place), p == here);
                b.CornerRadius = new CornerRadius(15);
                b.Padding = new Thickness(18.5, 5.5, 18.5, 8.5);
                places.Children.Add(b);
            }
            Children.Add(Ui.At(new Border { Child = places, Padding = new Thickness(4), CornerRadius = new CornerRadius(19), Background = MosaicPlate }, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 30, 0, 0));
            clock = new DayClock(S, 21, Ui.Normal, 14);
            clock.Margin = new Thickness(10, -3, 0, 0);
            Border bell = Bells(), more = More();
            bell.CornerRadius = more.CornerRadius = new CornerRadius(14);
            bell.Padding = more.Padding = new Thickness(11, 9, 11, 9);
            Children.Add(Ui.At(Ui.Row(bell, more, clock), HorizontalAlignment.Right, VerticalAlignment.Top, 0, 29, 64, 0));
        }
        /// <summary>Only words, their feet on one line. The place you are in is written large.</summary>
        void Calm()
        {
            Height = 110;
            avatar.Width = avatar.Height = 44;
            avatar.CornerRadius = new CornerRadius(12);
            avatar.BorderThickness = new Thickness(0);
            StackPanel places = Ui.Row();
            foreach (string p in Places)
            {
                string place = p;
                bool on = p == here;
                TextBlock t = Ui.Text(Lang.T(p), on ? 40 : 22, on ? Ui.White : Ui.Soft, Ui.Normal);
                if (on) t.FontWeight = FontWeights.Bold;
                Border b = Add(t, t, () => S.Go(place), on);
                b.CornerRadius = new CornerRadius(0);
                b.BorderThickness = new Thickness(0, 0, 0, 3);
                b.Padding = new Thickness(0, 0, 0, on ? 2 : 7);
                b.Margin = new Thickness(0, 0, 38, 0);
                b.VerticalAlignment = VerticalAlignment.Bottom;
                places.Children.Add(b);
            }
            places.Height = 62;
            Children.Add(Ui.At(places, HorizontalAlignment.Left, VerticalAlignment.Top, 100, 36, 0, 0));
            clock = new DayClock(S, 22, Ui.Normal, 15);
            clock.Margin = new Thickness(14, -3, 22, 0);
            name.FontSize = 20;
            tag.Margin = new Thickness(14, -3, 4, 0);
            status.FontSize = 17;
            status.Margin = new Thickness(0, 0, 10, 0);
            Border bell = Bells(), more = More(), who = Who(Ui.Row(avatar, tag), new Thickness(2));
            bell.CornerRadius = more.CornerRadius = new CornerRadius(0);
            bell.BorderThickness = new Thickness(0, 0, 0, 3);
            bell.Padding = new Thickness(6, 8, 6, 6);
            bell.Margin = new Thickness(0, 0, 14, 0);
            who.CornerRadius = new CornerRadius(14);
            more.BorderThickness = new Thickness(0, 0, 0, 3);
            more.Padding = new Thickness(6, 8, 6, 6);
            Children.Add(Ui.At(Ui.Row(status, bell, more, clock, who), HorizontalAlignment.Right, VerticalAlignment.Top, 0, 38, 96, 0));
        }

        static readonly Brush MosaicPlate = Ui.Solid(110, 8, 12, 14);

        /// <summary>Close to the edges and quiet: words over the evening, the open place bold and white.</summary>
        void Horizon()
        {
            Height = 96;
            avatar.Bare = true;
            avatar.Width = avatar.Height = 40;
            avatar.CornerRadius = new CornerRadius(20);
            avatar.BorderThickness = new Thickness(0);
            name.FontSize = 20;
            status.FontSize = 15;
            name.Effect = Ui.Halo(12, 0.6);
            StackPanel words = new StackPanel { Margin = new Thickness(13, -3, 0, 0), VerticalAlignment = VerticalAlignment.Center }, places = Ui.Row();
            words.Children.Add(name);
            words.Children.Add(status);
            Children.Add(Ui.At(Sun(Who(Ui.Row(avatar, words), new Thickness(0, 6, 0, 6)), 1.05), HorizontalAlignment.Left, VerticalAlignment.Top, 69.5, 13, 0, 0));
            foreach (string p in Places)
            {
                string place = p;
                TextBlock t = Ui.Text(Lang.T(p), 21, Ui.White, Ui.Normal);
                t.Effect = Ui.Halo(12, 0.6);
                if (p == here) t.FontWeight = FontWeights.Bold;
                Border b = Sun(Add(t, t, () => S.Go(place), p == here), 1);
                b.Padding = new Thickness(17, 5, 17, 9);
                b.Margin = new Thickness(9.5, 0, 9.5, 0);
                places.Children.Add(b);
            }
            Children.Add(Ui.At(places, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 18, 0, 0));
            clock = new DayClock(S, 20, Ui.Normal, 14);
            clock.Time.Effect = Ui.Halo(12, 0.6);
            clock.Day.Effect = Ui.Halo(12, 0.6);
            clock.Margin = new Thickness(12, -3, 0, 0);
            Border more = More();
            TextBlock dots = (TextBlock)more.Child;
            dots.FontSize = 20;
            dots.Effect = Ui.Halo(12, 0.6);
            Children.Add(Ui.At(Ui.Row(Sun(more, 1.3), clock), HorizontalAlignment.Right, VerticalAlignment.Top, 0, 17, 19, 0));
        }

        /// <summary>The last item gets a small sun below it, for when it is chosen with the keys.</summary>
        /// <param name="big">Without words of a page name it also grows so much under the pointer.</param>
        Border Sun(Border b, double big)
        {
            Item it = items[items.Count - 1];
            it.Soft = true;
            it.Big = big;
            it.Dot = new Ellipse { Width = 6, Height = 6, Fill = Ui.Edge, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -9), IsHitTestVisible = false };
            UIElement content = b.Child;
            b.Child = null;
            Grid g = new Grid();
            g.Children.Add(content);
            g.Children.Add(it.Dot);
            if (big > 1) content.RenderTransform = it.Size = new ScaleTransform(1, 1);
            content.RenderTransformOrigin = new Point(content is TextBlock ? 0.5 : 0, 0.5);
            b.Child = g;
            return b;
        }

        Border Who(UIElement content, Thickness inside)
        {
            Border b = Add(content, null, () => S.ProfileMenu(), false);
            b.CornerRadius = new CornerRadius(38);
            b.Padding = inside;
            return b;
        }

        /// <summary>The bell, with a green light while there is something new.</summary>
        Border Bells()
        {
            TextBlock sign = Ui.Icon("\uEA8F", 21, Ui.White);
            ring = new Ellipse { Width = 10, Height = 10, Fill = PlayerTag.Green, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -3, -4, 0), IsHitTestVisible = false };
            Border b = Add(new Grid { Children = { sign, ring } }, sign, () => S.Bell.Open(), false);
            b.Padding = new Thickness(13, 11, 13, 11);
            return b;
        }

        Border More()
        {
            TextBlock dots = Ui.Icon(Glyph.More, 21, Ui.White);
            Border more = Add(dots, dots, () => S.MainMenu(), false);
            more.Padding = new Thickness(15, 11, 15, 11);
            return more;
        }

        void Classic()
        {
            Height = 84;
            StackPanel words = new StackPanel { Margin = new Thickness(12, -2, 0, 0), VerticalAlignment = VerticalAlignment.Center }, places = Ui.Row();
            words.Children.Add(name);
            words.Children.Add(status);
            Children.Add(Ui.At(Who(Ui.Row(avatar, words), new Thickness(6, 5, 26, 5)), HorizontalAlignment.Left, VerticalAlignment.Center, 22, 0, 0, 0));
            foreach (string p in Places)
            {
                string place = p;
                TextBlock t = Ui.Text(Lang.T(p), 20, Ui.White, Ui.Semi);
                Border b = Add(t, t, () => S.Go(place), p == here);
                b.Padding = new Thickness(20, 6, 20, 8);
                b.Margin = new Thickness(6, 0, 6, 0);
                places.Children.Add(b);
            }
            Children.Add(Ui.At(places, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0));
            clock = new DayClock(S, 20, Ui.Normal, 14);
            clock.Margin = new Thickness(16, -3, 0, 0);
            Children.Add(Ui.At(Ui.Row(More(), clock), HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 34, 0));
        }

        Border Add(UIElement content, TextBlock text, Action run, bool on)
        {
            int n = items.Count;
            Border b = new Border { Child = content, Background = Ui.Clear, CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(2.5), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            items.Add(new Item { Box = b, Text = text, Run = run, Here = on });
            if (on) index = n;
            Ui.OnClick(b, () => { S.Audio.Play(Sfx.Open); run(); });
            // The pointer only lights it. What is chosen on the page stays chosen, and the light goes when the pointer does.
            b.MouseEnter += delegate { if (!Shell.MouseMoved) return; over = n; if (Active) index = n; Paint(); };
            b.MouseLeave += delegate { if (over != n) return; over = -1; Paint(); };
            return b;
        }

        public void Tick()
        {
            name.Text = Lang.Name(S.PlayerName);
            status.Text = S.Status ?? S.Greeting;
            if (look == "Tiles" || look == "Still water") status.Visibility = S.Status == null ? Visibility.Collapsed : Visibility.Visible; // it greets on the hub
            clock.Tick();
            if (tag != null) tag.Tick(look == "Tiles" ? S.Status : null, null); // the others say it at the right
            if (ring != null) ring.Visibility = S.Bell.Any ? Visibility.Visible : Visibility.Hidden;
        }

        public void Refresh()
        {
            if (look != Theme.LookOf(S.Settings.Theme)) { Build(); return; }
            avatar.Update();
            Tick();
        }

        public void SetActive(bool on) { Active = on; Paint(); }

        void Paint()
        {
            for (int i = 0; i < items.Count; i++)
            {
                Item it = items[i];
                bool key = Active && i == index, f = key || i == over;
                if (look == "Horizon")
                {
                    // No plates here: words that grow brighter, and a small sun under the one chosen with the keys.
                    Ui.To(it.Box.Child, OpacityProperty, f || it.Here || !it.Soft ? 1 : 0.7, 140);
                    Ui.To(it.Dot, OpacityProperty, key ? 1 : 0, 140);
                    if (it.Size != null) { Ui.To(it.Size, ScaleTransform.ScaleXProperty, f ? it.Big : 1, 140); Ui.To(it.Size, ScaleTransform.ScaleYProperty, f ? it.Big : 1, 140); }
                    continue;
                }
                if (look == "Still water")
                {
                    it.Box.BorderBrush = key ? Ui.Ring : i == over ? Ui.Soft : Ui.Clear;
                    if (it.Text != null) it.Text.Foreground = f || it.Here ? Ui.White : Ui.Soft;
                    continue;
                }
                if (look == "Tiles")
                {
                    it.Box.Background = it.Here ? Ui.White : f ? Ui.Panel : Ui.Clear;
                    it.Box.BorderBrush = key ? Ui.Ring : Ui.Clear;
                    if (it.Text != null) it.Text.Foreground = it.Here ? Ui.Dark : Ui.White;
                    continue;
                }
                {
                    bool open = look == "Sky"; // only words, the place you are in has no plate
                    it.Box.BorderBrush = f ? (Brush)Ui.Rim : Ui.Clear;
                    it.Box.Background = f ? Ui.PanelStrong : it.Here && !open ? Ui.Panel : Ui.Clear;
                }
                if (it.Text != null) it.Text.Opacity = f || it.Here || look == "Sky" ? 1 : 0.78;
            }
        }

        public void OnNav(Nav n)
        {
            if (n == Nav.Accept) { S.Audio.Play(Sfx.Open); items[index].Run(); return; }
            int to = index + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (to == index || to < 0 || to >= items.Count) return;
            index = to;
            S.Audio.Play(Sfx.Move);
            Paint();
        }
    }
}
