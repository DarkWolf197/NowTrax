using System;
using System.IO;
using Microsoft.Win32;

namespace NowTrax
{
    /// <summary>Fino alla 0.25 il programma si chiamava TraxPop: chi lo usava già ritrova impostazioni, immagini e avvio automatico.</summary>
    static class OldName
    {
        public const string Name = "TraxPop";

        /// <summary>Da chiamare quando la versione vecchia è chiusa e prima di leggere le impostazioni.</summary>
        public static void Bring()
        {
            try { BringSettings(); }
            catch (Exception ex) { Log.Write("Impostazioni di " + Name, ex); }
            try { BringAutoStart(); }
            catch (Exception ex) { Log.Write("Avvio automatico di " + Name, ex); }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AppUserModelId\" + Name + ".NowPlaying", false); }
            catch (Exception ex) { Log.Write("Notifiche di " + Name, ex); }
        }

        /// <summary>La cartella vecchia resta dov'è, come copia di riserva.</summary>
        static void BringSettings()
        {
            var from = Path.Combine(Path.GetDirectoryName(Settings.Folder), Name);
            if (File.Exists(Settings.FilePath) || !Directory.Exists(from)) return;
            Directory.CreateDirectory(Path.Combine(Settings.Folder, "images"));
            Copy(Path.Combine(from, "logo.png"), Path.Combine(Settings.Folder, "logo.png"));
            if (Directory.Exists(Path.Combine(from, "images")))
                foreach (var image in Directory.GetFiles(Path.Combine(from, "images")))
                    Copy(image, Path.Combine(Settings.Folder, "images", Path.GetFileName(image)));
            // Per ultime: finché mancano, all'avvio dopo si riprova da capo.
            Copy(Path.Combine(from, "settings.json"), Settings.FilePath);
        }

        static void Copy(string from, string to)
        {
            if (File.Exists(from)) File.Copy(from, to, true);
        }

        static void BringAutoStart()
        {
            using (var run = Registry.CurrentUser.OpenSubKey(Settings.RunKey, true))
            {
                if (run?.GetValue(Name) == null) return;
                // Gestione attività può averlo disattivato: resta com'era.
                using (var approved = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true))
                    if (approved?.GetValue(Name) is byte[] state)
                    {
                        approved.SetValue("NowTrax", state, RegistryValueKind.Binary);
                        approved.DeleteValue(Name, false);
                    }
                Settings.StartWithWindows = true;
                run.DeleteValue(Name, false);
            }
        }
    }
}
