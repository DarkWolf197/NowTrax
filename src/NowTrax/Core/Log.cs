using System;
using System.IO;

namespace NowTrax
{
    public static class Log
    {
        public static void Write(string what, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                var path = Path.Combine(Settings.Folder, "log.txt");
                if (File.Exists(path) && new FileInfo(path).Length > 200_000) File.Delete(path);
                File.AppendAllText(path, $"{DateTime.Now:s} {what}: {ex}\r\n");
            }
            catch { /* il log non deve mai fermare l'app */ }
        }
    }
}
