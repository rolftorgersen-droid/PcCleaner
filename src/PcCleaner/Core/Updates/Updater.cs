using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PcCleaner.Core.Updates;

/// <summary>En ny version som kan installeras.</summary>
public sealed class UpdateInfo
{
    public required string Version { get; init; }

    public required string DownloadUrl { get; init; }

    public string Notes { get; init; } = "";

    public string PageUrl { get; init; } = "";
}

/// <summary>
/// Letar efter nya versioner och installerar dem (samma lösning som i NetInfo, CaptureScreen och Looper2).
/// Först läses versionsfilen på rolfit.se:
/// <c>{ "version": "1.0.0", "url": "https://rolfit.se/program/pccleaner/PcCleaner-Setup-1.0.0.exe", "notes": "…" }</c>.
/// Går den inte att nå provas senaste releasen på GitHub.
/// Installationen sker i tyst läge; programmet stängs under tiden och startar sedan igen.
/// </summary>
public static class Updater
{
    public const string RolfIT = "https://rolfit.se/program/pccleaner/version.json";

    public const string GitHubLatest = "https://api.github.com/repos/rolftorgersen-droid/PcCleaner/releases/latest";

    private const string SetupPrefix = "PcCleaner-Setup";

    private static string DownloadFolder => Path.Combine(AppInfo.DataFolder, "uppdatering");

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(AppInfo.Name, AppInfo.Version));
        return http;
    }

    /// <summary>Jämför versionsnummer som "1.3.1" (ett eventuellt "v" och tillägg som "-beta" ignoreras).</summary>
    public static bool IsNewer(string candidate, string current) => Parse(candidate) > Parse(current);

    private static Version Parse(string v)
    {
        v = v.Trim().TrimStart('v', 'V');
        int dash = v.IndexOfAny(['-', '+', ' ']);
        if (dash >= 0)
        {
            v = v[..dash];
        }

        return System.Version.TryParse(v, out var ver) ? ver : new Version(0, 0);
    }

    /// <summary>
    /// Hämtar uppgifter om senaste versionen. Returnerar null om det inte finns någon nyare.
    /// Kastar ett fel med en begriplig text om kontrollen inte gick att göra.
    /// </summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        Exception? last = null;
        foreach (string source in new[] { RolfIT, GitHubLatest })
        {
            try
            {
                return await CheckSourceAsync(source, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
                Log.Warning($"Uppdateringskontroll mot {source} misslyckades: {ex.Message}");
            }
        }

        throw new InvalidOperationException(L.T("Ingen versionsinformation kunde hämtas. ", "No version information could be downloaded. ") + (last?.Message ?? ""));
    }

    private static async Task<UpdateInfo?> CheckSourceAsync(string source, CancellationToken ct)
    {
        using var http = CreateClient(TimeSpan.FromSeconds(20));
        using var resp = await http.GetAsync($"{source}?t={DateTime.UtcNow.Ticks}", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException(L.T("Versionsfilen finns inte (än).", "The version file does not exist (yet)."));
        }

        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;

        UpdateInfo info;
        if (root.TryGetProperty("tag_name", out var tag))
        {
            // GitHub: välj installationsfilen bland releasens filer.
            string? url = null;
            if (root.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.GetProperty("name").GetString() ?? "";
                    if (name.StartsWith(SetupPrefix, StringComparison.OrdinalIgnoreCase) &&
                        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        url = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }

            if (url is null)
            {
                return null;
            }

            info = new UpdateInfo
            {
                Version = (tag.GetString() ?? "").TrimStart('v'),
                DownloadUrl = url,
                Notes = !L.IsEnglish && root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
                PageUrl = root.TryGetProperty("html_url", out var html) ? html.GetString() ?? "" : "",
            };
        }
        else
        {
            // Egen versionsfil (rolfit.se).
            info = new UpdateInfo
            {
                Version = root.GetProperty("version").GetString() ?? "",
                DownloadUrl = root.GetProperty("url").GetString() ?? "",
                Notes = root.TryGetProperty(L.T("notes", "notes_en"), out var notes) ? notes.GetString() ?? "" : "",
                PageUrl = root.TryGetProperty(L.T("page", "page_en"), out var page) ? page.GetString() ?? "" : "",
            };
        }

        if (string.IsNullOrEmpty(info.DownloadUrl) ||
            !info.DownloadUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return IsNewer(info.Version, AppInfo.Version) ? info : null;
    }

    /// <summary>Laddar ner installationsfilen och kontrollerar att det är ett Windows-program.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<(double Fraction, string Text)> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(DownloadFolder);
        RemoveDownloads();
        string file = Path.Combine(DownloadFolder, $"{SetupPrefix}-{info.Version}.exe");

        using var http = CreateClient(TimeSpan.FromMinutes(30));
        using var resp = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? -1;

        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(file))
        {
            var buffer = new byte[1 << 16];
            long read = 0;
            int n;
            var sw = Stopwatch.StartNew();
            while ((n = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                read += n;
                if (sw.ElapsedMilliseconds > 150)
                {
                    sw.Restart();
                    double mb = read / 1048576.0;
                    progress.Report(total > 0
                        ? (read / (double)total, L.T($"Laddar ner … {mb:0} av {total / 1048576.0:0} MB", $"Downloading … {mb:0} of {total / 1048576.0:0} MB"))
                        : (0, L.T($"Laddar ner … {mb:0} MB", $"Downloading … {mb:0} MB")));
                }
            }
        }

        // En installationsfil är ett Windows-program ("MZ" först) och inte en felsida.
        var head = new byte[2];
        await using (var fs = File.OpenRead(file))
        {
            _ = await fs.ReadAsync(head, ct);
        }

        if (new FileInfo(file).Length < 1_000_000 || head[0] != (byte)'M' || head[1] != (byte)'Z')
        {
            File.Delete(file);
            throw new InvalidOperationException(L.T("Filen som laddades ner är inte en installationsfil.", "The downloaded file is not an installer."));
        }

        progress.Report((1, L.T("Klart", "Done")));
        return file;
    }

    /// <summary>Tar bort installationsfiler från tidigare uppdateringar.</summary>
    public static void RemoveDownloads()
    {
        try
        {
            if (!Directory.Exists(DownloadFolder))
            {
                return;
            }

            foreach (string old in Directory.GetFiles(DownloadFolder))
            {
                try
                {
                    File.Delete(old);
                }
                catch (Exception)
                {
                    // Används; tas bort nästa gång.
                }
            }
        }
        catch (Exception)
        {
            // Inte kritiskt.
        }
    }

    /// <summary>Startar installationen i tyst läge och avslutar programmet. PcCleaner startas igen efteråt.</summary>
    public static void InstallAndExit(string setupFile)
    {
        Log.Info($"Installerar uppdatering: {setupFile}");
        Process.Start(new ProcessStartInfo(setupFile)
        {
            UseShellExecute = true,
            Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS",
        });
        Environment.Exit(0);
    }
}
