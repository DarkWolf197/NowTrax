using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace NowTrax
{
    /// <summary>I valori di Theme.xaml per il codice.</summary>
    public static class Theme
    {
        static T Get<T>(string key) => (T)Application.Current.Resources[key];

        public static Color Color(string key) => Get<SolidColorBrush>(key).Color;
        public static double Number(string key) => Get<double>(key);
        public static Thickness Space(string key) => Get<Thickness>(key);
        public static GridLength Width(string key) => Get<GridLength>(key);

        /// <summary>Lo stesso colore per il menu dell'icona, che è di Windows Forms.</summary>
        public static System.Drawing.Color Drawing(string key) { var c = Color(key); return System.Drawing.Color.FromArgb(c.R, c.G, c.B); }

        public static FontFamily Font { get; } = new FontFamily(new Uri(Fonts.Folder + Path.DirectorySeparatorChar), Get<string>("FontNames"));

        /// <summary>Chi in Windows ha spento le animazioni non le vuole nemmeno qui.</summary>
        public static void FollowWindows()
        {
            if (!SystemParameters.ClientAreaAnimation) Application.Current.Resources["Quick"] = new Duration(TimeSpan.Zero);
        }
    }
}
