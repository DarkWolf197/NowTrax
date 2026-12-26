using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NowTrax
{
    /// <summary>Il logo del programma e l'immagine da mostrare nelle notifiche: copertina, immagine dell'utente o logo.</summary>
    public static class Art
    {
        /// <summary>Colore del programma: icona, impostazioni e accento quando la copertina non ne ha uno.</summary>
        public static readonly Color Brand = Color.FromRgb(0xE8, 0x59, 0x0C);

        /// <summary>I pallini della N, in una griglia di 5 per 5.</summary>
        static (int X, int Y)[] Dots => new[] { (0, 0), (0, 1), (0, 2), (0, 3), (0, 4), (1, 1), (2, 2), (3, 3), (4, 0), (4, 1), (4, 2), (4, 3), (4, 4) };

        static string Dot(double x, double y, double r) => FormattableString.Invariant($" M {x - r},{y} a {r},{r} 0 1 1 {2 * r},0 a {r},{r} 0 1 1 {-2 * r},0 Z");

        static Geometry Parse(string data) { var g = Geometry.Parse(data); g.Freeze(); return g; }

        /// <summary>Il logo di NowTrax in un quadrato di 100: una N di pallini, grandi sulla diagonale e più piccoli lontano.</summary>
        public static readonly Geometry Logo = Parse("F1" + string.Concat(Dots.Select(d => Dot(10 + 20 * d.X, 10 + 20 * d.Y, 9.9 - 1.18 * Math.Abs(d.X - d.Y)))));

        /// <summary>Immagine quadrata per gli stili che mostrano la copertina.</summary>
        public static BitmapSource Square(Track track, Settings s)
        {
            if (s.Picture == Picture.Cover && track.Cover != null) return track.Cover;
            if (s.Picture == Picture.Image && Custom(s) is BitmapSource own) return IsCutOut(own) ? Tile(own) : own;
            return LogoTile(256, false);
        }

        static readonly Dictionary<string, BitmapSource> tiles = new Dictionary<string, BitmapSource>();

        public static BitmapSource LogoTile(int size, bool rounded)
        {
            var key = $"{size}/{rounded}";
            if (tiles.TryGetValue(key, out var ready)) return ready;
            return tiles[key] = Draw(size, d =>
            {
                d.DrawRoundedRectangle(new SolidColorBrush(Brand), null, new Rect(0, 0, 100, 100), rounded ? 20 : 0, rounded ? 20 : 0);
                if (size <= 20)
                {
                    // Vicino all'orologio i pallini sono tutti di 2 pixel, allineati alla griglia dello schermo.
                    double px = 100.0 / size;
                    int edge = (size - 14) / 2;
                    foreach (var (x, y) in Dots) d.DrawRoundedRectangle(Brushes.White, null, new Rect((edge + 3 * x) * px, (edge + 3 * y) * px, 2 * px, 2 * px), 0.7 * px, 0.7 * px);
                    return;
                }
                double k = rounded ? 0.775 : 0.58; // gli stili tagliano i bordi del quadrato pieno
                d.PushTransform(new MatrixTransform(k, 0, 0, k, 50 - 50 * k, 50 - 50 * k));
                d.DrawGeometry(Brushes.White, null, Logo);
            });
        }

        /// <summary>Un logo ritagliato sta su un fondo scuro, senza essere tagliato.</summary>
        static BitmapSource Tile(BitmapSource cutOut) => Draw(256, d =>
        {
            d.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1C, 0x1D, 0x21)), null, new Rect(0, 0, 100, 100));
            double k = 78.0 / Math.Max(cutOut.PixelWidth, cutOut.PixelHeight), w = cutOut.PixelWidth * k, h = cutOut.PixelHeight * k;
            d.DrawImage(cutOut, new Rect(50 - w / 2, 50 - h / 2, w, h));
        });

        static BitmapSource Draw(int size, Action<DrawingContext> paint)
        {
            var v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var d = v.RenderOpen()) { d.PushTransform(new ScaleTransform(size / 100.0, size / 100.0)); paint(d); }
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            bmp.Freeze();
            return bmp;
        }

        static BitmapSource custom;
        static string customPath;
        static DateTime customTime;

        /// <summary>L'immagine scelta dall'utente per lo stile in uso, o null.</summary>
        public static BitmapSource Custom(Settings s)
        {
            try
            {
                var path = s.CustomImage;
                if (!File.Exists(path)) return null;
                var time = File.GetLastWriteTimeUtc(path);
                if (custom != null && path == customPath && time == customTime) return custom;
                using (var f = File.OpenRead(path)) custom = CoverArt.Load(f, false);
                customPath = path;
                customTime = time;
                return custom;
            }
            catch (Exception ex) { Log.Write("Immagine personalizzata", ex); return null; }
        }

        /// <summary>Vero se gli angoli sono trasparenti: è un logo ritagliato, non una foto.</summary>
        public static bool IsCutOut(BitmapSource image)
        {
            var bgra = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            var px = new byte[4];
            foreach (var x in new[] { 0, bgra.PixelWidth - 1 })
                foreach (var y in new[] { 0, bgra.PixelHeight - 1 })
                {
                    bgra.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
                    if (px[3] < 200) return true;
                }
            return false;
        }

        /// <summary>Icona vicino all'orologio.</summary>
        public static System.Drawing.Icon TrayIcon(int size)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(LogoTile(size, true)));
            using (var data = new MemoryStream())
            {
                png.Save(data);
                // Un .ico è un'intestazione seguita dal PNG.
                var ico = new MemoryStream();
                var w = new BinaryWriter(ico);
                w.Write((short)0); w.Write((short)1); w.Write((short)1);
                w.Write((byte)size); w.Write((byte)size); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                w.Write((int)data.Length); w.Write(22);
                w.Write(data.ToArray());
                ico.Position = 0;
                return new System.Drawing.Icon(ico);
            }
        }
    }
}
