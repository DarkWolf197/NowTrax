using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

namespace NowTrax
{
    /// <summary>I livelli particolari, troppo complicati da scrivere come rettangoli e testi: si muovono da soli o cambiano col brano.</summary>
    public sealed partial class StyleBanner
    {
        readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        readonly List<Action> ticks = new List<Action>(); // chi segue il tempo del brano

        void Tick() { foreach (var tick in ticks) tick(); }

        UIElement Special(string type, Panel parent, JsonObject layer, double x, double y, double w, double h, double r)
        {
            switch (type)
            {
                case "clock": return Clock(parent, layer, x, y);
                case "progress": return Progress(parent, layer, x, y, w, h);
                case "comet": return Comet(parent, layer, x, y, r);
                case "ticker": return Ticker(parent, layer, x, y, w, h);
                case "led": return Led(parent, layer, x, y, w, h);
                case "wave": return Wave(parent, layer, x, y, w, h);
                case "digits": return Digits(parent, layer, x, y, h);
                case "ransom": return Ransom(parent, layer, x, y, w);
                case "chat": return Chat(parent, layer, x, y, w);
                default: return null;
            }
        }

        /// <summary>A che punto è il brano, in minuti e secondi.</summary>
        TextBlock Clock(Panel parent, JsonObject layer, double x, double y)
        {
            var t = Text(parent, layer, x, y);
            void Show() { var now = SongTime; t.Text = $"{(int)now.TotalMinutes}:{now.Seconds:00}"; }
            Show();
            ticks.Add(Show);
            return t;
        }

        /// <summary>Una barra che si riempie col brano.</summary>
        Rectangle Progress(Panel parent, JsonObject layer, double x, double y, double w, double h)
        {
            var bar = Colored(Put(parent, new Rectangle { Height = h }, x, y), layer);
            void Show() => bar.Width = song.Length > TimeSpan.Zero ? w * SongTime.TotalSeconds / song.Length.TotalSeconds : 0;
            Show();
            ticks.Add(Show);
            return bar;
        }

        /// <summary>L'arco luminoso di Most Wanted: testa piena, coda che sfuma. Per farlo girare basta un movimento "rotate".</summary>
        Canvas Comet(Panel parent, JsonObject layer, double x, double y, double r)
        {
            const int n = 75;
            const double step = 4 * Math.PI / 180;
            var comet = Group(parent, x, y);
            Tint(layer.Get<object>("fill", "#FFFFFF"), c =>
            {
                comet.Children.Clear();
                for (int i = 0; i < n; i++)
                {
                    double a = -Math.PI / 2 + i * step, b = a + step * 1.15;
                    var fade = Math.Pow(1 - (double)i / n, 1.3);
                    comet.Children.Add(new Path
                    {
                        Stroke = new SolidColorBrush(Color.FromArgb((byte)(255 * fade), c.R, c.G, c.B)),
                        StrokeThickness = 2 + 2.2 * fade,
                        Data = new LineGeometry(new Point(r * Math.Cos(a), r * Math.Sin(a)), new Point(r * Math.Cos(b), r * Math.Sin(b)))
                    });
                }
            });
            return comet;
        }

        /// <summary>Testo che scorre in una finestrella, ripetuto senza interruzioni. Se ci sta tutto resta fermo. "parts" sono i pezzi della riga, ognuno col suo colore.</summary>
        Canvas Ticker(Panel parent, JsonObject layer, double x, double y, double w, double h)
        {
            var view = Put(parent, new Canvas { Width = w, Height = h, ClipToBounds = true }, x, y);
            var strip = Group(view);
            TextBlock Line(double left)
            {
                var line = Text(strip, new JsonObject { ["font"] = layer.Get("font", "Segoe UI"), ["size"] = Number(layer, "size", 20) }, left, 0);
                line.Text = null;
                foreach (JsonObject part in List(layer, "parts"))
                {
                    if (Number(part, "if", 1) == 0) continue;
                    var run = new Run(TextOf(part));
                    Paint(part.Get<object>("color", "#FFFFFF"), b => run.Foreground = b);
                    line.Inlines.Add(run);
                }
                line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetTop(line, (h - line.DesiredSize.Height) / 2);
                return line;
            }
            var width = Line(0).DesiredSize.Width;
            if (width <= w) return view;
            var step = width + Number(layer, "gap", 60);
            Line(step);
            if (!Still) MovesOf(strip).Shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, -step, TimeSpan.FromSeconds(step / Number(layer, "speed", 60)))
            { BeginTime = TimeSpan.FromMilliseconds(Number(layer, "delay", 0)), RepeatBehavior = RepeatBehavior.Forever });
            return view;
        }

        /// <summary>Tabellone a LED: il testo scorre su punti luminosi larghi "dot", un punto alla volta come un tabellone vero.</summary>
        Canvas Led(Panel parent, JsonObject layer, double x, double y, double w, double h)
        {
            var dot = Number(layer, "dot", 5);
            var view = Put(parent, new Canvas { Width = w, Height = h, ClipToBounds = true, OpacityMask = Dots(Brushes.White, dot) }, x, y);
            Put(view, new Rectangle { Width = w, Height = h, Fill = Brushes.Transparent }, 0, 0);
            var line = Text(view, layer, 0, Number(layer, "baseline", h));
            line.MaxWidth = double.PositiveInfinity;
            line.TextTrimming = TextTrimming.None;
            line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (Still) return view;
            int n = (int)Math.Ceiling((line.DesiredSize.Width + w) / dot);
            var pace = Math.Max(9, Math.Min(16, (options.Seconds * 1000 - 500) / n)); // se si può, il testo passa tutto
            var steps = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(250), RepeatBehavior = RepeatBehavior.Forever };
            for (int i = 0; i <= n; i++) steps.KeyFrames.Add(new DiscreteDoubleKeyFrame(w - i * dot, TimeSpan.FromMilliseconds(i * pace)));
            var move = MovesOf(line).Shift;
            move.X = w;
            move.BeginAnimation(TranslateTransform.XProperty, steps);
            return view;
        }

        /// <summary>L'onda sonora di Gran Turismo 7: sempre la stessa per lo stesso brano.</summary>
        Path Wave(Panel parent, JsonObject layer, double x, double y, double w, double h)
        {
            var title = words["title"];
            var random = new Random(title.Length * 7919 + (title.Length > 0 ? title[0] : 0));
            var wave = new StreamGeometry();
            using (var g = wave.Open())
                for (int i = 0; i * 4 < w; i++)
                {
                    double top = h - h / 42 * (8 + 34 * Math.Pow(random.NextDouble(), 0.6) * (0.65 + 0.35 * Math.Sin(i / 9.0))), left = i * 4, right = left + 2.6;
                    g.BeginFigure(new Point(left, top), true, true);
                    g.PolyLineTo(new[] { new Point(right, top), new Point(right, h), new Point(left, h) }, false, false);
                }
            wave.Freeze();
            return Colored(Put(parent, new Path { Data = wave }, x, y), layer);
        }

        /// <summary>Il nome di Persona 5: lettere una accanto all'altra, la seconda in negativo. Oltre w finisce con i puntini.</summary>
        Canvas Ransom(Panel parent, JsonObject layer, double x, double y, double w)
        {
            var name = Group(parent, x, y);
            var size = Number(layer, "size", 20);
            double at = 0;
            int index = 0;
            foreach (var part in Letters(TextOf(layer)))
            {
                bool flip = index++ == 1 && !string.IsNullOrWhiteSpace(part), end = at > w;
                var look = new JsonObject { ["text"] = "", ["font"] = layer.Get("font", "Segoe UI"), ["weight"] = layer.Get("weight", "Normal"), ["size"] = size, ["color"] = layer.Get<object>(flip ? "back" : "color") };
                var width = Letter(name, look, end ? "…" : part, at, 0);
                if (end) { at += size * 0.765; break; }
                if (string.IsNullOrWhiteSpace(part)) width = size * 0.265;
                if (flip)
                {
                    var box = Put(name, new Rectangle { Width = width + 2, Height = size * 0.97 }, at - 1, size * -0.765);
                    Paint(layer, "color", b => box.Fill = b);
                    Panel.SetZIndex(box, -1);
                }
                at += width;
            }
            Measured(layer, at, size);
            return name;
        }

        /// <summary>
        /// Un messaggio di pezzi di colore diverso, che va a capo dopo w e rientra di "indent". Sotto ogni parola c'è la sua ombra, un quarto del
        /// colore, spostata di uno; "under": false la toglie. Un pezzo può avere il suo "font", e con "joined" resta attaccato a quello prima. y è il bordo in alto, "baseline" la distanza da lì alla base della prima riga,
        /// "start" il posto lasciato all'inizio per un'immagine.
        /// </summary>
        Canvas Chat(Panel parent, JsonObject layer, double x, double y, double w)
        {
            var message = Group(parent, x, y);
            double size = Number(layer, "size", 9), high = Number(layer, "lineHeight", size), foot = Number(layer, "baseline", size), indent = Number(layer, "indent", 0), at = Number(layer, "start", 0);
            int most = Math.Max(1, (int)Number(layer, "lines", 1)), row = 0;
            bool shaded = layer.Get("under", true);
            var common = layer.Get("font", "Segoe UI");
            double Wide(string text, string font) => Formatted(new JsonObject { ["text"] = "", ["font"] = font }, size, double.PositiveInfinity, text).WidthIncludingTrailingWhitespace;
            var space = Wide(" ", common);
            var words = List(layer, "parts").Cast<JsonObject>().Where(part => Number(part, "if", 1) != 0).SelectMany(part => TextOf(part).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select((word, i) => (word, color: part.Get<object>("color", "#FFFFFF"), font: part.Get("font", common), joined: i == 0 && part.Get("joined", false)))).ToList();
            foreach (var (whole, color, font, joined) in words)
            {
                var word = whole;
                double start = at == 0 || joined ? at : at + space, width = Wide(word, font);
                bool cut = false;
                if (start + width > w && at > (row == 0 ? 0 : indent) && row + 1 < most) { row++; start = indent; }
                if (start + width > w)
                {
                    // Non c'è un'altra riga, o la parola da sola è più larga del messaggio.
                    var letters = Letters(word).ToList();
                    while (letters.Count > 0 && start + Wide(string.Concat(letters) + "...", font) > w) letters.RemoveAt(letters.Count - 1);
                    word = string.Concat(letters) + "...";
                    width = Wide(word, font);
                    cut = true;
                }
                var look = new JsonObject { ["text"] = "", ["font"] = font, ["size"] = size, ["color"] = color };
                if (shaded)
                {
                    var under = new JsonObject { ["text"] = "", ["font"] = font, ["size"] = size };
                    Tint(color, c => under["color"] = $"#{c.A:X2}{c.R / 4:X2}{c.G / 4:X2}{c.B / 4:X2}");
                    Letter(message, under, word, start + 1, row * high + foot + 1);
                }
                Letter(message, look, word, start, row * high + foot);
                at = start + width;
                if (cut && row + 1 >= most) break;
            }
            Measured(layer, w, (row + 1) * high);
            return message;
        }

        /// <summary>Cifre a sette segmenti, alte h.</summary>
        Path Digits(Panel parent, JsonObject layer, double x, double y, double h)
        {
            double w = h * 0.46, t = h * 0.1, m = h / 2, at = 0;
            var all = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var c in TextOf(layer))
            {
                if (c == '.') { all.Children.Add(new RectangleGeometry(new Rect(at - 1, h - t * 1.3, t * 1.3, t * 1.3))); at += t * 1.8; continue; }
                if (c < '0' || c > '9') throw new FormatException("\"digits\" scrive solo cifre e punti");
                int mask = new[] { 0x77, 0x24, 0x5D, 0x6D, 0x2E, 0x6B, 0x7B, 0x25, 0x7F, 0x6F }[c - '0'];
                var bars = new[]
                {
                    new Rect(at + t, 0, w - 2 * t, t), new Rect(at, t, t, h / 2 - 1.5 * t), new Rect(at + w - t, t, t, h / 2 - 1.5 * t), new Rect(at + t, m - t / 2, w - 2 * t, t),
                    new Rect(at, m + t / 2, t, h / 2 - 1.5 * t), new Rect(at + w - t, m + t / 2, t, h / 2 - 1.5 * t), new Rect(at + t, h - t, w - 2 * t, t)
                };
                for (int i = 0; i < 7; i++) if ((mask >> i & 1) != 0) all.Children.Add(new RectangleGeometry(bars[i]));
                at += w + t * 1.5;
            }
            return Colored(Put(parent, new Path { Data = all }, x, y), layer);
        }
    }
}
