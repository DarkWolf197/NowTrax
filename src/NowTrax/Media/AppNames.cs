using System;
using System.Linq;

namespace NowTrax
{
    public static class AppNames
    {
        static readonly (string part, string name, bool browser)[] Known =
        {
            ("spotify", "Spotify", false),
            ("applemusic", "Apple Music", false),
            ("itunes", "iTunes", false),
            ("tidal", "TIDAL", false),
            ("deezer", "Deezer", false),
            ("amazonmusic", "Amazon Music", false),
            ("zunemusic", "Media Player", false),
            ("foobar2000", "foobar2000", false),
            ("musicbee", "MusicBee", false),
            ("aimp", "AIMP", false),
            ("vlc", "VLC", false),
            ("msedge", "Edge", true),
            ("chrome", "Chrome", true),
            ("firefox", "Firefox", true),
            ("308046b0af4a39cb", "Firefox", true), // id di Firefox installato in modo standard
            ("brave", "Brave", true),
            ("opera", "Opera", true),
            ("vivaldi", "Vivaldi", true),
        };

        static (string part, string name, bool browser) Find(string id) =>
            Known.FirstOrDefault(k => id.IndexOf(k.part, StringComparison.OrdinalIgnoreCase) >= 0);

        public static bool IsBrowser(string id) => Find(id).browser;

        public static string Friendly(string id)
        {
            var known = Find(id).name;
            if (known != null) return known;
            var name = id.Split('!')[0].Split('_')[0].Split('\\').Last();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            return name.Split('.').Last();
        }
    }
}
