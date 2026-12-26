using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Microsoft.Win32;

namespace NowTrax
{
    [DataContract]
    public sealed class Settings
    {
        [DataMember] public string Style;
        [DataMember] public bool Shuffle;         // uno stile diverso a ogni brano
        [DataMember] public List<StyleLook> Looks; // solo gli stili modificati
        [DataMember] public bool IgnoreBrowsers;
        [DataMember(EmitDefaultValue = false)] int Circle; // fino alla 0.3: 2 = immagine scelta
        // Fino alla 0.10 banner e popup si accendevano a parte.
        [DataMember(EmitDefaultValue = false, Name = "Banner")] bool? oldBanner;
        [DataMember(EmitDefaultValue = false, Name = "Popup")] bool oldPopup;
        [DataMember(EmitDefaultValue = false, Name = "PopupCorner")] Corner oldPopupCorner;
        // Fino alla 0.13 posizione, durata e dimensione erano uguali per tutti gli stili.
        [DataMember(EmitDefaultValue = false, Name = "BannerCorner")] Corner oldCorner;
        [DataMember(EmitDefaultValue = false, Name = "Scale")] double oldScale;
        // Fino alla 0.14 lo erano anche immagine e colore.
        [DataMember(EmitDefaultValue = false, Name = "Picture")] Picture oldPicture;
        [DataMember(EmitDefaultValue = false, Name = "Accent")] string oldAccent;
        [DataMember] public bool ActiveScreen;   // schermo della finestra in uso, invece di quello principale
        [DataMember] public bool ShowOnResume;
        [DataMember] public bool HotkeyOn;
        [DataMember] public List<string> SeenApps;
        [DataMember] public List<string> MutedApps;
        [DataMember] public bool SyncGames;       // lo stile segue il gioco aperto
        [DataMember] public List<GameLink> GameLinks;
        [DataMember] public List<string> Types; // il tipo scelto per gli stili che ne hanno più di uno
        [DataMember] public string Language;      // vuoto = quella di Windows
        [DataMember] int version;

        /// <summary>Il gioco aperto adesso, o null. Lo aggiorna GameWatcher e non viene salvato.</summary>
        public Game Game;

        /// <summary>I valori dello stile in uso: li riempie With, non vengono salvati.</summary>
        public Corner BannerCorner;
        public int OffsetX, OffsetY;
        public double Seconds, Scale;
        public Picture Picture;
        public string Accent;

        /// <summary>Le impostazioni da usare adesso: quelle scelte, o quelle del gioco aperto.</summary>
        public Settings Now()
        {
            if (SyncGames && Game != null) return With(Chosen(StyleCatalog.Get(Game.Style)));
            return Shuffle ? this : With(StyleCatalog.Get(Style)); // a caso, lo stile si saprà solo al momento di mostrarlo
        }

        /// <summary>Una copia che usa questo stile, con i valori scelti per lui.</summary>
        public Settings With(StyleInfo style)
        {
            var look = LookOf(style);
            var with = (Settings)MemberwiseClone();
            with.Shuffle = false;
            with.Style = style.Id;
            with.BannerCorner = look.Corner;
            with.OffsetX = look.OffsetX;
            with.OffsetY = look.OffsetY;
            with.Seconds = Math.Max(1, style.Seconds + look.Shift / 1000.0);
            with.Scale = look.Scale;
            with.Picture = look.Picture;
            with.Accent = look.Accent;
            return with;
        }

        public StyleLook LookOf(StyleInfo style) => Looks.Find(l => l.Style == style.Id) ?? StyleLook.Default(style);

        public bool IsEdited(StyleInfo style) => Looks.Exists(l => l.Style == style.Id);

        public void Edit(StyleInfo style, Action<StyleLook> change)
        {
            var look = LookOf(style);
            change(look);
            look.KeepInRange();
            Reset(style);
            if (!look.SameAs(StyleLook.Default(style))) Looks.Add(look);
        }

        public void Reset(StyleInfo style) => Looks.RemoveAll(l => l.Style == style.Id);

        /// <summary>Lo stile nel tipo scelto l'ultima volta, o nel primo.</summary>
        public StyleInfo Chosen(StyleInfo style) => StyleCatalog.Types(style).FirstOrDefault(i => Types.Contains(i.Id)) ?? StyleCatalog.Get(style.Family);

        public void ChooseType(StyleInfo type)
        {
            if (StyleCatalog.Types(type).Length < 2) return;
            Types.RemoveAll(id => StyleCatalog.Get(id).Family == type.Family);
            Types.Add(type.Id);
        }

        /// <summary>Al posto del banner va la notifica nativa di Windows.</summary>
        public bool UsesWindows => !Shuffle && Style == StyleCatalog.Windows;

        /// <summary>Cambia quando serve ricreare la notifica invece di aggiornarne il testo.</summary>
        public string Look => $"{Style}{BannerCorner}{Scale}{Accent}{Picture}{ActiveScreen}";

        /// <summary>L'immagine personalizzata dello stile in uso: la sua, o quella comune scelta con le versioni fino alla 0.14.</summary>
        public string CustomImage => File.Exists(OwnImage(Style)) ? OwnImage(Style) : SharedImage;
        public static string OwnImage(string style) => Path.Combine(Folder, "images", style.Replace('/', '-') + ".png");
        static string SharedImage => Path.Combine(Folder, "logo.png");

        public bool FirstRun { get; private set; }

        public Settings() { Defaults(); version = 9; }

        [OnDeserializing] void OnDeserializing(StreamingContext c) => Defaults();

        void Defaults()
        {
            Style = StyleCatalog.First; BannerCorner = Corner.TopLeft; Seconds = 6; Scale = 1;
            Accent = ""; IgnoreBrowsers = false;
            Picture = Picture.Cover; Shuffle = false; ActiveScreen = false; ShowOnResume = false; HotkeyOn = true;
            SeenApps = new List<string>(); MutedApps = new List<string>();
            SyncGames = true; GameLinks = new List<GameLink>(); Types = new List<string>(); Looks = new List<StyleLook>(); Language = "";
        }

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NowTrax");
        public static string FilePath => Path.Combine(Folder, "settings.json");

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    using (var f = File.OpenRead(FilePath))
                    {
                        var s = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(f);
                        s.Looks = (s.Looks ?? new List<StyleLook>()).FindAll(l => l != null);
                        s.Looks.ForEach(l => l.KeepInRange());
                        s.Types = s.Types ?? new List<string>();
                        s.GameLinks = (s.GameLinks ?? new List<GameLink>()).FindAll(g => g?.Program != null);
                        if (s.version < 8)
                        {
                            s.Style = Named(s.Style);
                            s.Looks.ForEach(l => l.Style = Named(l.Style));
                            s.GameLinks.ForEach(g => g.Style = Named(g.Style));
                            s.Types = s.Types.ConvertAll(Named);
                        }
                        if (s.version < 3)
                        {
                            if (File.Exists(SharedImage)) s.Circle = 2; // la 0.2 usava logo.png da sola
                        }
                        if (s.version < 4)
                        {
                            if (s.Circle == 2) s.oldPicture = Picture.Image;
                            s.Circle = 0; s.FirstRun = true;
                        }
                        if (s.version < 5)
                        {
                            // Chi teneva acceso solo il popup lo ritrova come stile, nello stesso angolo.
                            if (s.oldBanner == false && s.oldPopup) { s.Style = StyleCatalog.Popup; s.oldCorner = s.oldPopupCorner; s.Shuffle = s.SyncGames = false; }
                            s.oldBanner = null; s.oldPopup = false; s.oldPopupCorner = default;
                        }
                        if (s.version < 6)
                        {
                            // La dimensione valeva per tutti, il punto dello schermo solo per lo stile scelto.
                            if (s.oldScale > 0)
                                foreach (var style in StyleCatalog.All.Where(i => i.IsDrawn)) s.Edit(style, l => l.Scale = s.oldScale);
                            if (s.version >= 2 && s.Style != StyleCatalog.Windows) s.Edit(StyleCatalog.Get(s.Style), l => l.Corner = s.oldCorner);
                            s.oldCorner = default; s.oldScale = 0;
                        }
                        if (s.version < 7)
                        {
                            foreach (var style in StyleCatalog.All)
                                s.Edit(style, l => { if (style.HasPicture) l.Picture = s.oldPicture; if (style.HasColor) l.Accent = s.oldAccent ?? ""; });
                            s.oldPicture = default; s.oldAccent = null;
                        }
                        s.SeenApps = s.SeenApps ?? new List<string>();
                        s.MutedApps = s.MutedApps ?? new List<string>();
                        s.version = 9;
                        return s;
                    }
            }
            catch (Exception ex) { Log.Write("Impostazioni illeggibili, uso quelle predefinite", ex); }
            return new Settings { FirstRun = true };
        }

        /// <summary>Fino alla 0.20 gli stili erano salvati col loro numero in questo elenco.</summary>
        static readonly string[] Numbered =
        {
            "TraxPop", "MostWanted", "MostWantedMenu", "Underground", "Carbon", "Fifa06", "Fc26", "Vinyl", "Cassette", "Neon", "Led", "Terminal", "Pixel", "Minimal",
            "Ssx3", "Gt7", "Xbox360", "XboxOne", "Ps3", "Ps4", "Ps5", "Steam", "SteamClassic", "Minecraft", "Terraria", "GtaV", "GtaRadio", "SanAndreas", "Codec", "Zelda", "Pokemon",
            "Undertale", "AnimalCrossing", "EldenRing", "Skyrim", "FinalFantasy", "Persona", "Overwatch", "HollowKnight", "League", "Apex", "Windows", "Popup", "Underground2",
            "Forza", "ForzaCover", "Forza5", "Forza5Cover"
        };

        static string Named(string style) => int.TryParse(style, out var number) && number >= 0 && number < Numbered.Length ? Numbered[number] : style;

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                using (var f = File.Create(FilePath)) new DataContractJsonSerializer(typeof(Settings)).WriteObject(f, this);
            }
            catch (Exception ex) { Log.Write("Salvataggio impostazioni", ex); }
        }

        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static string RunCommand => "\"" + System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName + "\"";

        /// <summary>Se l'exe è stato spostato o aggiornato, l'avvio automatico deve puntare a quello nuovo.</summary>
        public static void RepairAutoStart()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (k?.GetValue("NowTrax") is string old && old != RunCommand) k.SetValue("NowTrax", RunCommand);
            }
            catch (Exception ex) { Log.Write("Avvio automatico", ex); }
        }

        public static bool StartWithWindows
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("NowTrax") != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("NowTrax", RunCommand);
                    else k.DeleteValue("NowTrax", false);
                }
            }
        }
    }
}
