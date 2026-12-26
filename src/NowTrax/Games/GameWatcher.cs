using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace NowTrax
{
    /// <summary>
    /// Ogni due secondi guarda quali finestre sono aperte e se una è di un gioco conosciuto.
    /// Legge solo l'elenco dei programmi e i titoli delle finestre: non apre il processo del gioco, così non disturba gli anti-cheat.
    /// </summary>
    public sealed class GameWatcher
    {
        public struct OpenWindow { public string Program, Title; }

        readonly Settings settings;
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(2) };
        bool looking;

        public GameWatcher(Settings settings)
        {
            this.settings = settings;
            timer.Tick += (s, e) => Look();
        }

        public void Start() { Look(); timer.Start(); }

        public async void Look()
        {
            if (!settings.SyncGames) { settings.Game = null; return; }
            if (looking) return;
            looking = true;
            try
            {
                var own = settings.GameLinks.ToArray();
                settings.Game = await Task.Run(() => Windows().Select(w => GameCatalog.Match(w.Program, w.Title, own)).FirstOrDefault(g => g != null));
            }
            catch (Exception ex) { Log.Write("Ricerca del gioco", ex); }
            finally { looking = false; }
        }

        /// <summary>Le finestre visibili con un titolo, da quella davanti a quella più indietro.</summary>
        public static List<OpenWindow> Windows()
        {
            var programs = new Dictionary<uint, string>();
            foreach (var p in Process.GetProcesses())
                using (p)
                    try { programs[(uint)p.Id] = p.ProcessName; }
                    catch (InvalidOperationException) { /* chiuso nel frattempo */ }

            var found = new List<OpenWindow>();
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h)) return true;
                var title = new StringBuilder(256);
                if (GetWindowText(h, title, title.Capacity) == 0) return true;
                GetWindowThreadProcessId(h, out var id);
                if (programs.TryGetValue(id, out var program)) found.Add(new OpenWindow { Program = program, Title = title.ToString() });
                return true;
            }, IntPtr.Zero);
            return found;
        }

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    }
}
