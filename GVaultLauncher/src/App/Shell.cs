using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GVault
{
    /// <summary>The window: owns the services, the stack of screens and everything shared between them.</summary>
    public partial class Shell : Window
    {
        public readonly LibraryStore Store;
        public readonly AudioEngine Audio;
        public readonly ArtService Art;
        public readonly MusicService Music;
        public readonly SessionManager Sessions;
        public Settings Settings { get { return Store.Settings; } }
        public HomeScreen Home { get; private set; }
        public string Status { get; private set; }
        public bool Scanning { get; private set; }
        public PadKind LastInput { get; private set; }
        public static bool MouseMoved;

        readonly PadInput pad = new PadInput();
        readonly Grid root = new Grid(), screens = new Grid(), modals = new Grid();
        readonly Backdrop backdrop = new Backdrop();
        readonly SatinSky sky;
        readonly SkyPaint painting = new SkyPaint();
        readonly Evening evening = new Evening();

        readonly StackPanel hints = Ui.Row();
        internal readonly StackPanel toasts = new StackPanel();
        readonly Border tray = new Border();
        readonly List<View> stack = new List<View>();
        readonly DispatcherTimer musicDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        readonly ClipService clips = new ClipService();
        readonly DispatcherTimer clipDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        /// <summary>How long the song waits for the video, or the video for the song, before it goes alone.</summary>
        readonly DispatcherTimer meet = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3000) };
        readonly DispatcherTimer artRefresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        readonly DispatcherTimer sharpDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }, sizeDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        Starting starting;
        Game focused;
        Point lastMouse;
        DateTime mouseAt = DateTime.UtcNow;
        readonly bool testing;
        /// <summary>The bell, see Notices.</summary>
        public readonly Notices Bell;
        int looks;
        /// <summary>For tests: the volumes of the settings from the first moment, as for the user.</summary>
        internal static bool TestVolumes;

        public Shell(LibraryStore store, bool test)
        {
            Power.Look();
            Store = store;
            testing = test;
            Bell = new Notices(this);
            KeyMap.Load(store.Settings);
            Audio = new AudioEngine();
            if (test || Settings.Intro || !Settings.SetUp) Audio.SetStarter(true); // the intro comes first: nothing of the menu music before it
            Art = new ArtService(store);
            Music = new MusicService(store);
            Audio.Muted = test;
            Sessions = new SessionManager(store);

            Title = AppInfo.Name;
            Background = Brushes.Black;
            MinWidth = 960;
            MinHeight = 540;
            AllowDrop = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Animated); // smooth up and down as well, not only sideways: else large letters have steps
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale); // no coloured edges round letters: they lie over pictures, fade and move
            try { Icon = Interop.Icon(); } catch (Exception e) { Log.Error("Window icon", e); }

            tray.Child = hints;
            Ui.At(toasts, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 120, 60, 0);
            modals.IsHitTestVisible = true;
            sky = new SatinSky(this);
            foreach (UIElement e in new UIElement[] { backdrop, painting, evening, sky, screens, modals, tray, toasts }) root.Children.Add(e);
            toasts.IsHitTestVisible = false;
            Content = root;

            Upscaler.Use(Settings);
            Upscaler.Ready += Sharper;
            Action much = () => Dispatcher.BeginInvoke(new Action(ApplyUpscaler));
            Upscaler.TooMuch += much;
            Closed += delegate { Upscaler.Ready -= Sharper; Upscaler.TooMuch -= much; };
            sharpDelay.Tick += delegate { sharpDelay.Stop(); if (focused == null) return; Upscaler.Want(focused.HeroPath); Upscaler.Soon(Beside(focused).Select(g => g.HeroPath)); };
            sizeDelay.Tick += delegate { sizeDelay.Stop(); ApplyUpscaler(); };
            Ui.Unmirrored(backdrop);
            // A page without a place for the video ends it; the next one with a place begins it again.
            painting.Turned = evening.Turned = () => { if (!Reels) backdrop.StopClip(); else if (!backdrop.ClipOn) { clipDelay.Stop(); clipDelay.Start(); } };
            ApplyLanguage();
            ApplyTheme();
            ApplyVolume();
            Home = new HomeScreen(this);
            Push(Home);
            if (Made != null) Push(NewStudio());
            if (!test && !Settings.SetUp) SetupStep(null, 0);
            if (test || Settings.Intro) Push(new Welcome(this));
            else if (Settings.SetUp) Loaded += delegate { Ui.After(500, () => Audio.Arrive()); }; // no intro: its sound comes with the first page

            SizeChanged += delegate { Rescale(); };
            if (!test) PreviewKeyDown += OnKey;
            TextInput += delegate(object o, TextCompositionEventArgs e)
            {
                if (e.Text.Length > 0 && !char.IsControl(e.Text[0])) { Used(PadKind.Keyboard); Front.OnText(e.Text); }
            };
            PreviewMouseMove += OnMouseMoved;
            MouseWheel += delegate(object o, MouseWheelEventArgs e) { Front.OnWheel(e.Delta > 0 ? 1 : -1); };
            MouseUp += delegate(object o, MouseButtonEventArgs e)
            {
                Nav n = MouseNav(e.ChangedButton, CardAt(e.OriginalSource as DependencyObject), GameAt(e.OriginalSource as DependencyObject));
                if (n == Nav.None) return;
                e.Handled = true;
                UsingMouse();
                Send(n);
            };
            Drop += OnDrop;
            // Silent while another program is in front, like a console in the background.
            // Alt + Tab can touch this window only in passing: the music comes back when the user has stayed for a moment.
            stayed.Tick += delegate { stayed.Stop(); if (!behind) Audio.SetQuiet(Sessions.Current != null); };
            Activated += delegate { Audio.Aside = false; stayed.Stop(); stayed.Start(); backdrop.PauseClip(false); if (!backdrop.ClipOn) clipDelay.Start(); };
            Deactivated += delegate { if (testing) return; stayed.Stop(); Audio.Aside = true; MouseMoved = false; Audio.SetQuiet(true); backdrop.PauseClip(true); behind = true; GStudio.LanternFigure.Wake(false); };
            Activated += delegate { behind = false; Behind(sky.Showing == -2); };
            StateChanged += delegate { Behind(sky.Showing == -2); if (WindowState == WindowState.Minimized) { backdrop.StopClip(true); Ui.After(1500, Smaller); } else if (!backdrop.ClipOn) clipDelay.Start(); };
            clipDelay.Tick += delegate { clipDelay.Stop(); ShowClip(); };
            clips.Ready += g => Dispatcher.BeginInvoke(new Action(() => { if (g != focused || clipDelay.IsEnabled) return; if (!clips.Without(g)) ShowClip(); /* else it would ask again, and be told again, without end */ if (due != null && !ClipComing(g)) StartSong(); }));
            backdrop.ClipBegan += delegate { if (due != null && sung == focused) StartSong(); };
            // The trailer's own sound goes round with its picture.
            backdrop.ClipTurns += delegate { if (shownClip != null) Audio.Prepare(shownClip.Start); };
            backdrop.ClipTurned += delegate { Audio.Turn(); };
            meet.Tick += delegate { meet.Stop(); if (due != null) StartSong(); if (clipHeld) { alone = true; ShowClip(); } };

            pad.Active = () => IsActive;
            pad.Pressed += FromPad;
            pad.GuideHeld += ComeBack;

            Sessions.Changed += s => Dispatcher.BeginInvoke(new Action(() => GameAppeared(s)));
            Sessions.Ended += s => Dispatcher.BeginInvoke(new Action(() => GameEnded(s)));
            Art.Updated += g => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!artRefresh.IsEnabled) artRefresh.Start();
                if (g == focused && !backdrop.ClipOn) clipDelay.Start(); // its store page may be known only now
            }));
            Music.Updated += g => Dispatcher.BeginInvoke(new Action(() => { if (g == sung && due == null && !musicDelay.IsEnabled) PlayMusicFor(g); }));
            artRefresh.Tick += delegate { artRefresh.Stop(); RefreshAll(); if (Art.Pending > 0) artRefresh.Start(); else SharpenAll(); };
            musicDelay.Tick += delegate { musicDelay.Stop(); PlayMusicFor(sung); };

            DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            clock.Tick += delegate
            {
                stack[stack.Count - 1].Tick();
                if (!test && looks++ % 3 == 0) SteamStatus.Look(() => Dispatcher.BeginInvoke(new Action(TickFront)));
                Upscaler.Rest(Sessions.Current != null);
                if ((DateTime.UtcNow - mouseAt).TotalSeconds > 3 && IsActive) HideMouse();
            };
            clock.Start();
            // New games, and what could not be found before: tried again now and then, also after the internet was away.
            DispatcherTimer later = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
            later.Tick += delegate { if (Sessions.Current == null && !Scanning) { Art.QueueMissing(); Music.QueueMissing(); } };
            if (!test) later.Start();

            SourceInitialized += delegate
            {
                HwndSource src = HwndSource.FromHwnd(Handle);
                src.AddHook(Hook);
                RegisterHotKey(Handle, 1, 0x4003, 0x24); // Ctrl + Alt + Home
            };
            Loaded += delegate { Begin(); };
            Closed += delegate { UnregisterHotKey(Handle, 1); backdrop.StopClip(true); Audio.Dispose(); Music.Clean(); Store.SaveLibrary(); Store.SaveSettings(); };
        }

        /// <summary>Out of the way, as during a game: it takes no more memory than it must.</summary>
        void Smaller()
        {
            if (WindowState != WindowState.Minimized) return;
            Images.Trim(24L * 1024 * 1024);
            GStudio.Pics.Forget();
            Tidy.Pack();
        }

        IntPtr Handle { get { return new WindowInteropHelper(this).Handle; } }

        void Begin()
        {
            Rescale();
            if (testing) { IsHitTestVisible = false; return; } // only simulated input counts
            pad.Start();
            Activate();
            Net.PruneCache();
            ThreadPool.QueueUserWorkItem(delegate { Upscaler.Tidy(); });
            Ui.After(2500, () => { if (Made != null) World.Fetch(); else if (Airy || Evened) Feeds.Ahead(VisibleGames().ToList(), Evened); });
            Ui.After(4000, SharpenAll);
            Bell.Start();
            News();
            Power.Watch(() => IsActive && !Scanning && Sessions.Current == null && Sky.Showing == -2 && Settings.Motion && !Upscaler.Busy && Art.Pending == 0, ApplyUpscaler);
            if (Settings.ScanOnStart || Store.Games.Count == 0) Scan(); else ScanEmulatorsOnly();
        }

        /// <summary>The interface is laid out for 1080p height and scaled, so it reads the same on a TV or laptop.</summary>
        void Rescale()
        {
            if (root.Parent == null) return;
            FrameworkElement area = (FrameworkElement)VisualTreeHelper.GetParent(root);
            if (area == null || area.ActualWidth < 1) return;
            double k = Math.Min(area.ActualWidth / 1920, area.ActualHeight / 1080);
            root.LayoutTransform = new ScaleTransform(k, k);
        }

        // ------------------------------------------------------------ Look and sound

        /// <summary>Right to left, the whole interface is mirrored. The screens are made anew, in the other words.</summary>
        public void ApplyLanguage()
        {
            Lang.Use(Settings.Language);
            root.FlowDirection = Lang.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            if (Home == null) return; // still being built
            modals.Children.Clear();
            screens.Children.Clear();
            stack.Clear();
            Home = new HomeScreen(this);
            keepMusic = true;
            Push(Home);
            keepMusic = false;
            if (Made != null) { StudioScreen made = NewStudio(); Push(made); made.OpenSettings("Look", "Language"); return; }
            Push(new SettingsScreen(this, "Look", 0));
        }

        public void ApplyTheme()
        {
            Theme t = Theme.Get(Settings);
            Ui.SetRim(t);
            Dress(sky.Showing != -2);
            Pill.Shape(t.Name);
            Tone.Set(t);
            sky.Colour();
            painting.SetTheme(t);
            painting.Use(Airy, Settings.Motion);
            evening.Use(Evened, Settings.Motion, Tiled, Calm);
            Behind(sky.Showing == -2);
            backdrop.Lend(Airy ? painting.Reel : Evened ? evening.Reel : null);
            backdrop.SetTheme(t, Settings.Motion);
            ApplyPictures();
            ApplyBlur();
            Audio.SetTheme(t.Song, t.Name);
            // Pages under the settings still have the other look, and light words are lost on a light sky: Back goes to the games.
            if (look != null && look != t.Name && (Alone(look) || Alone(t.Name)) && stack.Count > 2 && stack[stack.Count - 1] is SettingsScreen)
                while (stack.Count > 2) { screens.Children.Remove(stack[1]); stack.RemoveAt(1); }
            look = t.Name;
        }

        string look;
        /// <summary>These have pages and a background that go with no other theme.</summary>
        internal static bool Alone(string look) { return look == "Sky" || look == "Horizon" || look == "Tiles" || look == "Still water" || StudioThemes.Is(look); }

        /// <summary>The colours of words and buttons. The starter is the same in every theme.</summary>
        public void Dress(bool starter) { Ui.Dress(Theme.Get(Settings), Airy && !starter, Horizon && !starter, Tiled && !starter, Calm && !starter); if (!starter && Made != null) Ui.Dress(Made); }

        bool behind; // another program is in front
        readonly DispatcherTimer stayed = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        /// <summary>What is behind the pages is to be seen, or the starter covers it and it may rest.</summary>
        public void Behind(bool seen)
        {
            if (stack.Count > 0 && stack[stack.Count - 1] is SettingsScreen) seen = false; // they have a background of their own
            bool own = Airy || Evened || Made != null; // they have a background of their own
            backdrop.Visibility = seen && !own ? Visibility.Visible : Visibility.Hidden;
            backdrop.Away(own || WindowState == WindowState.Minimized);
            painting.Rest(!seen || WindowState == WindowState.Minimized);
            evening.Rest(!seen || WindowState == WindowState.Minimized);
            bool drawn = Made != null && Settings.Motion && seen && !behind && WindowState != WindowState.Minimized;
            GStudio.LanternFigure.Wake(drawn);
        }

        public void ApplyPictures()
        {
            backdrop.SetLiving(Settings.LivingPictures, Settings.PictureMovement);
            Settle();
        }

        public void ApplyBlur() { backdrop.SetBlur(Settings.Blur); Settle(); }

        /// <summary>The same two settings for the themes with a background of their own.</summary>
        void Settle()
        {
            double far = Settings.LivingPictures ? 1 + 0.009 * Settings.PictureMovement : 1.03;
            painting.SetPicture(far, Settings.Blur);
            evening.SetPicture(far, Settings.Blur);
        }

        /// <summary>The user goes through the sizes: only the one they stop at is made.</summary>
        public void UpscalerSoon() { sizeDelay.Stop(); sizeDelay.Start(); }

        /// <summary>Another size for the background pictures, or none. What is on the screen follows at once.</summary>
        public void ApplyUpscaler()
        {
            Upscaler.Use(Settings);
            string path = focused != null ? focused.HeroPath : Home.Instead;
            backdrop.Sharper(path);
            if (Airy) painting.Anew();
            if (Evened) evening.Anew();
            Upscaler.Want(path);
            SharpenAll();
        }

        void Sharper(string path)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                backdrop.Sharper(path);
                painting.Sharper(path);
                evening.Sharper(path);
            }));
        }

        /// <summary>The other games' pictures, one after the other, so they are sharp before the user comes to them.</summary>
        void SharpenAll()
        {
            if (testing || Sessions.Current != null) return;
            Upscaler.Fill(VisibleGames().Where(g => !g.IsApp).OrderByDescending(g => g.LastPlayed).Select(g => g.HeroPath));
        }

        public void ApplyVolume()
        {
            bool off = testing && !TestVolumes;
            Audio.SetVolumes(off ? 0 : Settings.MusicVolume, Settings.GameMusicVolume, off ? 0 : Settings.EffectsVolume);
        }

        /// <summary>A short sound as loud as music would be. The menu music is left alone.</summary>
        public void TryVolume(int level) { if (!testing) Audio.Sample(level); }

        public void ApplyWindow()
        {
            WindowState = WindowState.Normal;
            if (Settings.Fullscreen)
            {
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
            }
            else
            {
                WindowStyle = WindowStyle.SingleBorderWindow;
                ResizeMode = ResizeMode.CanResize;
                Width = 1280;
                Height = 760;
            }
        }

        /// <summary>Follows the selected game with the background, and with its music once the user settles on it.</summary>
        /// <param name="plain">Only the game's picture, without its video, and with the menu music instead of its song. The library and the hub do this.</param>
        public void Focus(Game g, bool plain = false)
        {
            bool was = calm;
            calm = plain;
            if (Airy)
            {
                View top = stack.Count > 0 ? stack[stack.Count - 1] : null;
                if (top == null || top.Alone || Home == null) painting.Show(null, Canvass.Home);
                else if (!top.Paints) painting.Show(g != null ? PictureOf(g) : Home.Instead, top == Home ? Canvass.Home : null);
            }
            else if (Evened)
            {
                View top = stack.Count > 0 ? stack[stack.Count - 1] : null;
                if (top == null || top.Alone || Home == null) evening.Show(null, Tiled ? Vista.Mist : Calm ? Vista.WaterFar : Vista.Games);
                else if (!top.Paints) evening.Show(g != null ? PictureOf(g) : Home.Instead, Tiled ? Vista.Mist : Calm ? Vista.WaterFar : Vista.Far); // a page that is not one of its own
            }
            else if (Made == null) backdrop.Show(g);
            backdrop.Show(stack.Count > 0 ? stack[stack.Count - 1].Scene : Scene.Streaks);
            bool same = g == focused;
            focused = g;
            if (g != null) { sharpDelay.Stop(); sharpDelay.Start(); }
            if (!keepMusic && !(tryOut && same && was == plain)) Sing(plain ? null : g);
            if (same && was == plain) return;
            NextClip();
        }

        static string Wide(string cover) { return cover != null && cover.EndsWith("_icon.png") ? null : cover; }

        /// <summary>What is painted for a game.</summary>
        public static string PictureOf(Game g) { return g.HeroPath ?? Wide(g.CoverPath); }

        public Backdrop Backdrop { get { return backdrop; } }
        /// <summary>The sky, and the picture painted on it, in the Sky theme.</summary>
        public SkyPaint Painting { get { return painting; } }
        /// <summary>The evening, and the arc of light, in the Horizon theme.</summary>
        public Evening Evening { get { return evening; } }
        /// <summary>The Horizon theme.</summary>
        public bool Horizon { get { return Theme.LookOf(Settings.Theme) == "Horizon"; } }
        /// <summary>The theme whose pages are tiles.</summary>
        public bool Tiled { get { return Theme.LookOf(Settings.Theme) == "Tiles"; } }
        /// <summary>The theme whose pages lie at the water.</summary>
        public bool Calm { get { return Theme.LookOf(Settings.Theme) == "Still water"; } }
        /// <summary>One of those that have the Evening behind their pages.</summary>
        public bool Evened { get { return Horizon || Tiled || Calm; } }
        /// <summary>The light theme: a pale sky with the game painted on it.</summary>
        public bool Airy { get { return Theme.LookOf(Settings.Theme) == "Sky"; } }
        /// <summary>Behind the welcome screen and the first setup.</summary>
        public SatinSky Sky { get { return sky; } }
        /// <summary>Back to the picture, then to the game's video if the user stays.</summary>
        public void RestartClip()
        {
            NextClip();
        }

        bool calm;

        void NextClip()
        {
            backdrop.StopClip();
            clipHeld = alone = false;
            clips.Want(null);
            clipDelay.Stop();
            clipDelay.Start();
        }

        /// <summary>Videos are shown behind games at all: neither the theme nor a setting is against it.</summary>
        bool Videos { get { return Settings.Motion && !Settings.LivingPictures; } }

        /// <summary>The page has a place for the video. In Sky and Horizon it plays where the game's picture is.</summary>
        bool Reels { get { return Made != null ? false : Airy ? painting.Reel.Shows : !Evened || evening.Reel.Shows; } }

        bool MayMove(Game g)
        {
            if (!Reels || calm || g == null || g.IsApp || g.ClipOff || !Settings.Motion) return false;
            if (Settings.LivingPictures && string.IsNullOrEmpty(g.CustomClip)) return false; // a video the user picked always plays
            // A running game gets the whole graphics card.
            return Sessions.Current == null && WindowState != WindowState.Minimized && (testing || IsActive);
        }

        /// <summary>The game on the screen will have a video in a moment.</summary>
        bool ClipComing(Game g)
        {
            return g == focused && MayMove(g) && !backdrop.ClipVisible && !clips.Without(g) && (Settings.ArtOnline || ClipService.Local(g) != null);
        }

        bool clipHeld, alone; // the video is there and waits for the song; it has waited long enough
        Clip shownClip;

        void ShowClip()
        {
            Game g = focused;
            if (!MayMove(g) || backdrop.ClipOn) return;
            Clip c = ClipService.Local(g);
            if (c == null) { if (Settings.ArtOnline) clips.Want(g); return; }
            if (!alone && g == sung && !songOut && due == null && Settings.GameMusic)
            {
                // Its song is still being looked for or loaded: they start together.
                if (!clipHeld) { clipHeld = true; meet.Stop(); meet.Start(); }
                return;
            }
            clipHeld = false;
            if (c.Old && Settings.ArtOnline) clips.Want(g);
            clips.Soon(Next(g));
            shownClip = c;
            ClipService.Shown(g, c);
            backdrop.PlayClip(c, why =>
            {
                if (due != null) StartSong();
                clips.Broken(g, c.File);
                if (c.File == g.CustomClip) Toast(Lang.T("That video can't be played here. MP4 works best."));
            });
        }

        /// <summary>The games beside this one on the home row, whose videos had better be there when the user moves on.</summary>
        public IEnumerable<Game> Next(Game g)
        {
            if (!Videos || !Settings.ArtOnline) return new Game[0];
            return Beside(g).Where(x => !x.ClipOff && string.IsNullOrEmpty(x.CustomClip)).ToList();
        }

        /// <summary>With the limit on, the Games page shows so many.</summary>
        public const int RowMost = 20;

        /// <summary>
        /// The games of the Games page, in every theme. First what runs and the four played last, then what is new here and was not played yet,
        /// the newest first; then the others: played, favorites, by name. So a new game is in sight, however many there are.
        /// </summary>
        public List<Game> Row() { List<Game> all = WholeRow(); return Settings.RowLimit ? all.Take(RowMost).ToList() : all; }

        /// <summary>All of them, in the same order.</summary>
        internal List<Game> WholeRow()
        {
            List<Game> all = VisibleGames().Where(x => !x.IsApp).OrderByDescending(IsRunning).ThenByDescending(x => Math.Max(x.LastPlayed, 0)).ThenByDescending(x => x.Favorite).ThenBy(x => x.Title).ToList();
            long began, month = Clock.Now - 30 * 86400;
            lock (Store.Gate) began = Store.Games.Where(x => x.Added > 0).Select(x => x.Added).DefaultIfEmpty(0).Min() + 600; // what the first scan found is not new
            HashSet<Game> top = new HashSet<Game>(all.Take(4).Where(x => x.LastPlayed > 0)); // these are in front already
            List<Game> fresh = all.Where(x => !top.Contains(x) && x.LastPlayed < x.Added && x.Added > month && (x.Source == Scanner.Manual || x.Added > began) && !IsRunning(x)).OrderByDescending(x => x.Added).ToList();
            if (fresh.Count > 0)
            {
                List<Game> others = all.Except(fresh).ToList();
                int at = Math.Min(4, others.Count(x => x.LastPlayed > 0 || IsRunning(x)));
                all = others.Take(at).Concat(fresh).Concat(others.Skip(at)).ToList();
            }
            return all;
        }

        IEnumerable<Game> Beside(Game g)
        {
            List<Game> row = Row();
            int at = g == null ? -1 : row.IndexOf(g);
            return new[] { at + 1, at + 2, at - 1 }.Where(i => i >= 0 && i < row.Count).Select(i => row[i]);
        }

        public void ClipMenu(Game g)
        {
            bool own = !string.IsNullOrEmpty(g.CustomClip);
            List<MenuItemDef> m = new List<MenuItemDef>();
            m.Add(new MenuItemDef(!own && !g.ClipOff ? Glyph.Check : Glyph.Refresh, Lang.T("Automatic"), () => SetClip(g, null, 0, false)));
            if (!Settings.LivingPictures) m.Add(new MenuItemDef(Glyph.Switch, Lang.T("Another part of the trailer"), () => SetClip(g, null, (g.ClipPart + 1) % ClipService.Parts, false)));
            m.Add(new MenuItemDef(own && !g.ClipOff ? Glyph.Check : Glyph.Folder, Lang.T("Use a video from this PC"), () =>
            {
                string f = PickFile(Lang.F("Background video for {0}", g.Title), Lang.T("Videos") + "|*.mp4;*.m4v;*.mov;*.wmv");
                if (f != null) SetClip(g, f, g.ClipPart, false);
            }));
            m.Add(new MenuItemDef(g.ClipOff ? Glyph.Check : Glyph.Picture, Lang.T("Picture only"), () => SetClip(g, g.CustomClip, g.ClipPart, true)));
            string now = !Settings.Motion ? Lang.T("Moving background is off in Settings > Background") : own ? Path.GetFileName(g.CustomClip) : Settings.LivingPictures ? Lang.T("Set to 3D picture in Settings > Background") : Lang.T("Plays without sound");
            ShowModal(new Sheet(this, Lang.T("Background video"), now, m));
        }

        public void SetClip(Game g, string file, int part, bool off)
        {
            g.CustomClip = file;
            g.ClipPart = part;
            g.ClipOff = off;
            Store.SaveLibrary();
            RestartClip();
        }

        bool musicOn, keepMusic;
        Game sung;       // whose song it is; null: the menu music
        string songName; // as the home screen shows it
        bool tryOut; // a track was just picked by hand: it is heard once, even on a silent page
        public Game Focused { get { return focused; } }
        /// <summary>What is playing of this game, or null.</summary>
        public string SongOf(Game g) { return g == sung ? songName : null; }

        /// <summary>The music for a page. The same as before simply goes on: from page to page there must be no gap, the user wants it so.</summary>
        void Sing(Game g)
        {
            if (g != null && (g.IsApp || !Settings.GameMusic)) g = null;
            if (musicOn && g == sung) { if (songName != null && IsFront(Home)) Home.ShowSong(songName); return; }
            sung = g;
            RestartMusic();
        }

        public void RestartMusic()
        {
            musicOn = true;
            tryOut = false;
            songName = due = null;
            songOut = sung == null || !Settings.GameMusic;
            Home.ShowSong(null);
            musicDelay.Stop();
            if (songOut) { Audio.PlayFile(Settings.MenuMusic, false); return; }
            if (Audio.Singing) Audio.Hush(); // another song goes at once; the menu music stays until the song is there
            musicDelay.Start();
        }

        void PlayMusicFor(Game g)
        {
            if (g == null || g.IsApp || !Settings.GameMusic) { songOut = true; Audio.PlayFile(Settings.MenuMusic, false); return; }
            Music.Queue(g, true); // not looked up yet: Updated brings us back here
            bool known = !string.IsNullOrEmpty(g.Music);
            Music.Fetch(g, file => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (g != sung || !Settings.GameMusic || songOut) return; // moved on while it was loading, or it is out already
                if (file == null)
                {
                    Audio.PlayFile(Settings.MenuMusic, false);
                    if (Music.Looking(g) || (!known && !string.IsNullOrEmpty(g.Music))) return;
                    songOut = true; // it has none: the video need not wait
                    if (clipHeld) ShowClip();
                    return;
                }
                due = file;
                if (clipHeld) ShowClip();
                if (!ClipComing(g)) StartSong();
                else { meet.Stop(); meet.Start(); }
            })));
        }

        bool songOut; // the song has begun, or there is none
        string due;   // it is loaded, and begins with the video

        void StartSong()
        {
            Game g = sung;
            string file = due;
            due = null;
            if (g == null || file == null) return;
            songOut = true;
            bool film = MusicFinder.For(g) == null && g.Music != null && g.Music.StartsWith("hls:");
            // The trailer's own sound goes with its picture. The second four parts are of another trailer.
            Clip c = shownClip;
            bool same = film && backdrop.ClipOn && g == focused && c != null && c.Start >= 0 && g.ClipPart < 4 && string.IsNullOrEmpty(g.CustomClip);
            Audio.PlayFile(file, true, same ? () => backdrop.ClipVisible && shownClip == c && g == focused ? c.Start + backdrop.ClipPosition : -1 : (Func<double>)null);
            Home.ShowSong(songName = film ? Lang.F("{0}  \u00B7  Trailer", g.Title) : MusicFinder.For(g) != null || string.IsNullOrEmpty(g.MusicName) ? Path.GetFileNameWithoutExtension(file) : g.MusicName);
        }

        public void MusicMenu(Game g)
        {
            List<MenuItemDef> m = new List<MenuItemDef>();
            m.Add(new MenuItemDef(Glyph.Search, Lang.T("Find music online"), () => ShowModal(new TextPrompt(this, Lang.T("Song, soundtrack or artist"), g.Title, t => MusicResults(g, t), null))));
            m.Add(new MenuItemDef(Glyph.Folder, Lang.T("Use a file from this PC"), () =>
            {
                string f = PickFile(Lang.F("Music for {0}", g.Title), Lang.T("Music") + "|*.mp3;*.m4a;*.wav;*.wma;*.flac");
                if (f != null) SetMusic(g, f, null, null, true);
            }));
            m.Add(new MenuItemDef(Glyph.Refresh, Lang.T("Choose automatically"), () => { g.MusicVersion = 0; SetMusic(g, null, null, null, false); }));
            m.Add(new MenuItemDef(Glyph.Close, Lang.T("No music for this game"), () => SetMusic(g, null, null, null, true)));
            string now = !string.IsNullOrEmpty(g.CustomMusic) ? Path.GetFileName(g.CustomMusic) : g.MusicName;
            ShowModal(new Sheet(this, Lang.T("Game music"), string.IsNullOrEmpty(now) ? Lang.T("Nothing set") : Lang.F("Now: {0}", now), m));
        }

        void SetMusic(Game g, string file, string url, string name, bool picked)
        {
            g.CustomMusic = file;
            g.Music = url;
            g.MusicName = name;
            g.MusicPicked = picked;
            Store.SaveLibrary();
            sung = calm && file == null && url == null ? null : g;
            RestartMusic();
            tryOut = file != null || url != null;
        }

        void MusicResults(Game g, string text)
        {
            if (text.Length == 0) return;
            if (!Net.Online) { Toast(Lang.T(Net.Off)); return; }
            Toast(Lang.F("Searching for {0}", text));
            Net.Later("Music search", () => MusicService.Search(text), r =>
            {
                if (r == null || r.Count == 0) { Toast(r == null ? Lang.T("The search did not work. Check your connection.") : Lang.F("Nothing found for {0}", text)); return; }
                ShowModal(new Sheet(this, Lang.T("Pick a track"), Lang.T("It plays right away"), r.Select(t =>
                {
                    MenuItemDef d = new MenuItemDef(Glyph.Music, t.Name, () => { SetMusic(g, null, t.Url, t.Name, true); Toast(t.Name + "  \u00B7  " + t.Album); });
                    d.Value = t.Album;
                    return d;
                }).ToList()));
            });
        }

        public void PickMenuMusic()
        {
            string f = PickFile(Lang.T("Choose menu music"), Lang.T("Music") + "|*.mp3;*.m4a;*.wav;*.wma;*.flac");
            Settings.MenuMusic = f; // cancelling returns to the theme's song
            if (f == null) Toast(Lang.T("Playing the theme's song"));
            Store.SaveSettings();
            RestartMusic();
            RefreshAll();
        }

        // ------------------------------------------------------------ Screens

        public View Front { get { return modals.Children.Count > 0 ? (View)modals.Children[modals.Children.Count - 1] : stack[stack.Count - 1]; } }
        public bool IsFront(View v) { return stack.Count > 0 && stack[stack.Count - 1] == v; }

        public void Push(View v)
        {
            View before = stack.Count > 0 ? stack[stack.Count - 1] : null;
            if (before != null) before.Visibility = Visibility.Collapsed;
            if (Made != null && v != Home && !v.Alone && !(v is StudioScreen)) v.Background = Made.Paint("Back"); // a page of the launcher's own over it
            stack.Add(v);
            screens.Children.Add(v);
            sky.Follow(v);
            v.Opacity = 0;
            Ui.To(v, OpacityProperty, 1, 220);
            if (before is SettingsScreen) Behind(sky.Showing == -2);
            v.Shown();
            UpdateHints();
        }

        public void GoBack()
        {
            if (stack.Count < 2) return;
            Audio.Play(Sfx.Back);
            View v = stack[stack.Count - 2];
            screens.Children.Remove(stack[stack.Count - 1]);
            stack.RemoveAt(stack.Count - 1);
            v.Visibility = Visibility.Visible;
            v.Refresh();
            Behind(sky.Showing == -2);
            v.Shown();
            UpdateHints();
        }

        /// <summary>Leaves only the home screen underneath.</summary>
        void ClearStack()
        {
            Tidy.Soon();
            modals.Children.Clear();
            starting = null;
            while (stack.Count > 1) { screens.Children.Remove(stack[stack.Count - 1]); stack.RemoveAt(stack.Count - 1); }
        }

        /// <summary>Goes to one of the places named in the top bar.</summary>
        public void Go(string place)
        {
            if (Made != null) { Studio().Open(place); return; }
            if (place == "Hub" || place == "Store") Bell.Read(place); // now the player sees them
            switch (place)
            {
                case "Games": case "Apps":
                    if (Airy && place == "Apps") { ClearStack(); Push(new SkyApps(this)); break; }
                    if (Calm && place == "Apps") { ClearStack(); Push(new WaterApps(this)); break; }
                    if (Tiled && place == "Apps") { ClearStack(); Push(new TileApps(this)); break; }
                    if (Horizon && place == "Apps") { ClearStack(); Push(new HorizonApps(this)); break; }
                    GoHome();
                    Home.SwitchTab(place == "Apps" ? 1 : 0);
                    break;
                case "Library": OpenLibrary(false); break;
                case "Search": OpenLibrary(true); break;
                case "Hub": ClearStack(); Push(Calm ? (View)new WaterHub(this) : Tiled ? new TileHub(this) : Horizon ? new HorizonHub(this) : Airy ? (View)new SkyHub(this) : new HubScreen(this)); break;
                case "Store": ClearStack(); Push(Calm ? (View)new WaterStore(this) : Tiled ? new TileStore(this) : Horizon ? new HorizonStore(this) : Airy ? (View)new SkyStore(this) : new StoreScreen(this)); break;
            }
        }

        public void Dismiss(View v)
        {
            if (!stack.Contains(v) || stack.Count < 2) return;
            stack.Remove(v);
            screens.Children.Remove(v);
            View top = stack[stack.Count - 1];
            sky.Follow(top);
            top.Visibility = Visibility.Visible;
            top.Opacity = 0;
            Ui.To(top, OpacityProperty, 1, 420);
            top.Refresh();
            Behind(sky.Showing == -2);
            top.Shown();
            UpdateHints();
        }

        void GoHome()
        {
            ClearStack();
            Home.Visibility = Visibility.Visible;
            sky.Follow(Home);
            if (Made != null) { Push(NewStudio()); return; }
            Home.Refresh();
            Behind(sky.Showing == -2);
            Home.Shown();
            UpdateHints();
        }

        /// <summary>As at the very first opening. For the self-test.</summary>
        public void StartOver() { ClearStack(); SetupStep(null, 0); Push(new Welcome(this)); }

        /// <summary>From one step of the first setup to another. After the last come the games.</summary>
        public void SetupStep(View from, int step)
        {
            if (step >= GVault.SetupStep.Count) { Dismiss(from); return; }
            Push(GVault.SetupStep.Make(this, step));
            if (from == null) return;
            stack.Remove(from);
            screens.Children.Remove(from);
        }

        /// <summary>A question or a menu is open over the page.</summary>
        public bool Asking { get { return modals.Children.Count > 0; } }

        public void ShowModal(View v)
        {
            modals.Children.Add(v);
            v.Opacity = 0;
            Ui.To(v, OpacityProperty, 1, 140);
            v.Shown();
            UpdateHints();
        }

        public void CloseModal(View v)
        {
            modals.Children.Remove(v);
            if (v == starting) starting = null;
            UpdateHints();
        }

        public void RefreshAll()
        {
            stack[stack.Count - 1].Refresh();
        }

        public void OpenLibrary(bool search, string first = "")
        {
            if (Made != null) { StudioScreen s = Studio(); s.Open(search ? "Search" : "Library"); if (first != "") s.OnText(first); return; }
            ClearStack();
            if (Calm) { Push(search ? (View)new WaterSearch(this, first) : new WaterLibrary(this)); return; }
            if (Tiled) { Push(search ? (View)new TileSearch(this, first) : new TileLibrary(this)); return; }
            if (Airy) { Push(search ? (View)new SkySearch(this, first) : new SkyLibrary(this)); return; }
            if (Horizon) { Push(search ? (View)new HorizonSearch(this, first) : new HorizonLibrary(this)); return; }
            LibraryScreen l = new LibraryScreen(this);
            Push(l);
            if (search) l.Search(first);
        }

        public void OpenAchievements(Game g) { Audio.Play(Sfx.Open); Push(new AchievementsScreen(this, g)); }

        public void OpenSettings() { if (Made != null) { Studio().Open("Settings"); return; } Push(new SettingsScreen(this)); }

        public void Toast(string text)
        {
            TextBlock t = Ui.Text(text, 23, Ui.White, Ui.Normal);
            t.TextWrapping = TextWrapping.Wrap;
            Border b = new Border { Child = t, MaxWidth = 640, Background = Airy || Evened || Made != null ? Ui.Plate : Ui.Solid(240, 30, 36, 50), CornerRadius = new CornerRadius(18), Padding = new Thickness(28, 16, 28, 20), Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Right, Opacity = 0 };
            toasts.Children.Add(b);
            Ui.To(b, OpacityProperty, 1, 200);
            Ui.After(4200, () => Ui.To(b, OpacityProperty, 0, 350, 0, () => toasts.Children.Remove(b)));
        }

        public void UpdateHints()
        {
            if (stack.Count == 0) return; // still being built
            bool menu = Front is Sheet; // messages go to the other side, not over its rows
            Ui.At(toasts, menu ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment.Top, menu ? 60 : 0, 120, menu ? 0 : 60, 0);
            hints.Children.Clear();
            Hint[] all = Front.Hints;
            bool own = modals.Children.Count == 0 && all.Length > 0;
            double up = Front.HintsFromBottom;
            tray.LayoutTransform = own && Calm ? new ScaleTransform(0.86, 0.86) : null; // small, the pages lie down to there
            if (own && Airy) Ui.At(tray, HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 0, 0, 46);
            else if (own && Horizon) Ui.At(tray, HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 0, 0, 19);
            else if (own && Calm) Ui.At(tray, Front is WaterLibrary ? HorizontalAlignment.Right : HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 0, Front is WaterLibrary ? 88 : 0, 24);
            else if (own && Tiled) Ui.At(tray, HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 0, 0, 28);
            else if (up > 0) Ui.At(tray, HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 0, 0, up);
            else Ui.At(tray, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 60, 36);
            foreach (Hint h in all)
            {
                // Each hint is also a button for the mouse.
                Nav n = h.Key;
                FrameworkElement k = KeyCap(n);
                k.Margin = new Thickness(0, 0, Horizon ? 11 : 9, 0);
                StackPanel pair = Ui.Row();
                pair.Children.Add(k);
                Border box = new Border { Child = pair, Tag = n, Background = Ui.Clear, CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(1, -7, 1, -7), Cursor = Cursors.Hand };
                if (own && Horizon) box.Padding = new Thickness(15, 7, 15, 7);
                if (own && Tiled) box.Padding = new Thickness(13, 7, 13, 7);
                Border cap = k as Border;
                if (Horizon && LastInput == PadKind.Keyboard && cap != null && cap.Child is TextBlock) // the key is only a word, a little stronger than what it does
                {
                    cap.Background = Ui.Clear;
                    cap.Padding = new Thickness(0);
                    cap.MinWidth = 0;
                    ((TextBlock)cap.Child).Foreground = Ui.White;
                    ((TextBlock)cap.Child).FontSize = 17;
                    cap.Effect = Ui.Halo(10, 0.9);
                    k.Margin = new Thickness(0, 0, 9, 0);
                }
                Ui.OnClick(box, () => { UsingMouse(); Send(n); });
                hints.Children.Add(box);
                TextBlock t = Ui.Text(h.Text, own && Airy ? 20 : own && Horizon ? 19 : 18, Ui.White, Ui.Normal);
                if (up > 0 || own) t.Effect = Ui.Halo(10, 0.9);
                pair.Children.Add(t);
                bool words = Horizon;
                if (words) t.Opacity = 0.72;
                box.MouseEnter += delegate { if (!MouseMoved) return; if (words) Ui.To(t, OpacityProperty, 1, 120); else box.Background = Ui.PanelStrong; };
                box.MouseLeave += delegate { if (words) Ui.To(t, OpacityProperty, 0.72, 160); else box.Background = Ui.Clear; };
            }
        }

        /// <summary>A button symbol that matches whatever the player last used.</summary>
        public FrameworkElement KeyCap(Nav n) { return KeyCap(n, 28); }

        public FrameworkElement KeyCap(Nav n, double size)
        {
            PadKind k = LastInput;
            if (UsingPad && Settings.PadIcons == "Xbox") k = PadKind.Xbox;
            if (UsingPad && Settings.PadIcons == "PlayStation") k = PadKind.PlayStation;
            FrameworkElement e = Prompts.For(n, k, size);
            if (e != null) return e;
            // Nothing on the mouse does this, but clicking the hint does.
            return Ui.Icon(n == Nav.Search ? Glyph.Search : n == Nav.Hub ? Glyph.Home : n == Nav.Menu ? Glyph.More : n == Nav.Filter ? Glyph.Library : Glyph.Switch, size * 0.68, Ui.White);
        }

        /// <summary>A controller is in use, rather than keyboard or mouse.</summary>
        public bool UsingPad { get { return LastInput == PadKind.Xbox || LastInput == PadKind.PlayStation; } }


        // ------------------------------------------------------------ Input

        public void Send(Nav n)
        {
            Tidy.Touched();
            View v = Front;
            // These work from every page, but not over a menu or before the start.
            if (modals.Children.Count == 0 && !v.Alone)
            {
                if (n == Nav.Menu) { MainMenu(); return; }
                if (v is StudioScreen) { v.OnNav(n); return; } // every other key is the page's own
                if (n == Nav.Hub) { Audio.Play(Sfx.Open); Go(v is HubScreen || v is SkyHub || v is HorizonHub || v is TileHub || v is WaterHub ? "Games" : "Hub"); return; }
                    if (n == Nav.Search && !(v is LibraryScreen || v is SkySearch || v is HorizonSearch || v is TileSearch || v is WaterSearch)) { Audio.Play(Sfx.Open); Go("Search"); return; }
                if (n == Nav.Filter && !(v is LibraryScreen || v is SkyLibrary || v is HorizonLibrary || v is TileLibrary || v is WaterLibrary)) { Audio.Play(Sfx.Open); Go("Library"); return; }
            }
            if (n == Nav.Left || n == Nav.Up) Evening.Way = -1; else if (n == Nav.Right || n == Nav.Down) Evening.Way = 1;
            if (n == Nav.Left || n == Nav.Up) Painting.Way = -1;
            else if (n == Nav.Right || n == Nav.Down) Painting.Way = 1;
            v.OnNav(n);
        }

        /// <summary>In a mirrored interface, left on the device is "next" on the page. The same goes for the shoulder buttons, but not for Tab.</summary>
        public Nav Turned(Nav n, bool pad)
        {
            if (!Lang.Rtl || !Front.Mirrored) return n;
            switch (n)
            {
                case Nav.Left: return Nav.Right;
                case Nav.Right: return Nav.Left;
                case Nav.PrevTab: return pad ? Nav.NextTab : n;
                case Nav.NextTab: return pad ? Nav.PrevTab : n;
                default: return n;
            }
        }

        public void SendText(string s) { Front.OnText(s); }

        void Used(PadKind k)
        {
            MouseMoved = false;
            SetDevice(k);
        }

        void UsingMouse() { SetDevice(PadKind.Mouse); }

        public void SetDevice(PadKind k)
        {
            if (k == LastInput) return;
            LastInput = k;
            UpdateHints();
            stack[stack.Count - 1].Tick();
        }

        /// <summary>The next key or button goes here and does nothing else: the user gives it to an action. A button is called by what it does at first.</summary>
        internal Action<Key, Nav> Catch;

        /// <summary>A button of a controller, by what it does at first.</summary>
        internal void FromPad(Nav button)
        {
            Used(pad.LastKind);
            HideMouse();
            if (Catch != null) Catch(Key.None, button); else Send(Turned(KeyMap.FromPad(button), true));
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            Key k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (Press(k, Keyboard.Modifiers, e.IsRepeat)) e.Handled = true;
        }

        static readonly string[] Places = { "Hub", "Games", "Apps", "Library", "Store", "Search" };

        /// <summary>What a key means on its own.</summary>
        public static Nav KeyNav(Key k, ModifierKeys mods, bool typing)
        {
            if (mods == ModifierKeys.Alt) return k == Key.Left ? Nav.Back : Nav.None; // the rest, like Alt+F4, is Windows'
            if (mods == ModifierKeys.Control) return k == Key.F && !typing ? Nav.Search : Nav.None;
            if (mods == ModifierKeys.None)
            {
                Nav own = KeyMap.FromKey(k);
                if (own != Nav.None) return typing && KeyMap.Writes(k) ? Nav.None : own;
                // Enter, Esc and the arrows go on working as long as nothing else has them, so nobody locks themselves out.
                if (KeyMap.Moved(k) && k != Key.Enter && k != Key.Escape && k != Key.Up && k != Key.Down && k != Key.Left && k != Key.Right) return Nav.None;
            }
            switch (k)
            {
                case Key.Up: return Nav.Up;
                case Key.Down: return Nav.Down;
                case Key.Left: return Nav.Left;
                case Key.Right: return Nav.Right;
                case Key.Enter: return Nav.Accept;
                case Key.Escape: case Key.BrowserBack: return Nav.Back;
                case Key.Back: return typing ? Nav.None : Nav.Back;
                case Key.Space: return typing ? Nav.None : Nav.Play;
                case Key.Tab: return mods == ModifierKeys.Shift ? Nav.PrevTab : Nav.NextTab;
                case Key.PageUp: return Nav.PrevTab;
                case Key.PageDown: return Nav.NextTab;
                case Key.Home: return Nav.First;
                case Key.End: return Nav.Last;
                case Key.F2: case Key.Apps: return Nav.Options;
                case Key.F3: case Key.BrowserSearch: return Nav.Search;
                case Key.F4: return Nav.Hub;
                case Key.F5: return Nav.Filter;
                case Key.F10: return Nav.Menu;
                default: return Nav.None;
            }
        }

        /// <summary>Handles one key press. Returns false to leave the key to Windows.</summary>
        public bool Press(Key k, ModifierKeys mods, bool repeat)
        {
            if (Catch != null) { if (!repeat) Catch(k, Nav.None); return true; }
            bool typing = Front.TextMode, free = modals.Children.Count == 0 && !Front.Alone;
            bool ctrl = mods == ModifierKeys.Control;
            if (typing && k == Key.Back) { Used(PadKind.Keyboard); Front.OnText(ctrl ? "\0" : "\b"); return true; }
            if (typing && ctrl && k == Key.V)
            {
                string s = "";
                try { s = Clipboard.GetText(); } catch (System.Runtime.InteropServices.ExternalException) { } // another program holds it
                s = Regex.Replace(s, @"[\x00-\x1F]+", " ").Trim();
                if (s.Length > 0) { Used(PadKind.Keyboard); Front.OnText(s); }
                return true;
            }
            if (k == Key.F11 || (k == Key.Enter && mods == ModifierKeys.Alt))
            {
                if (!repeat) { Settings.Fullscreen = !Settings.Fullscreen; ApplyWindow(); Store.SaveSettings(); RefreshAll(); }
                return true;
            }
            if (free && !repeat)
            {
                int place = k - Key.D1;
                if (ctrl && place >= 0 && place < Places.Length) { Used(PadKind.Keyboard); Audio.Play(Sfx.Open); Go(Places[place]); return true; }
                if (ctrl && k == Key.D && focused != null) { Used(PadKind.Keyboard); Game g = focused; ToggleFavorite(g); Toast(g.Favorite ? Lang.F("{0} added to favorites", g.Title) : Lang.F("{0} removed from favorites", g.Title)); return true; }
                if (k == Key.F1 && mods == ModifierKeys.None) { Used(PadKind.Keyboard); OpenControls(); return true; }
            }
            Nav n = Turned(KeyNav(k, mods, typing), false);
            if (n == Nav.None) return false;
            if (repeat && (int)n > (int)Nav.Right) return true; // holding Enter must not launch twice
            Used(PadKind.Keyboard);
            // Tab must not leave the text box.
            if (typing && (n == Nav.PrevTab || n == Nav.NextTab) && !(Front is StudioScreen)) return true;
            Send(n);
            return true;
        }

        /// <summary>What a mouse button means. The left one belongs to whatever is under it.</summary>
        /// <summary>The game whose tile this is part of.</summary>
        static Game GameAt(DependencyObject o)
        {
            while (o != null && !(o is Pane)) o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o);
            return o == null ? null : ((Pane)o).Game;
        }

        public Nav MouseNav(MouseButton b, Card over, Game on = null)
        {
            if (Front is Welcome) return b == MouseButton.Left ? Nav.None : Nav.Accept;
            switch (b)
            {
                case MouseButton.XButton1: return Nav.Back;
                case MouseButton.XButton2: return Nav.NextTab;
                case MouseButton.Right: return Nav.Options;
                // Only on a game itself, so a stray click on the background starts nothing.
                case MouseButton.Middle: return on != null && on == focused ? Nav.Play : over != null && over.Game != null && over.Game == focused ? Nav.Play : Nav.None;
                default: return Nav.None;
            }
        }

        static Card CardAt(DependencyObject o)
        {
            while (o != null && !(o is Card)) o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o);
            return (Card)o;
        }

        public void OpenControls()
        {
            if (Made != null) { Studio().OpenSettings("Controls", null); return; }
            if (Front is SettingsScreen) GoBack();
            Push(new SettingsScreen(this, "Controls"));
        }

        void OnMouseMoved(object o, MouseEventArgs e)
        {
            Point p = e.GetPosition(this);
            if (Math.Abs(p.X - lastMouse.X) + Math.Abs(p.Y - lastMouse.Y) < 3) return; // layout moved, not the mouse
            lastMouse = p;
            if (behind) return; // the pointer goes over the window while another program is in front: nothing here is meant
            Tidy.Touched();
            MouseMoved = true;
            UsingMouse();
            mouseAt = DateTime.UtcNow;
            Cursor = Cursors.Arrow;
            ForceCursor = false;
        }

        void HideMouse() { Cursor = Cursors.None; ForceCursor = true; }

        // ------------------------------------------------------------ Library

        public IEnumerable<Game> VisibleGames() { lock (Store.Gate) return Store.Games.Where(g => g.Installed && !g.Hidden).ToList(); }
        public IEnumerable<Game> HiddenGames() { lock (Store.Gate) return Store.Games.Where(g => g.Installed && g.Hidden).ToList(); }

        public void Scan()
        {
            if (Scanning) return;
            Scanning = true;
            SetStatus(Lang.T("Scanning your games"));
            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; // the pages go first
                ScanResult r = Scanner.Run(Settings, s => Dispatcher.BeginInvoke(new Action(() => SetStatus(Lang.F("Scanning {0}", Lang.Maybe(s))))));
                int added = Store.Merge(r);
                Store.SaveLibrary();
                Thread.CurrentThread.Priority = ThreadPriority.Normal;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!r.FailedSources.Contains(Scanner.Emulated)) Emulators.Found = r.Emulators;
                    Scanning = false;
                    SetStatus(null);
                    RefreshAll();
                    if (added > 0) Audio.Own(Sfx.Done);
                    if (added > 0) Toast(added == 1 ? Lang.T("1 new item in your library") : Lang.F("{0} new items in your library", added));
                    Art.QueueMissing();
                    Music.QueueMissing();
                    clips.Soon(Next(null)); // the first ones, during the setup already
                }));
            });
        }

        void SetStatus(string s)
        {
            Status = s;
            TickFront();
        }

        /// <summary>The page in front writes its bar anew: the clock, the status, the bell.</summary>
        internal void TickFront() { stack[stack.Count - 1].Tick(); }

        public string PlayerName { get { return string.IsNullOrEmpty(Settings.PlayerName) ? AppInfo.Name : Settings.PlayerName; } }
        public string ClockText { get { return Lang.Time(DateTime.Now, Settings.Clock24); } }
        public string Greeting
        {
            get { int h = DateTime.Now.Hour; return h < 5 ? Lang.T("Up late") : h < 12 ? Lang.T("Good morning") : h < 18 ? Lang.T("Good afternoon") : Lang.T("Good evening"); }
        }

        public void ProfileMenu()
        {
            List<MenuItemDef> m = new List<MenuItemDef> { new MenuItemDef(Glyph.Edit, Lang.T("Change name"), EditName), new MenuItemDef(Glyph.Picture, Lang.T("Choose picture"), () => ShowModal(new PickLogo(this))) };
            if (!string.IsNullOrEmpty(Settings.Avatar)) m.Add(new MenuItemDef(Glyph.Delete, Lang.T("Remove picture"), () => { Settings.Avatar = null; ProfileChanged(); }));
            m.Add(new MenuItemDef(Glyph.Info, Lang.T("Open hub"), () => Go("Hub")));
            ShowModal(new Sheet(this, PlayerName, Lang.T("Your profile"), m));
        }

        public void EditName()
        {
            ShowModal(new TextPrompt(this, Lang.T("Your name"), Settings.PlayerName, t => { Settings.PlayerName = t.Length == 0 ? AppInfo.Name : t.Length > 24 ? t.Substring(0, 24) : t; ProfileChanged(); }, null));
        }

        public void PickAvatar()
        {
            string f = PickFile(Lang.T("Choose your picture"), Lang.T("Pictures") + "|*.jpg;*.jpeg;*.png;*.bmp");
            if (f == null) return;
            try
            {
                string to = Path.Combine(Paths.Data, "avatar" + Path.GetExtension(f).ToLowerInvariant());
                if (!string.Equals(f, to, StringComparison.OrdinalIgnoreCase)) File.Copy(f, to, true);
                File.SetLastWriteTimeUtc(to, DateTime.UtcNow); // a new picture under the same name must not come from the cache
                Settings.Avatar = to;
                ProfileChanged();
            }
            catch (Exception e) { Log.Error("Copying picture", e); Toast(Lang.T("That picture could not be used.")); }
        }

        public void SetAvatar(string id) { Settings.Avatar = id; ProfileChanged(); }

        void ProfileChanged() { Store.SaveSettings(); RefreshAll(); }

        public void OpenWeb(string url)
        {
            Uri u;
            // Links come from news feeds: only ever hand real web addresses to Windows.
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) return;
            Shellopen(u.AbsoluteUri);
        }

        public void OpenStorePage(string id)
        {
            if (!Regex.IsMatch(id ?? "", @"^\d+$")) return;
            Shellopen(Scanner.SteamPath() != null ? "steam://store/" + id : "https://store.steampowered.com/app/" + id + "/");
        }

        void Shellopen(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Exception e) { Log.Error("Opening " + address, e); Toast(Lang.T("That page could not be opened.")); }
        }

        /// <summary>With start-up scans off, emulators known from last time still have to be usable.</summary>
        void ScanEmulatorsOnly()
        {
            foreach (Game g in Store.Games.Where(x => x.Platform == "Emulator" && File.Exists(x.Target)))
            {
                EmulatorDef d = Emulators.Of(g) ?? Emulators.Detect(g.Target);
                if (d != null) Emulators.Found.Add(new Emulator { Def = d, Exe = g.Target });
            }
            Art.QueueMissing();
            Music.QueueMissing();
            clips.Soon(Next(null)); // the first ones, during the setup already
        }

        public void ToggleFavorite(Game g)
        {
            g.Favorite = !g.Favorite;
            if (g.Favorite ? !Audio.Also("Favourite") : !Audio.Own(Sfx.Off)) Audio.Play(Sfx.Select);
            Store.SaveLibrary();
            RefreshAll();
        }

        void Changed(Game g) { Store.SaveLibrary(); RefreshAll(); }

        public void GameMenu(Game g)
        {
            if (!Audio.Also("Options")) Audio.Play(Sfx.Open);
            List<MenuItemDef> m = new List<MenuItemDef>();
            bool running = IsRunning(g);
            m.Add(new MenuItemDef(Glyph.Play, running ? Lang.T("Resume") : g.IsApp ? Lang.T("Open") : Lang.T("Play"), () => Launch(g)));
            if (running) m.Add(new MenuItemDef(Glyph.Close, Lang.T("Close game"), AskCloseGame));
            m.Add(new MenuItemDef(g.Favorite ? Glyph.HeartFull : Glyph.Heart, g.Favorite ? Lang.T("Remove from favorites") : Lang.T("Add to favorites"), () => ToggleFavorite(g)));
            if (Achievements.Known(g) != null && !(stack[stack.Count - 1] is AchievementsScreen)) m.Add(new MenuItemDef(Glyph.Check, g.Platform == "PlayStation 3" ? Lang.T("Trophies") : Lang.T("Achievements"), () => OpenAchievements(g)));
            if (!g.IsApp && Settings.ArtOnline) m.Add(new MenuItemDef(Glyph.Search, Lang.T("Fix this game"), () => FixMenu(g)));
            m.Add(new MenuItemDef(Glyph.Edit, Lang.T("Rename"), () => ShowModal(new TextPrompt(this, Lang.T("Name"), g.Title, t =>
            {
                if (t.Length == 0) return;
                g.Title = t;
                g.TitleEdited = true;
                Changed(g);
            }, null))));
            m.Add(new MenuItemDef(Glyph.Picture, Lang.T("Choose cover"), () => PickArt(g, true)));
            m.Add(new MenuItemDef(Glyph.Screen, Lang.T("Choose background"), () => PickArt(g, false)));
            if (Store.Settings.ArtOnline) m.Add(new MenuItemDef(Glyph.Refresh, Lang.T("Find another background"), () => { Toast(Lang.T("Looking for a picture...")); Art.Another(g); }));
            if (!g.IsApp) m.Add(new MenuItemDef(Glyph.Play, Lang.T("Background video"), () => ClipMenu(g)));
            if (!g.IsApp) m.Add(new MenuItemDef(Glyph.Music, Lang.T("Game music"), () => MusicMenu(g)));
            m.Add(new MenuItemDef(Glyph.Refresh, Lang.T("Reset and reload artwork"), () =>
            {
                g.CustomCover = g.CustomHero = g.Cover = g.Hero = g.Logo = null;
                g.WideSeen = null;
                g.ArtVersion = 0;
                Art.Queue(g);
                Changed(g);
            }));
            if (g.Launch == "rom")
            {
                List<Emulator> e = Emulators.For(g.Platform).ToList();
                if (e.Count > 1)
                {
                    MenuItemDef x = new MenuItemDef(Glyph.Switch, Lang.T("Emulator"), () => PickEmulator(g, e));
                    x.Value = Emulators.Choose(g).Def.Name;
                    m.Add(x);
                }
            }
            MenuItemDef launch = new MenuItemDef(Glyph.Code, Lang.T("Launch options"), () => ShowModal(new TextPrompt(this, Lang.T("Extra launch options"), g.ExtraArgs, t => { g.ExtraArgs = t; Changed(g); }, null)));
            launch.Value = g.ExtraArgs;
            m.Add(launch);
            EmulatorDef plays = Emulators.Of(g);
            if (g.Launch == "exe" && g.Target != null && g.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && (plays == null ? g.Source == Scanner.Manual && g.IsApp : !Emulators.Sure(plays)))
            {
                MenuItemDef use = new MenuItemDef(Glyph.Switch, plays == null ? Lang.T("Use as an emulator") : Lang.T("Which console does it play?"), () => AskConsole(g.Target));
                use.Value = plays == null ? null : string.Join(", ", plays.Platforms);
                m.Add(use);
            }
            m.Add(new MenuItemDef(g.IsApp ? Glyph.Game : Glyph.Apps, g.IsApp ? Lang.T("Move to Games") : Lang.T("Move to Apps"), () => { g.IsApp = !g.IsApp; g.KindEdited = true; Changed(g); }));
            string folder = g.Launch == "rom" ? Path.GetDirectoryName(g.Target) : g.InstallDir;
            if (!string.IsNullOrEmpty(folder)) m.Add(new MenuItemDef(Glyph.Folder, Lang.T("Open file location"), () => OpenPath(folder)));
            m.Add(new MenuItemDef(g.Hidden ? Glyph.Show : Glyph.Hide, g.Hidden ? Lang.T("Show in library") : Lang.T("Hide from library"), () =>
            {
                g.Hidden = !g.Hidden;
                if (g.Hidden) Toast(Lang.F("{0} is hidden. Find it under Hidden in the library.", g.Title));
                Changed(g);
            }));
            if (g.Source == Scanner.Manual)
                m.Add(new MenuItemDef(Glyph.Delete, Lang.T("Remove from library"), () => ShowModal(new Ask(this, Lang.F("Remove {0}?", g.Title), Lang.T("It leaves this library along with its playtime. Its files stay on your PC."), Lang.T("Remove"), () =>
                {
                    lock (Store.Gate) Store.Games.Remove(g);
                    if (stack[stack.Count - 1] is GameScreen) GoBack();
                    Changed(g);
                }, Lang.T("Cancel")))));
            ShowModal(new Sheet(this, g.Title, Lang.Maybe(g.Platform == "PC" ? g.Source : g.Platform), m));
        }

        /// <summary>From the settings: an emulator that is not in the list yet.</summary>
        public void AddEmulator()
        {
            string f = PickFile(Lang.T("Add an emulator"), Lang.T("Programs and shortcuts") + "|*.exe;*.lnk");
            if (f == null) return;
            if (f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { string args; f = Behind(f, out args) ?? f; }
            if (!f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { Toast(Lang.T("That file could not be added.")); return; }
            EmulatorDef d = Emulators.Recognise(f);
            if (d == null || d.Platforms.Length == 0) AskConsole(f); else Enroll(d, f);
        }

        /// <summary>Its file does not say what it plays, so the user does.</summary>
        void AskConsole(string file)
        {
            ShowModal(new Sheet(this, Lang.T("Which console does it play?"), Path.GetFileName(file), Emulators.Consoles.Select(c => new MenuItemDef(Glyph.Game, Lang.Maybe(c), () =>
            {
                try { Enroll(Emulators.Teach(file, c), file); }
                catch (IOException e) { Log.Error("Keeping the emulator " + file, e); Toast(Lang.T("That file could not be added.")); }
            })).ToList()));
        }

        /// <summary>From now on it is an emulator: in the settings, among the apps, and for the games of its console.</summary>
        internal Game Enroll(EmulatorDef d, string file)
        {
            Emulator e = new Emulator { Def = d, Exe = file };
            Emulators.Found = Emulators.Found.Where(x => x.Def.Id != d.Id).Concat(new[] { e }).ToList();
            if (!Settings.EmulatorFiles.Contains(file, StringComparer.OrdinalIgnoreCase)) Settings.EmulatorFiles.Add(file);
            Game g = Store.Enroll(e);
            Store.SaveSettings();
            Store.SaveLibrary();
            Toast(Lang.F("{0} was added to your emulators", g.Title));
            Audio.Own(Sfx.Done);
            RefreshAll();
            Art.Queue(g);
            return g;
        }

        /// <summary>The program a shortcut leads to, or null.</summary>
        static string Behind(string shortcut, out string args)
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcut });
            string target = (string)link.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null);
            args = (string)link.GetType().InvokeMember("Arguments", BindingFlags.GetProperty, null, link, null);
            return File.Exists(target) ? target : null;
        }

        void PickEmulator(Game g, List<Emulator> list)
        {
            ShowModal(new Sheet(this, Lang.T("Emulator"), g.Title, list.Select(e => new MenuItemDef(Emulators.Choose(g) == e ? Glyph.Check : Glyph.Game, e.Def.Name, () => { g.EmulatorId = e.Def.Id; Changed(g); })).ToList()));
        }

        public void PictureMenu(Game g)
        {
            Audio.Play(Sfx.Open);
            List<MenuItemDef> m = new List<MenuItemDef> { new MenuItemDef(Glyph.Picture, Lang.T("Choose cover"), () => PickArt(g, true)), new MenuItemDef(Glyph.Screen, Lang.T("Choose background"), () => PickArt(g, false)) };
            if (Store.Settings.ArtOnline) m.Add(new MenuItemDef(Glyph.Refresh, Lang.T("Find another background"), () => { Toast(Lang.T("Looking for a picture...")); Art.Another(g); }));
            if (!g.IsApp) m.Add(new MenuItemDef(Glyph.Play, Lang.T("Background video"), () => ClipMenu(g)));
            ShowModal(new Sheet(this, Lang.T("Pictures"), Lang.Name(g.Title), m));
        }

        void PickArt(Game g, bool cover)
        {
            string f = PickFile(cover ? Lang.T("Choose a cover") : Lang.T("Choose a background"), Lang.T("Pictures") + "|*.jpg;*.jpeg;*.png;*.bmp");
            if (f == null) return;
            try
            {
                // Copied, so the picture survives if the original is moved.
                string to = Path.Combine(Paths.Art, Titles.Safe(g.Id) + (cover ? "_mycover" : "_myhero") + Path.GetExtension(f).ToLowerInvariant());
                if (!string.Equals(f, to, StringComparison.OrdinalIgnoreCase)) File.Copy(f, to, true);
                if (cover) g.CustomCover = to; else g.CustomHero = to;
                Changed(g);
            }
            catch (Exception e) { Log.Error("Copying picture", e); Toast(Lang.T("That picture could not be copied.")); }
        }

        string PickFile(string title, string filter)
        {
            OpenFileDialog d = new OpenFileDialog { Title = title, Filter = filter };
            Cursor = Cursors.Arrow;
            ForceCursor = false;
            return d.ShowDialog(this) == true ? d.FileName : null;
        }

        public void AddProgram(bool app)
        {
            string f = PickFile(app ? Lang.T("Add an app") : Lang.T("Add a game"), Lang.T("Programs and shortcuts") + "|*.exe;*.lnk;*.url;*.bat;*.cmd");
            if (f != null) AddFile(f, app);
        }

        void OnDrop(object o, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            foreach (string f in files)
            {
                if (Directory.Exists(f)) AddFolder(f);
                else if (Regex.IsMatch(f, @"\.(exe|lnk|url|bat|cmd)$", RegexOptions.IgnoreCase)) AddFile(f, false);
                else Toast(Lang.F("Can't add {0}. For disc images, add their folder.", Path.GetFileName(f)));
            }
        }

        public Game AddFile(string file, bool app)
        {
            try
            {
                Game g = new Game { Title = Titles.FromFileName(Path.GetFileNameWithoutExtension(file)), Source = Scanner.Manual, Platform = "PC", Launch = "exe", Target = file, IsApp = app, KindEdited = true, Installed = true, Added = Clock.Now };
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".url")
                {
                    Scanner.Shortcut link = Scanner.ReadShortcut(file);
                    if (string.IsNullOrEmpty(link.Address)) throw new InvalidDataException("no address in the shortcut");
                    g.Launch = "uri";
                    g.Target = link.Address;
                    g.InstallDir = Scanner.PlaceOf(link.Program); // where its playing time is seen
                }
                else if (ext == ".lnk")
                {
                    string args, target = Behind(file, out args);
                    if (target != null) { g.Target = target; g.Args = args; }
                }
                // An emulator is not just any program: the settings and the games of its console must know it as well.
                EmulatorDef known = g.Launch == "exe" && string.IsNullOrEmpty(g.Args) && g.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Emulators.Recognise(g.Target) : null;
                if (known != null) { Game added = Enroll(known, g.Target); if (IsFront(Home)) Home.Reveal(added); return added; }
                if (g.Launch == "exe") g.InstallDir = Path.GetDirectoryName(g.Target);
                g.Id = "user_" + Guid.NewGuid().ToString("N").Substring(0, 12);
                lock (Store.Gate)
                {
                    if (Store.Games.Any(x => x.Installed && x.Launch == g.Launch && string.Equals(x.Target, g.Target, StringComparison.OrdinalIgnoreCase) && (x.Args ?? "") == (g.Args ?? "")))
                    {
                        Toast(Lang.F("{0} is already in your library.", g.Title));
                        return null;
                    }
                    Store.Games.Add(g);
                }
                Store.SaveLibrary();
                Toast(Lang.F("{0} added", g.Title));
                Audio.Own(Sfx.Done);
                RefreshAll();
                if (IsFront(Home)) Home.Reveal(g);
                Art.Queue(g);
                Music.Queue(g, false);
                return g;
            }
            catch (Exception e)
            {
                Log.Error("Adding " + file, e);
                Audio.Play(Sfx.Error);
                Toast(Lang.T("That file could not be added."));
                return null;
            }
        }

        public void PickFolder()
        {
            using (System.Windows.Forms.FolderBrowserDialog d = new System.Windows.Forms.FolderBrowserDialog { Description = Lang.T("Choose a folder that holds games or emulators"), ShowNewFolderButton = false })
                if (d.ShowDialog(new Interop.Owner(Handle)) == System.Windows.Forms.DialogResult.OK) AddFolder(d.SelectedPath);
        }

        void AddFolder(string path)
        {
            if (!Settings.ExtraFolders.Contains(path, StringComparer.OrdinalIgnoreCase)) Settings.ExtraFolders.Add(path);
            Store.SaveSettings();
            Toast(Lang.F("Searching {0}", path));
            Scan();
        }

        public void RemoveFolder()
        {
            if (Settings.ExtraFolders.Count == 0) { Toast(Lang.T("No folders have been added.")); return; }
            ShowModal(new Sheet(this, Lang.T("Remove a folder"), Lang.T("Nothing on disk is deleted"), Settings.ExtraFolders.Select(f => new MenuItemDef(Glyph.Folder, f, () => { Settings.ExtraFolders.Remove(f); Store.SaveSettings(); Scan(); RefreshAll(); })).ToList()));
        }

        public void OpenPath(string path)
        {
            try { Process.Start("explorer.exe", "\"" + path + "\""); }
            catch (Exception e) { Log.Error("Opening " + path, e); Toast(Lang.T("That folder could not be opened.")); }
        }

        public void OpenEmulator(Emulator e)
        {
            Game g = Store.Games.FirstOrDefault(x => x.Id == "emu_" + e.Def.Id);
            if (g != null) Launch(g);
        }

        // ------------------------------------------------------------ Playing

        public bool IsRunning(Game g) { return Sessions.Current != null && Sessions.Current.Game == g; }

        /// <summary>For the self-test: when this is a list, games are only noted here and never start.</summary>
        internal static List<Game> NotStarted;

        public void Launch(Game g)
        {
            if (NotStarted != null) { NotStarted.Add(g); return; }
            if (IsRunning(g))
            {
                if (Sessions.Resume()) WindowState = WindowState.Minimized;
                else Toast(Lang.T("The game's window can't be reached yet."));
                return;
            }
            try
            {
                Session s = Sessions.Start(g);
                Audio.Play(Sfx.Launch);
                if (s == null) { Toast(Lang.F("Opening {0}", g.Title)); return; }
                Audio.SetQuiet(true);
                backdrop.StopClip(true);
                Upscaler.Rest(true);
                starting = new Starting(this, g);
                ShowModal(starting);
                if (!Airy && !Horizon && Made == null) backdrop.Show(g);
            }
            catch (LaunchException e)
            {
                Audio.Play(Sfx.Error);
                ShowModal(new Ask(this, Lang.F("Can't start {0}", g.Title), e.Message, null, null, Lang.T("OK")));
            }
        }

        void GameAppeared(Session s)
        {
            Ui.After(2500, () =>
            {
                if (Sessions.Current != s) return;
                if (starting != null) CloseModal(starting);
                WindowState = WindowState.Minimized; // out of the way, and no GPU use while playing
                RefreshAll();
            });
        }

        void GameEnded(Session s)
        {
            bool wasAway = WindowState == WindowState.Minimized || starting != null;
            GoHome();
            Audio.SetQuiet(behind); // in front again it is heard, see Activated
            if (wasAway) BringUp();
            if (!s.Running && !s.Cancelled) Toast(Lang.F("{0} did not start, or closed right away.", s.Game.Title));
            else if (s.Running && s.Seconds >= 60) Toast(Lang.F("You played {0} for {1}", s.Game.Title, Lang.PlayTime((long)s.Seconds)));
            Home.Reveal(s.Game);
        }

        void BringUp()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = Settings.Fullscreen ? WindowState.Maximized : WindowState.Normal;
            if (testing) return; // a test never takes the keyboard away from anyone
            SessionManager.Foreground(Handle);
            Activate();
        }

        /// <summary>Guide button or hotkey: return here with the running game's controls ready.</summary>
        void ComeBack()
        {
            if (IsActive) return;
            BringUp();
            Session s = Sessions.Current;
            if (s == null) return;
            GoHome();
            Home.Reveal(s.Game);
            ShowModal(new Sheet(this, s.Game.Title, Lang.T("Running now"), new List<MenuItemDef>
            {
                new MenuItemDef(Glyph.Play, Lang.T("Resume"), () => Launch(s.Game)),
                new MenuItemDef(Glyph.Library, Lang.T("Browse the launcher"), null),
                new MenuItemDef(Glyph.Close, Lang.T("Close game"), AskCloseGame)
            }));
        }

        public void AskCloseGame()
        {
            Session s = Sessions.Current;
            if (s == null) return;
            ShowModal(new Ask(this, Lang.F("Close {0}?", s.Game.Title), Lang.T("Anything you haven't saved in the game will be lost."), Lang.T("Close game"), () =>
            {
                if (s.Running) { Toast(Lang.F("Closing {0}", s.Game.Title)); Sessions.Close(); } else Sessions.Forget();
            }, Lang.T("Keep playing")));
        }

        // ------------------------------------------------------------ System

        public void MainMenu()
        {
            Audio.Play(Sfx.Open);
            List<MenuItemDef> m = new List<MenuItemDef>
            {
                new MenuItemDef(Glyph.Info, Lang.T("Hub"), () => Go("Hub")),
                new MenuItemDef(Glyph.Library, Lang.T("Library"), () => Go("Library")),
                new MenuItemDef(Glyph.Game, Lang.T("Controls"), OpenControls),
                new MenuItemDef(Glyph.Add, Lang.T("Add a game"), () => AddProgram(false)),
                new MenuItemDef(Glyph.Refresh, Lang.T("Scan now"), () => Scan()),
                new MenuItemDef(Glyph.Settings, Lang.T("Settings"), () => { GoHome(); OpenSettings(); }),

                new MenuItemDef(Glyph.Minimize, Lang.T("Minimize"), () => WindowState = WindowState.Minimized),
                new MenuItemDef(Glyph.Power, Lang.T("Power"), PowerMenu)
            };
            if (Updates.Newer != null) m.Insert(m.Count - 2, new MenuItemDef(Glyph.Refresh, Lang.T("New version"), AskUpdate) { Value = Updates.Newer });
            ShowModal(new Sheet(this, AppInfo.Name, null, m));
        }

        public void PowerMenu()
        {
            ShowModal(new Sheet(this, Lang.T("Power"), null, new List<MenuItemDef>
            {
                new MenuItemDef(Glyph.Close, Lang.F("Exit {0}", AppInfo.Name), Close),
                new MenuItemDef(Glyph.Moon, Lang.T("Sleep"), () => SetSuspendState(false, false, false)),
                new MenuItemDef(Glyph.Refresh, Lang.T("Restart PC"), () => Confirm(Lang.T("Restart this PC?"), Lang.T("Restart"), "/r /t 0")),
                new MenuItemDef(Glyph.Power, Lang.T("Shut down PC"), () => Confirm(Lang.T("Shut down this PC?"), Lang.T("Shut down"), "/s /t 0"))
            }));
        }

        void Confirm(string title, string yes, string args)
        {
            ShowModal(new Ask(this, title, Lang.T("Save your work in other programs first."), yes, () =>
            {
                Store.SaveLibrary();
                Process.Start(new ProcessStartInfo("shutdown.exe", args) { CreateNoWindow = true, UseShellExecute = false });
            }, Lang.T("Cancel")));
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public bool StartsWithWindows
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(AppInfo.Name) != null; }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(AppInfo.Name, "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                    else k.DeleteValue(AppInfo.Name, false);
            }
        }

        public static readonly int ShowMessage = RegisterWindowMessage("GVaultLauncher.Show");

        /// <summary>Full screen stays full screen. Programs that lay windows out as tiles (GlazeWM, komorebi, FancyZones) else give it a part of the screen, or the room beside a bar.</summary>
        static void Hold(IntPtr w, IntPtr at)
        {
            WindowPos p = (WindowPos)Marshal.PtrToStructure(at, typeof(WindowPos));
            if ((p.Flags & 3) == 3 || p.X <= -30000 && p.Y <= -30000) return; // neither moved nor resized, or minimized
            Edges want = new Edges { Left = p.X, Top = p.Y, Right = p.X + Math.Max(1, p.Width), Bottom = p.Y + Math.Max(1, p.Height) }; ScreenInfo s = new ScreenInfo { Size = Marshal.SizeOf(typeof(ScreenInfo)) };
            if (!GetMonitorInfo((p.Flags & 3) == 0 ? MonitorFromRect(ref want, 2) : MonitorFromWindow(w, 2), ref s)) return;
            p.X = s.All.Left; p.Y = s.All.Top; p.Width = s.All.Right - s.All.Left; p.Height = s.All.Bottom - s.All.Top; p.Flags &= ~3; Marshal.StructureToPtr(p, at, false);
        }
        bool fitting; int fits, fitFrom;
        /// <summary>Is it as large as its screen, or need it not be?</summary>
        bool Fits(IntPtr w)
        {
            if (testing || !Settings.Fullscreen || WindowStyle != WindowStyle.None || IsIconic(w) || !IsWindowVisible(w)) return true; Edges r; ScreenInfo s = new ScreenInfo { Size = Marshal.SizeOf(typeof(ScreenInfo)) };
            if (!GetWindowRect(w, out r) || r.Left <= -30000 || !GetMonitorInfo(MonitorFromWindow(w, 2), ref s)) return true;
            return r.Left == s.All.Left && r.Top == s.All.Top && r.Right == s.All.Right && r.Bottom == s.All.Bottom;
        }
        /// <summary>Back to the whole screen. Whoever insists on another size wins after ten times in five seconds: no endless fight.</summary>
        void Fit(IntPtr w)
        {
            fitting = false; if (Fits(w)) return; int now = Environment.TickCount; if (now - fitFrom > 5000 || now < fitFrom) { fitFrom = now; fits = 0; } if (++fits > 10) return;
            SetWindowPos(w, IntPtr.Zero, 0, 0, 1, 1, 0x2 | 0x4 | 0x10); // Hold gives it the size and the place; the order of the windows stays
            if (!Fits(w)) { fitting = true; Ui.After(250, () => Fit(w)); }
        }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Edges r);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int width, int height, int flags);
        [StructLayout(LayoutKind.Sequential)] struct WindowPos { public IntPtr Window, After; public int X, Y, Width, Height, Flags; }
        [StructLayout(LayoutKind.Sequential)] struct Edges { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct ScreenInfo { public int Size; public Edges All, Work; public int Flags; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref Edges r, int how);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr w, int how);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref ScreenInfo i);

        IntPtr Hook(IntPtr w, int msg, IntPtr a, IntPtr b, ref bool handled)
        {
            if (msg == 0x0312 && a.ToInt32() == 1) { ComeBack(); handled = true; }
            else if (msg == ShowMessage) { BringUp(); handled = true; } // a second copy was started
            else if (msg == 0x0046 && !testing && Settings.Fullscreen && WindowStyle == WindowStyle.None) Hold(w, b);
            else if (msg == 0x0047 && !fitting && !Fits(w)) { fitting = true; Ui.After(80, () => Fit(w)); } // moved without being asked
            return IntPtr.Zero;
        }

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr w, int id, int mods, int key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr w, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, int msg, IntPtr a, IntPtr b);
        [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    }

    static class Interop
    {
        public class Owner : System.Windows.Forms.IWin32Window
        {
            readonly IntPtr h;
            public Owner(IntPtr handle) { h = handle; }
            public IntPtr Handle { get { return h; } }
        }

        public static ImageSource Icon()
        {
            using (System.Drawing.Icon i = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
            {
                System.Windows.Media.Imaging.BitmapSource s = Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                s.Freeze();
                return s;
            }
        }
    }
}
