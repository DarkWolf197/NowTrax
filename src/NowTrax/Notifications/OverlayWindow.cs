using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NowTrax
{
    /// <summary>
    /// Base per banner e popup: finestra trasparente sempre in primo piano, che lascia passare i clic
    /// e non ruba mai il focus al gioco o al programma in uso.
    /// </summary>
    public abstract class OverlayWindow : Window
    {
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal);
        ScreenArea screen;
        bool leaving;

        protected OverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            IsHitTestVisible = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            timer.Tick += (s, e) => Leave();
            Closed += (s, e) => timer.Stop();
        }

        /// <summary>Vero mentre si disegna una figura della galleria: niente movimento, si va subito allo stato finale.</summary>
        protected static bool Still { get; private set; }

        /// <summary>Il contenuto già entrato e fermo, pronto da fotografare.</summary>
        public static FrameworkElement Posed(Func<OverlayWindow> create)
        {
            Still = true;
            try
            {
                var w = create();
                var box = w.TakeContent();
                w.Close();
                return box;
            }
            finally { Still = false; }
        }

        public string TrackKey { get; protected set; }
        public abstract void SetCover(Track track);
        protected abstract void PlayIn();
        /// <summary>Avvia l'uscita e restituisce quanto dura.</summary>
        protected abstract TimeSpan PlayOut();

        protected static bool IsRight(Corner c) => c == Corner.TopRight || c == Corner.BottomRight;
        protected static bool IsBottom(Corner c) => c == Corner.BottomLeft || c == Corner.BottomRight || c == Corner.BottomCenter;
        protected static bool IsCentre(Corner c) => c == Corner.TopCenter || c == Corner.BottomCenter;

        /// <summary>Dove va una notifica dentro uno schermo grande w x h.</summary>
        public static Point Spot(Corner c, double w, double h, double width, double height, double edgeX, double edgeY) => new Point(
            IsCentre(c) ? (w - width) / 2 : IsRight(c) ? w - width - edgeX : edgeX,
            IsBottom(c) ? h - height - edgeY : edgeY);

        /// <summary>Vero se può passare a un altro brano senza uscire e rientrare.</summary>
        public virtual bool CanSwap => false;
        public bool IsLeaving => leaving;
        protected virtual void PlaySwap(Track track) { }

        public void Swap(Track track, double seconds)
        {
            TrackKey = track.Key;
            PlaySwap(track);
            Stay(seconds);
        }

        void Stay(double seconds)
        {
            timer.Stop();
            timer.Interval = TimeSpan.FromSeconds(seconds);
            timer.Start();
        }

        public void Present(ScreenArea screen, Placement place)
        {
            this.screen = screen;
            // Due volte: se il monitor ha un'altra scala, il primo spostamento fa ridimensionare la finestra a WPF.
            MoveTo(place);
            Show();
            MoveTo(place);
            PlayIn();
        }

        /// <summary>Mette il banner nel suo punto e fa ripartire il tempo che resta sullo schermo.</summary>
        public void MoveTo(Placement place)
        {
            var area = screen.WorkPixels;
            double k = screen.Scale, w = area.Width / k, h = area.Height / k;
            var spot = Spot(place.Corner, w, h, Width, Height, place.X, place.Y);
            // Per quanto lo si sposti, almeno metà del banner resta sullo schermo.
            if (place.OffsetX != 0) spot.X = Math.Max(-Width / 2, Math.Min(w - Width / 2, spot.X + place.OffsetX));
            if (place.OffsetY != 0) spot.Y = Math.Max(-Height / 2, Math.Min(h - Height / 2, spot.Y + place.OffsetY));
            const int NOSIZE = 1, NOACTIVATE = 0x10;
            SetWindowPos(new WindowInteropHelper(this).EnsureHandle(), TopMost, (int)Math.Round(area.Left + spot.X * k), (int)Math.Round(area.Top + spot.Y * k),
                         0, 0, NOSIZE | NOACTIVATE);
            Stay(place.Seconds);
        }

        /// <summary>Per le figure della galleria: stacca il contenuto dalla finestra, che non viene mai mostrata, e avvia l'entrata.</summary>
        public FrameworkElement TakeContent()
        {
            var content = (FrameworkElement)Content;
            content.SetValue(TextElement.FontFamilyProperty, FontFamily);
            content.SetValue(TextElement.FontStyleProperty, FontStyle);
            Content = null;
            var box = new Grid { Width = Width, Height = Height, IsHitTestVisible = false };
            box.Children.Add(content);
            PlayIn();
            return box;
        }

        public void Leave()
        {
            if (leaving) return;
            leaving = true;
            timer.Stop();
            var end = new DispatcherTimer(DispatcherPriority.Normal) { Interval = PlayOut() + TimeSpan.FromMilliseconds(40) };
            end.Tick += (s, e) => { end.Stop(); Close(); };
            end.Start();
        }

        protected static void Slide(TranslateTransform t, double from, double to, int delayMs, int ms, EasingMode mode)
        {
            t.X = Still ? to : from;
            if (Still) return;
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = new QuarticEase { EasingMode = mode }
            });
        }

        protected static void Fade(UIElement e, double from, double to, int delayMs, int ms)
        {
            e.Opacity = Still ? to : from;
            if (Still) return;
            e.BeginAnimation(OpacityProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs)
            });
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var h = new WindowInteropHelper(this).Handle;
            const int GWL_EXSTYLE = -20, TRANSPARENT = 0x20, TOOLWINDOW = 0x80, NOACTIVATE = 0x08000000;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | TRANSPARENT | TOOLWINDOW | NOACTIVATE);
        }

        static readonly IntPtr TopMost = new IntPtr(-1);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, int flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
    }
}
