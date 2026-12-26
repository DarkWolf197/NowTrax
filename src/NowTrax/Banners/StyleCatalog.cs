using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NowTrax
{
    /// <summary>
    /// L'elenco degli stili: uno per ogni file .json dentro le cartelle di styles. I file della stessa cartella sono i tipi dello stesso stile.
    /// Per aggiungere uno stile basta una cartella nuova, senza toccare il codice.
    /// </summary>
    public static class StyleCatalog
    {
        /// <summary>La notifica nativa: la disegna Windows, quindi non ha un file.</summary>
        public const string Windows = "Windows";
        public const string First = "MostWanted", Popup = "Popup";

        public static string Folder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "styles");

        /// <summary>Le categorie nell'ordine della galleria; quelle inventate da chi scrive uno stile vengono dopo.</summary>
        static readonly string[] Categories = { "Apps and Launchers", "Consoles", "Games", "Default" };

        /// <summary>Tutti gli stili, nell'ordine della galleria.</summary>
        public static readonly StyleInfo[] All = Load();

        /// <summary>Gli stili che NowTrax disegna, un solo tipo per ognuno: sono le schede sotto i titoli della galleria.</summary>
        public static readonly StyleInfo[] Cards = All.Where(i => i.IsDrawn && i.Family == i.Id).ToArray();

        public static double Zoom(Settings s, double screenHeight) => screenHeight / 900 * s.Scale;

        /// <summary>I tipi tra cui scegliere per uno stile, lui compreso.</summary>
        public static StyleInfo[] Types(StyleInfo style) => All.Where(i => i.Family == style.Family).ToArray();

        public static StyleInfo Get(string id) => Find(id) ?? Find(First) ?? Cards.FirstOrDefault() ?? All[0];
        static StyleInfo Find(string id) => All.FirstOrDefault(i => i.Id == id);

        static StyleInfo[] Load()
        {
            var found = new List<StyleInfo>();
            if (Directory.Exists(Folder))
                foreach (var folder in Directory.GetDirectories(Folder))
                {
                    var types = Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Select(Read).OrderBy(i => i.Order).ToList();
                    foreach (var style in types)
                    {
                        // Una cartella copiata per farne uno stile nuovo ha ancora l'id di quella di partenza.
                        if (style.Id == Windows || found.Any(i => i.Id == style.Id)) style.Id = NameOf(style.File);
                        style.Family = types[0].Id;
                        found.Add(style);
                    }
                }
            int Place(string category) { var i = Array.FindIndex(Categories, c => Same(c, category)); return i < 0 ? Categories.Length : i; }
            return new[] { new StyleInfo { Id = Windows, Family = Windows, HasPicture = true } }
                .Concat(found.OrderBy(i => Place(i.Category)).ThenBy(i => i.Category, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Order).ThenBy(i => i.Family)).ToArray();
        }

        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>"steam/classic" per il file styles/steam/classic.json.</summary>
        public static string NameOf(string file) => Path.GetFileName(Path.GetDirectoryName(file)) + "/" + Path.GetFileNameWithoutExtension(file);

        static StyleInfo Read(string file)
        {
            var style = new StyleInfo { File = file, Id = NameOf(file), Category = "Default" };
            try
            {
                var all = Json.Parse(File.ReadAllText(file));
                var header = all.Get<JsonObject>("header") ?? throw new FormatException("manca \"header\"");
                style.Id = header.Get<string>("id") ?? style.Id;
                style.NameText = header.Get<object>("name");
                style.TypeText = header.Get<object>("type");
                style.Category = header.Get<string>("category") ?? style.Category;
                style.Order = header.Get("order", style.Order);
                style.HasPicture = header.Get("picture", false);
                style.HasColor = header.Get("color", false);
                style.Seconds = all.Get("seconds", style.Seconds);
                if (all.Get<JsonObject>("position") is JsonObject at)
                {
                    var corner = at.Get<string>("corner") ?? "TopLeft";
                    if (!Enum.TryParse(corner, true, out style.Home)) throw new FormatException($"\"{corner}\" non è un punto dello schermo");
                    style.X = at.Get("x", style.X);
                    style.Y = at.Get("y", style.Y);
                }
            }
            catch (Exception ex) { Log.Write("Stile " + file, ex); } // resta nella galleria: il suo banner dirà cosa non va
            return style;
        }

        static readonly Random random = new Random();
        static string last;

        /// <summary>Uno stile disegnato a caso, mai due volte di fila lo stesso.</summary>
        public static StyleInfo Surprise()
        {
            var others = Cards.Where(i => i.Id != last).ToArray();
            var pick = others.Length == 0 ? Get(last) : others[random.Next(others.Length)];
            last = pick.Id;
            return pick;
        }
    }
}
