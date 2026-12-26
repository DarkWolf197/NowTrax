using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace NowTrax
{
    /// <summary>
    /// Legge i brani dai controlli multimediali di Windows (gli stessi del pannello volume),
    /// quindi funziona con Spotify e con ogni altro lettore che li usa, senza login né API.
    /// Tutto gira sul thread dell'interfaccia: gli eventi di Windows chiedono solo una nuova lettura.
    /// </summary>
    public sealed class MediaWatcher : ITrackSource
    {
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        readonly Settings settings;
        readonly DispatcherTimer debounce, poll;
        readonly List<Session> hooked = new List<Session>();
        readonly Dictionary<string, Track> announced = new Dictionary<string, Track>();
        Manager manager;
        bool scanning, scanAgain;

        public event Action<Track> TrackStarted;
        public event Action<Track> CoverArrived;
        public Track Current { get; private set; }
        public string Problem { get; private set; }

        public MediaWatcher(Settings settings)
        {
            this.settings = settings;
            // I lettori aggiornano titolo, artista e copertina in più passi: aspettiamo che finiscano.
            debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            debounce.Tick += (s, e) => { debounce.Stop(); Scan(); };
            // Rete di sicurezza, se un lettore non manda gli eventi.
            poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            poll.Tick += (s, e) => Scan();
        }

        public async void Start()
        {
            try
            {
                manager = await Manager.RequestAsync();
                manager.SessionsChanged += (s, e) => ui.BeginInvoke(new Action(() => { Hook(); RequestScan(); }));
                Hook();
                Problem = null;
                poll.Start();
                RequestScan();
            }
            catch (Exception ex)
            {
                // Può succedere appena acceso il PC: riprova finché Windows non è pronto.
                if (Problem == null) Log.Write("Controlli multimediali non disponibili", ex);
                Problem = T.Of("now.problem");
                var retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
                retry.Tick += (s, e) => { retry.Stop(); Start(); };
                retry.Start();
            }
        }

        void RequestScan() { debounce.Stop(); debounce.Start(); }

        void OnProperties(Session s, MediaPropertiesChangedEventArgs e) => ui.BeginInvoke(new Action(RequestScan));
        void OnPlayback(Session s, PlaybackInfoChangedEventArgs e) => ui.BeginInvoke(new Action(RequestScan));

        void Hook()
        {
            foreach (var s in hooked)
            {
                try { s.MediaPropertiesChanged -= OnProperties; s.PlaybackInfoChanged -= OnPlayback; }
                catch { /* sessione già chiusa */ }
            }
            hooked.Clear();
            try
            {
                foreach (var s in manager.GetSessions())
                {
                    s.MediaPropertiesChanged += OnProperties;
                    s.PlaybackInfoChanged += OnPlayback;
                    hooked.Add(s);
                }
            }
            catch (Exception ex) { Log.Write("Lettura sessioni", ex); }
        }

        async void Scan()
        {
            if (scanning) { scanAgain = true; return; }
            scanning = true;
            try
            {
                var present = new HashSet<string>();
                Track playing = null;
                foreach (var session in hooked.ToArray())
                {
                    try { playing = await Read(session, present) ?? playing; }
                    catch (Exception ex)
                    {
                        // Sessione che si chiude durante la lettura: conserva ciò che era già stato annunciato.
                        Keep(SafeId(session), present);
                        Log.Write("Lettura brano", ex);
                    }
                }
                Current = playing;
                foreach (var old in announced.Keys.Where(k => !present.Contains(k)).ToList()) announced.Remove(old);
            }
            finally
            {
                scanning = false;
                if (scanAgain) { scanAgain = false; RequestScan(); }
            }
        }

        static string SafeId(Session s) { try { return s.SourceAppUserModelId ?? ""; } catch { return ""; } }

        void Keep(string app, HashSet<string> present)
        {
            foreach (var k in announced.Keys) if (k.StartsWith(app + "\n")) present.Add(k);
        }

        /// <summary>Restituisce il brano se la sessione sta suonando, altrimenti null.</summary>
        async Task<Track> Read(Session session, HashSet<string> present)
        {
            var id = session.SourceAppUserModelId ?? "";
            if (settings.IgnoreBrowsers && AppNames.IsBrowser(id)) return null;
            var app = AppNames.Friendly(id);
            if (!settings.SeenApps.Contains(app)) { settings.SeenApps.Add(app); settings.Save(); }
            if (settings.MutedApps.Contains(app)) return null;

            var p = await session.TryGetMediaPropertiesAsync();
            if (p == null || string.IsNullOrWhiteSpace(p.Title)) { Keep(id, present); return null; }

            var key = id + "\n" + p.Title + "\n" + p.Artist;
            present.Add(key);
            if (session.GetPlaybackInfo()?.PlaybackStatus != Status.Playing)
            {
                if (announced.TryGetValue(key, out var stopped)) stopped.WasPaused = true;
                return null;
            }

            if (announced.TryGetValue(key, out var known))
            {
                if (known.WasPaused)
                {
                    known.WasPaused = false;
                    if (settings.ShowOnResume) TrackStarted?.Invoke(known);
                }
                if (known.Cover == null && (known.Cover = await ReadCover(p, id)) != null) CoverArrived?.Invoke(known);
                return known;
            }

            var track = new Track
            {
                Key = key,
                Title = p.Title.Trim(),
                Artist = string.IsNullOrWhiteSpace(p.Artist) ? p.AlbumArtist : p.Artist,
                Album = p.AlbumTitle,
                App = app,
                Cover = await ReadCover(p, id)
            };
            try
            {
                var time = session.GetTimelineProperties();
                track.Position = time.Position;
                track.Length = time.EndTime - time.StartTime;
                // La posizione è di quando il lettore l'ha comunicata: aggiungiamo il tempo passato, se è credibile.
                var age = DateTimeOffset.UtcNow - time.LastUpdatedTime;
                if (age > TimeSpan.Zero && age < track.Length) track.ReadAt -= age;
            }
            catch (Exception ex) { Log.Write("Durata del brano", ex); }
            announced[key] = track;
            TrackStarted?.Invoke(track);
            return track;
        }

        static async Task<BitmapSource> ReadCover(GlobalSystemMediaTransportControlsSessionMediaProperties p, string id)
        {
            if (p.Thumbnail == null) return null;
            try
            {
                var buffer = new MemoryStream();
                using (var source = await p.Thumbnail.OpenReadAsync())
                using (var stream = source.AsStreamForRead())
                    await stream.CopyToAsync(buffer);
                if (buffer.Length == 0) return null;
                buffer.Position = 0;
                return CoverArt.Load(buffer, id.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0);
            }
            catch (Exception ex) { Log.Write("Copertina", ex); return null; }
        }
    }
}
