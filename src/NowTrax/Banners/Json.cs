using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NowTrax
{
    /// <summary>Un oggetto JSON: { "nome": valore, ... }.</summary>
    public sealed class JsonObject : Dictionary<string, object>
    {
        public bool Has(string name) => ContainsKey(name);

        /// <summary>Il valore con quel nome, o quello di riserva se manca. Un valore di un altro genere è un errore.</summary>
        public T Get<T>(string name, T otherwise = default)
        {
            if (!TryGetValue(name, out var value) || value == null) return otherwise;
            return value is T right ? right : throw new FormatException($"il valore di \"{name}\" non è del genere giusto");
        }
    }

    /// <summary>
    /// Legge un file JSON. Gli oggetti diventano JsonObject, gli elenchi List&lt;object&gt;, i numeri double.
    /// Accetta anche i commenti // e una virgola di troppo in fondo, e negli errori dice la riga: questi file si scrivono a mano.
    /// </summary>
    public sealed class Json
    {
        readonly string text;
        int at;

        Json(string text) { this.text = text; }

        public static JsonObject Parse(string text)
        {
            var json = new Json(text);
            if (!(json.Value() is JsonObject all)) throw json.Error("il file deve cominciare con {");
            if (json.Next() != '\0') throw json.Error("c'è qualcosa dopo l'ultima }");
            return all;
        }

        FormatException Error(string what)
        {
            int line = 1;
            for (int i = 0; i < at && i < text.Length; i++) if (text[i] == '\n') line++;
            return new FormatException($"riga {line}: {what}");
        }

        /// <summary>Salta spazi e commenti e restituisce il carattere che viene dopo, senza passarlo.</summary>
        char Next()
        {
            while (at < text.Length)
            {
                if (char.IsWhiteSpace(text[at]) || text[at] == '\uFEFF') at++;
                else if (text[at] == '/' && at + 1 < text.Length && text[at + 1] == '/') while (at < text.Length && text[at] != '\n') at++;
                else return text[at];
            }
            return '\0';
        }

        object Value()
        {
            var c = Next();
            if (c == '{') return Object();
            if (c == '[') return List();
            if (c == '"') return String();
            int start = at;
            while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] == '-' || text[at] == '+' || text[at] == '.')) at++;
            var word = text.Substring(start, at - start);
            if (word == "true") return true;
            if (word == "false") return false;
            if (word == "null") return null;
            if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return number;
            at = start;
            throw Error(word == "" ? "manca un valore" : $"\"{word}\" non è un valore: i testi vanno tra virgolette");
        }

        JsonObject Object()
        {
            var all = new JsonObject();
            at++;
            while (Next() != '}')
            {
                if (Next() != '"') throw Error("mi aspettavo un nome tra virgolette, oppure }");
                var name = String();
                if (Next() != ':') throw Error($"dopo \"{name}\" mancano i due punti");
                at++;
                if (all.ContainsKey(name)) throw Error($"\"{name}\" c'è due volte");
                all[name] = Value();
                Separator('}');
            }
            at++;
            return all;
        }

        List<object> List()
        {
            var all = new List<object>();
            at++;
            while (Next() != ']')
            {
                all.Add(Value());
                Separator(']');
            }
            at++;
            return all;
        }

        void Separator(char end)
        {
            var c = Next();
            if (c == ',') at++;
            else if (c != end) throw Error($"manca una virgola, oppure {end}");
        }

        string String()
        {
            var b = new StringBuilder();
            for (at++; ; at++)
            {
                if (at >= text.Length || text[at] == '\n') throw Error("mancano le virgolette di chiusura");
                var c = text[at];
                if (c == '"') { at++; return b.ToString(); }
                if (c != '\\') { b.Append(c); continue; }
                if (++at >= text.Length) continue;
                switch (text[at])
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case '"': case '\\': case '/': b.Append(text[at]); break;
                    case 'u':
                        if (at + 4 >= text.Length || !int.TryParse(text.Substring(at + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                            throw Error("dopo \\u servono quattro cifre esadecimali");
                        b.Append((char)code);
                        at += 4;
                        break;
                    default: throw Error($"\\{text[at]} non esiste (per una barra scrivi \\\\)");
                }
            }
        }
    }
}
