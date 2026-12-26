using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NowTrax
{
    /// <summary>
    /// Il banner di uno stile, disegnato seguendo il suo file JSON. Il file si rilegge ogni volta, così una modifica si vede subito.
    /// Le misure sono in pixel di uno schermo alto 900. Qui c'è l'insieme; i livelli, i colori, i valori e i movimenti stanno nei file accanto.
    /// </summary>
    public sealed partial class StyleBanner : OverlayWindow
    {
        readonly Settings options;
        readonly Canvas root = new Canvas();
        readonly Canvas all = new Canvas(); // tutti i livelli: negli stili si chiama "all"
        readonly string file;
        readonly double zoom;
        Track song;
        JsonObject style = new JsonObject();
        readonly DispatcherTimer swap = new DispatcherTimer();

        public StyleBanner(string file, Track track, Settings settings, double screenHeight)
        {
            this.file = file;
            Title = "NowTrax";
            FontFamily = new FontFamily("Segoe UI");
            song = track;
            options = settings;
            TrackKey = track.Key;
            zoom = StyleCatalog.Zoom(settings, screenHeight);
            root.HorizontalAlignment = HorizontalAlignment.Left;
            root.VerticalAlignment = VerticalAlignment.Top;
            root.LayoutTransform = new ScaleTransform(zoom, zoom);
            root.Children.Add(all);
            Content = root;
            typing.Tick += (o, e) => TypeNext();
            clock.Tick += (o, e) => Tick();
            swap.Tick += (o, e) => Swapped();
            root.Unloaded += (o, e) => Stop();
            try
            {
                style = Json.Parse(File.ReadAllText(file));
                Size(Need("width"), Need("height"));
                SongValues();
                Set("wide", root.Width);
                Set("high", root.Height);
                Set("right", IsRight(settings.BannerCorner) ? 1 : 0);
                Set("center", IsCentre(settings.BannerCorner) ? 1 : 0);
                Set("bottom", IsBottom(settings.BannerCorner) ? 1 : 0);
                Set("seconds", settings.Seconds);
                Set("zoom", zoom);
                ids["all"] = new List<UIElement> { all };
                AddAll(all, List(style, "layers"));
                foreach (var motion in new[] { style, style.Get<JsonObject>("swap") }) if (motion != null) { Check(motion, "in"); Check(motion, "out"); }
            }
            catch (Exception ex) { Fail(ex); }
        }

        double Need(string name) => style.Has(name) ? style.Get<double>(name) : throw new FormatException($"manca \"{name}\"");

        void Size(double width, double height)
        {
            Width = (root.Width = width) * zoom;
            Height = (root.Height = height) * zoom;
        }

        void Stop() { typing.Stop(); wait.Stop(); clock.Stop(); swap.Stop(); }

        /// <summary>Se il file ha un errore, al posto dello stile compare un riquadro che dice dov'è.</summary>
        void Fail(Exception ex)
        {
            Log.Write("Stile " + file, ex);
            Stop();
            style = new JsonObject();
            pictures.Clear(); accents.Clear(); queue.Clear();
            root.Children.Clear();
            Size(520, 110);
            root.Children.Add(new Border
            {
                Width = 520, Height = 110, Background = Solid("#F2202226"), BorderBrush = Solid("#E23D3D"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 8, 14, 8),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = StyleCatalog.NameOf(file) + ".json", FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
                        new TextBlock { Text = ex.Message, FontSize = 14, Foreground = Solid("#D0D4DB"), TextWrapping = TextWrapping.Wrap, MaxHeight = 60 }
                    }
                }
            });
        }

        static List<object> List(JsonObject from, string name) => from.Get<List<object>>(name) ?? new List<object>();

        // ---------- quello che chiede la finestra ----------

        /// <summary>La copertina può arrivare dopo: cambiano le immagini e, se viene da lei, il colore.</summary>
        public override void SetCover(Track track)
        {
            song = track;
            foreach (var paint in pictures.ToArray()) paint();
            if (string.IsNullOrEmpty(options.Accent)) foreach (var paint in accents.ToArray()) paint();
        }

        protected override void PlayIn()
        {
            Play(List(style, "in"));
            StartTyping();
            if (ticks.Count > 0 && !Still) clock.Start();
        }

        protected override TimeSpan PlayOut()
        {
            swap.Stop();
            return TimeSpan.FromMilliseconds(Play(List(style, "out")));
        }

        /// <summary>Gli stili con "swap" passano a un altro brano senza uscire e rientrare.</summary>
        public override bool CanSwap => !IsLeaving && style.Has("swap");

        protected override void PlaySwap(Track track)
        {
            song = track;
            if (swap.IsEnabled) return; // si sta già chiudendo: si riaprirà con l'ultimo brano
            var how = style.Get<JsonObject>("swap");
            Play(List(how, "out"));
            swap.Interval = TimeSpan.FromMilliseconds(Number(how, "wait", 0));
            swap.Start();
        }

        void Swapped()
        {
            swap.Stop();
            var how = style.Get<JsonObject>("swap");
            SongValues();
            foreach (string id in List(how, "refresh")) Renew(id);
            SetCover(song);
            Play(List(how, "in"));
        }
    }
}
