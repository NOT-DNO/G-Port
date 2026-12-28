using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace GStudio
{
    /// <summary>A piece of cloth or hair in the wind.</summary>
    class Cloth : ShaderEffect
    {
        // One for each: a shared one would hold on to every picture there ever was.
        static PixelShader Load() { PixelShader p = new PixelShader(); using (Stream s = typeof(Cloth).Assembly.GetManifestResourceStream("Cloth.ps")) p.SetStreamSource(s); return p; }
        static DependencyProperty N(string n, int r) { return DependencyProperty.Register(n, typeof(double), typeof(Cloth), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(r))); }
        static readonly DependencyProperty In = RegisterPixelShaderSamplerProperty("In", typeof(Cloth), 0, SamplingMode.Bilinear), Full = RegisterPixelShaderSamplerProperty("Full", typeof(Cloth), 1, SamplingMode.Bilinear);
        static readonly DependencyProperty A = N("A", 0), B = N("B", 1), V = N("V", 2);
        readonly double turn;
        public Cloth(BitmapSource of, bool hair, double seconds)
        {
            turn = seconds; PixelShader = Load(); SetValue(Full, new ImageBrush(of)); SetValue(V, hair ? 1.0 : 0.0); SetValue(A, .8); SetValue(B, 2.0);
            foreach (DependencyProperty p in new[] { In, Full, A, B, V }) UpdateShaderValue(p);
        }
        public void Go()
        {
            if (a != null) { a.Controller.Resume(); b.Controller.Resume(); return; }
            a = GVault.Ui.RollClock(this, A, .8, .8 + 2 * Math.PI, turn); b = GVault.Ui.RollClock(this, B, 2, 2 + 2 * Math.PI, turn * .63);
        }
        AnimationClock a, b;
        /// <summary>For a figure with a clock of its own.</summary>
        public void At(double t) { SetValue(A, .8 + t * 2 * Math.PI / turn); SetValue(B, 2 + t * 2 * Math.PI / (turn * .63)); }
        /// <summary>It stays as it is, and goes on from there: else it would jump.</summary>
        public void Rest() { if (a == null) return; a.Controller.Pause(); b.Controller.Pause(); }
    }
}
