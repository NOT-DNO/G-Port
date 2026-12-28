using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>The part of the background that moves a game's picture and plays a video over it.</summary>
    public partial class Backdrop
    {
        /// <summary>A player and its twin. Near the end of the video the twin begins it again and fades in over the first one, so it goes round without a jump.</summary>
        MediaElement clip = Player(), twin = Player();
        static MediaElement Player()
        {
            return new MediaElement
            {
                LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, IsMuted = true, Volume = 0, Opacity = 0, IsHitTestVisible = false, ScrubbingEnabled = true,
                Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
        }
        const double Over = 1.0; // seconds of the video that are seen together with its beginning
        bool twinReady, turning, alone; // the twin waits at the beginning; it fades in now; it could not be opened
        readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        double clipSeconds;
        bool clipShown, clipPaused, clipLeaving;
        Action<string> clipFailed;
        int clipTicket;

        /// <summary>Both players. They stand over the pictures here, or in the background of a theme that has its own: see Lend.</summary>
        readonly Grid film = new Grid { IsHitTestVisible = false };
        Reel lent;

        /// <summary>The video plays in this theme's own background; null: here again.</summary>
        internal void Lend(Reel to)
        {
            if (to == lent) return;
            StopClip(true);
            ((Panel)film.Parent).Children.Remove(film);
            film.BeginAnimation(OpacityProperty, null);
            film.Opacity = 1;
            film.OpacityMask = null;
            film.Width = film.Height = double.NaN;
            lent = to;
            if (to == null) { Panel.SetZIndex(film, 5); art.Children.Add(film); return; }
            to.StillOn = () => ClipVisible && ClipCover > 0.98;
            to.Take(film);
        }

        /// <summary>Adds the video to the picture layer, over the pictures and under the shade.</summary>
        void AddMotion()
        {
            foreach (Image i in images)
            {
                i.RenderTransformOrigin = new Point(0.5, 0.5);
                TransformGroup g = new TransformGroup();
                g.Children.Add(new ScaleTransform());
                g.Children.Add(new TranslateTransform());
                i.RenderTransform = g;
            }
            Panel.SetZIndex(film, 5);
            art.Children.Add(film);
            foreach (MediaElement m in new[] { clip, twin })
            {
                MediaElement me = m;
                Panel.SetZIndex(me, 5);
                film.Children.Add(me);
                me.MediaOpened += delegate { if (me == twin && ClipOn && me.Source != null) twinReady = true; };
                me.MediaEnded += delegate
                {
                    if (me != clip || !ClipOn) return;
                    if (twinReady && !turning) { Turn(); return; } // it was shorter than it says
                    // Very short, or the twin is not there: it is wound back.
                    me.Position = TimeSpan.Zero;
                    me.Play();
                    Rounds++;
                    if (ClipTurned != null) ClipTurned();
                };
                me.MediaFailed += delegate(object o, ExceptionRoutedEventArgs e)
                {
                    if (!ClipOn || me.Source == null) return; // one that was let go says so too
                    Log.Error("Playing a background video" + (me == twin ? " again" : "") + " (" + System.IO.Path.GetFileName(me.Source.LocalPath) + ", 0x" + e.ErrorException.HResult.ToString("X8") + ")", e.ErrorException);
                    if (me == twin) { alone = true; if (!turning) Free(me); return; }
                    Action<string> f = clipFailed;
                    StopClip();
                    if (f != null) f(e.ErrorException.Message);
                };
            }
            watch.Tick += delegate { WatchClip(); };
            Living.Refused += delegate { SetLiving(false, movement); };
        }

        // ---- Living pictures ----

        bool living, resting;
        int movement;

        public bool Alive { get { return drawn == shown && Deep(images[front]); } }
        static bool Deep(Image i) { Living l = i.Effect as Living; return l != null && l.Deep; }
        public double LivingPower { get { Living l = images[front].Effect as Living; return l == null ? 0 : l.Power; } }
        public double LivingSeconds { get { Living l = images[front].Effect as Living; return l == null ? 0 : l.Seconds; } }

        public void SetLiving(bool on, int howFar)
        {
            living = on && Living.Works;
            movement = howFar;
            foreach (Image i in images)
            {
                Living l = i.Effect as Living;
                if (l == null || !living || !moving) { if (l != null) Flat(i); continue; }
                l.Set(movement, false);
                if (l.Leaving) l.Wake();
            }
            Enliven();
        }

        /// <summary>Gives the picture on show depth, as soon as its map is there. Until then it waits, already as large as it will be.</summary>
        void Enliven()
        {
            Image i = images[front];
            BitmapSource b = i.Source as BitmapSource;
            if (!living || !moving || b == null || Deep(i) || !drawnIsHero || drawn != shown) return; // the next picture will ask for itself
            int mine = ticket;
            // Only for a game the user stays on: passing by quickly should cost nothing.
            Ui.After(600, () => { if (mine == ticket && i == images[front] && i.Source == b) Enliven(i, b, mine); });
        }

        void Enliven(Image i, BitmapSource b, int mine)
        {
            DepthMaps.Load(drawn, () => mine == ticket, map =>
            {
                if (map == null) { if (mine == ticket && !Deep(i)) Flat(i); return; } // no depth to be had: it zooms slowly instead
                Attach(i, b, map, mine);
            });
        }

        void Attach(Image i, BitmapSource b, BitmapSource map, int mine)
        {
            if (mine != ticket || !living || !moving || Deep(i)) return;
            if (i.Effect != null) { ((Living)i.Effect).SetDepth(map); return; }
            double zoom = Living.Zoom(movement);
            if (!At(i, zoom))
            {
                // It was zooming slowly: first softly to where the camera starts.
                Glide(i, zoom, 1800);
                Ui.After(1900, () => Attach(i, b, map, mine));
                return;
            }
            Hold(i, b).SetDepth(map);
        }

        /// <summary>The camera shows the very same view as the plain picture would, holding still until there is depth.</summary>
        Living Hold(Image i, BitmapSource b)
        {
            Living l = new Living(b);
            l.Set(movement, true);
            if (resting) l.Rest(true);
            Place(i, 1);
            i.Effect = l;
            return l;
        }

        /// <summary>From depth back to a plain picture, softly.</summary>
        void Flat(Image i)
        {
            Living l = i.Effect as Living;
            if (l == null) { Drift(i); return; }
            Action plain = () => { if (i.Effect != l) return; double zoom = l.ShownZoom; Still(i); Place(i, zoom); Drift(i); };
            if (Living.Works && veils[Array.IndexOf(images, i)].Opacity > 0) l.Sleep(plain); else plain();
        }

        // ---- Where a picture is ----

        static ScaleTransform Scaling(Image i) { return (ScaleTransform)((TransformGroup)i.RenderTransform).Children[0]; }
        static TranslateTransform Sliding(Image i) { return (TranslateTransform)((TransformGroup)i.RenderTransform).Children[1]; }

        static bool At(Image i, double zoom) { return Math.Abs(Scaling(i).ScaleX - zoom) < 0.0001 && Math.Abs(Sliding(i).X) < 0.01 && Math.Abs(Sliding(i).Y) < 0.01; }

        /// <summary>In the middle and this large, at once and without moving.</summary>
        static void Place(Image i, double zoom)
        {
            ScaleTransform s = Scaling(i);
            TranslateTransform t = Sliding(i);
            foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) { s.BeginAnimation(p, null); s.SetValue(p, zoom); }
            foreach (DependencyProperty p in new[] { TranslateTransform.XProperty, TranslateTransform.YProperty }) { t.BeginAnimation(p, null); t.SetValue(p, 0.0); }
        }

        static void Glide(Image i, double zoom, int ms)
        {
            foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Ui.Glide(Scaling(i), p, zoom, ms, null);
            foreach (DependencyProperty p in new[] { TranslateTransform.XProperty, TranslateTransform.YProperty }) Ui.Glide(Sliding(i), p, 0, ms, null);
        }

        /// <summary>A picture nobody has seen yet: it waits for its depth, zooms slowly, or stays still.</summary>
        void Begin(Image i)
        {
            if (i.Effect != null) return;
            BitmapSource b = i.Source as BitmapSource;
            if (living && moving && drawnIsHero && b != null)
            {
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.Linear);
                Hold(i, b); // from its first moment, so nothing changes hands in sight
                return;
            }
            Place(i, moving ? 1.05 : 1);
            Drift(i);
        }

        static void Still(Image i)
        {
            Living l = i.Effect as Living;
            if (l == null) return;
            i.Effect = null;
            l.End();
        }

        // ---- Blur ----

        /// <summary>Softens the game picture and video, 0 to 10. The graphics card does it.</summary>
        public void SetBlur(int level)
        {
            int radius = 2 * Math.Max(0, Math.Min(10, level));
            art.Effect = radius == 0 ? null : new System.Windows.Media.Effects.BlurEffect { Radius = radius, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance };
            // A blur fades at the edges, so those are kept outside the screen.
            art.Margin = new Thickness(-2 * radius);
            art.ClipToBounds = true;
        }

        // ---- Drawing only what can be seen ----

        bool covered;

        /// <summary>A picture that fills the screen hides the moving lights, so they rest until it goes.</summary>
        void Covered(bool on)
        {
            if (on == covered) return;
            covered = on;
            waves.Visibility = streaks.Visibility = on ? Visibility.Hidden : Visibility.Visible;
            silk.Running = moving && !covered && !away && scene == Scene.Waves;
            RestLights();
        }

        /// <summary>The same for the pictures while a video is on top of them.</summary>
        void PicturesShown(bool on) { if (lent != null) { lent.Covered(!on); return; } foreach (Image i in images) i.Visibility = on ? Visibility.Visible : Visibility.Hidden; }

        public string PictureSize { get { BitmapSource b = images[front].Source as BitmapSource; return b == null ? "none" : b.PixelWidth + "x" + b.PixelHeight; } }

        // ---- Picture ----

        /// <summary>
        /// Slowly zooms and slides a picture, from where it is now. It is always enlarged a little more than it
        /// slides, so its edges stay out of sight.
        /// </summary>
        void Drift(Image i)
        {
            if (i.Effect != null) return; // a living picture moves by itself
            ScaleTransform zoom = Scaling(i);
            TranslateTransform slide = Sliding(i);
            // While moving, the graphics card scales the picture; the finer method could redo it on the processor every frame.
            if (!moving)
            {
                if (At(i, 1)) { RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return; }
                Glide(i, 1, 600);
                Ui.After(650, () => { if (!moving && At(i, 1)) RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); });
                return;
            }
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.Linear);
            int seed = (shown ?? "").GetHashCode();
            double x = (seed & 1) == 0 ? 34 : -34, y = (seed & 2) == 0 ? 16 : -16;
            Ui.Loop(zoom, ScaleTransform.ScaleXProperty, zoom.ScaleX, 1.16, 22);
            Ui.Loop(zoom, ScaleTransform.ScaleYProperty, zoom.ScaleY, 1.16, 22);
            Ui.Loop(slide, TranslateTransform.XProperty, slide.X, x, 22);
            Ui.Loop(slide, TranslateTransform.YProperty, slide.Y, y, 22);
        }

        // ---- Video ----

        public bool ClipOn { get; private set; }
        /// <summary>The video is moving and fades in now.</summary>
        public event Action ClipBegan;
        /// <summary>In a few seconds it begins again; it has begun again now.</summary>
        public event Action ClipTurns, ClipTurned;
        /// <summary>How often it has begun again.</summary>
        public int Rounds { get; private set; }
        /// <summary>How often of these the twin took over, so that nobody could see where it ends.</summary>
        public int Seamless { get; private set; }
        /// <summary>For the self-test: how much of the screen is covered by the video, 0 to 1.</summary>
        public double ClipCover { get { return !ClipOn ? 0 : Math.Max(clip.Opacity, turning ? twin.Opacity : 0); } }
        public bool ClipVisible { get { return ClipOn && clipShown; } }
        public double ClipPosition { get { return clip.Position.TotalSeconds; } }
        public string ClipSize { get { return clip.NaturalVideoWidth + "x" + clip.NaturalVideoHeight; } }
        public bool ClipReleased { get { return clip.Source == null && twin.Source == null; } }
        public bool PictureVisible { get { return art.Opacity > 0.9 && images[front].Source != null && veils[front].Opacity > 0.8; } }
        public double Zoom { get { return ((ScaleTransform)((TransformGroup)images[front].RenderTransform).Children[0]).ScaleX; } }

        /// <summary>Starts a silent video over the picture. It fades in once it is really moving, and goes round until it is stopped.</summary>
        public void PlayClip(Clip c, Action<string> failed)
        {
            clipTicket++;
            Free(twin);
            turning = alone = false;
            Rounds = Seamless = 0;
            ClipOn = true;
            clipShown = clipPaused = clipLeaving = false;
            clipFailed = failed;
            clipSeconds = c.Seconds;
            clip.BeginAnimation(OpacityProperty, null);
            clip.Source = new Uri(c.File);
            clip.Play();
            watch.Start();
        }

        void WatchClip()
        {
            if (clip.NaturalDuration.HasTimeSpan)
            {
                // The shorter of what its name and what the player says.
                double real = clip.NaturalDuration.TimeSpan.TotalSeconds;
                if (clipSeconds <= 0 || (real > 1 && real < clipSeconds)) clipSeconds = real;
            }
            double at = ClipPosition;
            if (!clipShown && at > 0.15 && clip.NaturalVideoWidth > 0)
            {
                clipShown = true;
                if (ClipBegan != null) ClipBegan();
                Ui.To(art, OpacityProperty, 1, 350);
                int mine = clipTicket;
                Ui.To(clip, OpacityProperty, 1, 1100);
                Ui.After(1250, () => { if (mine == clipTicket && ClipVisible) PicturesShown(false); });
            }
            else if (clipShown && clipSeconds > 8 && !turning && !alone)
            {
                if (twin.Source == null && at > clipSeconds - 5)
                {
                    // In time, so that it stands ready on its first picture.
                    twin.Source = clip.Source;
                    twin.Play();
                    twin.Pause();
                    if (ClipTurns != null) ClipTurns();
                }
                else if (twinReady && at > clipSeconds - Over - 0.15) Turn();
            }
        }

        /// <summary>The twin begins the video again, over the end of it, and from now on it is the video.</summary>
        void Turn()
        {
            MediaElement old = clip;
            clip = twin;
            twin = old;
            turning = true;
            twinReady = false;
            Rounds++;
            Seamless++;
            Panel.SetZIndex(old, 4);
            Panel.SetZIndex(clip, 5);
            clip.Play();
            if (ClipTurned != null) ClipTurned();
            int mine = clipTicket;
            Ui.To(clip, OpacityProperty, 1, (int)(Over * 850), 60, () => { if (mine != clipTicket) return; turning = false; Free(old); });
        }

        /// <summary>Lets go of the file and the decoder of one of the two.</summary>
        void Free(MediaElement m)
        {
            if (m == twin) twinReady = false;
            m.BeginAnimation(OpacityProperty, null);
            m.Opacity = 0;
            if (m.Source == null) return;
            m.Close();
            m.Source = null;
        }

        /// <summary>Holds the video and the living picture still while another program is in front.</summary>
        public void PauseClip(bool on)
        {
            resting = on;
            foreach (Image i in images) if (i.Effect is Living) ((Living)i.Effect).Rest(on);
            if (!ClipOn || on == clipPaused) return;
            clipPaused = on;
            if (on) { clip.Pause(); if (turning) twin.Pause(); watch.Stop(); } else { clip.Play(); if (turning) twin.Play(); watch.Start(); }
        }

        /// <summary>Fades back to the picture, then frees the file and the decoder. "now" skips the fade.</summary>
        public void StopClip(bool now = false)
        {
            PicturesShown(true);
            if (ClipOn)
            {
                ClipOn = clipShown = false;
                clipLeaving = true;
                watch.Stop();
                clip.Pause();
                if (turning) twin.Pause(); else Free(twin);
                if (string.IsNullOrEmpty(shown)) Ui.To(art, OpacityProperty, 0, 450);
                int mine = ++clipTicket;
                if (!now)
                {
                    Ui.To(clip, OpacityProperty, 0, lent != null ? 210 : 400, 0, () => { if (mine == clipTicket) Release(); });
                    if (turning) Ui.To(twin, OpacityProperty, 0, lent != null ? 210 : 400);
                }
            }
            if (now && !ClipReleased) { clipTicket++; Release(); }
        }

        void Release()
        {
            clipLeaving = turning = false;
            Free(clip);
            Free(twin);
        }
    }
}
