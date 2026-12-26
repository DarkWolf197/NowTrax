using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace NowTrax
{
    /// <summary>
    /// I caratteri della cartella fonts, in comune tra tutti gli stili. Negli stili si scrive il nome del file ("TPHero.ttf")
    /// oppure quello di un carattere, che si cerca prima nella cartella e poi in Windows ("Segoe UI").
    /// </summary>
    public static class Fonts
    {
        public static string Folder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts");

        static readonly Dictionary<string, Typeface> known = new Dictionary<string, Typeface>();

        public static Typeface Get(string font)
        {
            if (known.TryGetValue(font, out var ready)) return ready;
            var name = font;
            var style = FontStyles.Normal;
            var weight = FontWeights.Normal;
            var stretch = FontStretches.Normal;
            if (font.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || font.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
            {
                var path = Path.Combine(Folder, font);
                if (!File.Exists(path)) throw new FormatException($"nella cartella fonts non c'è {font}");
                var file = new GlyphTypeface(new Uri(path));
                name = file.FamilyNames.TryGetValue(CultureInfo.GetCultureInfo("en-US"), out var english) ? english : file.FamilyNames.Values.First();
                style = file.Style;
                weight = file.Weight;
                stretch = file.Stretch;
            }
            var family = new FontFamily(new Uri(Folder + Path.DirectorySeparatorChar), $"./#{name}, {name}, Segoe UI");
            return known[font] = new Typeface(family, style, weight, stretch);
        }
    }
}
