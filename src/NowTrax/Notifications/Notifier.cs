using System;
using System.Windows.Threading;

namespace NowTrax
{
    /// <summary>Per ogni brano mostra il banner dello stile in uso, o la notifica di Windows.</summary>
    public sealed class Notifier
    {
        readonly Settings settings;
        readonly WindowsNotification windows = new WindowsNotification();
        readonly DispatcherTimer next = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(50) };
        OverlayWindow open;
        Track pending;
        string look;

        public bool Paused;

        public Notifier(Settings settings)
        {
            this.settings = settings;
            // Il banner nuovo entra solo quando il vecchio ha finito di uscire, così non si sovrappongono.
            next.Tick += (s, e) => { if (open != null) return; next.Stop(); Open(pending); };
        }

        public void Show(Track track)
        {
            var now = settings.Now();
            if (now.UsesWindows)
            {
                next.Stop();
                open?.Leave();
                windows.Show(track, now);
                return;
            }

            pending = track;
            if (next.IsEnabled) return; // sta già uscendo il brano precedente: entrerà direttamente l'ultimo
            if (open == null) { Open(track); return; }

            // Cambio di brano con il banner ancora a schermo: se lo stile lo permette, cambia solo il contenuto.
            if (!open.IsLeaving && !now.Shuffle && look == now.Look && open.CanSwap) { open.Swap(track, now.Seconds); return; }
            open.Leave();
            next.Start();
        }

        public void UpdateCover(Track track)
        {
            if (open?.TrackKey == track.Key) open.SetCover(track);
            windows.CoverArrived(track);
        }

        void Open(Track track)
        {
            var now = settings.Now();
            if (now.UsesWindows) return; // scelta mentre il banner di prima usciva: non c'è un banner da aprire
            look = now.Look;
            var screen = ScreenArea.Pick(settings.ActiveScreen);
            var place = Placement.For(track, now, screen.Height);
            open = place.Window;
            open.Closed += (s, e) => { open = null; MemoryCare.Rest(); };
            open.Present(screen, place);
        }

        /// <summary>Mentre si regola lo spostamento, il banner aperto segue il cursore; se non ce n'è uno, compare.</summary>
        public void Follow(Track track)
        {
            var now = settings.Now();
            if (open == null || open.IsLeaving || next.IsEnabled || look != now.Look) Show(track);
            else open.MoveTo(Placement.Where(now, ScreenArea.Pick(settings.ActiveScreen).Height));
        }
    }
}
