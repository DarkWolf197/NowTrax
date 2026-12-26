using System;
using System.Runtime.Serialization;

namespace NowTrax
{
    /// <summary>Posizione, durata, dimensione, immagine e colore di uno stile, decisi dall'utente.</summary>
    [DataContract]
    public sealed class StyleLook
    {
        [DataMember] public string Style;
        [DataMember] public Corner Corner;
        [DataMember] public int Shift; // millisecondi in più o in meno della durata originale
        [DataMember] public int OffsetX, OffsetY; // spostamento dal punto scelto, verso destra e verso il basso, su uno schermo alto 900
        [DataMember] public double Scale;
        [DataMember] public Picture Picture;
        [DataMember] public string Accent = ""; // vuoto = dalla copertina, altrimenti #RRGGBB

        public const int MaxShift = 5000, MaxOffsetX = 800, MaxOffsetY = 450;
        public const double MinScale = 0.4, MaxScale = 1.6;

        /// <summary>Come nasce lo stile, prima di ogni modifica.</summary>
        public static StyleLook Default(StyleInfo style) => new StyleLook { Style = style.Id, Corner = style.Home, Scale = 1 };

        [OnDeserializing] void OnDeserializing(StreamingContext c) => Accent = ""; // manca nei file della 0.14

        public bool SameAs(StyleLook other) => Corner == other.Corner && Shift == other.Shift && OffsetX == other.OffsetX && OffsetY == other.OffsetY &&
                                               Scale == other.Scale && Picture == other.Picture && Accent == other.Accent;

        public void KeepInRange()
        {
            Shift = Math.Max(-MaxShift, Math.Min(MaxShift, Shift));
            OffsetX = Math.Max(-MaxOffsetX, Math.Min(MaxOffsetX, OffsetX));
            OffsetY = Math.Max(-MaxOffsetY, Math.Min(MaxOffsetY, OffsetY));
            Scale = Math.Max(MinScale, Math.Min(MaxScale, Scale));
        }
    }
}
