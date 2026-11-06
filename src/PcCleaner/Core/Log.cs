using System.IO;
using System.Text;

namespace PcCleaner.Core;

/// <summary>
/// Enkel loggfil i %LocalAppData%\PcCleaner\logg, en fil per dag. Filer äldre än
/// två veckor tas bort automatiskt. Loggen hjälper till att felsöka om något går fel.
/// </summary>
public static class Log
{
    private static readonly object Gate = new();
    private static bool _cleaned;

    public static string Folder => Path.Combine(AppInfo.DataFolder, "logg");

    public static void Info(string message) => Write("INFO", message);

    public static void Warning(string message) => Write("VARNING", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("FEL", ex is null ? message : $"{message}{Environment.NewLine}{ex}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                if (!_cleaned)
                {
                    _cleaned = true;
                    RemoveOldFiles();
                }

                string file = Path.Combine(Folder, $"pccleaner-{DateTime.Now:yyyy-MM-dd}.log");
                File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss} {level,-7} {message}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch (Exception)
        {
            // Loggen får aldrig få programmet att krascha.
        }
    }

    private static void RemoveOldFiles()
    {
        var cutoff = DateTime.Now.AddDays(-14);
        foreach (string file in Directory.EnumerateFiles(Folder, "*.log"))
        {
            try
            {
                if (File.GetLastWriteTime(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
            catch (Exception)
            {
                // Används; tas bort nästa gång.
            }
        }
    }
}
