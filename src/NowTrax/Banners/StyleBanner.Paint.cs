using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NowTrax
{
    /// <summary>
    /// I colori. "#RRGGBB" o "#AARRGGBB" (le prime due cifre sono la trasparenza), "accent" per quello scelto dall'utente, "picture" per la copertina;
    /// una lista [[0, "#..."], [1, "#..."]] è una sfumatura dall'alto in basso.
    /// </summary>
    public sealed partial class StyleBanner
    {
        // Come rifare immagini e colori quando arriva la copertina.
        readonly List<Action> pictures = new List<Action>(), accents = new List<Action>();

        static SolidColorBrush Solid(string hex) => new SolidColorBrush(Hex(hex));

        static Color Hex(string hex)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch (FormatException) { throw new FormatException($"\"{hex}\" non è un colore"); }
        }

        /// <summary>Un colore solo. "accent" ha tre varianti: accent.text si legge sul nero, accent.on si legge sopra l'accento, accent.pale è quasi bianco.</summary>
        void Tint(object value, Action<Color> set)
        {
            var name = Fill(value as string ?? throw new FormatException("qui serve un colore"));
            if (!name.StartsWith("accent")) { set(Hex(name)); return; }
            void Paint()
            {
                var c = string.IsNullOrEmpty(options.Accent) ? CoverArt.Accent(song.Cover) : Hex(options.Accent);
                switch (name)
                {
                    case "accent": break;
                    case "accent.text": c = CoverArt.AsText(c); break;
                    case "accent.on": c = CoverArt.On(c); break;
                    case "accent.pale": c = CoverArt.AsText(c); c = Color.FromRgb(Pale(c.R), Pale(c.G), Pale(c.B)); break;
                    default: throw new FormatException($"\"{name}\" non è un colore");
                }
                set(c);
            }
            Paint();
            accents.Add(Paint);
        }

        static byte Pale(byte b) => (byte)(255 - (255 - b) / 4);

        void Paint(JsonObject layer, string name, Action<Brush> set) { if (layer.TryGetValue(name, out var value) && value != null) Paint(value, set); }

        void Paint(object value, Action<Brush> set)
        {
            switch (value)
            {
                case string picture when picture == "picture":
                    void Photo() => set(Cover(Art.Square(song, options)));
                    Photo();
                    pictures.Add(Photo);
                    break;
                case string _: Tint(value, c => set(new SolidColorBrush(c))); break;
                case List<object> stops: set(Gradient(stops, "down")); break;
                case JsonObject special when special.Has("stops"): set(Gradient(List(special, "stops"), special.Get("direction", "down"))); break;
                case JsonObject special when special.Has("stripes"): Tint(special["stripes"], c => set(Stripes(c))); break;
                case JsonObject special when special.Has("dots"): Tint(special["dots"], c => set(Dots(new SolidColorBrush(c), Number(special, "size", 5)))); break;
                default: throw new FormatException("questo non è un colore");
            }
        }

        static ImageBrush Cover(BitmapSource image) => new ImageBrush(image) { Stretch = Stretch.UniformToFill };

        LinearGradientBrush Gradient(List<object> stops, string direction)
        {
            var end = direction == "down" ? new Point(0, 1) : direction == "right" ? new Point(1, 0) : direction == "diagonal" ? new Point(1, 1)
                : throw new FormatException($"\"{direction}\" non è down, right o diagonal");
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = end };
            foreach (var stop in stops)
            {
                if (!(stop is List<object> pair) || pair.Count != 2) throw new FormatException("una sfumatura è fatta di coppie [punto da 0 a 1, \"#colore\"]");
                var part = new GradientStop { Offset = Number(pair[0]) };
                Tint(pair[1], c => part.Color = c);
                brush.GradientStops.Add(part);
            }
            return brush;
        }

        /// <summary>Righe diagonali da sinistra in basso a destra in alto, una ogni 13 unità.</summary>
        static Brush Stripes(Color c)
        {
            var none = Color.FromArgb(0, c.R, c.G, c.B);
            return new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat,
                StartPoint = new Point(0, 0), EndPoint = new Point(9.6, 8.8),
                GradientStops = { new GradientStop(none, 0), new GradientStop(none, 0.5), new GradientStop(c, 0.58), new GradientStop(c, 0.92), new GradientStop(none, 1) }
            };
        }

        /// <summary>Punti tondi in griglia, come i LED di un tabellone.</summary>
        static Brush Dots(Brush on, double size) => new DrawingBrush(new GeometryDrawing(on, null, new EllipseGeometry(new Point(size / 2, size / 2), size * 0.42, size * 0.42)))
        {
            TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, size, size),
            ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, size, size)
        };
    }
}
