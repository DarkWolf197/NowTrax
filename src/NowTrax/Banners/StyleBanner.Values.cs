using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;

namespace NowTrax
{
    /// <summary>Numeri e testi: tra { } un testo può contenere i dati del brano, una parola tradotta o un calcolo.</summary>
    public sealed partial class StyleBanner
    {
        readonly Dictionary<string, double> numbers = new Dictionary<string, double>();
        readonly Dictionary<string, string> words = new Dictionary<string, string>();

        void Set(string name, double value) => numbers[name] = value;

        void SongValues()
        {
            words["title"] = song.Title ?? "";
            words["artist"] = string.IsNullOrWhiteSpace(song.Artist) ? song.App ?? "" : song.Artist; // senza artista si scrive il programma
            words["album"] = song.Album ?? "";
            words["app"] = song.App ?? "";
            words["time"] = DateTime.Now.ToString("HH:mm");
            words["length"] = song.Length > TimeSpan.Zero ? $"{(int)song.Length.TotalMinutes}:{song.Length.Seconds:00}" : ""; // vuoto se il lettore non lo dice
            Set("hasArtist", string.IsNullOrWhiteSpace(song.Artist) ? 0 : 1);
            Set("hasAlbum", string.IsNullOrWhiteSpace(song.Album) ? 0 : 1);
            Set("otherAlbum", string.IsNullOrWhiteSpace(song.Album) || string.Equals(song.Album, song.Title, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1); // i singoli hanno spesso un album col loro stesso titolo
            Set("songLength", song.Length.TotalSeconds); // zero se il lettore non lo dice
            Set("songTime", SongTime.TotalSeconds);
        }

        TimeSpan SongTime
        {
            get
            {
                var now = song.Position + (DateTime.UtcNow - song.ReadAt);
                return song.Length > TimeSpan.Zero && now > song.Length ? song.Length : now;
            }
        }

        double Number(JsonObject from, string name, double otherwise) => from.TryGetValue(name, out var value) ? Number(value) : otherwise;

        double Number(object value)
        {
            switch (value)
            {
                case double number: return number;
                case bool yes: return yes ? 1 : 0;
                case string formula: return Formula.Of(formula, Find);
                default: throw new FormatException("manca un numero");
            }
        }

        double[] Numbers(JsonObject from, string name, int count)
        {
            var list = List(from, name).Select(Number).ToArray();
            return list.Length == count ? list : throw new FormatException($"\"{name}\" vuole {count} numeri");
        }

        /// <summary>Il valore di un nome in un calcolo. "title.length" è il numero di lettere, "name.width" la larghezza del livello con quell'id.</summary>
        double Find(string name)
        {
            if (numbers.TryGetValue(name, out var value)) return value;
            if (name.EndsWith(".length"))
            {
                var parts = name.Split('.');
                if (words.TryGetValue(parts[0], out var word)) return parts.Skip(1).Take(parts.Length - 2).Aggregate(word, Shape).Length;
            }
            throw new FormatException($"\"{name}\" non è un valore conosciuto");
        }

        static readonly Regex Braces = new Regex(@"\{([^{}]+)\}");

        string Fill(string text) => text.IndexOf('{') < 0 ? text : Braces.Replace(text, m =>
        {
            var parts = m.Groups[1].Value.Split('|');
            var name = parts[0].Trim();
            var word = words.TryGetValue(name, out var known) ? known : T.Find(name);
            if (word == null) return Formula.Of(m.Groups[1].Value, Find).ToString("0.###", CultureInfo.InvariantCulture);
            return parts.Skip(1).Aggregate(word, (w, how) => Shape(w, how.Trim()));
        });

        /// <summary>Le trasformazioni di un testo: {title|upper}, {artist|initials}, {title|head23}...</summary>
        static string Shape(string text, string how)
        {
            var number = Regex.Match(how, @"^(head|tail|pad)(\d+)$");
            if (number.Success)
            {
                int n = int.Parse(number.Groups[2].Value);
                if (number.Groups[1].Value == "pad") return text.PadRight(n);
                // Un testo più lungo di n si divide in due a uno spazio: head è l'inizio, tail il resto.
                int cut = text.Length > n ? text.LastIndexOf(' ', n) : -1;
                return number.Groups[1].Value == "head" ? cut > 0 ? text.Substring(0, cut) : text : cut > 0 ? text.Substring(cut + 1) : "";
            }
            switch (how)
            {
                case "upper": return text.ToUpper();
                case "lower": return text.ToLower();
                // L'ultima parola, e tutto quello che viene prima.
                case "end": return text.Trim().Split(' ').Last();
                case "start": var whole = text.Trim(); return whole.Substring(0, Math.Max(0, whole.LastIndexOf(' '))).TrimEnd(',', ' ');
                case "slug": return text.ToLowerInvariant().Replace(' ', '-');
                // Maiuscola solo la prima lettera di ogni parola.
                case "initials":
                    return new string(text.Select((c, i) => i == 0 || !char.IsLetterOrDigit(text[i - 1]) && text[i - 1] != '\'' && text[i - 1] != '’' ? char.ToUpper(c) : char.ToLower(c)).ToArray());
                default: throw new FormatException($"\"{how}\" non è una trasformazione di testo");
            }
        }

        static IEnumerable<string> Letters(string text)
        {
            var each = StringInfo.GetTextElementEnumerator(text);
            while (each.MoveNext()) yield return each.GetTextElement();
        }
    }
}
