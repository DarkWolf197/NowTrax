using System;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace NowTrax
{
    /// <summary>La notifica normale di Windows. Aspetto, punto dello schermo e durata li decide Windows.</summary>
    public sealed class WindowsNotification
    {
        /// <summary>Il nome con cui Windows riconosce chi manda la notifica: senza, un programma non installato non può mandarne.</summary>
        const string AppId = "NowTrax.NowPlaying";

        Settings settings; // quelle dello stile, al momento della notifica
        readonly DispatcherTimer coverWait = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(900) };
        Track waiting;
        bool registered;

        static string Folder => Path.Combine(Settings.Folder, "toast");

        public WindowsNotification()
        {
            coverWait.Tick += (s, e) => Send();
        }

        /// <summary>Una notifica già a schermo non si può completare, quindi una copertina in ritardo si aspetta un momento.</summary>
        public void Show(Track track, Settings now)
        {
            settings = now;
            waiting = track;
            if (track.Cover == null && settings.Picture == Picture.Cover) { coverWait.Stop(); coverWait.Start(); }
            else Send();
        }

        public void CoverArrived(Track track)
        {
            if (coverWait.IsEnabled && waiting?.Key == track.Key) Send();
        }

        /// <summary>Vero se l'utente, o chi gestisce il PC, ha spento le notifiche di Windows o quelle di NowTrax.</summary>
        public static bool TurnedOff
        {
            get
            {
                try { return ToastNotificationManager.CreateToastNotifier(AppId).Setting != NotificationSetting.Enabled; }
                catch (Exception) { return false; } // prima della prima notifica Windows può non conoscere ancora NowTrax
            }
        }

        void Send()
        {
            coverWait.Stop();
            var track = waiting;
            waiting = null;
            try
            {
                Register();
                var xml = new XmlDocument();
                xml.LoadXml(Content(track, SavePicture(track)));
                // Stesso Tag: nel centro notifiche resta solo il brano attuale, e per poco.
                var toast = new ToastNotification(xml) { Tag = "track", Group = "NowTrax", ExpirationTime = DateTimeOffset.Now.AddMinutes(5) };
                ToastNotificationManager.CreateToastNotifier(AppId).Show(toast);
            }
            catch (Exception ex) { Log.Write("Notifica di Windows", ex); }
            MemoryCare.Rest();
        }

        static string Content(Track track, string picture) =>
            new XElement("toast",
                new XElement("visual", new XElement("binding", new XAttribute("template", "ToastGeneric"),
                    new XElement("text", new XAttribute("hint-maxLines", "1"), track.Title),
                    string.IsNullOrWhiteSpace(track.Artist) ? null : new XElement("text", track.Artist),
                    new XElement("text", new XAttribute("placement", "attribution"), string.IsNullOrWhiteSpace(track.Album) ? track.App : track.App + " · " + track.Album),
                    new XElement("image", new XAttribute("placement", "appLogoOverride"), new XAttribute("src", new Uri(picture).AbsoluteUri)))),
                new XElement("audio", new XAttribute("silent", "true"))).ToString(SaveOptions.DisableFormatting);

        /// <summary>Windows legge l'immagine da un file, anche dopo un po': ogni brano ha il suo e si tengono gli ultimi tre.</summary>
        string SavePicture(Track track)
        {
            Directory.CreateDirectory(Folder);
            foreach (var old in new DirectoryInfo(Folder).GetFiles("cover-*.png").OrderByDescending(f => f.LastWriteTimeUtc).Skip(2))
                try { old.Delete(); } catch (IOException) { /* la sta ancora leggendo Windows */ }
            var path = Path.Combine(Folder, $"cover-{DateTime.UtcNow.Ticks}.png");
            Save(Art.Square(track, settings), path);
            return path;
        }

        void Register()
        {
            if (registered) return;
            Directory.CreateDirectory(Folder);
            var icon = Path.Combine(Folder, "icon.png");
            Save(Art.LogoTile(96, true), icon);
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppId))
            {
                key.SetValue("DisplayName", "NowTrax");
                key.SetValue("IconUri", icon);
            }
            registered = true;
        }

        static void Save(BitmapSource image, string path)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(path)) png.Save(file);
        }
    }
}
