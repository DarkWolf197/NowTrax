using System;

namespace NowTrax
{
    /// <summary>Il banner da mostrare, dove e per quanto.</summary>
    public sealed class Placement
    {
        public OverlayWindow Window;
        public Corner Corner;
        public double X, Y, Seconds;
        /// <summary>Quanto si allontana dal punto scelto, verso destra e verso il basso.</summary>
        public double OffsetX, OffsetY;

        public static Placement For(Track track, Settings s, double screenHeight)
        {
            if (s.Shuffle) s = s.With(s.Chosen(StyleCatalog.Surprise()));
            var place = Where(s, screenHeight);
            place.Window = StyleCatalog.Get(s.Style).Create(track, s, screenHeight);
            return place;
        }

        /// <summary>Solo il punto, per spostare un banner già aperto.</summary>
        public static Placement Where(Settings s, double screenHeight)
        {
            var style = StyleCatalog.Get(s.Style);
            var zoom = StyleCatalog.Zoom(s, screenHeight);
            // Una distanza grande vale solo per il punto del gioco: negli altri angoli il banner deve stare vicino al bordo.
            var y = s.BannerCorner == style.Home ? style.Y : Math.Min(style.Y, 60);
            return new Placement
            {
                Corner = s.BannerCorner, X = style.X * zoom, Y = y * zoom, Seconds = s.Seconds,
                OffsetX = s.OffsetX * screenHeight / 900, OffsetY = s.OffsetY * screenHeight / 900
            };
        }
    }
}
