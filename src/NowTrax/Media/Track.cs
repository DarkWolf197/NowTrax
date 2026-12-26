using System;
using System.Windows.Media.Imaging;

namespace NowTrax
{
    public sealed class Track
    {
        public string Key;
        public string Title;
        public string Artist;
        public string Album;
        public string App;
        public BitmapSource Cover;
        public bool WasPaused;
        /// <summary>Punto del brano quando è stato letto. Length è zero se il lettore non lo dice.</summary>
        public TimeSpan Position, Length;
        public DateTime ReadAt = DateTime.UtcNow;
    }
}
