using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

// What is behind the settings. Every theme has a picture of its own there, made of light in the chosen colour; no game is in it. See Ground.hlsl.
namespace GVault
{
    class GroundLight : ShaderEffect
    {
        static DependencyProperty Of(string name, int n, object first) { return DependencyProperty.Register(name, first.GetType(), typeof(GroundLight), new UIPropertyMetadata(first, PixelShaderConstantCallback(n))); }
        public static readonly DependencyProperty TimeProperty = Of("Time", 0, 0.0), SizeProperty = Of("Size", 1, new Point(1920, 1080)), ToneProperty = Of("Tone", 2, Colors.White);

        public GroundLight(string theme)
        {
            // One of its own: a shared one would hold on to every page there ever was.
            PixelShader mine = new PixelShader { ShaderRenderMode = ShaderRenderMode.HardwareOnly };
            using (Stream s = typeof(GroundLight).Assembly.GetManifestResourceStream("Ground-" + theme + ".ps")) mine.SetStreamSource(s);
            PixelShader = mine;
            foreach (DependencyProperty p in new[] { TimeProperty, SizeProperty, ToneProperty }) UpdateShaderValue(p);
        }
    }

    /// <summary>The whole window behind the settings.</summary>
    class Ground : Grid
    {
        const double Begin = 40, Round = 3600; // seconds
        readonly Shell S;
        readonly Rectangle sheet = new Rectangle { Fill = Brushes.Black };
        readonly GroundLight light;
        /// <summary>For the self-test: whose it is.</summary>
        public readonly string Theme1;

        public Ground(Shell s)
        {
            S = s;
            IsHitTestVisible = false;
            Theme1 = Theme.LookOf(s.Settings.Theme);
            Children.Add(sheet);
            if (Power.Light) CacheMode = new BitmapCache(0.7); // see SatinSky
            if (StudioThemes.Is(Theme1)) sheet.Visibility = Visibility.Collapsed; // its settings are a page of its own
            else if (Living.Works) sheet.Effect = light = new GroundLight(Theme1.Replace("Still water", "Water"));
            else if (Theme1 == "Sky") sheet.Visibility = Visibility.Collapsed;
            SizeChanged += delegate { if (light != null) light.SetValue(GroundLight.SizeProperty, new Point(Math.Max(100, ActualWidth), Math.Max(100, ActualHeight))); };
            Loaded += delegate { S.Activated += Back; S.Deactivated += Gone; away = false; Run(); };
            Unloaded += delegate { S.Activated -= Back; S.Deactivated -= Gone; Hold(); };
            if (light != null) light.SetValue(GroundLight.TimeProperty, Begin);
            Dye();
        }

        /// <summary>The colour may have been changed on this very page.</summary>
        public void Dye()
        {
            Color c = Theme.GlintOf(Theme.ColourOf(S.Settings));
            if (Math.Min(c.R, Math.Min(c.G, c.B)) > 225) c = Color.FromRgb(196, 208, 226); // white light, but not a glaring one
            if (light != null) { light.SetValue(GroundLight.ToneProperty, c); return; }
            RadialGradientBrush b = new RadialGradientBrush { Center = new Point(0.7, 0.2), GradientOrigin = new Point(0.7, 0.2), RadiusX = 0.9, RadiusY = 1.1 };
            b.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(8 + c.R / 9), (byte)(9 + c.G / 9), (byte)(12 + c.B / 9)), 0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(7, 8, 12), 1));
            b.Freeze();
            sheet.Fill = b;
        }

        bool away; // another program is in front
        void Gone(object o, EventArgs e) { Away(true); }
        void Back(object o, EventArgs e) { Away(false); }
        /// <summary>While the user is in another program it stands still, so they come back to the very same light.</summary>
        internal void Away(bool on) { if (on == away) return; away = on; Run(); }
        /// <summary>For the self-test: the moment it shows.</summary>
        internal double Time { get { return light == null ? 0 : (double)light.GetValue(GroundLight.TimeProperty); } }

        void Hold()
        {
            if (light == null) return;
            double at = Time;
            light.BeginAnimation(GroundLight.TimeProperty, null);
            light.SetValue(GroundLight.TimeProperty, at);
        }

        /// <summary>It moves only while movement is on. Stopped and set going it stays where it is: from the beginning again, the light would jump.</summary>
        public void Run()
        {
            if (light == null) return;
            Hold();
            if (!S.Settings.Motion || !IsLoaded || away) return;
            DoubleAnimation a = new DoubleAnimation(Time, Time + Round, TimeSpan.FromSeconds(Round)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(a, 30);
            light.BeginAnimation(GroundLight.TimeProperty, a);
        }
    }
}