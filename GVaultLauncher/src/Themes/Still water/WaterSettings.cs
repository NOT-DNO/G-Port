using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>
    /// The settings in the Still water theme: the lake at night. The parts stand at the far shore, the open one in the middle, under the moon and in the
    /// water once more; the others glide round. Its settings lie on the water below, in one quiet column.
    /// </summary>
    public partial class SettingsScreen
    {
        class RowS { public Grid All; public int K; public Rectangle Under, Glow, Fine; public TranslateTransform Slide = new TranslateTransform(); }
        class Part1 { public Grid All; public TextBlock Name; public ScaleTransform Size = new ScaleTransform(1, 1); public TranslateTransform Place = new TranslateTransform(); public double Wide; public int At = 99; }
        const double ShoreY = 264, SideX = 420, SideW = 1080, RowH = 84, Row0 = 372, Small = 0.54;
        const int InView = 7;
        bool calm;
        Shore pier;
        Canvas rowsAt;
        readonly List<RowS> rowsS = new List<RowS>();
        readonly List<Part1> partsS = new List<Part1>();
        TextBlock further;
        Border table1;
        int firstS;

        void LayWater()
        {
            Background = Ui.Clear;
            pier = new Shore(ShoreY, 104, 0.42, 9);
            Children.Add(pier);
            pier.Put(new Word(Glyph.Back, Lang.T("Settings"), () => S.GoBack(), 26, 56, true), 100, 40);
            Avatar face = new Avatar(S, 44) { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(0), Margin = new Thickness(20, 0, 0, 0) };
            skyClock = new DayClock(S, 22, Ui.Normal, 15);
            TextBlock who = Ui.Text(Lang.Name(S.PlayerName), 20, Ui.White, Ui.Semi);
            skyTag = new PlayerTag(who, 15) { Margin = new Thickness(14, -3, 4, 0) };
            fixedFresh = () => { face.Update(); who.Text = Lang.Name(S.PlayerName); };
            StackPanel right = Ui.Row(skyClock, face, skyTag);
            Canvas.SetRight(right, 90);
            Canvas.SetTop(right, 40);
            pier.Children.Add(right);
            partsS.Clear();
            rowsS.Clear();
            for (int i = 0; i < pages.Count; i++)
            {
                int n = i;
                Part1 p = new Part1 { Name = Eve.Bold(Lang.T(pages[i].Key), 54) };
                p.Name.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                p.Wide = Math.Ceiling(p.Name.DesiredSize.Width) + 4;
                p.Name.TextTrimming = TextTrimming.None;
                p.All = new Grid { Width = p.Wide, Height = 76, Background = Ui.Clear, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(0, 1), RenderTransform = new TransformGroup { Children = { p.Size, p.Place } }, Children = { p.Name } };
                p.Name.VerticalAlignment = VerticalAlignment.Bottom;
                Canvas.SetTop(p.All, ShoreY - 76 + 4);
                Ui.OnClick(p.All, () => { if (n == page) return; row = -1; S.Audio.Play(Sfx.Tab); Open(n); S.UpdateHints(); });
                Ui.OnHover(p.All, on => { if (n != page) p.Name.Foreground = on ? Ui.White : Ui.Soft; });
                pier.Bank.Children.Add(p.All);
                partsS.Add(p);
            }
            rowsAt = new Canvas { Width = 1920, Height = 1080 };
            pier.Children.Add(rowsAt);
            further = Ui.Icon("\uE70D", 15, Ui.Soft);
            pier.Put(further, 952, Row0 + InView * RowH + 14);
        }

        /// <summary>The open part in the middle, the others on both sides of it. They go round the short way.</summary>
        void GlideParts()
        {
            int n = partsS.Count, half = n / 2;
            double[] at = new double[n];
            const double gap = 62;
            double wide = partsS[page].Wide;
            at[page] = 960 - wide / 2;
            double l = 960 - wide / 2 - gap, r = 960 + wide / 2 + gap;
            for (int k = 1; k <= half; k++)
            {
                int b = (page + k) % n, a = (page - k + n) % n;
                at[b] = r;
                r += partsS[b].Wide * Small + gap;
                if (a == b) continue;
                l -= partsS[a].Wide * Small;
                at[a] = l;
                l -= gap;
            }
            for (int i = 0; i < n; i++)
            {
                int k = ((i - page) % n + n) % n;
                if (k > half) k -= n;
                Part1 p = partsS[i];
                bool on = k == 0, jump = p.At == 99 || Math.Abs(k - p.At) > half;
                int ms = jump ? 0 : 420;
                double seen = on ? 1 : Math.Max(0.35, 0.95 - 0.16 * Math.Abs(k));
                p.At = k;
                foreach (DependencyProperty q in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) if (ms == 0) { p.Size.BeginAnimation(q, null); p.Size.SetValue(q, on ? 1 : Small); } else Ui.To(p.Size, q, on ? 1 : Small, ms);
                if (ms == 0) { p.Place.BeginAnimation(TranslateTransform.XProperty, null); p.Place.X = at[i]; p.All.BeginAnimation(OpacityProperty, null); p.All.Opacity = 0; } else Ui.To(p.Place, TranslateTransform.XProperty, at[i], ms);
                Ui.To(p.All, OpacityProperty, seen, 420);
                p.Name.Foreground = !on ? Ui.Soft : row < 0 ? (Brush)Ui.Ring : Ui.White;
            }
        }

        void OpenWater()
        {
            rowsAt.Children.Clear();
            rowsS.Clear();
            fresh.Clear();
            firstS = 0;
            List<Setting> l = pages[page].Value;
            for (int i = 0; i < l.Count; i++) RowWater(l[i], i);
            table1 = null;
            if (pages[page].Key == "Controls")
            {
                double y = Row0 + l.Count * RowH + 18;
                Eve.Set(rowsAt, table1 = new Border { Width = SideW, Height = 1000 - y, Child = new Viewbox { Child = new ControlsTable(S.LastInput), Stretch = Stretch.Uniform } }, SideX, y);
            }
            row = Math.Min(row, l.Count - 1);
            // What is on the water comes up one after the other.
            for (int i = 0; i < Math.Min(InView, rowsS.Count); i++)
            {
                RowS r = rowsS[i];
                r.Slide.Y = 26;
                Ui.To(r.Slide, TranslateTransform.YProperty, 0, 380, i * 36, null);
                r.All.Opacity = 0;
                Ui.To(r.All, OpacityProperty, 1, 320, i * 36, null);
            }
            if (table1 != null) Eve.Fade(table1);
            Refresh();
            Paint();
        }

        void RowWater(Setting s, int k)
        {
            RowS r = new RowS { K = k };
            r.All = new Grid { Width = SideW, Height = RowH, Background = Ui.Clear, Cursor = Cursors.Hand, RenderTransform = r.Slide };
            FrameworkElement e = s.Is != null ? SwitchWater(s) : s.Dots != null ? DotsWater(s, k) : s.Set != null ? LevelWater(s, k) : null;
            if (e == null)
            {
                TextBlock t = Eve.Bold("", 20);
                t.MaxWidth = 420;
                fresh.Add(() => t.Text = Lang.Name(s.Value()));
                e = t;
            }
            e.HorizontalAlignment = HorizontalAlignment.Right;
            e.VerticalAlignment = VerticalAlignment.Center;
            e.Margin = new Thickness(0, 0, 2, 0);
            e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Width = SideW - Math.Max(s.Turns && s.Dots == null ? 270 : 130, e.DesiredSize.Width) - 40 };
            TextBlock name = Eve.Bold(Lang.Name(s.Name), 22);
            name.HorizontalAlignment = HorizontalAlignment.Left;
            text.Children.Add(name);
            if (s.About != null)
            {
                TextBlock a = Bits.Quiet(Lang.Name(s.About), 16);
                a.HorizontalAlignment = HorizontalAlignment.Left;
                a.Margin = new Thickness(0, 4, 0, 0);
                a.TextWrapping = TextWrapping.Wrap;
                a.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                a.LineHeight = 19;
                a.MaxHeight = 39;
                text.Children.Add(a);
            }
            r.Fine = new Rectangle { Height = 1, Fill = Ui.Line, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            r.Glow = new Rectangle { Height = 22, Fill = Shoreline.Glow, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -22), Opacity = 0, IsHitTestVisible = false };
            r.Under = new Rectangle { Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = Ui.Ring, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0, IsHitTestVisible = false };
            foreach (UIElement x in new UIElement[] { text, e, r.Fine, r.Glow, r.Under }) r.All.Children.Add(x);
            r.All.MouseEnter += delegate { if (Shell.MouseMoved) Take(k); };
            Ui.OnClick(r.All, () => { Take(k); if (s.Set == null) Change(0); });
            Eve.Set(rowsAt, r.All, SideX, 0);
            rowsS.Add(r);
        }

        FrameworkElement SwitchWater(Setting s)
        {
            Border knob = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(8), Margin = new Thickness(5, 0, 5, 0) }, b = new Border { Width = 72, Height = 38, CornerRadius = new CornerRadius(11), Child = knob };
            fresh.Add(() => { bool on = s.Is(); b.Background = on ? (Brush)Ui.Ring : Shoreline.Track; knob.Background = on ? Ui.Dark : Ui.White; knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; });
            return b;
        }

        FrameworkElement LevelWater(Setting s, int k)
        {
            TextBlock number = Eve.Bold("", 20);
            number.Width = 50;
            number.TextAlignment = TextAlignment.Right;
            number.Margin = new Thickness(20, 0, 8, 3);
            LevelBar line = Pull(s, k, 300);
            line.Dress(Shoreline.Track, Ui.Ring, Ui.Dark);
            fresh.Add(() => { line.Show(s.Now()); number.Text = Grade(s); });
            return Ui.Row(line, number);
        }

        FrameworkElement DotsWater(Setting s, int k)
        {
            StackPanel p = Ui.Row();
            for (int i = 0; i < s.Dots.Length; i++)
            {
                int n = i;
                Color c = Theme.GlintOf(Theme.Colours[i].Name);
                Pane b = new Pane(36, 36, 10) { Margin = new Thickness(18, 0, 0, 0), Cursor = Cursors.Hand };
                b.Fill(Ui.Solid(255, c.R, c.G, c.B));
                Ui.OnHover(b, on => b.Over = on);
                Ui.OnClick(b, () => { Take(k); s.ToDot(n); Changed(Sfx.Select); });
                fresh.Add(() => b.On = n == s.Dot());
                p.Children.Add(b);
            }
            p.Margin = new Thickness(0, 0, 8, 0);
            return p;
        }

        /// <summary>The chosen row is in sight.</summary>
        void PlaceWater()
        {
            if (row >= 0) firstS = Math.Max(row - InView + 1, Math.Min(firstS, row));
            firstS = Math.Max(0, Math.Min(firstS, Math.Max(0, rowsS.Count - InView)));
            for (int n = 0; n < rowsS.Count; n++)
            {
                rowsS[n].All.Visibility = n >= firstS && n < firstS + InView ? Visibility.Visible : Visibility.Hidden;
                Canvas.SetTop(rowsS[n].All, Row0 + (n - firstS) * RowH);
            }
            further.Visibility = firstS + InView < rowsS.Count ? Visibility.Visible : Visibility.Hidden;
        }

        void PaintWater()
        {
            PlaceWater();
            GlideParts();
            foreach (RowS r in rowsS)
            {
                bool on = r.K == row;
                Ui.To(r.Under, OpacityProperty, on ? 1 : 0, 140);
                Ui.To(r.Glow, OpacityProperty, on ? 0.55 : 0, 140);
            }
            if (fixedFresh != null) fixedFresh();
            foreach (Action a in fresh) a();
        }

        void WheelWater(int d)
        {
            if (row >= 0 && pages[page].Value[row].Set != null) { Change(d); return; }
            StepRow(-d);
        }

        bool StepRow(int d)
        {
            int to = row + d;
            if (to < 0 || to >= rowsS.Count) return false;
            row = to;
            S.Audio.Play(Sfx.Move);
            Paint();
            S.UpdateHints();
            return true;
        }

        void PartWater(int d)
        {
            S.Audio.Play(Sfx.Tab);
            row = Math.Min(row, 0);
            Open((page + d + pages.Count) % pages.Count);
            S.UpdateHints();
        }

        void NavWater(Nav n)
        {
            if (n == Nav.PrevTab || n == Nav.NextTab) { PartWater(n == Nav.PrevTab ? -1 : 1); return; }
            if (row < 0)
            {
                if (n == Nav.Back) S.GoBack();
                else if (n == Nav.Down || n == Nav.Accept) StepRow(1);
                else if (n == Nav.Left || n == Nav.Right) PartWater(n == Nav.Left ? -1 : 1);
                return;
            }
            if (n == Nav.Back && S.LastInput == PadKind.Mouse) S.GoBack();
            else if (n == Nav.Back || (n == Nav.Up && row == 0))
            {
                S.Audio.Play(n == Nav.Back ? Sfx.Back : Sfx.Move);
                row = -1;
                Paint();
                S.UpdateHints();
            }
            else if (n == Nav.Up || n == Nav.Down) StepRow(n == Nav.Up ? -1 : 1);
            else if (n == Nav.Left || n == Nav.Right) Side(pages[page].Value[row], n == Nav.Left ? -1 : 1);
            else if (n == Nav.Accept) Change(0);
        }

        Hint[] HintsWater()
        {
            if (row < 0) return new[] { new Hint(Nav.Right, Lang.T("Next part")), new Hint(Nav.Accept, Lang.T("Select")), new Hint(Nav.Back, Lang.T("Back")) };
            return new[] { new Hint(Nav.Accept, Lang.T("Change")), new Hint(Nav.NextTab, Lang.T("Next part")), new Hint(Nav.Back, Lang.T("Back")) };
        }
    }
}