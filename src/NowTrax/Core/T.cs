using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;

namespace NowTrax
{
    /// <summary>
    /// I testi del programma nella lingua scelta. Per aggiungere una lingua: un file in Lang e il suo codice in Languages.
    /// Nello XAML si scrive {local:T chiave}, nel codice T.Of("chiave").
    /// </summary>
    public sealed class T : MarkupExtension
    {
        public static readonly string[] Languages = { "it", "en", "fr", "de", "es", "pt" };

        static Dictionary<string, string> texts = new Dictionary<string, string>(), english = texts;
        readonly string key;

        /// <summary>La lingua in uso, come codice: "it".</summary>
        public static string Language { get; private set; } = "en";

        public T(string key) { this.key = key; }
        public override object ProvideValue(IServiceProvider services) => Of(key);

        /// <summary>Lingua vuota o sconosciuta = quella di Windows, e se non c'è inglese.</summary>
        public static void Load(string language)
        {
            if (Array.IndexOf(Languages, language) < 0) language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (Array.IndexOf(Languages, language) < 0) language = "en";
            Language = language;
            english = Read("en");
            texts = Read(language);
        }

        public static string Of(string key) => Find(key) ?? key;
        public static string Of(string key, params object[] values) => string.Format(Of(key), values);
        public static string Find(string key) => texts.TryGetValue(key, out var text) || english.TryGetValue(key, out text) ? text : null;

        /// <summary>Come si chiama una lingua nella lingua stessa.</summary>
        public static string NameOf(string language) => Read(language)["language"];

        static Dictionary<string, string> Read(string language)
        {
            var all = new Dictionary<string, string>();
            using (var r = new StreamReader(Application.GetResourceStream(new Uri($"pack://application:,,,/NowTrax;component/Assets/Lang/{language}.txt")).Stream))
                for (string line; (line = r.ReadLine()) != null;)
                {
                    int cut = line.IndexOf(" = ", StringComparison.Ordinal);
                    if (cut > 0) all[line.Substring(0, cut)] = line.Substring(cut + 3);
                }
            return all;
        }
    }
}
