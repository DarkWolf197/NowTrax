using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NowTrax
{
    /// <summary>Brano finto per il pulsante "Prova" quando non sta suonando nulla.</summary>
    public static class Demo
    {
        public static Track Track() => new Track
        {
            Key = "demo", Title = T.Of("demo.title"), Artist = T.Of("demo.artist"), Album = T.Of("demo.album"), App = "Spotify", Position = TimeSpan.FromSeconds(42), Length = TimeSpan.FromSeconds(205), Cover = Cover()
        };

        public static BitmapSource Cover()
        {
            var v = new DrawingVisual();
            using (var d = v.RenderOpen())
            {
                d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xFF, 0x7A, 0x18), Color.FromRgb(0x5B, 0x1A, 0x8C), 60), null, new Rect(0, 0, 200, 200));
                for (int r = 90; r > 0; r -= 18)
                    d.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 3), new Point(130, 120), r, r);
            }
            var bmp = new RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            bmp.Freeze();
            return bmp;
        }
    }
}
