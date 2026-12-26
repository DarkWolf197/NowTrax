using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace NowTrax
{
    /// <summary>Scorciatoia globale Ctrl+Alt+M: rimostra il brano attuale anche mentre si gioca.</summary>
    public sealed class Hotkey : IDisposable
    {
        const int Id = 1, WM_HOTKEY = 0x312, ALT = 1, CTRL = 2, NOREPEAT = 0x4000;
        readonly HwndSource window;
        readonly Action pressed;
        bool active;

        public Hotkey(Action pressed)
        {
            this.pressed = pressed;
            window = new HwndSource(new HwndSourceParameters("NowTrax.Hotkey") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            window.AddHook(Hook);
        }

        /// <summary>Restituisce false se la combinazione è già usata da un altro programma.</summary>
        public bool Set(bool on)
        {
            if (active) { UnregisterHotKey(window.Handle, Id); active = false; }
            if (on) active = RegisterHotKey(window.Handle, Id, CTRL | ALT | NOREPEAT, 'M');
            return active == on;
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == WM_HOTKEY) { handled = true; pressed(); }
            return IntPtr.Zero;
        }

        public void Dispose() { Set(false); window.Dispose(); }

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, int modifiers, int key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    }
}
