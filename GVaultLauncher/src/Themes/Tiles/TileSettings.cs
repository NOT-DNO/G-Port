using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GVault
{
    /// <summary>
    /// The settings in the Tiles theme: nine small tiles, one for every part. The one that is opened flies up and becomes the head of the page,
    /// the others go, and there is nothing but its settings. Back, and it flies to its place again.
    /// </summary>
    public partial class SettingsScreen
    {
        const double TileW = 330, TileH = 164, TileGap = 16, TileX = 449, TileY = 262, HeadX = 380, HeadY = 112, HeadW = 1160, HeadH = 84, LineH = 78, LineGap = 10, Lines0 = 218;
        const int LinesSeen = 8;
        class Row1 { public Pane All; public TranslateTransform Slide = new TranslateTransform(); }
        bool tiled, inside;
        Board plan;
        Canvas wall, focusRows;
        Grid focusRoom;
        Pane head;
        Grid headIn;
        TextBlock headSign, headName, headMore;
        readonly List<Pane> nine = new List<Pane>();
        readonly List<Row1> rows1 = new List<Row1>();
        readonly TranslateTransform roll = new TranslateTransform();
        int firstRow;
        Action fixedFresh;

        void LayTiles()
        {
            Background = Ui.Clear;
            inside = row >= 0;
            nine.Clear();
            rows1.Clear();
            Avatar face = new Avatar(S, 44) { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(0) };
            TextBlock who = Eve.Bold(Lang.Name(S.PlayerName), 23);
            skyTag = new PlayerTag(who, 15) { Margin = new Thickness(14, -3, 0, 0) };
            fixedFresh = () => { face.Update(); who.Text = Lang.Name(S.PlayerName); };
            Children.Add(Ui.At(Ui.Row(face, skyTag), HorizontalAlignment.Left, VerticalAlignment.Top, 64, 34, 0, 0));
            Children.Add(Ui.At(Eve.Bold(Lang.T("Settings"), 28), HorizontalAlignment.Center, VerticalAlignment.Top, 0, 34, 0, 0));
            skyClock = new DayClock(S, 21, Ui.Normal, 14);
            Children.Add(Ui.At(skyClock, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 32, 64, 0));

            plan = new Board { RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1) };
            Children.Add(plan);
            for (int i = 0; i < pages.Count; i++)
            {
                int n = i;
                Pane p = new Pane(TileW, TileH, 22);
                p.Put(Ui.Icon(Signs[Array.IndexOf(Signs, pages[i].Key) + 1], 32, Ui.White), 24, 26);
                TextBlock name = Eve.Bold(Lang.T(pages[i].Key), 22);
                name.MaxWidth = TileW - 48;
                p.Low(name, 25, 25);
                nine.Add(p);
                plan.Spot(p, TileX + i % 3 * (TileW + TileGap), TileY + i / 3 * (TileH + TileGap), () => { page = n; Enter1(0); });
            }
            plan.Moved = pointer => { if (inside) return; page = nine.IndexOf(plan.Now); Paint(); };

            wall = Eve.Stage(); // only the open part
            Children.Add(wall);
            focusRows = new Canvas { RenderTransform = roll };
            focusRoom = new Grid { Width = HeadW + 60, Height = LinesSeen * (LineH + LineGap) + 20, ClipToBounds = true, Children = { focusRows } };
            Eve.Set(wall, focusRoom, HeadX - 30, Lines0 - 10);
            head = new Pane(HeadW, HeadH, 22) { Open = true };
            headSign = Ui.Icon("", 30, Ui.Dark);
            headName = Eve.Bold("", 30);
            headName.Foreground = Ui.Dark;
            headName.Margin = new Thickness(20, -5, 0, 0);
            headMore = Ui.Text("", 18, Ui.Dark, Ui.Normal);
            headMore.Opacity = 0.62;
            headIn = new Grid { Width = HeadW, Height = HeadH };
            headIn.Children.Add(Ui.At(Ui.Row(headSign, headName), HorizontalAlignment.Left, VerticalAlignment.Center, 30, 0, 0, 0));
            headIn.Children.Add(Ui.At(headMore, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 30, 2));
            head.In.Children.Add(headIn);
            head.Cursor = Cursors.Hand; // the parts in a list
            Ui.OnClick(head, () => { S.Audio.Play(Sfx.Select); S.PickOne(Lang.T("Settings"), pages.Select(p => Lang.T(p.Key)).ToArray(), page, null, n => PartTiles(n - page)); });
            Eve.Set(wall, head, HeadX, HeadY);
            Focus1(inside, false);
        }

        /// <summary>The page turns to one part and nothing else, or back to all of them.</summary>
        void Focus1(bool on, bool slowly)
        {
            Rect tile = nine[page].Where, up = new Rect(HeadX, HeadY, HeadW, HeadH), from = on ? tile : up, to = on ? up : tile;
            int ms = slowly ? 360 : 0;
            Far(head, WidthProperty, from.Width, to.Width, ms);
            Far(head, HeightProperty, from.Height, to.Height, ms);
            Far(head, Canvas.LeftProperty, from.X, to.X, ms);
            Far(head, Canvas.TopProperty, from.Y, to.Y, ms);
            Far(headIn, OpacityProperty, on ? 0 : 1, on ? 1 : 0, slowly ? 260 : 0);
            // The others come nearer and are gone, as if one went in between them.
            plan.RenderTransformOrigin = new Point((tile.X + tile.Width / 2) / 1920, (tile.Y + tile.Height / 2) / 1080);
            Far(plan.RenderTransform, ScaleTransform.ScaleXProperty, on ? 1 : 1.35, on ? 1.35 : 1, ms);
            Far(plan.RenderTransform, ScaleTransform.ScaleYProperty, on ? 1 : 1.35, on ? 1.35 : 1, ms);
            Far(plan, OpacityProperty, on ? 1 : 0, on ? 0 : 1, slowly ? 240 : 0);
            plan.IsHitTestVisible = !on;
            wall.IsHitTestVisible = on;
            if (on) { head.BeginAnimation(OpacityProperty, null); head.Opacity = 1; }
            else Far(head, OpacityProperty, slowly ? 1 : 0, 0, slowly ? 420 : 0);
            if (!on) Far(focusRoom, OpacityProperty, slowly ? 1 : 0, 0, slowly ? 130 : 0);
            else { focusRoom.BeginAnimation(OpacityProperty, null); focusRoom.Opacity = 1; }
        }

        static void Far(System.Windows.Media.Animation.IAnimatable e, DependencyProperty p, double from, double to, int ms)
        {
            e.BeginAnimation(p, null);
            ((DependencyObject)e).SetValue(p, ms == 0 ? to : from);
            if (ms > 0) Ui.To(e, p, to, ms);
        }

        void Enter1(int at)
        {
            inside = true;
            row = at;
            S.Audio.Play(Sfx.Open);
            OpenTiles();
            Focus1(true, true);
            Fall1(0, 130);
            S.UpdateHints();
        }

        void Leave1()
        {
            inside = false;
            row = -1;
            S.Audio.Play(Sfx.Back);
            Focus1(false, true);
            Paint();
            S.UpdateHints();
        }

        /// <summary>The rows come in one after the other: from below, or from the side one is going to.</summary>
        void Fall1(int side, int wait)
        {
            for (int i = 0; i < rows1.Count; i++)
            {
                Row1 r = rows1[i];
                DependencyProperty p = side == 0 ? TranslateTransform.YProperty : TranslateTransform.XProperty;
                int later = wait + Math.Min(i, LinesSeen) * 32;
                r.Slide.SetValue(p, side == 0 ? 46.0 : 90.0 * side);
                Ui.To(r.Slide, p, 0, 340, later, null);
                r.All.Opacity = 0;
                Ui.To(r.All, OpacityProperty, 1, 260, later, null);
            }
        }

        void OpenTiles()
        {
            focusRows.Children.Clear();
            rows1.Clear();
            fresh.Clear();
            firstRow = 0;
            roll.BeginAnimation(TranslateTransform.YProperty, null);
            roll.Y = 0;
            headSign.Text = Signs[Array.IndexOf(Signs, pages[page].Key) + 1];
            headName.Text = Lang.T(pages[page].Key);
            headMore.Text = Lang.Number((page + 1) + " / " + pages.Count);
            List<Setting> l = pages[page].Value;
            for (int i = 0; i < l.Count; i++)
            {
                Row1 one = new Row1 { All = Line1(l[i], i) };
                one.All.RenderTransform = one.Slide;
                Eve.Set(focusRows, one.All, 30, 10 + i * (LineH + LineGap));
                rows1.Add(one);
            }
            if (pages[page].Key == "Controls")
            {
                double high = (LinesSeen - l.Count) * (LineH + LineGap) - LineGap;
                Pane p = new Pane(HeadW, high, 20);
                p.In.Children.Add(Ui.At(new Viewbox { Child = new ControlsTable(S.LastInput), StretchDirection = StretchDirection.DownOnly }, HorizontalAlignment.Center, VerticalAlignment.Center, 20, 10, 20, 12));
                Row1 one = new Row1 { All = p };
                p.RenderTransform = one.Slide;
                Eve.Set(focusRows, p, 30, 10 + l.Count * (LineH + LineGap));
                rows1.Add(one);
            }
            row = inside ? Math.Max(0, Math.Min(row, l.Count - 1)) : -1;
            Refresh();
            Paint();
        }

        Pane Line1(Setting s, int k)
        {
            Pane p = new Pane(HeadW, LineH, 20) { Background = Ui.Clear, Cursor = Cursors.Hand };
            FrameworkElement e = s.Is != null ? Switch(s) : s.Dots != null ? Squares(s, k) : s.Set != null ? Pulled(s, k) : s.Turns ? Chip(s) : null;
            if (e == null)
            {
                TextBlock t = Eve.Bold("", 20);
                t.MaxWidth = 420;
                fresh.Add(() => t.Text = Lang.Name(s.Value()));
                e = t;
            }
            e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(28, 0, 0, 3), Width = HeadW - 28 - 26 - 30 - Math.Max(s.Turns && s.Dots == null ? 260 : 90, e.DesiredSize.Width) };
            text.Children.Add(Left1(Eve.Bold(Lang.Name(s.Name), 21)));
            if (s.About != null)
            {
                TextBlock a = Left1(Bits.Quiet(Lang.Name(s.About), 15.5));
                a.TextWrapping = TextWrapping.Wrap;
                a.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                a.LineHeight = 18;
                a.MaxHeight = 37;
                a.Margin = new Thickness(0, 2, 0, 0);
                text.Children.Add(a);
            }
            p.In.Children.Add(text);
            p.In.Children.Add(Ui.At(e, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 26, 0));
            p.MouseEnter += delegate { if (Shell.MouseMoved) Take(k); };
            Ui.OnClick(p, () =>
            {
                Take(k);
                if (s.Set == null) Change(0); // a level has its bar
            });
            return p;
        }

        static TextBlock Left1(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Left; return t; }

        FrameworkElement Switch(Setting s)
        {
            Border knob = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(10), Margin = new Thickness(5, 0, 5, 0) }, b = new Border { Width = 74, Height = 40, CornerRadius = new CornerRadius(14), Child = knob };
            fresh.Add(() => { bool on = s.Is(); b.Background = on ? (Brush)Ui.Ring : Ui.Panel; knob.Background = on ? Ui.Dark : Ui.White; knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; });
            return b;
        }

        FrameworkElement Pulled(Setting s, int k)
        {
            TextBlock number = Eve.Bold("", 20);
            number.Width = 48;
            number.TextAlignment = TextAlignment.Right;
            number.Margin = new Thickness(12, -4, 0, 0);
            LevelBar line = Pull(s, k, 340);
            fresh.Add(() => { line.Dress(Tints.Track, Ui.Ring, Ui.Dark); line.Show(s.Now()); number.Text = Grade(s); });
            return Ui.Row(line, number);
        }

        /// <summary>What it is now, on a small tile. The others are in the list that opens.</summary>
        FrameworkElement Chip(Setting s)
        {
            TextBlock t = Eve.Bold("", 18);
            t.MaxWidth = 380;
            fresh.Add(() => t.Text = Lang.Name(s.Value()));
            t.Text = Lang.Name(s.Value());
            return new Border { Child = t, Background = Ui.Panel, CornerRadius = new CornerRadius(14), Padding = new Thickness(22, 8, 22, 11) };
        }
        FrameworkElement Squares(Setting s, int k)
        {
            StackPanel p = Ui.Row();
            for (int i = 0; i < s.Dots.Length; i++)
            {
                int n = i;
                Color c = Theme.FrameOf(Theme.Colours[i].Name);
                Pane b = new Pane(38, 38, 12) { Margin = new Thickness(i == 0 ? 0 : 18, 0, 4, 0), Cursor = Cursors.Hand };
                b.Fill(Ui.Solid(255, c.R, c.G, c.B));
                Ui.OnHover(b, on => b.Over = on);
                Ui.OnClick(b, () => { Take(k); s.ToDot(n); Changed(Sfx.Select); });
                fresh.Add(() => b.On = n == s.Dot());
                p.Children.Add(b);
            }
            return p;
        }

        void PaintTiles()
        {
            plan.Choose(nine[page]);
            plan.Paint(!inside);
            for (int i = 0; i < rows1.Count; i++) rows1[i].All.On = inside && i == row;
            int all = pages[page].Value.Count;
            if (row >= 0) firstRow = Math.Max(row - LinesSeen + 1, Math.Min(firstRow, row));
            firstRow = Math.Max(0, Math.Min(firstRow, Math.Max(0, all - LinesSeen)));
            Ui.To(roll, TranslateTransform.YProperty, -firstRow * (LineH + LineGap), 200);
            if (fixedFresh != null) fixedFresh();
            foreach (Action a in fresh) a();
        }

        void PartTiles(int d)
        {
            int to = (page + d + pages.Count) % pages.Count;
            S.Audio.Play(Sfx.Tab);
            page = to;
            if (!inside) { Paint(); S.UpdateHints(); return; }
            row = 0;
            OpenTiles();
            Fall1(Lang.Rtl ? -d : d, 0);
            Far(headIn, OpacityProperty, 0.2, 1, 260);
            S.UpdateHints();
        }

        void WheelTiles(int d)
        {
            if (!inside) return;
            if (row >= 0 && pages[page].Value[row].Set != null) { Change(d); return; }
            Down1(-d);
        }

        void Down1(int d)
        {
            int to = Math.Max(0, Math.Min(pages[page].Value.Count - 1, row + d));
            if (to == row) return;
            row = to;
            S.Audio.Play(Sfx.Move);
            Paint();
            S.UpdateHints();
        }

        void NavTiles(Nav n)
        {
            if (n == Nav.PrevTab || n == Nav.NextTab) { PartTiles(n == Nav.PrevTab ? -1 : 1); return; }
            if (!inside)
            {
                if (n == Nav.Back) S.GoBack();
                else if (n == Nav.Accept) Enter1(0);
                else { plan.Choose(nine[page]); if (plan.Step(n)) S.Audio.Play(Sfx.Move); }
                return;
            }
            Setting s = pages[page].Value[row];
            if (n == Nav.Back) Leave1();
            else if (n == Nav.Up || n == Nav.Down) Down1(n == Nav.Up ? -1 : 1);
            else if (n == Nav.First || n == Nav.Last) Down1(n == Nav.First ? -99 : 99);
            else if (n == Nav.Left || n == Nav.Right) Side(s, n == Nav.Left ? -1 : 1);
            else if (n == Nav.Accept) Change(0);
        }

        /// <summary>Left or right on a setting: its level, or off and on.</summary>
        void Side(Setting s, int d)
        {
            if (s.Is != null) { if (s.Is() != d > 0) Change(d); }
            else if (s.Set != null) Change(d);
        }

        Hint[] HintsTiles()
        {
            if (!inside) return new[] { new Hint(Nav.Accept, Lang.T("Open")), new Hint(Nav.Back, Lang.T("Back")) };
            Setting s = row >= 0 && row < pages[page].Value.Count ? pages[page].Value[row] : null;
            return new[] { new Hint(s != null && s.Set != null ? Nav.Right : Nav.Accept, Lang.T("Change")), new Hint(Nav.NextTab, Lang.T("Next part")), new Hint(Nav.Back, Lang.T("Back")) };
        }
    }
}