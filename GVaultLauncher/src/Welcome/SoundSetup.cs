using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GVault
{
    /// <summary>The first step at the first opening: how loud things are, heard while it is changed. It can be skipped.</summary>
    public class SoundSetup : SetupStep
    {
        class Row { public Band Box; public Wave Line; public TextBlock Icon, Value; public Func<int> Get; public Action<int> Set; public int Before; }

        const double High = 128;
        readonly List<Row> rows = new List<Row>();
        readonly Grid preview = new Grid { Height = 76 };
        int zone, heard; // the rows, then the buttons; and the row last used

        public SoundSetup(Shell s) : base(s, 0, "Sound settings", "Adjust each volume and hear the change.")
        {
            Settings o = s.Settings;
            Add("\uE8D6", "Menu music", () => o.MusicVolume, v => o.MusicVolume = v);
            Add("\uE7FC", "Game music", () => o.GameMusicVolume, v => o.GameMusicVolume = v);
            Add("\uE767", "Effects", () => o.EffectsVolume, v => o.EffectsVolume = v);
            Put(preview, Left + 8, 836);
        }

        void Add(string icon, string name, Func<int> get, Action<int> set)
        {
            int n = rows.Count;
            Row r = new Row { Get = get, Set = set, Before = get(), Box = new Band { Width = Wide, Height = High } };
            r.Icon = Ui.Icon(icon, 46, Starter.Pale);
            Border mute = new Border { Width = 130, Height = High, Background = Ui.Clear, Child = Ui.Unmirrored(r.Icon), Cursor = Cursors.Hand };
            Ui.OnClick(mute, () => { Zone(n); Level(n, get() > 0 ? 0 : Math.Max(1, r.Before)); });
            r.Box.Children.Add(Ui.At(mute, HorizontalAlignment.Left, VerticalAlignment.Center, 24, 0, 0, 0));
            r.Box.Children.Add(Ui.At(Starter.Text(Lang.T(name), 39, Ui.White), HorizontalAlignment.Left, VerticalAlignment.Center, 184, 0, 0, 6));
            r.Line = new Wave(891, n + 1, S.Settings.Motion, v => { Zone(n); Level(n, v); });
            r.Box.Children.Add(Ui.At(r.Line, HorizontalAlignment.Left, VerticalAlignment.Center, 576, 0, 0, 0));
            r.Value = Starter.Text("", 37, Starter.Pale);
            r.Value.Width = 170;
            r.Value.TextAlignment = TextAlignment.Center;
            r.Box.Children.Add(Ui.At(r.Value, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 22, 6));
            r.Box.MouseEnter += delegate { if (Shell.MouseMoved && zone != n) Zone(n); };
            rows.Add(r);
            Put(r.Box, Left, 356 + n * (High + 14));
        }

        void Level(int n, int v)
        {
            v = Math.Max(0, Math.Min(10, v));
            Row r = rows[n];
            if (v == r.Get()) return;
            r.Set(v);
            S.ApplyVolume();
            if (n == 1) S.TryVolume(v); else S.Audio.Level(v);
            r.Line.Sound();
            Paint();
        }

        /// <summary>A short sound, as loud as the selected row says.</summary>
        void Preview()
        {
            rows[heard].Line.Sound();
            if (heard == 2) S.Audio.Play(Sfx.Open); else S.TryVolume(rows[heard].Get());
        }

        void Zone(int z) { zone = z; if (z < rows.Count) heard = z; Paint(); }

        void Paint()
        {
            for (int n = 0; n < rows.Count; n++)
            {
                Row r = rows[n];
                int v = r.Get();
                bool on = n == zone;
                r.Box.On = on;
                r.Icon.Foreground = on ? (Brush)Starter.Accent : Starter.Pale;
                r.Icon.Opacity = v == 0 ? 0.4 : 1;
                r.Value.Text = v == 0 ? Lang.T("Off") : Lang.Number(v * 10 + "%");
                r.Value.Foreground = on ? Ui.White : Starter.Pale;
                r.Line.Show(v, on);
            }
            PaintButtons();
        }

        protected override void Devices()
        {
            preview.Children.Clear();
            preview.Children.Add(Starter.Tip(S, Lang.T("Preview sound"), 50, 33, Preview, Nav.Play));
        }

        protected override bool AtButtons { get { return zone == rows.Count; } }
        protected override void ToButtons() { Zone(rows.Count); }
        protected override void Leave(bool keep)
        {
            if (!keep) foreach (Row r in rows) r.Set(r.Before);
            S.ApplyVolume();
        }

        public override void Refresh() { Paint(); }
        public override void OnWheel(int d) { if (zone < rows.Count) Level(zone, rows[zone].Get() + d); }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Play) { Preview(); return; }
            if (Common(n)) return;
            if (n == Nav.Accept) { S.Audio.Play(Sfx.Select); Zone(zone + 1); return; }
            if (n == Nav.Left || n == Nav.Right) { Level(zone, rows[zone].Get() + (n == Nav.Right ? 1 : -1)); return; }
            if (n != Nav.Up && n != Nav.Down) return;
            int to = Math.Max(0, Math.Min(rows.Count, zone + (n == Nav.Up ? -1 : 1)));
            if (to == zone) return;
            Zone(to);
            S.Audio.Play(Sfx.Move);
        }

        protected override IEnumerable<FrameworkElement> Tips() { return new[] { Tip("Select", Nav.Up, Nav.Down), Tip("Adjust", Nav.Left, Nav.Right) }; }
    }
}
