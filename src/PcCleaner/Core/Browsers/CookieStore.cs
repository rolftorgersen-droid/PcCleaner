using System.IO;
using PcCleaner.Core.Cleaning;

namespace PcCleaner.Core.Browsers;

/// <summary>En kakdatabas som hör till en profil i en webbläsare.</summary>
/// <param name="Browser">Namnet som visas, t.ex. "Google Chrome".</param>
/// <param name="ProcessName">Processen som måste vara stängd, t.ex. "chrome".</param>
/// <param name="File">Databasfilen.</param>
/// <param name="Table">Tabellen med kakor.</param>
/// <param name="HostColumn">Kolumnen med webbplatsens namn.</param>
public sealed record CookieStore(string Browser, string ProcessName, string File, string Table, string HostColumn)
{
    /// <summary>Antal kakor per webbplats.</summary>
    public IReadOnlyList<(string Host, long Count)> Hosts()
    {
        using var db = Sqlite.Open(File, write: false);
        return db.TableExists(Table)
            ? db.Query($"SELECT {HostColumn}, count(*) FROM {Table} GROUP BY {HostColumn}")
            : [];
    }

    /// <summary>
    /// Tar bort kakorna vars webbplats godkänns av <paramref name="match"/>. Allt görs i en transaktion:
    /// går något fel ändras ingenting.
    /// </summary>
    public int Delete(Func<string, bool> match)
    {
        using var db = Sqlite.Open(File, write: true);
        if (!db.TableExists(Table))
        {
            return 0;
        }

        db.Execute("BEGIN IMMEDIATE");
        try
        {
            int deleted = 0;
            foreach (var (host, _) in db.Query($"SELECT {HostColumn}, count(*) FROM {Table} GROUP BY {HostColumn}"))
            {
                if (match(host))
                {
                    deleted += db.Execute($"DELETE FROM {Table} WHERE {HostColumn} = ?1", host);
                }
            }

            db.Execute("COMMIT");
            return deleted;
        }
        catch
        {
            try
            {
                db.Execute("ROLLBACK");
            }
            catch (IOException)
            {
                // SQLite ångrar själv när databasen stängs.
            }

            throw;
        }
    }

    /// <summary>Kakdatabaserna i Chrome, Edge, Brave och Firefox för den inloggade användaren.</summary>
    public static IReadOnlyList<CookieStore> FindAll()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        return
        [
            .. Chromium("Google Chrome", "chrome", Path.Combine(local, "Google", "Chrome", "User Data")),
            .. Chromium("Microsoft Edge", "msedge", Path.Combine(local, "Microsoft", "Edge", "User Data")),
            .. Chromium("Brave", "brave", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
            .. Firefox(Path.Combine(roaming, "Mozilla", "Firefox", "Profiles")),
        ];
    }

    internal static IEnumerable<CookieStore> Chromium(string browser, string process, string userDataDir) =>
        CleanTargets.ChromiumProfiles(userDataDir)
            // Nyare versioner sparar kakorna i undermappen Network, äldre direkt i profilen.
            .SelectMany(profile => new[] { Path.Combine(profile, "Network", "Cookies"), Path.Combine(profile, "Cookies") })
            .Where(IsRealFile)
            .Select(file => new CookieStore(browser, process, file, "cookies", "host_key"));

    internal static IEnumerable<CookieStore> Firefox(string profilesDir) =>
        FileSystemSafety
            .Enumerate(() => Directory.Exists(profilesDir) ? Directory.EnumerateDirectories(profilesDir) : Enumerable.Empty<string>())
            .Select(profile => Path.Combine(profile, "cookies.sqlite"))
            .Where(IsRealFile)
            .Select(file => new CookieStore("Firefox", "firefox", file, "moz_cookies", "host"));

    private static bool IsRealFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.LinkTarget is null;
        }
        catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
        {
            return false;
        }
    }
}
