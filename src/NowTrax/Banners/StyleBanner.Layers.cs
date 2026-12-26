using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace NowTrax
{
    /// <summary>I livelli: ogni "type" di un file di stile diventa qui un pezzo di disegno, dal primo (sotto) all'ultimo (sopra).</summary>
    public sealed partial class StyleBanner
    {
        /// <summary>I pezzi con lo stesso id si muovono insieme.</summary>
        readonly Dictionary<string, List<UIElement>> ids = new Dictionary<string, List<UIElement>>();
        readonly Dictionary<string, (JsonObject layer, Panel parent, UIElement made)> made = new Dictionary<string, (JsonObject, Panel, UIElement)>();
        readonly Dictionary<UIElement, Rect> cuts = new Dictionary<UIElement, Rect>(); // la zona visibile dei livelli con "clip"

        void AddAll(Panel parent, List<object> layers)
        {
            foreach (var item in layers)
            {
                var layer = item as JsonObject ?? throw new FormatException("ogni livello va tra { }");
                try { Repeat(layer, () => Add(parent, layer)); }
                catch (Exception ex) when (!(ex is LayerException)) { throw new LayerException($"livello {(layer.Has("id") ? layer["id"] : layer.Get<object>("type"))}: {ex.Message}", ex); }
            }
        }

        sealed class LayerException : Exception { public LayerException(string message, Exception inner) : base(message, inner) { } }

        /// <summary>
        /// "if" salta il pezzo, "repeat": 5 lo ripete con i = 0, 1, 2, 3, 4, "each": { "x": [10, 90] } lo ripete con x = 10 e poi 90.
        /// Vale per i livelli e per i movimenti.
        /// </summary>
        void Repeat(JsonObject item, Action make)
        {
            var each = item.Get<JsonObject>("each");
            var before = new Dictionary<string, double>(); // un livello ripetuto può contenerne altri: alla fine i valori tornano quelli di fuori
            foreach (var name in each != null ? each.Keys.Concat(new[] { "i" }) : new[] { "i" }) if (numbers.TryGetValue(name, out var was)) before[name] = was;
            int times = each != null ? each.Values.Max(v => ((List<object>)v).Count) : (int)Number(item, "repeat", 1);
            for (int i = 0; i < times; i++)
            {
                if (each != null || item.Has("repeat")) Set("i", i);
                if (each != null) foreach (var one in each) Set(one.Key, Number(((List<object>)one.Value)[i]));
                if (Number(item, "if", 1) != 0) make();
            }
            foreach (var one in before) Set(one.Key, one.Value);
        }

        void Add(Panel parent, JsonObject layer)
        {
            // Un livello con solo "set" non disegna niente: dà un nome a dei calcoli.
            if (layer.Get<JsonObject>("set") is JsonObject set) { foreach (var one in set) Set(one.Key, Number(one.Value)); return; }
            var element = Make(parent, layer);
            Dress(element, layer);
            if (!layer.Has("id")) return;
            var id = Fill(layer.Get<string>("id"));
            made[id] = (layer, parent, element);
            if (layer.Get<string>("type") != "letters") Know(id, element); // le lettere si muovono una per una
        }

        void Know(string id, UIElement element)
        {
            if (!ids.TryGetValue(id, out var list)) ids[id] = list = new List<UIElement>();
            list.Add(element);
        }

        /// <summary>Rifà un livello col brano nuovo, lasciandolo al suo posto.</summary>
        void Renew(string id)
        {
            if (!made.TryGetValue(id, out var old)) return;
            void Forget(JsonObject layer)
            {
                if (layer.Has("id")) ids.Remove(Fill(layer.Get<string>("id")));
                foreach (JsonObject inner in List(layer, "layers")) Forget(inner);
            }
            Forget(old.layer);
            int place = old.parent.Children.IndexOf(old.made);
            old.parent.Children.RemoveAt(place);
            AddAll(old.parent, new List<object> { old.layer });
            var renewed = made[id].made;
            old.parent.Children.Remove(renewed);
            old.parent.Children.Insert(place, renewed);
        }

        static T Put<T>(Panel parent, T e, double x, double y) where T : UIElement
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            parent.Children.Add(e);
            return e;
        }

        static Canvas Group(Panel parent, double x = 0, double y = 0) => Put(parent, new Canvas(), x, y);

        UIElement Make(Panel parent, JsonObject layer)
        {
            var type = layer.Get<string>("type");
            if (type == "group" || type == "part")
            {
                var group = Group(parent);
                if (type == "part") Part(group, layer); else FillGroup(group, layer, List(layer, "layers"));
                // Dopo averlo riempito: un gruppo può spostarsi secondo quanto è largo quello che contiene.
                Canvas.SetLeft(group, Number(layer, "x", 0));
                Canvas.SetTop(group, Number(layer, "y", 0));
                return group;
            }
            double x = Number(layer, "x", 0), y = Number(layer, "y", 0), w = Number(layer, "w", 0), h = Number(layer, "h", 0), r = Number(layer, "r", 0);
            switch (type)
            {
                case "rect":
                    var radius = Number(layer, "radius", 0);
                    return Colored(Put(parent, new Rectangle { Width = Math.Max(0, w), Height = Math.Max(0, h), RadiusX = radius, RadiusY = radius }, x, y), layer);
                case "circle": return Colored(Put(parent, new Ellipse { Width = 2 * r, Height = 2 * r }, x - r, y - r), layer);
                case "ellipse": return Colored(Put(parent, new Ellipse { Width = w, Height = h }, x, y), layer);
                case "path": return Colored(Put(parent, new Path { Data = Outline(layer) }, x, y), layer);
                case "text": return Text(parent, layer, x, y);
                case "heavyText": return HeavyText(parent, layer, x, y);
                case "outlineText": return OutlineText(parent, layer, x, y);
                case "stretchText": return StretchText(parent, layer, x, y, w, h);
                case "letters": return SpacedLetters(parent, layer, x, y);
                case "pixelPicture": return PixelPicture(parent, layer, x, y, w);
                case "badge": return Badge(parent, layer, x, y, r);
                case "logo":
                    var logo = Colored(Put(parent, new Path { Data = Art.Logo }, x, y), layer);
                    logo.RenderTransform = new ScaleTransform(w / 100, w / 100);
                    return logo;
                case "cup": return Cup(parent, layer, x, y, w);
                default: return Special(type, parent, layer, x, y, w, h, r) ?? throw new FormatException($"\"{type}\" non è un tipo di livello");
            }
        }

        // ---------- quello che ogni livello può avere ----------

        void Dress(UIElement e, JsonObject layer)
        {
            if (layer.Has("opacity")) e.Opacity = Number(layer["opacity"]);
            if (layer.Has("z")) Panel.SetZIndex(e, (int)Number(layer["z"]));
            if (layer.Get<JsonObject>("shadow") is JsonObject shadow)
            {
                var effect = new DropShadowEffect { ShadowDepth = Number(shadow, "depth", 0), BlurRadius = Number(shadow, "blur", 0), Opacity = Number(shadow, "opacity", 1) };
                Tint(shadow.Get<object>("color", "#000000"), c => effect.Color = c);
                e.Effect = effect;
            }
            if (layer.Has("blur")) e.Effect = new BlurEffect { Radius = Number(layer["blur"]) };
            Paint(layer, "mask", b => e.OpacityMask = b);
            if (layer.Has("cache")) e.CacheMode = new BitmapCache(Number(layer["cache"])); // disegnato una volta sola, per i pezzi che si muovono sempre
            if (layer.Has("clip"))
            {
                var cut = Numbers(layer, "clip", 4);
                cuts[e] = new Rect(cut[0], cut[1], Math.Max(0, cut[2]), Math.Max(0, cut[3]));
                e.Clip = new RectangleGeometry(cuts[e]);
            }
            if (layer.Has("pivot") || layer.Has("scale") || layer.Has("rotate") || layer.Has("skew"))
            {
                var moves = MovesOf(e);
                if (layer.TryGetValue("pivot", out var pivot))
                    if (pivot as string == "center") e.RenderTransformOrigin = new Point(0.5, 0.5);
                    else
                    {
                        var at = Numbers(layer, "pivot", 2);
                        moves.Skew.CenterX = moves.Scale.CenterX = moves.Turn.CenterX = at[0];
                        moves.Skew.CenterY = moves.Scale.CenterY = moves.Turn.CenterY = at[1];
                    }
                if (layer.TryGetValue("scale", out var scale))
                {
                    var both = scale is List<object> ? Numbers(layer, "scale", 2) : new[] { Number(scale), Number(scale) };
                    moves.Scale.ScaleX = both[0];
                    moves.Scale.ScaleY = both[1];
                }
                moves.Turn.Angle = Number(layer, "rotate", 0);
                moves.Skew.AngleX = Number(layer, "skew", 0);
            }
        }

        T Colored<T>(T shape, JsonObject layer) where T : Shape
        {
            Paint(layer, "fill", b => shape.Fill = b);
            Paint(layer, "stroke", b => shape.Stroke = b);
            shape.StrokeThickness = Number(layer, "strokeWidth", 1);
            if (layer.Get("round", false)) shape.StrokeStartLineCap = shape.StrokeEndLineCap = PenLineCap.Round;
            if (layer.Has("miter")) shape.StrokeMiterLimit = Number(layer["miter"]);
            return shape;
        }

        Geometry Outline(JsonObject layer)
        {
            var data = Fill(layer.Get<string>("data") ?? throw new FormatException("manca \"data\""));
            try { return Geometry.Parse(data); }
            catch (FormatException) { throw new FormatException("il disegno in \"data\" ha un errore"); }
        }

        // ---------- gruppi ----------

        void FillGroup(Canvas group, JsonObject layer, List<object> layers)
        {
            if (layer.Has("w"))
            {
                group.Width = Number(layer["w"]);
                group.Height = Number(layer, "h", 0);
                group.ClipToBounds = layer.Get("crop", false);
                // Uno sfondo trasparente fissa l'area della maschera, che altrimenti seguirebbe quello che c'è dentro.
                if (layer.Has("mask")) Put(group, new Rectangle { Width = group.Width, Height = group.Height, Fill = Brushes.Transparent }, 0, 0);
            }
            if (!layer.Get("mirror", false)) { AddAll(group, layers); return; }
            // La metà destra disegnata due volte, la seconda allo specchio.
            foreach (var side in new[] { 1, -1 })
            {
                var half = Group(group);
                half.RenderTransform = new ScaleTransform(side, 1);
                AddAll(half, layers);
            }
        }

        /// <summary>Un pezzo scritto una volta sola in "parts" e usato più volte, con altri valori.</summary>
        void Part(Canvas group, JsonObject layer)
        {
            var name = layer.Get<string>("part") ?? "";
            var layers = style.Get<JsonObject>("parts")?.Get<List<object>>(name) ?? throw new FormatException($"in \"parts\" non c'è \"{name}\"");
            if (layer.Get<JsonObject>("with") is JsonObject with)
                foreach (var one in with)
                    if (one.Value is string text) words[one.Key] = text; else Set(one.Key, Number(one.Value));
            FillGroup(group, layer, layers);
        }

        // ---------- testi ----------

        string TextOf(JsonObject layer) => Fill(layer.Get<string>("text") ?? "");

        void Measured(JsonObject layer, double width, double height)
        {
            if (!layer.Has("id")) return;
            var id = Fill(layer.Get<string>("id"));
            Set(id + ".width", width);
            Set(id + ".height", height);
        }

        /// <summary>
        /// Una riga di testo: y è la linea di base, w la larghezza massima oltre la quale finisce con i puntini.
        /// Con "fit": 0.5 prima rimpicciolisce, fino a metà. Con "lines": 2 va a capo, e allora y è il bordo in alto.
        /// </summary>
        TextBlock Text(Panel parent, JsonObject layer, double x, double y)
        {
            var face = Fonts.Get(layer.Get("font", "Segoe UI"));
            var size = Number(layer, "size", 20);
            var max = Number(layer, "w", double.PositiveInfinity);
            var t = new TextBlock
            {
                Text = TextOf(layer), FontFamily = face.FontFamily, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis,
                FontWeight = layer.Has("weight") ? Weight(layer.Get<string>("weight")) : face.Weight, FontStyle = layer.Get("italic", false) ? FontStyles.Italic : face.Style, FontStretch = face.Stretch,
                LineHeight = size * 1.4, LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
            Paint(layer.Get<object>("color", "#FFFFFF"), b => t.Foreground = b);
            var endless = new Size(double.PositiveInfinity, double.PositiveInfinity);
            if (layer.Has("lines"))
            {
                t.TextWrapping = TextWrapping.Wrap;
                t.LineHeight = Number(layer, "lineHeight", size * 1.3);
                t.Width = max;
                t.MaxHeight = t.LineHeight * Number(layer["lines"]);
                t.Measure(new Size(max, t.MaxHeight));
                Measured(layer, max, t.DesiredSize.Height);
                if (layer.Get("typing", false)) Type(t);
                return Put(parent, t, x, y);
            }
            if (layer.Has("fit"))
            {
                t.Measure(endless);
                t.FontSize = size *= Math.Max(Number(layer["fit"]), Math.Min(1, max * 0.98 / t.DesiredSize.Width));
                t.LineHeight = size * 1.4;
            }
            t.MaxWidth = max;
            // Con altezza di riga fissa la base dipende dal carattere: la chiediamo a WPF invece di indovinarla.
            t.Measure(endless);
            var width = t.DesiredSize.Width;
            Measured(layer, width, t.DesiredSize.Height);
            if (layer.Get("typing", false)) Type(t);
            return Put(parent, t, x - width * Side(layer), y - t.BaselineOffset);
        }

        /// <summary>Con "align" x è il centro o la fine della riga, invece dell'inizio.</summary>
        static double Side(JsonObject layer)
        {
            var align = layer.Get("align", "left");
            return align == "left" ? 0 : align == "center" ? 0.5 : align == "right" ? 1 : throw new FormatException($"\"{align}\" non è left, center o right");
        }

        static FontWeight Weight(string name)
        {
            try { return (FontWeight)new FontWeightConverter().ConvertFromInvariantString(name); }
            catch (Exception) { throw new FormatException($"\"{name}\" non è uno spessore (per esempio SemiBold o Bold)"); }
        }

        /// <summary>Il testo ingrossato di Most Wanted: y è il bordo in alto, size l'altezza delle maiuscole.</summary>
        HeavyText HeavyText(Panel parent, JsonObject layer, double x, double y)
        {
            var t = new HeavyText { Text = TextOf(layer).Trim(), Cap = Number(layer, "size", 17.5), Face = Fonts.Get(layer.Get("font", "Aldrich-Regular.ttf")), MaxWidth = Number(layer, "w", double.PositiveInfinity) };
            Paint(layer.Get<object>("color", "#FFFFFF"), b => t.Fill = b);
            return Put(parent, t, x, y);
        }

        FormattedText Formatted(JsonObject layer, double size, double max, string text = null)
        {
            var face = Fonts.Get(layer.Get("font", "Segoe UI"));
            if (layer.Has("weight")) face = new Typeface(face.FontFamily, face.Style, Weight(layer.Get<string>("weight")), face.Stretch);
#pragma warning disable CS0618 // geometria vettoriale: i DPI non contano
            var f = new FormattedText(text ?? TextOf(layer), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, Brushes.Black)
            { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
#pragma warning restore CS0618
            if (!double.IsInfinity(max)) f.MaxTextWidth = max;
            return f;
        }

        /// <summary>Scritta con il contorno; "stretch" la allarga in orizzontale.</summary>
        Canvas OutlineText(Panel parent, JsonObject layer, double x, double y)
        {
            var stretch = Number(layer, "stretch", 1);
            var f = Formatted(layer, Number(layer, "size", 20), Number(layer, "w", double.PositiveInfinity) / stretch);
            var width = f.Width * stretch;
            Measured(layer, width, f.Height);
            var at = new Matrix(stretch, 0, 0, 1, x - width * Side(layer), y - f.Baseline);
            var shape = new GeometryGroup { Children = { f.BuildGeometry(new Point()) }, Transform = new MatrixTransform(at), FillRule = FillRule.Nonzero };
            var both = Group(parent);
            var thick = Number(layer, "strokeWidth", 0);
            if (thick > 0) Paint(layer, "stroke", Put(both, new Path { Data = shape, StrokeThickness = thick * 2, StrokeLineJoin = PenLineJoin.Round }, 0, 0), (p, b) => p.Stroke = b);
            Paint(layer, "color", Put(both, new Path { Data = shape }, 0, 0), (p, b) => p.Fill = b);
            return both;
        }

        void Paint(JsonObject layer, string name, Path path, Action<Path, Brush> set) => Paint(layer, name, b => set(path, b));

        /// <summary>Una parola tirata fino a riempire w per h, centrata su x e y: la scritta TRAX sulle linguette.</summary>
        Path StretchText(Panel parent, JsonObject layer, double x, double y, double w, double h)
        {
            var word = Colored(Put(parent, new Path { Data = Formatted(layer, 40, double.PositiveInfinity).BuildGeometry(new Point()), Stretch = Stretch.Fill, Width = w, Height = h }, x - w / 2, y - h / 2), layer);
            word.RenderTransformOrigin = new Point(0.5, 0.5);
            return word;
        }

        /// <summary>
        /// Riga centrata su x con le lettere distanziate, ognuna per conto suo, così possono comparire una dopo l'altra. Dietro ogni lettera
        /// c'è la sua ombra. Se la riga è troppo larga si stringe tutta (fino a metà).
        /// </summary>
        Canvas SpacedLetters(Panel parent, JsonObject layer, double x, double y)
        {
            var id = layer.Has("id") ? Fill(layer.Get<string>("id")) : null;
            double size = Number(layer, "size", 20), gap = Number(layer, "gap", 0), narrow = Number(layer, "stretch", 1), max = Number(layer, "w", double.PositiveInfinity), at = 0;
            var outer = Group(parent);
            var row = Group(outer, 0, y);
            var text = TextOf(layer);
            // Le scritture in cui le lettere si legano restano parole intere.
            bool joined = text.Any(c => c >= 0x0590 && c < 0x0E00);
            foreach (var part in joined ? text.Split(' ').SelectMany(word => new[] { word, " " }) : Letters(text))
            {
                if (string.IsNullOrWhiteSpace(part)) { at += size * 0.3 + gap; continue; }
                var letter = Group(row, at);
                var look = new JsonObject { ["text"] = "", ["font"] = layer.Get("font", "Segoe UI"), ["size"] = size, ["color"] = "#C0000000" };
                Letter(letter, look, part, 1.6, 1.8);
                look["color"] = layer.Get<object>("color", "#FFFFFF");
                at += Letter(letter, look, part, 0, 0) + gap;
                if (id != null) Know(id, letter);
            }
            var fit = Math.Max(0.5, Math.Min(1, max / Math.Max(1, (at - gap) * narrow)));
            row.RenderTransform = new ScaleTransform(narrow * fit, fit);
            Canvas.SetLeft(row, x - (at - gap) * narrow * fit / 2);
            Measured(layer, Math.Max(0, at - gap) * narrow * fit, size);
            return outer;
        }

        double Letter(Panel parent, JsonObject look, string text, double x, double y)
        {
            var t = Text(parent, look, x, y);
            t.Text = text; // dopo, perché una { del titolo non è un calcolo
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetTop(t, y - t.BaselineOffset);
            return t.DesiredSize.Width;
        }

        // ---------- immagini ----------

        /// <summary>La copertina ridotta a pochi pixel, per i giochi a bassa risoluzione.</summary>
        Image PixelPicture(Panel parent, JsonObject layer, double x, double y, double size)
        {
            var image = Put(parent, new Image { Width = size, Height = size, Stretch = Stretch.Fill }, x, y);
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            var pixels = Number(layer, "pixels", 16);
            void Set()
            {
                var full = Art.Square(song, options);
                image.Source = new TransformedBitmap(full, new ScaleTransform(pixels / full.PixelWidth, pixels / full.PixelHeight));
            }
            Set();
            pictures.Add(Set);
            return image;
        }

        /// <summary>Quello che va nel cerchio negli stili dei giochi: copertina, immagine scelta, o il logo colorato con "fill".</summary>
        Canvas Badge(Panel parent, JsonObject layer, double x, double y, double r)
        {
            var badge = Group(parent, x, y);
            Brush mark = Brushes.White;
            Paint(layer, "fill", b => mark = b);
            void Set()
            {
                badge.Children.Clear();
                var own = options.Picture == Picture.Image ? Art.Custom(options) : null;
                var photo = options.Picture == Picture.Cover ? song.Cover : own != null && !Art.IsCutOut(own) ? own : null;
                if (photo != null) Put(badge, new Ellipse { Width = 2 * r, Height = 2 * r, Fill = Cover(photo) }, -r, -r);
                else if (own != null) Put(badge, new Image { Source = own, Stretch = Stretch.Uniform, Width = r * 1.6, Height = r * 1.2 }, -r * 0.8, -r * 0.6);
                else
                {
                    double size = r * 1.22;
                    Put(badge, new Path { Data = Art.Logo, Fill = mark, RenderTransform = new ScaleTransform(size / 100, size / 100) }, -size / 2, -size / 2);
                }
            }
            Set();
            pictures.Add(Set);
            return badge;
        }

        /// <summary>La coppa degli obiettivi e dei trofei.</summary>
        Path Cup(Panel parent, JsonObject layer, double x, double y, double size)
        {
            var cup = Colored(Put(parent, new Path
            {
                Data = Geometry.Parse("M 4,0 H 16 V 2.5 H 20 Q 20,10 14,11 Q 12,13 12,16 H 15 V 20 H 5 V 16 H 8 Q 8,13 6,11 Q 0,10 0,2.5 H 4 Z " +
                                      "M 4,4.5 H 2 Q 2.3,7.5 4.7,8.8 Z M 16,4.5 L 15.3,8.8 Q 17.7,7.5 18,4.5 Z")
            }, x, y), layer);
            cup.RenderTransform = new ScaleTransform(size / 20, size / 20);
            return cup;
        }
    }
}
