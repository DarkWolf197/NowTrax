using System;

namespace NowTrax
{
    /// <summary>Da dove arrivano i brani. In produzione è MediaWatcher.</summary>
    public interface ITrackSource
    {
        event Action<Track> TrackStarted;
        event Action<Track> CoverArrived;
        Track Current { get; }
        /// <summary>Null se tutto va bene, altrimenti cosa non funziona.</summary>
        string Problem { get; }
        void Start();
    }
}
