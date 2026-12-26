using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace NowTrax
{
    public partial class App : Application
    {
        Mutex single;
        EventWaitHandle openSignal;
        Forms.NotifyIcon tray;
        Forms.ToolStripMenuItem recentMenu;
        readonly List<string> recent = new List<string>(); // solo i testi: le copertine dei brani passati peserebbero
        Settings settings;
        Notifier notifier;
        ITrackSource source;
        GameWatcher games;
        Hotkey hotkey;
        SettingsWindow window;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            // Disegna il processore: banner piccoli e brevi non hanno bisogno della scheda video,
            // che costerebbe molta memoria e intanto serve al gioco.
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            Theme.FollowWindows();
            // I suggerimenti durano 20 secondi. Senza un limite WPF usa un tempo quasi infinito, e quel timer ferma tutti gli altri (banner compresi) finché il suggerimento resta aperto.
            System.Windows.Controls.ToolTipService.ShowDurationProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(20000));
            // Questi due nomi restano quelli di TraxPop: così le versioni vecchie e nuove si accorgono l'una dell'altra.
            openSignal = new EventWaitHandle(false, EventResetMode.AutoReset, OldName.Name + ".OpenSettings");
            single = new Mutex(false, OldName.Name + ".SingleInstance");
            if (!TakeMutex(0) && !(CloseOlderVersion() && TakeMutex(3000)))
            {
                openSignal.Set(); // già aperta: mostra le impostazioni di quella
                Shutdown();
                return;
            }

            DispatcherUnhandledException += (s, a) => { Log.Write("Errore", a.Exception); a.Handled = true; };
            ThreadPool.RegisterWaitForSingleObject(openSignal,
                (s, t) => Dispatcher.BeginInvoke(new Action(OpenSettings)), null, -1, false);

            OldName.Bring();
            settings = Settings.Load();
            T.Load(settings.Language);
            if (StyleCatalog.Cards.Length == 0)
            {
                MessageBox.Show(T.Of("files.missing", StyleCatalog.Folder), "NowTrax"); // l'exe è stato spostato senza le sue cartelle
                Shutdown();
                return;
            }
            Settings.RepairAutoStart();
            notifier = new Notifier(settings);
            source = CreateSource(settings);
            source.TrackStarted += OnTrack;
            source.CoverArrived += notifier.UpdateCover;
            BuildTray();
            hotkey = new Hotkey(ShowCurrent);
            if (!hotkey.Set(settings.HotkeyOn)) Log.Write("Ctrl+Alt+M è già usata da un altro programma", null);
            source.Start();
            games = new GameWatcher(settings);
            games.Start();
            if (settings.FirstRun) { settings.Save(); OpenSettings(); }
            MemoryCare.Rest();
        }

        bool TakeMutex(int wait)
        {
            try { return single.WaitOne(wait); }
            catch (AbandonedMutexException) { return true; } // la versione vecchia è stata chiusa adesso
        }

        /// <summary>Aprendo una versione più recente, quella vecchia ancora attiva viene chiusa da sola.</summary>
        static bool CloseOlderVersion()
        {
            var me = Process.GetCurrentProcess();
            var mine = Assembly.GetExecutingAssembly().GetName().Version;
            bool closed = false;
            foreach (var p in Process.GetProcesses())
                try
                {
                    if (p.Id == me.Id || p.SessionId != me.SessionId || !IsOurs(p.ProcessName)) continue;
                    var info = p.MainModule.FileVersionInfo;
                    if (!IsOurs(info.ProductName ?? "") || !Version.TryParse(info.FileVersion, out var theirs) || theirs >= mine) continue;
                    p.Kill();
                    closed |= p.WaitForExit(3000);
                }
                catch (Exception ex) { Log.Write("Chiusura della versione precedente", ex); }
            return closed;
        }

        static bool IsOurs(string name) =>
            name.StartsWith("NowTrax", StringComparison.OrdinalIgnoreCase) || name.StartsWith(OldName.Name, StringComparison.OrdinalIgnoreCase);

        void OnTrack(Track track)
        {
            var line = string.IsNullOrEmpty(track.Artist) ? track.Title : track.Artist + " - " + track.Title;
            recent.Remove(line);
            recent.Insert(0, line);
            if (recent.Count > 10) recent.RemoveAt(10);
            var tip = track.Title + (string.IsNullOrEmpty(track.Artist) ? "" : " - " + track.Artist);
            tray.Text = tip.Length > 63 ? tip.Substring(0, 60) + "..." : tip; // limite di Windows
            if (!notifier.Paused) notifier.Show(track);
        }

        void BuildTray()
        {
            tray = new Forms.NotifyIcon { Text = "NowTrax" };
            BuildMenu();
            SetIcon();
            tray.Visible = true;
            tray.DoubleClick += (s, e) => OpenSettings();
        }

        void BuildMenu()
        {
            var menu = new Forms.ContextMenuStrip { Renderer = new DarkMenu(), ShowImageMargin = false, ShowCheckMargin = true, ForeColor = DarkMenu.Text };
            menu.Items.Add(T.Of("tray.show"), null, (s, e) => ShowCurrent());
            recentMenu = new Forms.ToolStripMenuItem(T.Of("tray.recent"));
            ((Forms.ToolStripDropDownMenu)recentMenu.DropDown).ShowImageMargin = false;
            recentMenu.DropDown.Renderer = menu.Renderer;
            menu.Items.Add(recentMenu);
            var pause = new Forms.ToolStripMenuItem(T.Of("tray.pause")) { CheckOnClick = true, Checked = notifier.Paused };
            pause.CheckedChanged += (s, e) => notifier.Paused = pause.Checked;
            menu.Items.Add(pause);
            menu.Items.Add(T.Of("tray.settings"), null, (s, e) => OpenSettings());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(T.Of("tray.exit"), null, (s, e) => Shutdown());
            menu.Opening += (s, e) => FillRecent();

            tray.ContextMenuStrip?.Dispose();
            tray.ContextMenuStrip = menu;
        }

        void SetIcon()
        {
            var old = tray.Icon;
            tray.Icon = Art.TrayIcon(Forms.SystemInformation.SmallIconSize.Width);
            old?.Dispose();
        }

        void FillRecent()
        {
            recentMenu.Enabled = recent.Count > 0;
            recentMenu.DropDownItems.Clear();
            foreach (var text in recent)
            {
                var item = new Forms.ToolStripMenuItem(text.Replace("&", "&&")) { ForeColor = DarkMenu.Text };
                item.Click += (s, e) =>
                {
                    try { Forms.Clipboard.SetText(text); }
                    catch (Exception ex) { Log.Write("Appunti", ex); }
                };
                recentMenu.DropDownItems.Add(item);
            }
        }

        void ShowCurrent()
        {
            if (source.Current != null) notifier.Show(source.Current);
            else tray.ShowBalloonTip(3000, "NowTrax", T.Of("tray.nothing"), Forms.ToolTipIcon.None);
        }

        void OpenSettings()
        {
            if (window == null) NewWindow().Show();
            window.WindowState = WindowState.Normal;
            window.Activate();
        }

        SettingsWindow NewWindow()
        {
            var w = window = new SettingsWindow(settings, source, hotkey, () => notifier.Show(source.Current ?? Demo.Track()), games, ChangeLanguage);
            w.Moved = () => notifier.Follow(source.Current ?? Demo.Track());
            w.Closed += (s, e) => { if (window == w) window = null; MemoryCare.Rest(); };
            return w;
        }

        /// <summary>I testi si leggono quando si crea una finestra: con una lingua nuova se ne apre una uguale al posto della vecchia.</summary>
        void ChangeLanguage()
        {
            T.Load(settings.Language);
            BuildMenu();
            var old = window;
            var w = NewWindow();
            w.TakePlaceOf(old);
            old.Close();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            hotkey?.Dispose();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            base.OnExit(e);
        }
    }
}
