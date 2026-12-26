using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace NowTrax
{
    /// <summary>
    /// Testo pesante e spaziato, simile al carattere squadrato di Most Wanted: un carattere ingrossato, soprattutto in orizzontale per non chiudere gli occhielli.
    /// Se non ci sta si stringe in orizzontale, e solo dopo viene tagliato con i puntini.
    /// </summary>
    public sealed class HeavyText : FrameworkElement
    {
        const double Weight = 0.03, Widen = 0.115, Spacing = 0.06, Narrowest = 0.7; // in proporzione all'altezza delle maiuscole
        public Typeface Face { get; set; }

        Geometry shape;
        double squeeze = 1;

        public string Text { get; set; } = "";
        public Brush Fill { get; set; } = Brushes.White;
        /// <summary>Altezza delle maiuscole.</summary>
        public double Cap { get; set; } = 17.5;

        protected override Size MeasureOverride(Size available)
        {
            var text = Text;
            var width = Build(text);
            var max = double.IsInfinity(available.Width) ? width : available.Width;
            while (width * Narrowest > max && text.Length > 1)
            {
                // Taglia per caratteri interi, così emoji e accenti composti non si spezzano.
                var parts = StringInfo.ParseCombiningCharacters(text);
                text = parts.Length > 1 ? text.Substring(0, parts[parts.Length - 1]) : "";
                width = Build(text.TrimEnd() + "...");
            }
            squeeze = width > max ? max / width : 1;
            return new Size(Math.Min(width, max), Cap);
        }

        /// <summary>Crea il contorno con la linea di base a y = Cap e restituisce la larghezza.</summary>
        double Build(string text)
        {
            var pen = Cap * Weight;
            var size = (Cap - pen) / 0.7; // le maiuscole di Aldrich sono alte circa 0,7 em
            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            double x = pen / 2;
            // Le scritture non latine vanno composte tutte insieme, senza spaziatura forzata.
            var pieces = text.All(c => c < 0x250) ? text.Select(c => c.ToString()) : new[] { text };
            foreach (var piece in pieces)
            {
#pragma warning disable CS0618 // geometria vettoriale: i DPI non contano
                var ft = new FormattedText(piece, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, size, Brushes.White);
#pragma warning restore CS0618
                for (int i = 0; i < 4; i++)
                    group.Children.Add(ft.BuildGeometry(new Point(x + Cap * Widen * i / 3, Cap - pen / 2 - ft.Baseline)));
                x += ft.WidthIncludingTrailingWhitespace + Cap * Spacing;
            }
            shape = group;
            return x - Cap * (Spacing - Widen) + pen / 2;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (shape == null) return;
            dc.PushTransform(new ScaleTransform(squeeze, 1));
            dc.DrawGeometry(Fill, new Pen(Fill, Cap * Weight) { LineJoin = PenLineJoin.Miter, MiterLimit = 2 }, shape);
            dc.Pop();
        }
    }
}
