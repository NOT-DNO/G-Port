using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GVault
{
    /// <summary>
    /// The place of a game's video in a theme that has a background of its own (Sky and Horizon). The players themselves belong to the
    /// Backdrop, which starts, loops and stops them; here they only get the shape of the picture they play over.
    /// </summary>
    class Reel
    {
        readonly Canvas place;
        readonly UIElement stills; // the pictures under it: they rest while the video covers them
        Grid film;
        string shape;
        bool shows, covered;
        Action again;

        /// <summary>The video has a place on this page.</summary>
        public bool Shows { get { return shows; } }

        public Reel(Canvas place, UIElement stills) { this.place = place; this.stills = stills; }

        /// <summary>From here on the video plays in this theme.</summary>
        public void Take(Grid g)
        {
            film = g;
            Panel.SetZIndex(g, 5);
            place.Children.Add(g);
            shape = null;
            shows = covered = false;
            if (again != null) again();
        }

        /// <summary>The video covers the pictures now, or is about to go.</summary>
        public void Covered(bool on)
        {
            if (on == covered) return;
            covered = on;
            if (stills != null) Ui.To(stills, UIElement.OpacityProperty, on ? 0 : 1, on ? 500 : 1);
        }

        public bool Over { get { return covered; } }

        /// <param name="name">Another name means another place: a running video fades out, moves there and comes back.</param>
        /// <param name="where">Left, top, width and height.</param>
        /// <param name="mask">What fades its edges, given to it at once or a little later; or null.</param>
        public void Lay(string name, bool here, Rect where, Action<Action<Brush>> mask)
        {
            again = () => Lay(name, here, where, mask);
            if (name == shape || film == null) return;
            bool first = shape == null, was = shows;
            shape = name;
            shows = here;
            Action put = () =>
            {
                if (shape != name) return;
                Action seen = () => Ui.To(film, UIElement.OpacityProperty, here ? 1 : 0, first ? 1 : 420);
                if (here)
                {
                    film.Width = where.Width;
                    film.Height = where.Height;
                    Canvas.SetLeft(film, where.X);
                    Canvas.SetTop(film, where.Y);
                    if (mask != null)
                    {
                        bool now = false, waited = false;
                        mask(b => { if (shape != name) return; now = true; film.OpacityMask = b; if (waited) seen(); });
                        if (!now) { waited = true; Ui.To(film, UIElement.OpacityProperty, 0, 1); return; } // never without its shape
                    }
                    else film.OpacityMask = null;
                }
                seen();
            };
            if (first || !was) { put(); return; }
            Ui.To(film, UIElement.OpacityProperty, 0, 150, 0, put);
            if (!covered) return;
            // The next page's picture is seen first, and then the video over it.
            Covered(false);
            Ui.After(1100, () => { if (shape == name && here && !covered && StillOn != null && StillOn()) Covered(true); });
        }

        /// <summary>The video is running and whole.</summary>
        public Func<bool> StillOn;
    }
}