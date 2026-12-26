using System.Runtime.Serialization;

namespace NowTrax
{
    /// <summary>Un gioco aggiunto dall'utente: con quel programma aperto si usa quello stile.</summary>
    [DataContract]
    public sealed class GameLink
    {
        [DataMember] public string Program, Name;
        [DataMember] public string Style;
    }
}
