using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NowTrax
{
    public static class CoverArt
    {
        public static readonly Color DefaultAccent = Art.Brand;

        const int Largest = 480; // pixel: più del cerchio più grande su uno schermo 4K

        public static BitmapSource Load(Stream stream, bool spotify)
        {
            // Una copertina da 3000 pixel occuperebbe 36 MB: la decodifichiamo già ridotta.
            var start = stream.Position;
            var size = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
            int w = size.PixelWidth, h = size.PixelHeight;
            stream.Position = start;
            var image = new BitmapImage();
            image.BeginInit();
            if (Math.Min(w, h) > Largest) { if (w <= h) image.DecodePixelWidth = Largest; else image.DecodePixelHeight = Largest; }
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return spotify ? TrimSpotifyFrame(image) : image;
        }

        /// <summary>
        /// Alcune versioni di Spotify passano a Windows un 300x300 con la copertina (233x233) dentro una cornice col logo.
        /// Se il bordo sinistro è tutto di un colore, ritaglia la copertina.
        /// </summary>
        static BitmapSource TrimSpotifyFrame(BitmapSource image)
        {
            if (image.PixelWidth != 300 || image.PixelHeight != 300) return image;
            var px = Pixels(image);
            for (int y = 0; y < 300; y += 3)
                for (int x = 0; x < 30; x += 3)
                    for (int c = 0; c < 4; c++)
                        if (Math.Abs(px[(y * 300 + x) * 4 + c] - px[c]) > 6) return image;
            var crop = new CroppedBitmap(image, new Int32Rect(34, 0, 233, 233));
            crop.Freeze();
            return crop;
        }

        static byte[] Pixels(BitmapSource image)
        {
            var bgra = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            var px = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
            bgra.CopyPixels(px, bgra.PixelWidth * 4, 0);
            return px;
        }

        /// <summary>Colore più vivace della copertina, reso abbastanza acceso da funzionare come accento.</summary>
        public static Color Accent(BitmapSource cover)
        {
            if (cover == null) return DefaultAccent;
            var px = Pixels(new TransformedBitmap(cover, new ScaleTransform(40.0 / cover.PixelWidth, 40.0 / cover.PixelHeight)));
            var weight = new double[24]; var hue = new double[24]; var sat = new double[24];
            for (int i = 0; i + 3 < px.Length; i += 4)
            {
                ToHsv(px[i + 2], px[i + 1], px[i], out var h, out var s, out var v);
                var w = s * s * v;
                if (s < 0.25 || v < 0.2) continue;
                var bin = (int)(h / 15) % 24;
                weight[bin] += w; hue[bin] += h * w; sat[bin] += s * w;
            }
            int best = 0;
            for (int i = 1; i < 24; i++) if (weight[i] > weight[best]) best = i;
            if (weight[best] < 8) return DefaultAccent; // copertina quasi in bianco e nero
            return FromHsv(hue[best] / weight[best], Math.Max(0.65, sat[best] / weight[best]), 0.95);
        }

        public static double Luminance(Color c)
        {
            double L(byte b) { var x = b / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
        }

        /// <summary>Nero o bianco, a seconda di quale si legge meglio sopra il colore.</summary>
        public static Color On(Color c) => Luminance(c) > 0.18 ? Color.FromRgb(0x0C, 0x0E, 0x12) : Colors.White;

        /// <summary>Schiarisce il colore finché si legge come testo su fondo scuro.</summary>
        public static Color AsText(Color c)
        {
            while (Luminance(c) < 0.3)
                c = Color.FromRgb((byte)(c.R + (255 - c.R) / 8 + 1), (byte)(c.G + (255 - c.G) / 8 + 1), (byte)(c.B + (255 - c.B) / 8 + 1));
            return c;
        }

        static void ToHsv(byte r, byte g, byte b, out double h, out double s, out double v)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max / 255; s = max == 0 ? 0 : d / max;
            if (d == 0) h = 0;
            else if (max == r) h = 60 * (((g - b) / d + 6) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }

        static Color FromHsv(double h, double s, double v)
        {
            byte F(double n) { var k = (n + h / 60) % 6; return (byte)(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); }
            return Color.FromRgb(F(5), F(3), F(1));
        }
    }
}
