using System;
using System.Collections.Generic;
using System.Linq;

namespace NowTrax
{
    /// <summary>Uno stile, letto dall'intestazione ("header") del suo file: nome, categoria, posizione e durata di partenza.</summary>
    public sealed class StyleInfo
    {
        /// <summary>Finisce nelle impostazioni salvate: se cambia, le modifiche fatte allo stile si perdono.</summary>
        public string Id;
        /// <summary>Lo stile principale della stessa cartella, che dà la scheda nella galleria. Uguale a Id se è lui.</summary>
        public string Family;
        /// <summary>Il file dello stile. Null per la notifica di Windows, che non ha un disegno.</summary>
        public string File;
        public string Category = "";
        public double Order = 1000; // dal più piccolo al più grande, dentro la categoria
        public bool HasPicture, HasColor;
        public Corner Home = Corner.TopLeft; // il punto in cui sta nel gioco, da cui parte
        public double X = 40, Y = 40; // distanza dai bordi su uno schermo alto 900
        public double Seconds = 6; // quanto resta nel gioco, dall'inizio dell'entrata all'inizio dell'uscita

        /// <summary>Un testo, oppure un oggetto con un testo per lingua.</summary>
        public object NameText, TypeText;

        public string Name => In(NameText) ?? T.Find("style." + Id) ?? Id;
        /// <summary>Il nome del tipo ("In gioco", "Menu"), o null se lo stile ne ha uno solo.</summary>
        public string Type => In(TypeText);
        public string FullName => Type == null ? Name : Name + " · " + Type;
        public bool IsDrawn => File != null;

        /// <summary>Cambia quando il file viene salvato di nuovo.</summary>
        public long Stamp => File == null ? 0 : System.IO.File.GetLastWriteTimeUtc(File).Ticks;

        public OverlayWindow Create(Track track, Settings settings, double screenHeight) => new StyleBanner(File, track, settings, screenHeight);

        static string In(object text)
        {
            if (!(text is JsonObject all)) return text as string;
            foreach (var language in new[] { T.Language, "en" })
                if (all.TryGetValue(language, out var name)) return name as string;
            return all.Values.OfType<string>().FirstOrDefault();
        }
    }
}
