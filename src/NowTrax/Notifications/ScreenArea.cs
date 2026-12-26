using System;
using System.Runtime.InteropServices;
using System.Windows;
using Forms = System.Windows.Forms;

namespace NowTrax
{
    /// <summary>Lo schermo su cui mostrare le notifiche. Le misure in pixel fisici funzionano anche con monitor a scale diverse.</summary>
    public sealed class ScreenArea
    {
        public Rect WorkPixels;
        public double Scale = 1;
        /// <summary>Altezza dello schermo in unità WPF: serve agli stili che copiano le proporzioni di un gioco.</summary>
        public double Height = 900;

        public static ScreenArea Pick(bool activeScreen)
        {
            var screen = activeScreen ? Forms.Screen.FromHandle(GetForegroundWindow()) : Forms.Screen.PrimaryScreen;
            var w = screen.WorkingArea;
            var area = new ScreenArea { WorkPixels = new Rect(w.X, w.Y, w.Width, w.Height) };
            try
            {
                var centre = new POINT { X = screen.Bounds.X + screen.Bounds.Width / 2, Y = screen.Bounds.Y + screen.Bounds.Height / 2 };
                if (GetDpiForMonitor(MonitorFromPoint(centre, 2), 0, out var dpi, out _) == 0 && dpi > 0) area.Scale = dpi / 96.0;
            }
            catch (Exception ex) { Log.Write("Scala dello schermo", ex); }
            area.Height = screen.Bounds.Height / area.Scale;
            return area;
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, int flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    }
}
