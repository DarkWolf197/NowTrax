using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.Windows.Shapes.Path;

namespace NowTrax
{
    /// <summary>Ogni modifica vale subito e viene salvata.</summary>
    public partial class SettingsWindow : Window
    {
        readonly Settings s;
        readonly ITrackSource source;
        readonly DispatcherTimer replay = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(150) };
        readonly DispatcherTimer status = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        readonly DispatcherTimer settle = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(1700) };
        readonly Dictionary<string, Border> thumbs = new Dictionary<string, Border>();
        readonly Dictionary<StyleInfo, RadioButton> tiles = new Dictionary<StyleInfo, RadioButton>();
        readonly RadioButton syncCard, shuffleCard, windowsCard;
        readonly TextBlock syncState;
        readonly GameWatcher games;
        /// <summary>Chiamata a ogni ritocco di Orizzontale e Verticale, per spostare subito il banner.</summary>
        public Action Moved;
        bool play;     // lo stile è appena stato scelto: va fatto vedere sullo schermo
        bool choosing; // vero mentre è il programma, e non l'utente, a cambiare le scelte
        int page;
        string shownKey, seenStamp;
        UniformGrid section; // dove vanno le schede che si stanno creando
        readonly List<(Grid Row, TextBlock Title)> groups = new List<(Grid, TextBlock)>();
        readonly ArrowKeys typeKeys, pictureKeys;

        public SettingsWindow(Settings settings, ITrackSource source, Hotkey hotkey, Action tryOnScreen,
                              GameWatcher games, Action languageChanged)
        {
            InitializeComponent();
            Height = Math.Min(Height, SystemParameters.WorkArea.Height);
            s = settings;
            this.source = source;
            this.games = games;
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            VersionText.Text = T.Of("version", $"{v.Major}.{v.Minor}");

            for (int i = 0; i < Nav.Children.Count; i++)
            {
                int index = i;
                var item = (RadioButton)Nav.Children[i];
                item.Checked += (o, e) => ShowPage(index);
            }

            Bind(ActiveScreen, s.ActiveScreen, x => s.ActiveScreen = x);
            Bind(Resume, s.ShowOnResume, x => s.ShowOnResume = x);
            Bind(IgnoreBrowsers, s.IgnoreBrowsers, x => s.IgnoreBrowsers = x);
            Bind(AutoStart, Settings.StartWithWindows, x => Settings.StartWithWindows = x);
            Bind(HotkeyOn, s.HotkeyOn, x =>
            {
                s.HotkeyOn = x;
                if (!hotkey.Set(x)) MessageBox.Show(this, T.Of("general.hotkey.taken"), "NowTrax");
            });
            FillLinked();
            foreach (var code in new[] { "" }.Concat(T.Languages))
                LanguageList.Items.Add(new ComboBoxItem { Content = code == "" ? T.Of("general.auto") : T.NameOf(code), Tag = code, IsSelected = s.Language == code });
            LanguageList.SelectionChanged += (o, e) =>
            {
                if (!(LanguageList.SelectedItem is ComboBoxItem item) || (string)item.Tag == s.Language) return;
                s.Language = (string)item.Tag;
                s.Save();
                Dispatcher.BeginInvoke(languageChanged); // dopo la scelta: la finestra viene sostituita da una uguale nella lingua nuova
            };
            Corners(BannerCorner, "banner", c => Edit(l => l.Corner = c));

            Section(T.Of("group.auto"));
            shuffleCard = Leader("M 1,5 H 4 C 9,5 9,13 14,13 H 17 M 1,13 H 4 C 9,13 9,5 14,5 H 17 M 14.5,2.5 L 17,5 L 14.5,7.5 M 14.5,10.5 L 17,13 L 14.5,15.5",
                                 T.Of("surprise.row"), out var surprise, () => { s.SyncGames = false; s.Shuffle = true; });
            surprise.Text = T.Of("surprise.sub");
            syncCard = Leader("M 5,4 H 13 A 4,4 0 0 1 17,8 L 17.5,13 A 2,2 0 0 1 14,14.5 L 12,12 H 6 L 4,14.5 A 2,2 0 0 1 0.5,13 L 1,8 A 4,4 0 0 1 5,4 Z M 4,8 H 7 M 5.5,6.5 V 9.5 M 12.5,7 V 7.1 M 14,9 V 9.1",
                              T.Of("sync.row"), out syncState, () => s.SyncGames = true);
            windowsCard = Leader("M 1,3 H 17 V 14 H 1 Z M 9.5,8.5 H 15 V 12 H 9.5 Z", T.Of("style.Windows"), out var native, () => { s.SyncGames = false; Use(StyleCatalog.Get(StyleCatalog.Windows)); });
            native.Text = T.Of("windows.sub");
            foreach (var group in StyleCatalog.Cards.GroupBy(x => x.Category))
            {
                Section(GroupName(group.Key));
                foreach (var style in group) tiles[style] = Card(Figure(style), style.Name, () => { s.SyncGames = false; Use(s.Chosen(style)); });
            }
            // Quante schede per riga dipende dalla larghezza della finestra.
            Gallery.SizeChanged += (o, e) =>
            {
                if (!e.WidthChanged) return;
                var columns = Math.Max(2, (int)Math.Round((Gallery.ActualWidth - Theme.Width("GroupWidth").Value) / Theme.Number("TileWidth")));
                foreach (var (row, _) in groups)
                {
                    var tilesOf = (UniformGrid)row.Children[1];
                    tilesOf.Columns = row == groups[0].Row ? Math.Min(3, columns) : columns;
                }
            };
            SizeChanged += (o, e) => FitPlaceScreen();
            GalleryScroll.ScrollChanged += (o, e) => HoldTitles();
            // Con la tastiera ogni gruppo di scelte è una fermata sola.
            new ArrowKeys(Nav, () => Nav.Children.OfType<RadioButton>());
            new ArrowKeys(Gallery, () => groups.SelectMany(g => ((UniformGrid)g.Row.Children[1]).Children.OfType<RadioButton>()));
            new ArrowKeys(BannerCorner, () => BannerCorner.Children.OfType<RadioButton>());
            new ArrowKeys(Swatches, () => Swatches.Children.OfType<RadioButton>());
            typeKeys = new ArrowKeys(Types, () => Types.Children.OfType<RadioButton>());
            pictureKeys = new ArrowKeys(Pictures, () => Pictures.Children.OfType<RadioButton>(), false); // "Immagine personalizzata" apre una finestra: serve la conferma
            GamesHelp.Click += (o, e) => GamesHint.Visibility = Shown(GamesHelp.IsChecked == true);
            WindowsSettings.Click += (o, e) =>
            {
                try { Process.Start(new ProcessStartInfo("ms-settings:notifications") { UseShellExecute = true }); }
                catch (Exception ex) { Log.Write("Impostazioni di Windows", ex); }
            };
            Link.DropDownOpened += (o, e) => Programs(true);
            Link.SelectionChanged += (o, e) => { if (!choosing && Link.SelectedItem is ComboBoxItem item) Connect((GameLink)item.Tag); };

            Fallback.Items.Add(T.Of("surprise.row"));
            foreach (var style in StyleCatalog.All) Fallback.Items.Add(style.FullName);
            Fallback.SelectionChanged += (o, e) =>
            {
                if (choosing) return;
                if (Fallback.SelectedIndex == 0) s.Shuffle = true; else Use(StyleCatalog.All[Fallback.SelectedIndex - 1]);
                Mark();
                Changed();
                play = true;
            };
            Mark();

            foreach (var (id, name) in new[] { (Picture.Cover, T.Of("look.cover")), (Picture.Image, T.Of("look.custom")), (Picture.Logo, T.Of("look.applogo")) })
            {
                var choice = new RadioButton { Style = (Style)FindResource("Picture"), GroupName = "picture", ToolTip = name, Content = new Grid { Width = FaceSize, Height = FaceSize } };
                AutomationProperties.SetName(choice, name);
                Pictures.Children.Add(choice);
                choice.Click += (o, e) => { if (id == Picture.Image && Art.Custom(Chosen) == null) PickImage(); else Edit(l => l.Picture = id); };
            }
            ChangeImage.Click += (o, e) => PickImage();

            AddSwatch("", T.Of("color.cover"), null);
            foreach (var (hex, name) in new[] { ("#C8F02C", T.Of("color.lime")), ("#FF7A18", T.Of("color.orange")), ("#F2354B", T.Of("color.red")),
                                                ("#22B8F0", T.Of("color.blue")), ("#F4F6FA", T.Of("color.white")) })
                AddSwatch(hex, name, hex);
            ShowLook();

            Offset(OffsetX, StyleLook.MaxOffsetX, (l, v) => l.OffsetX = v);
            Offset(OffsetY, StyleLook.MaxOffsetY, (l, v) => l.OffsetY = v);
            Time.Maximum = StyleLook.MaxShift; Time.Minimum = -StyleLook.MaxShift;
            Size.Maximum = StyleLook.MaxScale * 100; Size.Minimum = StyleLook.MinScale * 100;
            Time.ValueChanged += (o, e) => { if (!choosing) Edit(l => l.Shift = (int)Math.Round(Time.Value / 100) * 100); };
            Size.ValueChanged += (o, e) => { if (!choosing) Edit(l => l.Scale = Math.Round(Size.Value) / 100); };
            ResetStyle.Click += (o, e) => { s.Reset(StyleCatalog.Get(s.Style)); ShowLook(); Changed(); play = true; };
            Try.Click += (o, e) => tryOnScreen();

            replay.Tick += (o, e) =>
            {
                replay.Stop();
                Thumbnails();
                if (!s.SyncGames && !s.Shuffle) Live(StyleCatalog.Get(s.Style));
                if (play) tryOnScreen();
                play = false;
            };
            settle.Tick += (o, e) => { settle.Stop(); Freeze(); };
            status.Tick += (o, e) => Status();
            Loaded += (o, e) => { Labels(); Status(); ShowPage(page); status.Start(); Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ShowChosen)); };
            Closed += (o, e) => { replay.Stop(); status.Stop(); settle.Stop(); toDraw.Clear(); };
        }

        // ---------- scelta dello stile ----------

        /// <summary>Comincia un gruppo di schede, col suo nome a sinistra.</summary>
        void Section(string title)
        {
            var name = new TextBlock { Style = (Style)FindResource("Title"), Text = title, Margin = Theme.Space("GroupTitleGap"), RenderTransform = new TranslateTransform() };
            var row = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = Theme.Width("GroupWidth") }, new ColumnDefinition() } };
            Grid.SetColumn(section = new UniformGrid { Columns = 3 }, 1);
            row.Children.Add(name);
            row.Children.Add(section);
            Gallery.Children.Add(new Border { Child = row, Padding = Theme.Space("GroupPad"), BorderThickness = new Thickness(0, groups.Count == 0 ? 0 : 1, 0, 0), BorderBrush = (Brush)FindResource("Line") });
            groups.Add((row, name));
        }

        /// <summary>Scorrendo, il nome del gruppo resta in vista finché si vedono le sue schede.</summary>
        void HoldTitles()
        {
            foreach (var (row, title) in groups)
            {
                if (!row.IsVisible) return;
                var above = -row.TranslatePoint(new Point(), GalleryScroll).Y;
                ((TranslateTransform)title.RenderTransform).Y = Math.Round(Math.Max(0, Math.Min(above, row.ActualHeight - title.ActualHeight - title.Margin.Top)));
            }
        }

        /// <summary>All'apertura la galleria è già sullo stile scelto.</summary>
        void ShowChosen()
        {
            var tile = tiles.Values.FirstOrDefault(t => t.IsChecked == true);
            if (tile == null || !tile.IsVisible) return;
            var y = tile.TranslatePoint(new Point(), GalleryScroll).Y;
            if (y + tile.ActualHeight > GalleryScroll.ViewportHeight) GalleryScroll.ScrollToVerticalOffset(y - (GalleryScroll.ViewportHeight - tile.ActualHeight) / 2);
        }

        static string GroupName(string category) => T.Find("group." + category.ToLowerInvariant().Replace(" ", "")) ?? category;

        /// <summary>Una scheda della galleria.</summary>
        RadioButton Card(UIElement figure, string name, Action pick)
        {
            var card = new RadioButton { Style = (Style)FindResource("Tile"), GroupName = "style", ToolTip = name, Content = figure };
            AutomationProperties.SetName(card, name);
            card.Checked += (o, e) => { if (choosing) return; pick(); Mark(); games.Look(); Changed(); play = true; };
            section.Children.Add(card);
            return card;
        }

        /// <summary>Dentro la scheda di uno stile: il suo banner, il nome e quanti tipi ha.</summary>
        UIElement Figure(StyleInfo style)
        {
            var name = new DockPanel { Margin = new Thickness(0, 7, 0, 0), LastChildFill = false };
            int types = StyleCatalog.Types(style).Length;
            var count = new TextBlock { Text = types > 1 ? T.Of("card.types", types) : "", FontWeight = FontWeights.Normal, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(8, 0, 0, 0) };
            var words = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } }, HorizontalAlignment = HorizontalAlignment.Left };
            Grid.SetColumn(count, 1);
            words.Children.Add(new TextBlock { Text = style.Name, TextTrimming = TextTrimming.CharacterEllipsis });
            words.Children.Add(count);
            name.Children.Add(words);
            return new StackPanel { Children = { (thumbs[style.Id] = new Border { Height = Theme.Number("ThumbHeight") }), name } };
        }

        /// <summary>Le prime tre scelte non sono stili: hanno un disegno e una riga di spiegazione al posto del banner.</summary>
        RadioButton Leader(string drawing, string name, out TextBlock under, Action pick)
        {
            var icon = new Path { Data = Geometry.Parse(drawing), Stroke = (Brush)FindResource("Text"), StrokeThickness = 1.3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 18, Height = 18 };
            var figure = new Viewbox { Child = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 12, 0) };
            under = new TextBlock { Style = (Style)FindResource("Small"), FontWeight = FontWeights.Normal };
            DockPanel.SetDock(figure, Dock.Left);
            return Card(new DockPanel { VerticalAlignment = VerticalAlignment.Center, Children = { figure, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap }, under } } } }, name, pick);
        }

        /// <summary>Gli stili dei giochi vanno dove stanno nel gioco; poi si può spostarli.</summary>
        void Use(StyleInfo style)
        {
            s.Shuffle = false;
            s.Style = style.Id;
            s.ChooseType(style);
        }

        /// <summary>Segna nell'elenco e nei riquadri quello che dicono le impostazioni.</summary>
        void Mark()
        {
            choosing = true;
            var style = StyleCatalog.Get(s.Style);
            (s.SyncGames ? syncCard : s.Shuffle ? shuffleCard : !style.IsDrawn ? windowsCard : tiles[StyleCatalog.Get(style.Family)]).IsChecked = true;
            Fallback.SelectedIndex = s.Shuffle ? 0 : 1 + Array.IndexOf(StyleCatalog.All, style);
            ShowTypes(style);
            Programs(false);
            choosing = false;
            ShowLook();
        }

        /// <summary>Cambia un valore del solo stile scelto.</summary>
        void Edit(Action<StyleLook> change)
        {
            s.Edit(StyleCatalog.Get(s.Style), change);
            ShowLook();
            Changed();
        }

        void Offset(Slider slider, int max, Action<StyleLook, int> set)
        {
            slider.Maximum = max;
            slider.Minimum = -max;
            slider.ValueChanged += (o, e) =>
            {
                if (choosing) return;
                var value = (int)Math.Round(e.NewValue);
                // Trascinando, vicino allo zero si ferma da solo; con le frecce si va di un pixel per volta.
                if (Math.Abs(value) <= 8 && Math.Abs(e.NewValue - e.OldValue) > 1.5) value = 0;
                Edit(l => set(l, value));
                Moved?.Invoke();
            };
        }

        static string Pixels(int value, string more, string less) => value == 0 ? "0 px" : $"{(value > 0 ? more : less)} {Math.Abs(value)} px";

        /// <summary>Le impostazioni come le usa lo stile scelto.</summary>
        Settings Chosen => s.With(StyleCatalog.Get(s.Style));

        /// <summary>Riempie "Modifica stile" con i valori dello stile scelto.</summary>
        void ShowLook()
        {
            var style = StyleCatalog.Get(s.Style);
            var look = s.LookOf(style);
            choosing = true;
            foreach (RadioButton r in BannerCorner.Children) r.IsChecked = (Corner)r.Tag == look.Corner;
            CornerText.Text = T.Of("corner." + look.Corner);
            OffsetX.Value = look.OffsetX;
            OffsetY.Value = look.OffsetY;
            OffsetXText.Text = Pixels(look.OffsetX, "\u2192", "\u2190");
            OffsetYText.Text = Pixels(look.OffsetY, "\u2193", "\u2191");
            Time.Value = look.Shift;
            TimeText.Text = T.Of("time.seconds", Chosen.Seconds.ToString("0.0", CultureInfo.GetCultureInfo(T.Language)));
            Size.Value = look.Scale * 100;
            SizeText.Text = $"{look.Scale * 100:0}%";
            foreach (RadioButton r in Swatches.Children) r.IsChecked = (string)r.Tag == look.Accent;
            for (int i = 0; i < Pictures.Children.Count; i++) ((RadioButton)Pictures.Children[i]).IsChecked = i == (int)look.Picture;
            ChangeImage.Visibility = Shown(look.Picture == Picture.Image);
            // Ogni stile mostra solo quello che può cambiare; la notifica di Windows non ha un banner da regolare.
            PlaceRow.Visibility = Shown(style.IsDrawn);
            PictureRow.Visibility = Shown(style.HasPicture);
            ColorRow.Visibility = Shown(style.HasColor);
            ResetStyle.IsEnabled = s.IsEdited(style);
            choosing = false;
        }

        /// <summary>I tipi dello stile scelto, solo se sono più di uno. Sceglierne uno lo prova, come nella galleria.</summary>
        void ShowTypes(StyleInfo style)
        {
            var types = StyleCatalog.Types(style);
            TypeRow.Visibility = Shown(types.Length > 1);
            if (Types.Children.Count == types.Length && types.All(t => Types.Children.OfType<RadioButton>().Any(r => r.Tag == t)))
            {
                foreach (RadioButton r in Types.Children) r.IsChecked = r.Tag == style; // gli stessi di prima: così la tastiera non perde il punto
                return;
            }
            Types.Children.Clear();
            double widest = 0;
            foreach (var type in types)
            {
                var name = type.Type ?? type.Name;
                var choice = new RadioButton { Style = (Style)FindResource("Segment.Pick"), GroupName = "type", Tag = type, ToolTip = name, IsChecked = type == style, Content = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis } };
                AutomationProperties.SetName(choice, name);
                choice.Checked += (o, e) => { if (choosing) return; Use(type); Mark(); Changed(); play = true; };
                Types.Children.Add(choice);
                var measure = new TextBlock { Text = name, FontFamily = FontFamily, FontSize = FontSize, FontWeight = FontWeights.SemiBold };
                measure.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                widest = Math.Max(widest, measure.DesiredSize.Width);
            }
            // Uno accanto all'altro se i nomi ci stanno, altrimenti uno sotto l'altro.
            var room = Theme.Width("PanelWidth").Value - Theme.Space("PanelPad").Left - Theme.Space("PanelPad").Right - 6;
            bool row = (widest + 14) * types.Length <= room;
            Types.Rows = row ? 1 : types.Length;
            Types.Columns = row ? types.Length : 1;
            FitPlaceScreen();
            typeKeys?.Refresh();
        }

        /// <summary>Quando lo spazio è poco lo schermo della posizione si accorcia, per lasciare in vista le altre regolazioni.</summary>
        void FitPlaceScreen() => PlaceScreen.Height = ActualHeight < 660 || Types.Rows > 1 ? 92 : 136;

        /// <summary>
        /// Il menu del programma collegato allo stile. I programmi aperti si cercano solo quando il menu si apre,
        /// chiuso basta il nome di quello già collegato.
        /// </summary>
        void Programs(bool all)
        {
            bool before = choosing;
            choosing = true;
            LinkRow.Visibility = Shown(!s.SyncGames && !s.Shuffle);
            var linked = LinkOf(s.Style);
            Link.Items.Clear();
            Link.Items.Add(new ComboBoxItem { Content = T.Of("link.none"), IsSelected = linked == null });
            if (linked != null) Link.Items.Add(new ComboBoxItem { Content = linked.Program + ".exe", ToolTip = linked.Name, Tag = linked, IsSelected = true });
            if (all)
                foreach (var w in GameWatcher.Windows().Where(w => !GameCatalog.IsShell(w.Program) && !Same(w.Program, linked?.Program))
                                             .GroupBy(w => w.Program, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).OrderBy(w => w.Program))
                    Link.Items.Add(new ComboBoxItem { Content = w.Program + ".exe", ToolTip = w.Title, Tag = new GameLink { Program = w.Program, Name = Short(w.Title), Style = s.Style } });
            Hint(LinkHint, linked == null ? null : T.Of("link.hint", T.Of("sync.row")));
            choosing = before;
        }

        GameLink LinkOf(string style) => s.GameLinks.FirstOrDefault(l => l.Style == style);

        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        static string Short(string title) => title.Length > 40 ? title.Substring(0, 39) + "…" : title;

        /// <summary>Collega un programma allo stile scelto, al posto di quello di prima. Null lo scollega.</summary>
        void Connect(GameLink link)
        {
            var old = LinkOf(s.Style);
            if (link == old) return;
            s.GameLinks.Remove(old);
            if (link != null)
            {
                s.GameLinks.RemoveAll(l => Same(l.Program, link.Program)); // un programma ha un solo stile
                s.GameLinks.Add(link);
            }
            s.Save();
            FillLinked();
            // Dopo la scelta: l'elenco non si può rifare mentre il menu si sta chiudendo.
            Dispatcher.BeginInvoke(new Action(() => Programs(false)));
        }

        void ShowPage(int index)
        {
            page = index;
            for (int i = 0; i < Pages.Children.Count; i++) Pages.Children[i].Visibility = Shown(i == page);
            (Pages.Children[page] as ScrollViewer)?.ScrollToTop();
            if (page == 0) Thumbnails();
        }

        const double FaceSize = 46; // le tre immagini da scegliere

        static Visibility Shown(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Apre questa finestra nello stesso punto e sulla stessa pagina di un'altra.</summary>
        public void TakePlaceOf(SettingsWindow old)
        {
            var at = old.RestoreBounds;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = at.Left; Top = at.Top; Width = at.Width; Height = at.Height;
            page = old.page;
            ((RadioButton)Nav.Children[page]).IsChecked = true;
            Show();
            if (old.WindowState == WindowState.Maximized) WindowState = WindowState.Maximized;
        }

        /// <summary>L'elenco dei programmi collegati agli stili, nel pannello di "Sincronizzato col gioco".</summary>
        void FillLinked()
        {
            Linked.Children.Clear();
            foreach (var link in s.GameLinks.OrderBy(l => l.Program))
            {
                var remove = new Button { Style = (Style)FindResource("Icon"), Content = Geometry.Parse("M 0,0 L 9,9 M 9,0 L 0,9"), ToolTip = T.Of("link.remove") };
                AutomationProperties.SetName(remove, T.Of("link.remove") + ": " + link.Program);
                remove.Click += (o, e) => { s.GameLinks.Remove(link); s.Save(); FillLinked(); Programs(false); };
                var style = new TextBlock { Style = (Style)FindResource("Small"), Text = StyleCatalog.Get(link.Style).FullName };
                var program = new TextBlock { Text = link.Program + ".exe", TextTrimming = TextTrimming.CharacterEllipsis };
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10), ToolTip = link.Name };
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                row.Children.Add(new StackPanel { Children = { program, style } });
                Linked.Children.Add(row);
            }
            Hint(LinkedHint, T.Of("link.list.hint", T.Of("link")));
            games.Look();
        }

        void Changed() { s.Save(); Labels(); replay.Stop(); replay.Start(); }

        void Labels()
        {
            EditStyle.Visibility = Shown(!s.SyncGames && !s.Shuffle); // si modifica uno stile per volta
            WindowsOff.Visibility = Shown(s.UsesWindows && WindowsNotification.TurnedOff);
            ResetStyle.Visibility = EditStyle.Visibility;
            FallbackRow.Visibility = SyncRow.Visibility = Shown(s.SyncGames);
            GameStatus();
            Icon = Art.LogoTile(64, true);

            // Le figure delle tre scelte sono quelle che si vedranno davvero.
            var chosen = Chosen;
            chosen.Picture = Picture.Image;
            var track = source.Current ?? Demo.Track();
            var cover = track.Cover ?? Demo.Cover();
            Face(0, cover);
            ((RadioButton)Swatches.Children[0]).Background = new ImageBrush(cover) { Stretch = Stretch.UniformToFill };
            Face(1, Art.Custom(chosen) == null ? null : Art.Square(track, chosen));
            Face(2, Art.LogoTile(256, false));
        }

        static void Hint(TextBlock block, string text) { block.Text = text ?? ""; block.Visibility = Shown(text != null); }

        /// <summary>Quello che dipende dal gioco aperto in questo momento.</summary>
        void GameStatus()
        {
            var now = s.Now();
            var game = s.SyncGames ? s.Game : null;
            var style = StyleCatalog.Get(now.Style);
            syncState.Text = game == null ? T.Of("sync.waiting") : T.Of("sync.open", game.Name);
            StyleName.Text = s.SyncGames ? T.Of("sync.row") : s.Shuffle ? T.Of("surprise.row") : style.Name;
            Hint(StyleInfo, game != null ? T.Of("sync.now", game.Name) + ". " + T.Of("sync.uses", style.FullName)
                : s.SyncGames ? T.Of("sync.hint") : s.Shuffle ? T.Of("surprise.hint") : !style.IsDrawn ? T.Of("windows.hint") : null);
        }

        void Face(int index, BitmapSource image)
        {
            var frame = (Grid)((RadioButton)Pictures.Children[index]).Content;
            frame.Children.Clear();
            if (image != null) { frame.Children.Add(new Image { Source = image, Stretch = Stretch.UniformToFill }); return; }
            frame.Children.Add(new Rectangle { Fill = (Brush)FindResource("Page"), Stroke = (Brush)FindResource("Edge"), StrokeDashArray = { 3, 3 }, RadiusX = 2, RadiusY = 2 });
            frame.Children.Add(new Path { Data = Geometry.Parse("M 6,0 V 12 M 0,6 H 12"), Stroke = (Brush)FindResource("Muted"), StrokeThickness = 1.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        }

        readonly Queue<StyleInfo> toDraw = new Queue<StyleInfo>();
        readonly Dictionary<string, string> drawn = new Dictionary<string, string>(); // com'era ogni figura l'ultima volta

        /// <summary>
        /// Ridisegna le figure che non sono più attuali. Una alla volta e mentre la finestra è libera: decine di banner vivi insieme
        /// peserebbero molto e rallenterebbero l'apertura.
        /// </summary>
        void Thumbnails()
        {
            bool idle = toDraw.Count == 0;
            // Prima quelle vicine allo stile scelto: la galleria si apre lì.
            int near = Array.FindIndex(StyleCatalog.Cards, c => c.Id == StyleCatalog.Get(s.Style).Family);
            foreach (var card in StyleCatalog.Cards.Select((c, i) => (Card: c, Far: Math.Abs(i - near))).OrderBy(c => c.Far).Select(c => c.Card))
            {
                var look = s.With(s.Chosen(card));
                var key = $"{KeyOf(source.Current)}{look.Style}{StyleCatalog.Get(look.Style).Stamp}{look.Picture}{look.Accent}{(look.Picture == Picture.Image ? look.CustomImage + File.GetLastWriteTimeUtc(look.CustomImage).Ticks : "")}";
                if (drawn.TryGetValue(card.Id, out var old) && old == key) continue;
                drawn[card.Id] = key;
                if (!toDraw.Contains(card)) toDraw.Enqueue(card);
            }
            if (toDraw.Count == 0) return;
            if (idle) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(DrawNext));
        }

        void DrawNext()
        {
            if (toDraw.Count == 0) return;
            var style = toDraw.Dequeue();
            thumbs[style.Id].Child = Photo(s.Chosen(style));
            if (toDraw.Count > 0) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(DrawNext));
            else System.Threading.Tasks.Task.Run(() => GC.Collect()); // i banner appena disegnati non servono più
        }

        OverlayWindow Sample(StyleInfo style) => style.Create(source.Current ?? Demo.Track(), new Settings { Style = style.Id, Picture = s.LookOf(style).Picture, Accent = s.LookOf(style).Accent }, 900);

        /// <summary>La scheda appena scelta rifà l'entrata vera, poi torna una figura ferma.</summary>
        void Live(StyleInfo style)
        {
            Freeze();
            if (!style.IsDrawn) return;
            var banner = Sample(style);
            var box = banner.TakeContent();
            banner.Close();
            // Inquadrata come la figura ferma: solo la parte dove c'è il banner.
            if (!areas.TryGetValue(style.Id, out var area)) area = new Rect(0, 0, box.Width, box.Height);
            Canvas.SetLeft(box, -area.X);
            Canvas.SetTop(box, -area.Y);
            var frame = new Canvas { Width = area.Width, Height = area.Height, ClipToBounds = true, Children = { box } };
            thumbs[style.Family].Child = new Viewbox { Child = frame, HorizontalAlignment = HorizontalAlignment.Left };
            settle.Stop();
            settle.Start();
        }

        void Freeze()
        {
            // Rifatta da capo: se si cambia scheda in fretta, l'entrata non è ancora finita.
            foreach (var thumb in thumbs)
                if (thumb.Value.Child is Viewbox) thumb.Value.Child = Photo(s.Chosen(StyleCatalog.Get(thumb.Key)));
        }

        readonly Dictionary<string, Rect> areas = new Dictionary<string, Rect>(); // dove sta il banner dentro il suo spazio

        /// <summary>La figura ferma di uno stile, ritagliata sul banner: lo spazio vuoto intorno lo renderebbe minuscolo.</summary>
        Image Photo(StyleInfo style)
        {
            var box = OverlayWindow.Posed(() => Sample(style));
            box.ClipToBounds = true;
            box.Measure(new Size(box.Width, box.Height));
            box.Arrange(new Rect(0, 0, box.Width, box.Height));
            box.UpdateLayout();
            var area = areas[style.Id] = Drawn(box);
            // Un po' più grande dello spazio nella scheda, così resta nitida.
            var k = Math.Min(Theme.Number("TileWidth") / area.Width, Theme.Number("ThumbHeight") / area.Height) * 1.25 * VisualTreeHelper.GetDpi(this).DpiScaleX;
            var whole = Shot(box, k);
            int x = (int)(area.X * k), y = (int)(area.Y * k);
            var cut = new Int32Rect(x, y, Math.Max(1, Math.Min(whole.PixelWidth - x, (int)Math.Ceiling(area.Width * k))), Math.Max(1, Math.Min(whole.PixelHeight - y, (int)Math.Ceiling(area.Height * k))));
            var shot = new WriteableBitmap(new CroppedBitmap(whole, cut)); // una copia: il ritaglio terrebbe in memoria la figura intera
            shot.Freeze();
            var still = new Image { Source = shot, HorizontalAlignment = HorizontalAlignment.Left };
            RenderOptions.SetBitmapScalingMode(still, BitmapScalingMode.HighQuality);
            return still;
        }

        static RenderTargetBitmap Shot(FrameworkElement box, double k)
        {
            var shot = new RenderTargetBitmap((int)Math.Ceiling(box.Width * k), (int)Math.Ceiling(box.Height * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
            shot.Render(box);
            return shot;
        }

        /// <summary>Il rettangolo dove c'è davvero qualcosa di disegnato, senza le ombre leggere.</summary>
        static Rect Drawn(FrameworkElement box)
        {
            const double k = 0.5;
            var shot = Shot(box, k);
            int w = shot.PixelWidth, h = shot.PixelHeight, left = w, top = 0, right = -1, bottom = -1;
            var px = new byte[w * h * 4];
            shot.CopyPixels(px, w * 4, 0);
            bool Full(int x, int y) => px[(y * w + x) * 4 + 3] >= 60;
            // Se il banner ha due parti molto lontane, come quello di Hollow Knight, si inquadra la più alta.
            for (int y = 0, start = -1, last = -1; y <= h; y++)
            {
                if (y < h && Enumerable.Range(0, w).Any(x => Full(x, y))) { if (start < 0) start = y; last = y; }
                else if (start >= 0 && (y == h || y - last > h / 6))
                {
                    if (last - start > bottom - top) { top = start; bottom = last; }
                    start = -1;
                }
            }
            for (int y = top; y <= bottom; y++)
                for (int x = 0; x < w; x++)
                    if (Full(x, y)) { left = Math.Min(left, x); right = Math.Max(right, x); }
            var all = new Rect(0, 0, box.Width, box.Height);
            if (right < 0) return all;
            var area = new Rect(new Point((left - 1) / k, (top - 1) / k), new Point((right + 2) / k, (bottom + 2) / k));
            area.Intersect(all);
            return area;
        }

        /// <summary>La copertina può arrivare dopo il titolo: anche allora le figure vanno rifatte.</summary>
        static string KeyOf(Track t) => t == null ? null : t.Key + (t.Cover != null);

        void Status()
        {
            var t = source.Current;
            // Titolo e artista su due righe: un titolo lungo non fa sparire l'artista.
            NowTitle.Text = source.Problem ?? (t == null ? T.Of("now.none") : t.Title);
            NowArtist.Text = t == null ? T.Of("now.try") : string.IsNullOrEmpty(t.Artist) ? T.Of("now.app", t.App) : T.Of("now.line", t.Artist, t.App);
            NowArtist.Visibility = Shown(source.Problem == null);
            NowBar.ToolTip = t == null ? null : t.Title + "\n" + NowArtist.Text;
            NowCover.ImageSource = t == null ? null : t.Cover ?? Art.LogoTile(128, false);
            NoSong.Visibility = Shown(t == null);
            if (KeyOf(t) + s.Now().Look != shownKey)
            {
                shownKey = KeyOf(t) + s.Now().Look;
                Labels();
                if (page == 0) Thumbnails();
            }

            // Salvando il file dello stile scelto, la scheda si ridisegna e il banner nuovo compare da solo.
            var stamp = s.Style + StyleCatalog.Get(s.Style).Stamp;
            if (stamp != seenStamp)
            {
                bool saved = seenStamp != null && seenStamp.StartsWith(s.Style) && !s.SyncGames && !s.Shuffle;
                seenStamp = stamp;
                if (saved) { play = true; replay.Stop(); replay.Start(); }
            }

            GameStatus();
            NoApps.Visibility = Shown(s.SeenApps.Count == 0);
            foreach (var app in s.SeenApps.Skip(Apps.Children.Count).ToList())
            {
                var box = new CheckBox { Content = app, IsChecked = !s.MutedApps.Contains(app) };
                box.Click += (o, e) =>
                {
                    s.MutedApps.Remove(app);
                    if (box.IsChecked != true) s.MutedApps.Add(app);
                    s.Save();
                };
                Apps.Children.Add(new Border { Style = (Style)FindResource("Row"), Child = box });
            }
        }

        void PickImage()
        {
            var dialog = new OpenFileDialog { Title = T.Of("image.title"), Filter = T.Of("image.filter") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
            if (dialog.ShowDialog(this) == true)
                try
                {
                    using (var f = File.OpenRead(dialog.FileName)) CoverArt.Load(f, false); // è davvero un'immagine?
                    var own = Settings.OwnImage(s.Style);
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(own));
                    if (!Same(dialog.FileName, own))
                    {
                        File.Copy(dialog.FileName, own, true);
                        File.SetLastWriteTimeUtc(own, DateTime.UtcNow); // la copia tiene la data vecchia
                    }
                    Edit(l => l.Picture = Picture.Image);
                }
                catch (Exception ex)
                {
                    Log.Write("Immagine personalizzata", ex);
                    MessageBox.Show(this, T.Of("image.bad"), "NowTrax");
                }
            // Annullando resta la scelta di prima.
            ShowLook();
        }

        void Bind(CheckBox box, bool value, Action<bool> set)
        {
            box.IsChecked = value;
            box.Click += (o, e) => { set(box.IsChecked == true); Changed(); };
        }

        void Corners(UniformGrid grid, string group, Action<Corner> set)
        {
            foreach (var c in new[] { Corner.TopLeft, Corner.TopCenter, Corner.TopRight, Corner.BottomLeft, Corner.BottomCenter, Corner.BottomRight })
            {
                var name = T.Of("corner." + c);
                var r = new RadioButton { Style = (Style)FindResource("Spot.Pick"), GroupName = group, ToolTip = name, Tag = c };
                var where = c.ToString();
                r.HorizontalContentAlignment = where.EndsWith("Left") ? HorizontalAlignment.Left : where.EndsWith("Right") ? HorizontalAlignment.Right : HorizontalAlignment.Center;
                r.VerticalContentAlignment = where.StartsWith("Top") ? VerticalAlignment.Top : VerticalAlignment.Bottom;
                AutomationProperties.SetName(r, name);
                r.Checked += (o, e) => { if (!choosing) set(c); };
                grid.Children.Add(r);
            }
        }

        void AddSwatch(string hex, string name, string background)
        {
            var r = new RadioButton { Style = (Style)FindResource("Swatch"), GroupName = "accent", ToolTip = name, Tag = hex };
            if (background != null) r.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(background));
            AutomationProperties.SetName(r, name);
            r.Checked += (o, e) => { if (!choosing) Edit(l => l.Accent = hex); };
            Swatches.Children.Add(r);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            // Barra del titolo scura e, da Windows 11, dello stesso colore della finestra; le versioni che non lo sanno fare lo ignorano.
            var bar = Theme.Color("Bar");
            int dark = 1, color = bar.R | bar.G << 8 | bar.B << 16;
            var handle = new WindowInteropHelper(this).Handle;
            DwmSetWindowAttribute(handle, 20, ref dark, 4);
            DwmSetWindowAttribute(handle, 35, ref color, 4);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
    }
}
