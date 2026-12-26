using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace NowTrax
{
    /// <summary>
    /// NowTrax passa quasi tutto il tempo fermo vicino all'orologio. Quando non c'è più niente a schermo
    /// butta via quello che è servito per disegnare e restituisce la memoria a Windows.
    /// </summary>
    public static class MemoryCare
    {
        static DispatcherTimer wait;

        /// <summary>Da chiamare quando si chiude una finestra o esce una notifica: agisce dopo qualche secondo di calma.</summary>
        public static void Rest()
        {
            if (wait == null)
            {
                wait = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(4) };
                wait.Tick += (s, e) =>
                {
                    wait.Stop();
                    // Con qualcosa ancora a schermo non serve riprovare: alla sua chiusura Rest viene richiamato.
                    if (!Application.Current.Windows.Cast<Window>().Any(w => w.IsVisible)) Task.Run(Release);
                };
            }
            wait.Stop();
            wait.Start();
        }

        static void Release()
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
            GC.WaitForPendingFinalizers(); // le immagini di WPF tengono la memoria vera fuori dal .NET
            GC.Collect();
            using (var me = Process.GetCurrentProcess()) SetProcessWorkingSetSize(me.Handle, new IntPtr(-1), new IntPtr(-1));
        }

        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
    }
}
