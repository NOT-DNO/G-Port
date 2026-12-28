using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace GVault
{
    public enum Sfx
    {
        Move, Select, Back, Open, Error, Launch, Boot, Tab,
        /// <summary>These belong to the starter: switched off, the next and the last page, the setup is finished, the logo comes in.</summary>
        Off, Page, Return, Done, Logo
    }

    /// <summary>
    /// The launcher's sound. The menu music is a song for each theme (see ThemeSongs); effects, and the music of the welcome screen, are generated
    /// from code; songs are read from their files. All of it is mixed here and streamed to Windows, music and
    /// effects apart: music is handed over far ahead, so nothing the window does can interrupt it, and
    /// effects at the last moment, so they are heard at once.
    /// </summary>
    public class AudioEngine : IDisposable
    {
        const int Rate = 44100;
        const int Frames = 640;
        const int MusicBuffers = 20, EffectBuffers = 5; // 290 ms and 73 ms
        const float EffectsLevel = 0.5f;
        /// <summary>What is mixed now is heard so many seconds later.</summary>
        const double Late = MusicBuffers * Frames / (double)Rate;

        /// <summary>What a volume from 0 to 10 means for the sound itself. The same for music, songs and effects, so equal numbers fit together.</summary>
        public static float Curve(int volume) { return volume <= 0 ? 0 : (float)Math.Pow(Math.Min(10, volume) / 10.0, 1.7); }

        class Voice { public float[] Data; public int Pos; public float Gain, Fall; }

        readonly object gate = new object();
        readonly List<Voice> voices = new List<Voice>();
        readonly Dictionary<Sfx, float[]> effects = new Dictionary<Sfx, float[]>();
        volatile bool stop;

        // The welcome screen and the setup have sounds and music of their own, made when they are first needed
        readonly Dictionary<Sfx, float[]> own = new Dictionary<Sfx, float[]>();
        readonly float[][] levels = new float[11][];
        short[] themed, calm;
        bool starter, making;
        Sfx? late;
        DateTime lateSince;
        /// <summary>For tests.</summary>
        public bool Starter { get { return starter; } }
        public bool StarterReady { get { lock (gate) return music != null && music == calm && own.Count > 0; } }
        Thread thread, quick;

        /// <summary>Music that fades out. Several, when themes change quickly: none is ever cut off.</summary>
        class Old { public short[] Data; public int Pos; public float Gain, Fall; }
        readonly List<Old> olds = new List<Old>();
        short[] music;
        int musicPos;
        float musicGain;
        ThemeSongs list; // null: its songs are not there, and the menu music is generated
        float listGain;
        readonly float[] air = new float[Frames * 2];
        Theme themeNow;
        string lookNow;
        static readonly float MenuLevel = (float)Math.Pow(10, (Loudness.Menu - Synth.Loud) / 20);
        float musicTarget, musicRise = 0.00001f;
        bool gentle; // the menu music gives way slowly to a song
        string menuFile; double menuAt; // where the user's own menu track was left
        int themeRequest;

        Song player, spare, leaving; // the one that plays; one that waits to begin the same song again; the one before it, fading out
        readonly List<Song> songs = new List<Song>(); // all that can be heard; only inside "gate"
        double leavingGain;
        int turns, aligned;
        DateTime alignAt;
        readonly DispatcherTimer fader;
        string playing, wanted;
        double playerGain;
        int musicVolume, effectsVolume, gameVolume;
        bool quiet, hush, wantedIsGame, playingIsGame;
        /// <summary>For tests: what is playing and how far in.</summary>
        public string PlayingFile { get { return playing; } }
        public double PlayingSeconds { get { return playing == null || player == null ? 0 : Math.Max(0, player.Position - Late); } }
        /// <summary>Where the song should be by now, while the picture it belongs to is on the screen; less than 0 when it is not.</summary>
        Func<double> wantedAt, playingAt;
        public double PlayingGain { get { return playerGain; } }
        /// <summary>A game's song is playing, or about to.</summary>
        public bool Singing { get { return wanted != null && wantedIsGame; } }
        /// <summary>Between two games' songs.</summary>
        /// <summary>For tests: how loud the music is, of both kinds together.</summary>
        public double Heard { get { return (music == null ? 0 : musicGain) + (list == null ? 0 : listGain) + (playing == null ? 0 : playerGain); } }
        /// <summary>No music of any kind.</summary>
        public bool Silent { get { return hush && playing == null; } }
        /// <summary>Songs are left out.</summary>
        public volatile bool Muted;
        /// <summary>In every test, and with GPORT_SILENT set: all goes on as usual, but the speakers get silence.</summary>
        public static readonly bool NoSound = Environment.GetEnvironmentVariable("GPORT_SILENT") != null || Array.IndexOf(Environment.GetCommandLineArgs(), "--selftest") >= 0;
        /// <summary>Buffers the sound device has accepted; the self-test uses it to prove output works.</summary>
        public long Delivered;
        /// <summary>For tests: how often the device ran dry, which is heard as a snap, and what would be heard if it were not silent.</summary>
        public int Dry;
        public Action<short[]> Ear;

        public AudioEngine()
        {
            list = new ThemeSongs();
            if (list.Dead) list = null;
            ThreadPool.QueueUserWorkItem(delegate { MakeEffects(); }); // beside the window, which need not wait for them
            fader = new DispatcherTimer();
            fader.Interval = TimeSpan.FromMilliseconds(40);
            fader.Tick += delegate { FadePlayer(); };
            fader.Start();
            thread = new Thread(() => Stream(true)) { IsBackground = true, Priority = ThreadPriority.Highest };
            quick = new Thread(() => Stream(false)) { IsBackground = true, Priority = ThreadPriority.Highest };
            thread.Start();
            quick.Start();
        }

        Song Begin(string path, double at, bool paused)
        {
            Song s = new Song(path, at, paused);
            lock (gate) songs.Add(s);
            return s;
        }

        /// <summary>The picture of this trailer begins again in a few seconds. Its sound waits at that place a second time.</summary>
        public void Prepare(double at)
        {
            DropSpare();
            if (playing == null || playingAt == null || at < 0 || playing != wanted) return;
            spare = Begin(playing, at + Late, true);
        }

        /// <summary>The picture has begun again: so does its sound, one fading into the other.</summary>
        public void Turn()
        {
            if (playing == null || playingAt == null || playingAt() < 0) { DropSpare(); return; }
            if (spare == null || !spare.Ready) return;
            if (leaving != null) leaving.Close();
            leaving = player;
            leavingGain = playerGain;
            player = spare;
            spare = null;
            playerGain = 0;
            turns = player.Turns;
            player.Volume = 0;
            player.Paused = false;
        }

        void DropSpare() { if (spare != null) spare.Close(); spare = null; }

        public void Dispose()
        {
            stop = true;
            fader.Stop();
            lock (gate)
            {
                foreach (Song s in songs) { s.Paused = true; s.Close(); }
                if (list != null) list.Close();
            }
            thread.Join(500);
            quick.Join(500);
        }

        public void SetVolumes(int musicLevel, int gameLevel, int effectsLevel)
        {
            gameVolume = gameLevel;
            musicVolume = musicLevel;
            effectsVolume = effectsLevel;
            UpdateTargets();
        }

        /// <summary>Silences music while a game is running.</summary>
        public void SetQuiet(bool on)
        {
            quiet = on;
            UpdateTargets();
        }

        volatile bool aside;
        /// <summary>Another program is in front: no effect is heard, and one that is heard now fades.</summary>
        public bool Aside
        {
            get { return aside; }
            set
            {
                aside = value;
                if (value) lock (gate) foreach (Voice v in voices) if (v.Fall == 0) v.Fall = v.Gain / (0.12f * Rate);
            }
        }

        /// <summary>For tests.</summary>
        internal ThemeSongs List { get { return list; } }
        /// <summary>For tests: how loud the menu's songs have been at most.</summary>
        internal float ListPeak;

        /// <summary>The sound of a trailer goes to where its picture is, twice, while it is still faint.</summary>
        void Align()
        {
            if (playingAt == null || aligned > 1 || !player.Ready || DateTime.UtcNow < alignAt) return;
            aligned++;
            alignAt = DateTime.UtcNow.AddMilliseconds(420);
            double at = playingAt(), off = at - PlayingSeconds;
            if (at >= 0 && Math.Abs(off) > 0.03 && Math.Abs(off) < 20) player.Move(off);
        }

        /// <summary>Plays a music file, or returns to the generated menu music when path is null.</summary>
        public void PlayFile(string path, bool isGame, Func<double> at = null)
        {
            wantedAt = at;
            hush = false;
            wantedIsGame = isGame;
            wanted = path != null && File.Exists(path) ? path : null;
            UpdateTargets();
        }

        /// <summary>Fades out while the next game's track is on its way, so the menu music does not flicker in between.</summary>
        public void Hush() { hush = true; wanted = null; UpdateTargets(); }

        public void Play(Sfx s)
        {
            if (effectsVolume == 0 || aside) return;
            lock (gate)
            {
                if (starter && making && s == Sfx.Logo && !own.ContainsKey(s)) { late = s; lateSince = DateTime.UtcNow; return; }
                Add(Of(s), 0);
            }
        }

        /// <summary>Only inside "gate". One that is not there yet is made on the spot.</summary>
        float[] Of(Sfx s)
        {
            float[] d;
            if (starter && own.TryGetValue(s, out d)) return d;
            if (!starter && worn != null && worn.TryGetValue(s, out d)) return d;
            return Usual(s);
        }

        /// <summary>For tests.</summary>
        internal float[] Effect(Sfx s) { lock (gate) return Of(s); }

        // A theme can have effects of its own. The others stay the usual ones.
        Dictionary<Sfx, float[]> worn;
        string wornBy;
        // And some for moments that are silent otherwise, by name: Welcome, Favourite, Section, Letter.
        volatile Dictionary<string, float[]> extra;

        void Wear(string look)
        {
            look = StudioThemes.Is(look) ? look : null;
            if (wornBy == look) return;
            wornBy = look;
            Dictionary<Sfx, float[]> set = new Dictionary<Sfx, float[]>();
            Dictionary<string, float[]> more = new Dictionary<string, float[]>();
            if (look != null)
                try { foreach (KeyValuePair<string, byte[]> s in StudioThemes.Sounds()) { Sfx known; if (Enum.TryParse(s.Key, out known)) set[known] = Wave(s.Value); else more[s.Key] = Wave(s.Value); } }
                catch (Exception e) { set.Clear(); more.Clear(); Log.Error("Reading the sounds of " + look, e); }
            lock (gate) { worn = set.Count == 0 ? null : set; extra = more.Count == 0 ? null : more; }
        }

        /// <summary>For tests.</summary>
        internal float[] Extra(string name) { float[] d; return extra != null && extra.TryGetValue(name, out d) ? d : null; }

        /// <summary>For tests: this effect is in the air.</summary>
        internal bool InAir(string name) { Sfx s; lock (gate) { float[] d = Enum.TryParse(name, out s) ? Of(s) : Extra(name); return d != null && voices.Any(v => v.Data == d); } }

        bool PlayExtra(string name)
        {
            float[] d = Extra(name);
            if (d == null) return false;
            if (effectsVolume > 0 && !aside) lock (gate) Add(d, 0);
            return true;
        }

        /// <summary>A sound only some themes have. False: this one has none of this name.</summary>
        public bool Also(string name) { return !starter && PlayExtra(name); }

        /// <summary>A switch that goes off, and something that is done, have a sound in these themes too.</summary>
        public bool Own(Sfx s) { if (starter || extra == null) return false; Play(s); return true; }

        /// <summary>G-Port opens. False: the logo has its usual sound.</summary>
        public bool Arrive() { return PlayExtra("Welcome"); }

        /// <summary>From the welcome screen into the launcher.</summary>
        public void Enter()
        {
            float[] d;
            if (extra == null || worn == null || !worn.TryGetValue(Sfx.Open, out d)) { Play(Sfx.Open); return; }
            if (effectsVolume > 0 && !aside) lock (gate) Add(d, 0);
        }

        /// <summary>A wave file: 16 bit, stereo, 44100 a second.</summary>
        internal static float[] Wave(byte[] b)
        {
            if (b.Length < 44 || BitConverter.ToInt16(b, 20) != 1 || BitConverter.ToInt16(b, 22) != 2 || BitConverter.ToInt32(b, 24) != Rate || BitConverter.ToInt16(b, 34) != 16) throw new InvalidDataException("Not such a wave file");
            int at = 12;
            while (at + 8 < b.Length && System.Text.Encoding.ASCII.GetString(b, at, 4) != "data") at += 8 + BitConverter.ToInt32(b, at + 4);
            if (at + 8 >= b.Length) throw new InvalidDataException("Nothing in it");
            float[] d = new float[Math.Min(BitConverter.ToInt32(b, at + 4), b.Length - at - 8) / 4 * 2];
            for (int i = 0; i < d.Length; i++) d[i] = BitConverter.ToInt16(b, at + 8 + i * 2) / 32768f;
            return d;
        }

        float[] Usual(Sfx s)
        {
            float[] d;
            return effects.TryGetValue(s, out d) ? d : effects[s] = Synth.Effect(s);
        }

        void MakeEffects()
        {
            try
            {
                foreach (Sfx s in Enum.GetValues(typeof(Sfx)))
                {
                    lock (gate) if (effects.ContainsKey(s)) continue;
                    float[] d = Synth.Effect(s);
                    lock (gate) if (!effects.ContainsKey(s)) effects[s] = d;
                }
            }
            catch (Exception e) { Log.Error("Making the sounds", e); } // each is made when it is needed
        }

        /// <summary>The same sound again fades the one before it, and is a little softer when it follows quickly: held keys must not hammer.</summary>
        void Add(float[] data, int from)
        {
            float gain = Curve(effectsVolume) * EffectsLevel;
            foreach (Voice v in voices)
            {
                if (v.Data != data || v.Fall > 0) continue;
                if (v.Pos < 0.03 * Rate * 2) return;
                if (v.Pos < 0.2 * Rate * 2) gain *= 0.7f;
                v.Fall = v.Gain / (0.03f * Rate);
            }
            if (extra != null && !starter && data.Length >= Rate * 2) foreach (Voice v in voices) if (v.Fall == 0 && v.Data != data && v.Data.Length >= Rate * 2) v.Fall = v.Gain / (0.3f * Rate); // its long sounds make room for each other
            if (voices.Count > 8) { Voice first = voices.FirstOrDefault(v => v.Fall == 0); if (first != null) first.Fall = first.Gain / (0.03f * Rate); }
            if (from < data.Length) voices.Add(new Voice { Data = data, Pos = from, Gain = gain });
        }

        /// <summary>The note for a volume, 0 to 10. Only the setup has it.</summary>
        public void Level(int level)
        {
            if (effectsVolume == 0) return;
            lock (gate) Add(levels[level] ?? Of(Sfx.Move), 0);
        }

        /// <summary>The logo has left before its sound was over.</summary>
        public void FadeLogo()
        {
            lock (gate)
            {
                late = null;
                float[] d;
                if (own.TryGetValue(Sfx.Logo, out d)) foreach (Voice v in voices) if (v.Data == d) v.Fall = v.Gain / (0.9f * Rate);
                d = Extra("Welcome");
                if (d != null) foreach (Voice v in voices) if (v.Data == d) v.Fall = v.Gain / (0.9f * Rate);
            }
        }

        /// <summary>The welcome screen or the setup is shown, or no longer.</summary>
        public void SetStarter(bool on)
        {
            lock (gate)
            {
                if (starter == on) return;
                starter = on;
                UpdateTargets();
                if (!on) { late = null; Swap(themed); calm = null; return; }
                Swap(calm);
                if (making) return;
                making = true;
            }
            ThreadPool.QueueUserWorkItem(delegate { MakeStarter(); });
        }

        void MakeStarter()
        {
            try
            {
                foreach (Sfx s in new[] { Sfx.Logo, Sfx.Open, Sfx.Move, Sfx.Select, Sfx.Back, Sfx.Off, Sfx.Page, Sfx.Return, Sfx.Done, Sfx.Launch })
                {
                    lock (gate) if (own.ContainsKey(s)) continue;
                    float[] d = Synth.StarterEffect(s);
                    lock (gate)
                    {
                        own[s] = d;
                        if (late != s) continue;
                        late = null; // asked for while it was made: from where it would be by now
                        Add(d, (int)((DateTime.UtcNow - lateSince).TotalSeconds * Rate) * 2);
                    }
                }
                for (int i = 0; i < levels.Length; i++) if (levels[i] == null) levels[i] = Synth.StarterLevel(i);
                short[] m = Synth.StarterMusic();
                lock (gate) { making = false; if (starter) { calm = m; Swap(m); } }
            }
            catch (Exception e) { lock (gate) making = false; Log.Error("Making the sounds of the setup", e); }
        }

        /// <summary>Other generated music; the one before fades out under it. One that is still fading out comes back from where it is.</summary>
        void Swap(short[] m)
        {
            if (m == music) return;
            if (music != null && musicGain > 0) olds.Add(new Old { Data = music, Pos = musicPos, Gain = musicGain, Fall = Math.Max(0.000001f, musicGain / (1.6f * Rate)) });
            Old back = olds.FirstOrDefault(x => x.Data == m && m != null);
            if (back != null) olds.Remove(back);
            music = m;
            musicPos = back == null ? 0 : back.Pos;
            musicGain = back == null ? 0 : back.Gain;
        }

        /// <summary>One chord at a music volume, instead of the one before it.</summary>
        public void Sample(int level)
        {
            lock (gate)
            {
                float[] chord = starter ? Of(Sfx.Launch) : Usual(Sfx.Launch); // the same in every theme, to compare
                foreach (Voice v in voices) if (v.Data == chord && v.Fall == 0) v.Fall = v.Gain / (0.04f * Rate);
                if (level > 0) voices.Add(new Voice { Data = chord, Gain = Curve(level) });
            }
        }

        string themeAsked;
        Timer rest;

        /// <summary>The music of this theme. Asked for again, as many settings do, it simply goes on.</summary>
        /// <param name="t">For the generated music.</param>
        public void SetTheme(Theme t, string look)
        {
            themeNow = t;
            lookNow = look;
            Wear(look);
            if (list != null) { list.Use(look); return; }
            if (themeAsked == t.Name) return;
            themeAsked = t.Name;
            int request = Interlocked.Increment(ref themeRequest);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    short[] m = Synth.Ambient(t);
                    if (request != themeRequest) return;
                    if (rest != null) rest.Dispose();
                    rest = new Timer(delegate { Synth.Rest(); }, null, 20000, Timeout.Infinite);
                    lock (gate) { themed = m; if (!starter) Swap(m); }
                }
                catch (Exception e) { if (request == themeRequest) themeAsked = null; Log.Error("Generating music", e); }
            });
        }

        void UpdateTargets()
        {
            float full = Curve(musicVolume);
            musicRise = Math.Max(0.00001f, full / 26000);
            double song = Curve(gameVolume);
            bool started = wanted != null && wanted == playing && playerGain >= song / 2;
            bool own = wanted != null && !wantedIsGame; // the user's own menu track; the starter has its own music all the same
            if (quiet || hush || (own && !starter)) { gentle = false; musicTarget = 0; }
            else if (wanted == null || own) { gentle = false; musicTarget = full; }
            else if (musicTarget > 0) { gentle = started; musicTarget = started ? 0 : full; } // it goes on until the song can be heard
        }

        DateTime placedBy;
        /// <summary>After a pause the sound of a trailer first goes to where its picture is, unheard: moved while it is loud, it would stumble.</summary>
        bool Placing { get { return playerGain <= 0.001 && aligned < 2 && playingAt != null && DateTime.UtcNow < placedBy && playingAt() >= 0; } }

        void FadePlayer()
        {
            if (player != null && player.Failed)
            {
                Log.Error("Playing " + playing, player.Why);
                player.Close();
                player = null;
                playing = wanted = null;
                playerGain = 0;
                UpdateTargets();
            }
            if (list != null && list.Dead)
            {
                lock (gate) { list = null; listGain = 0; }
                if (themeNow != null) SetTheme(themeNow, lookNow);
            }
            if (spare != null && spare.Failed) DropSpare();
            if (player != null && player.Turns != turns) { turns = player.Turns; playingAt = null; } // from its beginning again, whatever the picture does
            if (player != null) Align();
            double v = Curve(playingIsGame ? gameVolume : musicVolume);
            double target = !quiet && !(starter && !playingIsGame) && wanted != null && wanted == playing && player != null && (player.Ready || playerGain > 0) && !Placing ? v : 0;
            double step = Math.Max(0.004, v / 22);
            playerGain += Math.Max(-step * 1.5, Math.Min(step, target - playerGain));
            if (player != null)
            {
                bool wait = quiet && playerGain <= 0.001; // while a game runs it is not even read
                if (player.Paused && !wait) { aligned = 0; placedBy = DateTime.UtcNow.AddMilliseconds(1100); }
                player.Paused = wait;
                player.Volume = Muted ? 0 : (float)Math.Max(0, Math.Min(1, playerGain));
            }
            if (leaving != null)
            {
                leavingGain -= Math.Max(step, leavingGain * 0.08);
                if (leavingGain > 0.001) leaving.Volume = (float)Math.Min(1, leavingGain);
                else { leaving.Close(); leaving = null; }
            }
            if (wanted != null && musicTarget > 0) UpdateTargets();
            if (playerGain > 0.001 || wanted == playing || (starter && wanted != null && !wantedIsGame)) return;
            if (playing != null && !playingIsGame) { menuFile = playing; menuAt = PlayingSeconds; }
            DropSpare();
            if (player != null) player.Close();
            player = null;
            playing = wanted;
            playingIsGame = wantedIsGame;
            playingAt = wantedAt;
            if (playing == null) return;
            turns = aligned = 0;
            alignAt = DateTime.MinValue;
            double from = playingAt != null ? playingAt() + Late + 0.06 : !playingIsGame && playing == menuFile ? menuAt : 0;
            player = Begin(playing, from, false);
        }

        // ---- Output ----

        readonly float[] sum = new float[Frames * 2];
        uint noise = 1;

        void MixMusic(short[] o)
        {
            Array.Clear(sum, 0, sum.Length);
            bool any = false;
            lock (gate)
            {
                if (musicGain <= 0 && musicTarget <= 0) { if (music != null) musicPos = (musicPos + Frames * 2) % music.Length; } // as during a game: it only keeps its place
                else if (music != null)
                {
                    any = true;
                    for (int i = 0; i < Frames * 2; i += 2)
                    {
                        musicGain += Math.Max(gentle ? -musicRise : -0.00004f, Math.Min(musicRise, musicTarget - musicGain));
                        sum[i] += music[musicPos] * musicGain * MenuLevel;
                        sum[i + 1] += music[musicPos + 1] * musicGain * MenuLevel;
                        musicPos += 2;
                        if (musicPos >= music.Length) musicPos = 0;
                    }
                }
                if (list != null)
                {
                    float want = starter ? 0 : musicTarget;
                    if (listGain <= 0 && want <= 0)
                    {
                        list.Rest();
                    }
                    else
                    {
                        any = true;
                        Array.Clear(air, 0, air.Length);
                        list.Mix(air, Frames);
                        for (int i = 0; i < Frames * 2; i += 2)
                        {
                            listGain += Math.Max(gentle ? -musicRise : -0.00004f, Math.Min(musicRise, want - listGain));
                            sum[i] += air[i] * listGain * MenuLevel;
                            sum[i + 1] += air[i + 1] * listGain * MenuLevel;
                        }
                        ListPeak = Math.Max(ListPeak, listGain);
                    }
                }
                for (int n = olds.Count - 1; n >= 0; n--)
                {
                    Old x = olds[n];
                    any = true;
                    for (int i = 0; i < Frames * 2 && x.Gain > 0; i += 2)
                    {
                        x.Gain -= x.Fall;
                        float g = Math.Max(0, x.Gain) * MenuLevel;
                        sum[i] += x.Data[x.Pos] * g;
                        sum[i + 1] += x.Data[x.Pos + 1] * g;
                        x.Pos += 2;
                        if (x.Pos >= x.Data.Length) x.Pos = 0;
                    }
                    if (x.Gain <= 0) olds.RemoveAt(n);
                }
                for (int n = songs.Count - 1; n >= 0; n--)
                {
                    Song s = songs[n];
                    if (s.Over) { songs.RemoveAt(n); continue; }
                    if (s.Paused) continue;
                    any = true;
                    s.Mix(sum, Frames);
                }
            }
            Out(o, any);
        }

        readonly float[] few = new float[Frames * 2];

        void MixEffects(short[] o)
        {
            bool any;
            lock (gate)
            {
                any = voices.Count > 0;
                if (any) Array.Clear(few, 0, few.Length);
                for (int v = voices.Count - 1; v >= 0; v--)
                {
                    Voice x = voices[v];
                    int i = 0;
                    for (; i < Frames * 2 && x.Pos + 1 < x.Data.Length && x.Gain > 0; i += 2)
                    {
                        few[i] += x.Data[x.Pos++] * x.Gain * 32767;
                        few[i + 1] += x.Data[x.Pos++] * x.Gain * 32767;
                        x.Gain -= x.Fall;
                    }
                    if (i < Frames * 2) voices.RemoveAt(v);
                }
            }
            if (!any) { Array.Clear(o, 0, o.Length); return; }
            for (int i = 0; i < o.Length; i++) o[i] = (short)Round(few[i]);
        }

        /// <summary>To whole numbers, with a breath of noise: without it very quiet music sounds rough.</summary>
        void Out(short[] o, bool any)
        {
            if (!any) { Array.Clear(o, 0, o.Length); return; }
            for (int i = 0; i < o.Length; i++)
            {
                noise = noise * 1664525 + 1013904223;
                float a = (noise >> 16) / 65536f;
                noise = noise * 1664525 + 1013904223;
                o[i] = (short)Math.Floor(Round(sum[i]) + a - (noise >> 16) / 65536f + 0.5f);
            }
        }

        /// <summary>Peaks are rounded off, not cut.</summary>
        static float Round(float x)
        {
            const float From = 22000, Rest = 32000 - From;
            float a = Math.Abs(x);
            if (a <= From) return x;
            a = From + Rest * (float)Math.Tanh((a - From) / Rest);
            return x < 0 ? -a : a;
        }

        void Stream(bool isMusic)
        {
            while (!stop)
            {
                try { StreamToDevice(isMusic); }
                catch (Exception e) { Log.Error("Audio output", e); }
                for (int i = 0; i < 30 && !stop; i++) Thread.Sleep(100); // no device, or it was unplugged: try again
            }
        }

        void StreamToDevice(bool isMusic)
        {
            int Buffers = isMusic ? MusicBuffers : EffectBuffers;
            long written = 0;
            WaveFormat f = new WaveFormat { Tag = 1, Channels = 2, Rate = Rate, Bytes = Rate * 4, Align = 4, Bits = 16, Extra = 0 };
            IntPtr dev;
            using (AutoResetEvent ready = new AutoResetEvent(false))
            {
                if (waveOutOpen(out dev, uint.MaxValue, ref f, ready.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000) != 0) return;
                int size = Marshal.SizeOf(typeof(WaveHeader)), flagsAt = (int)Marshal.OffsetOf(typeof(WaveHeader), "Flags");
                IntPtr[] headers = new IntPtr[Buffers], data = new IntPtr[Buffers];
                short[] mix = new short[Frames * 2];
                for (int i = 0; i < Buffers; i++)
                {
                    data[i] = Marshal.AllocHGlobal(Frames * 4);
                    headers[i] = Marshal.AllocHGlobal(size);
                    Marshal.StructureToPtr(new WaveHeader { Data = data[i], Length = Frames * 4 }, headers[i], false);
                    waveOutPrepareHeader(dev, headers[i], size);
                    Marshal.WriteInt32(headers[i], flagsAt, Marshal.ReadInt32(headers[i], flagsAt) | 1);
                }
                try
                {
                    int silentWaits = 0;
                    while (!stop)
                    {
                        bool wrote = false;
                        int free = 0;
                        for (int i = 0; i < Buffers; i++) if ((Marshal.ReadInt32(headers[i], flagsAt) & 1) != 0) free++;
                        if (isMusic && free == Buffers && written > Buffers) Dry++;
                        for (int i = 0; i < Buffers; i++)
                        {
                            if ((Marshal.ReadInt32(headers[i], flagsAt) & 1) == 0) continue; // still playing
                            if (isMusic) MixMusic(mix); else MixEffects(mix);
                            if (isMusic && Ear != null) Ear(mix);
                            if (NoSound) Array.Clear(mix, 0, mix.Length);
                            Marshal.Copy(mix, 0, data[i], mix.Length);
                            if (waveOutWrite(dev, headers[i], size) != 0) return;
                            wrote = true;
                            written++;
                            if (isMusic) Delivered++;
                        }
                        silentWaits = wrote ? 0 : silentWaits + 1;
                        if (silentWaits > 30) return; // the device stopped consuming
                        ready.WaitOne(100);
                    }
                }
                finally
                {
                    waveOutReset(dev);
                    for (int i = 0; i < Buffers; i++)
                    {
                        waveOutUnprepareHeader(dev, headers[i], size);
                        Marshal.FreeHGlobal(headers[i]);
                        Marshal.FreeHGlobal(data[i]);
                    }
                    waveOutClose(dev);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        struct WaveFormat { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, Extra; }

        [StructLayout(LayoutKind.Sequential)]
        struct WaveHeader { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }

        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, uint id, ref WaveFormat f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);
    }

    /// <summary>Composes the menu music and effects.</summary>
    public static partial class Synth
    {
        const int Rate = 44100;
        /// <summary>All menu music is made this loud, in LUFS.</summary>
        public const double Loud = -20;
        static readonly float[] Sine = MakeSine();

        static float[] MakeSine()
        {
            float[] t = new float[4096];
            for (int i = 0; i < t.Length; i++) t[i] = (float)Math.Sin(i * 2 * Math.PI / t.Length);
            return t;
        }

        static double Hz(double midi) { return 440 * Math.Pow(2, (midi - 69) / 12); }

        /// <summary>
        /// A slow chord cycle on soft pads, a low drone and scattered bells. Every note is written into
        /// a circular buffer, so tails wrap round and the loop has no seam.
        /// </summary>
        public static short[] Ambient(Theme t)
        {
            lock (ready)
            {
                WeakReference kept;
                short[] m = ready.TryGetValue(t.Name, out kept) ? kept.Target as short[] : null;
                if (m == null) ready[t.Name] = new WeakReference(m = Compose(t));
                return m;
            }
        }

        static readonly Dictionary<string, WeakReference> ready = new Dictionary<string, WeakReference>();
        static float[][] work; // large, so it is used again; let go when the music is done
        /// <summary>No more music is needed for now.</summary>
        public static void Rest() { lock (ready) work = null; }

        static short[] Compose(Theme t)
        {
            int[][] chords = t.Chords;
            const double chordTime = 8.0;
            int n = (int)(chords.Length * chordTime * Rate);
            if (work == null || work[0].Length != n) work = new[] { new float[n], new float[n], new float[n], new float[n] };
            float[] l = work[0], r = work[1];
            Array.Clear(l, 0, l.Length);
            Array.Clear(r, 0, r.Length);
            Random rnd = new Random(t.Name.Length * 7919 + t.Root);

            for (int c = 0; c < chords.Length; c++)
            {
                int at = (int)(c * chordTime * Rate);
                Note(l, r, at, chordTime * 1.5, Hz(t.Root - 12 + chords[c][0]), 0.20f, 2.5, 5.0, 0, 0.10f);
                for (int k = 0; k < chords[c].Length; k++)
                {
                    double f = Hz(t.Root + 12 + chords[c][k]);
                    float pan = (float)(k / (double)(chords[c].Length - 1) * 1.4 - 0.7);
                    int late = at + (int)(k * 0.35 * Rate);
                    Note(l, r, late, chordTime * 1.45, f * 1.0017, 0.075f, 3.0, 4.5, pan, 0.25f);
                    Note(l, r, late, chordTime * 1.45, f * 0.9983, 0.075f, 3.4, 4.5, -pan, 0.25f);
                }
                int bells = 2 + rnd.Next(3);
                for (int b = 0; b < bells; b++)
                {
                    double start = c * chordTime + 0.8 + rnd.NextDouble() * (chordTime - 1.2);
                    int tone = chords[c][rnd.Next(chords[c].Length)] + (rnd.Next(3) == 0 ? 36 : 24);
                    Bell(l, r, (int)(start * Rate), Hz(t.Root + tone), 0.035f + (float)rnd.NextDouble() * 0.03f, (float)(rnd.NextDouble() * 1.6 - 0.8));
                }
            }

            Space(l, r, t.Brightness, work[2], work[3]);

            return Even(l, r, n);
        }

        /// <summary>All music at the same loudness, whatever it is made of.</summary>
        internal static short[] Even(float[] l, float[] r, int n)
        {
            Loudness m = new Loudness();
            float peak = 0.0001f;
            for (int i = 0; i < n; i++) { m.Add(l[i], r[i]); peak = Math.Max(peak, Math.Max(Math.Abs(l[i]), Math.Abs(r[i]))); }
            float g = (float)Math.Min(0.9 / peak, Math.Pow(10, (Loud - m.Lufs) / 20)) * 32767;
            short[] o = new short[n * 2];
            for (int i = 0; i < n; i++) { o[i * 2] = (short)(l[i] * g); o[i * 2 + 1] = (short)(r[i] * g); }
            return o;
        }

        static void Note(float[] l, float[] r, int at, double seconds, double hz, float gain, double attack, double release, float pan, float overtone)
        {
            int len = (int)(seconds * Rate), n = l.Length;
            double step = hz * Sine.Length / Rate, p = at % 4096, p2 = 0, wob = 0;
            float gl = gain * (1 - pan) * 0.5f, gr = gain * (1 + pan) * 0.5f;
            for (int i = 0; i < len; i++)
            {
                double time = i / (double)Rate;
                double e = Math.Min(1, time / attack) * Math.Min(1, (seconds - time) / release);
                e = e * e * (3 - 2 * e);
                wob += 0.21 * Sine.Length / Rate;
                float slow = 0.88f + 0.12f * Sine[(int)wob & 4095];
                float s = (Sine[(int)p & 4095] + overtone * Sine[(int)p2 & 4095]) * (float)e * slow;
                p += step;
                p2 += step * 2;
                int j = (at + i) % n;
                l[j] += s * gl;
                r[j] += s * gr;
            }
        }

        static void Bell(float[] l, float[] r, int at, double hz, float gain, float pan)
        {
            int len = (int)(4.0 * Rate), n = l.Length;
            double a = 0, b = 0, step = hz * Sine.Length / Rate;
            float gl = gain * (1 - pan), gr = gain * (1 + pan);
            for (int i = 0; i < len; i++)
            {
                double time = i / (double)Rate;
                float e = (float)(Math.Min(1, time / 0.012) * Math.Exp(-time * 1.7) * Math.Min(1, (4.0 - time) * 4));
                float s = (Sine[(int)a & 4095] + 0.22f * (float)Math.Exp(-time * 5) * Sine[(int)b & 4095]) * e;
                a += step;
                b += step * 2.76;
                int j = (at + i) % n;
                l[j] += s * gl;
                r[j] += s * gr;
            }
        }

        /// <summary>Cross-fed echoes plus a gentle low-pass. Two passes let the tail reach the loop's start.</summary>
        static void Space(float[] l, float[] r, float brightness, float[] wl, float[] wr)
        {
            int n = l.Length;
            int[] taps = { 4663, 7951, 12143, 17203 };
            Array.Clear(wl, 0, wl.Length);
            Array.Clear(wr, 0, wr.Length);
            float sl = 0, sr = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float el = 0, er = 0;
                    for (int k = 0; k < taps.Length; k++)
                    {
                        int j = i - taps[k];
                        if (j < 0) j += n;
                        if ((k & 1) == 0) { el += wr[j]; er += wl[j]; } else { el += wl[j]; er += wr[j]; }
                    }
                    sl += (l[i] + el * 0.19f - sl) * brightness;
                    sr += (r[i] + er * 0.19f - sr) * brightness;
                    wl[i] = sl;
                    wr[i] = sr;
                }
            for (int i = 0; i < n; i++) { l[i] = l[i] * 0.55f + wl[i] * 0.75f; r[i] = r[i] * 0.55f + wr[i] * 0.75f; }
        }

        public static float[] Effect(Sfx s)
        {
            switch (s)
            {
                case Sfx.Move: return Tones(0.13, new[] { 987.8 }, 0, 0.10f, 42, 0.005);
                case Sfx.Tab: return Tones(0.16, new[] { 783.9, 1174.7 }, 0.025, 0.09f, 28, 0.006);
                case Sfx.Off:
                case Sfx.Page:
                case Sfx.Select: return Tones(0.32, new[] { 659.3, 987.8 }, 0.055, 0.12f, 15, 0.007);
                case Sfx.Return:
                case Sfx.Back: return Tones(0.26, new[] { 740.0, 493.9 }, 0.045, 0.11f, 19, 0.007);
                case Sfx.Done:
                case Sfx.Open: return Tones(0.45, new[] { 493.9, 740.0, 987.8 }, 0.04, 0.09f, 10, 0.009);
                case Sfx.Error: return Tones(0.35, new[] { 233.1, 220.0 }, 0.09, 0.14f, 14, 0.009);
                case Sfx.Launch: return Tones(2.4, new[] { 146.8, 220.0, 293.7, 440.0, 587.3, 880.0 }, 0.07, 0.07f, 1.9, 0.06);
                default: return Tones(4.2, new[] { 98.0, 196.0, 293.7, 392.0, 493.9, 740.0, 1174.7 }, 0.17, 0.06f, 1.05, 0.25);
            }
        }

        /// <summary>A round beginning: a straight one is heard as a tick.</summary>
        static double Rise(double x) { return x >= 1 ? 1 : x * x * (3 - 2 * x); }

        static float[] Tones(double seconds, double[] hz, double gap, float gain, double decay, double attack)
        {
            int n = (int)(seconds * Rate);
            float[] o = new float[n * 2];
            for (int k = 0; k < hz.Length; k++)
            {
                float pan = hz.Length < 3 ? 0 : (float)(((k * 2) % hz.Length) / (double)(hz.Length - 1) * 1.2 - 0.6);
                int at = (int)(k * gap * Rate);
                for (int i = at; i < n; i++)
                {
                    double t = (i - at) / (double)Rate;
                    double e = Rise(t / attack) * Math.Exp(-t * decay) * Math.Min(1, (n - i) / (0.02 * Rate));
                    double v = (Math.Sin(2 * Math.PI * hz[k] * t) + 0.1 * Math.Sin(4 * Math.PI * hz[k] * t)) * e * gain;
                    o[i * 2] += (float)(v * (1 - pan));
                    o[i * 2 + 1] += (float)(v * (1 + pan));
                }
            }
            return o;
        }
    }

    public static class MusicFinder
    {
        public static readonly string[] Types = { ".mp3", ".m4a", ".wav", ".wma", ".flac" };

        /// <summary>A track picked by the user, else a file in data\music named after the game.</summary>
        public static string For(Game g)
        {
            if (!string.IsNullOrEmpty(g.CustomMusic) && File.Exists(g.CustomMusic)) return g.CustomMusic;
            try
            {
                string key = Titles.Key(g.Title), file = Titles.Key(g.FileTitle ?? g.Title);
                return Directory.GetFiles(Paths.Music).FirstOrDefault(f =>
                {
                    if (!Types.Contains(Path.GetExtension(f).ToLowerInvariant())) return false;
                    string k = Titles.Key(Path.GetFileNameWithoutExtension(f));
                    return k == key || k == file;
                });
            }
            catch (IOException) { return null; }
        }
    }
}
