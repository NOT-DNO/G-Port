using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>
    /// Gives a still picture depth: near and far parts move apart, as if a camera floats around it. Drawn live by
    /// the graphics card (Living.hlsl) and repeats every two minutes without a jump.
    /// </summary>
    public class Living : ShaderEffect
    {
        public const double Round = 120;

        static readonly PixelShader Shader = new PixelShader { ShaderRenderMode = ShaderRenderMode.HardwareOnly };
        static bool broken;

        /// <summary>Whether this PC's graphics card can draw it. If not, pictures zoom slowly as before.</summary>
        public static bool Works { get { return !broken && RenderCapability.IsPixelShaderVersionSupported(3, 0); } }

        /// <summary>The graphics card refused after all.</summary>
        public static event Action Refused;

        static DependencyProperty Texture(string name, int n) { return RegisterPixelShaderSamplerProperty(name, typeof(Living), n, SamplingMode.Bilinear); }
        static DependencyProperty Number(string name, int n) { return DependencyProperty.Register(name, typeof(double), typeof(Living), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(n))); }

        static readonly DependencyProperty PictureProperty = Texture("Picture", 0), NearProperty = Texture("Near", 1);
        static readonly DependencyProperty TimeProperty = Number("Time", 0), MovementProperty = Number("Movement", 1);
        public static readonly DependencyProperty PowerProperty = Number("Power", 2);

        static Living()
        {
            using (System.IO.Stream s = typeof(Living).Assembly.GetManifestResourceStream("Living.ps")) Shader.SetStreamSource(s);
            PixelShader.InvalidPixelShaderEncountered += delegate
            {
                if (broken) return;
                broken = true;
                Log.Write("The graphics card can't draw living pictures; using the slow zoom");
                if (Refused != null) Refused();
            };
        }

        readonly AnimationClock clock;

        public Living(BitmapSource picture)
        {
            PixelShader = Shader;
            foreach (DependencyProperty p in new[] { TimeProperty, MovementProperty, PowerProperty }) UpdateShaderValue(p);
            SetValue(PictureProperty, new ImageBrush(picture));
            SetValue(NearProperty, new ImageBrush(picture)); // not looked at until there is depth
            DoubleAnimation a = new DoubleAnimation(0, Round, TimeSpan.FromSeconds(Round)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(a, GVault.Power.Light ? 30 : 60);
            clock = a.CreateClock();
            ApplyAnimationClock(TimeProperty, clock);
        }

        public double Seconds { get { return (double)GetValue(TimeProperty); } }
        public double Power { get { return (double)GetValue(PowerProperty); } }

        static double Part(int movement) { return Math.Max(0, Math.Min(10, movement)) / 5.0; }

        /// <summary>How much larger than the screen the picture is drawn. The same as in Living.hlsl.</summary>
        public static double Zoom(int movement) { return 1.02 + 0.03 * Part(movement); }

        /// <summary>Movement from 0 to 10, where 5 is normal. Changed softly once it is on the screen.</summary>
        public void Set(int movement, bool now)
        {
            if (now) SetValue(MovementProperty, Part(movement)); else Ui.Glide(this, MovementProperty, Part(movement), 700, null);
        }

        public double ShownZoom { get { return 1.02 + 0.03 * (double)GetValue(MovementProperty); } }

        /// <summary>It is on its way out, until it is woken again.</summary>
        public bool Leaving { get; private set; }

        /// <summary>It knows what is near and far. Before that it shows the plain picture, holding still.</summary>
        public bool Deep { get; private set; }

        /// <summary>The same picture, but sharper.</summary>
        public void SetPicture(BitmapSource picture) { SetValue(PictureProperty, new ImageBrush(picture)); if (!Deep) SetValue(NearProperty, new ImageBrush(picture)); }

        public void SetDepth(BitmapSource near) { SetValue(NearProperty, new ImageBrush(near)); Deep = true; Wake(); }

        /// <summary>The movement grows from nothing.</summary>
        public void Wake() { Leaving = false; if (Deep) Ui.Glide(this, PowerProperty, 1, 4000, null); }

        /// <summary>The movement dies down, then "done", unless it was woken meanwhile.</summary>
        public void Sleep(Action done) { Leaving = true; Ui.Glide(this, PowerProperty, 0, Deep ? 1200 : 1, () => { if (Leaving) done(); }); }

        public void Rest(bool on) { if (on) clock.Controller.Pause(); else clock.Controller.Resume(); }

        /// <summary>Lets go of the pictures and the clock.</summary>
        public void End()
        {
            ApplyAnimationClock(TimeProperty, null);
            clock.Controller.Remove();
            // The shared program remembers every effect that uses it, and with it the pictures, until told otherwise.
            PixelShader = null;
            foreach (DependencyProperty p in new[] { PictureProperty, NearProperty }) ClearValue(p);
        }
    }
}
