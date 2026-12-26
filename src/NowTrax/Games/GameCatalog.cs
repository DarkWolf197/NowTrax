using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NowTrax
{
    /// <summary>Quale gioco è aperto, dal nome del programma e dal titolo della finestra. Il gioco non viene toccato.</summary>
    public static class GameCatalog
    {
        static Game G(string name, string style, string programs, string titles) =>
            new Game { Name = name, Style = style, Programs = Split(programs), Titles = Split(titles).Select(Plain).ToArray() };
        static string[] Split(string list) => list.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);

        // Underground sta prima di Most Wanted perché i due giochi hanno lo stesso programma, speed.exe: li distingue il titolo.
        static readonly Game Underground = G("Need for Speed Underground", "Underground", "", "Need for Speed Underground|NFS Underground");
        static readonly Game Underground2 = G("Need for Speed Underground 2", "Underground2", "speed2", "Need for Speed Underground 2|NFS Underground 2");

        public static readonly Game[] All =
        {
            Underground2, // prima del primo, che ha il nome contenuto nel suo
            Underground,
            G("Need for Speed Most Wanted (2005)", "MostWanted", "speed", "Need for Speed Most Wanted|NFS Most Wanted"),
            G("Need for Speed Carbon", "Carbon", "nfsc", "Need for Speed Carbon|NFS Carbon"),
            G("FIFA 06", "Fifa06", "fifa06|fifa2006", "FIFA 06|FIFA Soccer 06"),
            G("EA Sports FC", "Fc26", "fc24|fc25|fc26|fc27", "EA Sports FC 24|EA Sports FC 25|EA Sports FC 26|EA Sports FC 27"),
            G("Forza Horizon 6", "Forza", "forzahorizon6*", "Forza Horizon 6"),
            G("Forza Horizon 5", "Forza5", "forzahorizon5*|forzahorizon4*", "Forza Horizon 5|Forza Horizon 4"),
            G("Rocket League", "RocketLeague", "rocketleague", "Rocket League"),
            G("SSX 3", "Ssx3", "", "SSX 3"),
            G("Gran Turismo", "Gt7", "", "Gran Turismo|Gran Turismo 7"),
            G("Minecraft", "Minecraft", "minecraft.windows", "Minecraft|Minecraft for Windows"),
            G("Terraria", "Terraria", "terraria|tmodloader", "Terraria|tModLoader"),
            G("GTA V", "GtaRadio", "gta5|gta5_enhanced|fivem*", "Grand Theft Auto V"),
            G("GTA San Andreas", "SanAndreas", "gta_sa|gta-sa|sanandreas", "GTA San Andreas|Grand Theft Auto San Andreas"),
            G("Metal Gear Solid", "Codec", "metal gear solid*|mgsi|mgs2_sse|mgsvtpp|mgsgroundzeroes|mgsdelta*", "Metal Gear Solid"),
            G("Zelda", "Zelda", "soh|2ship", "Zelda|Ocarina of Time|Majora s Mask|Ship of Harkinian"),
            G("Pokémon", "Pokemon", "", "Pokemon"),
            G("Undertale", "Undertale", "undertale|deltarune", "Undertale|Deltarune"),
            G("Animal Crossing", "AnimalCrossing", "", "Animal Crossing"),
            G("Elden Ring", "EldenRing", "eldenring", "Elden Ring"),
            G("Skyrim", "Skyrim", "tesv|skyrimse|skyrimvr", "Skyrim|Skyrim Special Edition"),
            G("Final Fantasy VII", "FinalFantasy", "ff7|ff7_en|ff7_fr|ff7_de|ff7_es", "Final Fantasy VII"),
            G("Persona 5", "Persona", "p5r", "Persona 5|Persona 5 Royal"),
            G("Overwatch", "Overwatch", "overwatch", "Overwatch"),
            G("Hollow Knight", "HollowKnight", "hollow_knight|hollow knight*", "Hollow Knight|Hollow Knight Silksong"),
            G("League of Legends", "League", "league of legends", "League of Legends"),
            G("Apex Legends", "Apex", "r5apex*", "Apex Legends"),
        };

        /// <summary>Quando dall'emulatore non si capisce il gioco, resta lo stile della console.</summary>
        static readonly Game[] Consoles =
        {
            G("Xbox 360", "Xbox360", "xenia*", ""),
            G("PlayStation 3", "Ps3", "rpcs3", ""),
            G("PlayStation 4", "Ps4", "shadps4*", ""),
            G("PlayStation 5", "Ps5", "remoteplay|chiaki*", ""),
        };

        /// <summary>Programmi in cui il gioco si riconosce solo dal titolo: emulatori, Java (Minecraft) e .NET (tModLoader).</summary>
        static readonly string[] Hosts = Split("javaw|java|dotnet|pcsx2*|dolphin*|rpcs3|duckstation*|epsxe*|project64*|mupen64*|simple64*|rmg|ares|retroarch|mgba*|visualboyadvance*|" +
                                               "desmume*|melonds*|citra*|azahar*|lime3ds*|cemu*|ryujinx*|yuzu*|suyu*|eden|citron|xenia*|ppsspp*|shadps4*|xemu|emuhawk|remoteplay|chiaki*");

        /// <summary>Programmi con titoli scritti da altri (cartelle, pagine, brani, chat): il titolo non dice nulla.</summary>
        static readonly string[] Strangers = Split("explorer|spotify|discord*|steam|steamwebhelper|epicgameslauncher|notepad*|winword|code|vlc|obs64|nowtrax*|traxpop*");

        static bool Fits(string[] patterns, string program) => patterns.Any(p =>
            p.EndsWith("*") ? program.StartsWith(p.TrimEnd('*'), StringComparison.OrdinalIgnoreCase) : program.Equals(p, StringComparison.OrdinalIgnoreCase));

        /// <summary>Il gioco di questa finestra, o null. program è il nome senza .exe.</summary>
        public static Game Match(string program, string title, IEnumerable<GameLink> own)
        {
            var link = own.FirstOrDefault(l => l.Program.Equals(program, StringComparison.OrdinalIgnoreCase));
            if (link != null) return new Game { Name = link.Name, Style = link.Style };

            var plain = Plain(title);
            if (program.Equals("speed", StringComparison.OrdinalIgnoreCase) && Has(plain, "underground")) return Underground;
            var game = All.FirstOrDefault(g => Fits(g.Programs, program));
            if (game != null) return game;
            if (Fits(Hosts, program))
                return All.FirstOrDefault(g => g.Titles.Any(t => Has(plain, t))) ?? Consoles.FirstOrDefault(g => Fits(g.Programs, program));
            if (Fits(Strangers, program) || AppNames.IsBrowser(program)) return null;
            return All.FirstOrDefault(g => g.Titles.Contains(plain));
        }

        /// <summary>Vero per i pezzi di Windows e per NowTrax stesso, sempre aperti: collegarli a uno stile non avrebbe senso.</summary>
        public static bool IsShell(string program) =>
            Fits(Split("explorer|nowtrax*|traxpop*|applicationframehost|textinputhost|systemsettings|shellexperiencehost|searchhost|startmenuexperiencehost|taskmgr"), program);

        static bool Has(string plain, string words) => (" " + plain + " ").Contains(" " + words + " ");

        /// <summary>Solo lettere minuscole senza accenti e numeri, separati da uno spazio: "Need for Speed™: Carbon" = "need for speed carbon".</summary>
        static string Plain(string text)
        {
            var b = new StringBuilder();
            foreach (var c in (text ?? "").Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '™' || c == '®' || c == '©') continue;
                if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
                else if (b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' ');
            }
            return b.ToString().Trim();
        }
    }
}
