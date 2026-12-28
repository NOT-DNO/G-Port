using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GVault
{
    /// <summary>A level from 0 to 10 on a line with a knob. The mouse takes hold of it anywhere and pulls it left and right; the knob goes with the mouse.</summary>
    public class LevelBar : FrameworkElement
    {
        const double High = 46, Knob = 14;
        static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(LevelBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly DependencyProperty SizeProperty = DependencyProperty.Register("KnobSize", typeof(double), typeof(LevelBar), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        readonly Action<int> set;
        readonly Action done;
        Brush line = Ui.Line, ink = Ui.White, heart = Ui.Paper;
        int level = -1;
        bool held;

        /// <param name="set">Called with every new level while it is pulled.</param>
        /// <param name="done">It is let go.</param>
        public LevelBar(double wide, Action<int> set, Action done)
        {
            Width = wide;
            Height = High;
            this.set = set;
            this.done = done;
            Cursor = Cursors.Hand;
            VerticalAlignment = VerticalAlignment.Center;
            MouseLeftButtonDown += (o, e) => { e.Handled = true; CaptureMouse(); Hold(e.GetPosition(this).X); };
            MouseMove += (o, e) => { if (held) Hold(e.GetPosition(this).X); };
            MouseLeftButtonUp += (o, e) => { e.Handled = true; if (IsMouseCaptured) ReleaseMouseCapture(); LetGo(); };
            LostMouseCapture += delegate { LetGo(); };
            MouseEnter += delegate { Ui.To(this, SizeProperty, 1.18, 120); };
            MouseLeave += delegate { if (!held) Ui.To(this, SizeProperty, 1, 160); };
        }

        public bool Held { get { return held; } }

        /// <summary>The mouse is here with the button down.</summary>
        internal void Hold(double x)
        {
            held = true;
            double part = Math.Max(0, Math.Min(1, (x - Knob) / (Width - 2 * Knob)));
            BeginAnimation(AtProperty, null);
            SetValue(AtProperty, part);
            int to = (int)Math.Round(part * 10);
            if (to == level) return;
            level = to;
            set(to);
        }

        internal void LetGo()
        {
            if (!held) return;
            held = false;
            Ui.To(this, AtProperty, level / 10.0, 140);
            if (!IsMouseOver) Ui.To(this, SizeProperty, 1, 160);
            done();
        }

        /// <summary>The level as it is now.</summary>
        public void Show(int v)
        {
            if (held || v == level) return;
            bool first = level < 0;
            level = v;
            if (first) SetValue(AtProperty, v / 10.0); else Ui.To(this, AtProperty, v / 10.0, 140);
        }

        /// <param name="line">The empty part.</param>
        /// <param name="ink">The full part and the edge of the knob.</param>
        /// <param name="heart">Inside the knob.</param>
        public void Dress(Brush line, Brush ink, Brush heart)
        {
            if (this.line == line && this.ink == ink && this.heart == heart) return;
            this.line = line;
            this.ink = ink;
            this.heart = heart;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = Width, mid = High / 2, x = Knob + (w - 2 * Knob) * (double)GetValue(AtProperty), r = Knob * (double)GetValue(SizeProperty);
            d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, w, High)); // for the mouse
            d.DrawRoundedRectangle(line, null, new Rect(0, mid - 5, w, 10), 5, 5);
            if (x > Knob) d.DrawRoundedRectangle(ink, null, new Rect(0, mid - 5, x, 10), 5, 5);
            d.DrawEllipse(ink, null, new Point(x, mid), r, r);
            d.DrawEllipse(heart, null, new Point(x, mid), r - 4, r - 4);
        }
    }
}