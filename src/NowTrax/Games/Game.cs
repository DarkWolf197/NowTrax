namespace NowTrax
{
    /// <summary>Un gioco e lo stile che gli corrisponde.</summary>
    public sealed class Game
    {
        public string Name;
        public string Style;
        /// <summary>Nomi dei programmi senza .exe; con * finale basta l'inizio.</summary>
        public string[] Programs = { };
        /// <summary>Titoli della finestra: esatti per un programma qualsiasi, contenuti nel titolo per gli emulatori.</summary>
        public string[] Titles = { };
    }
}
