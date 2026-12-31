using System.IO;
using PcCleaner.Core.Browsers;

namespace PcCleaner.Core.Cleaning;

/// <summary>
/// Kakor i webbläsarna: antingen bara från kända spårare, eller alla. Är aldrig förvald och ingår varken
/// i Snabbrensa eller veckorensningen. En webbläsare som är igång lämnas helt orörd, eftersom den
/// har kakorna i minnet och skriver tillbaka dem.
/// </summary>
public sealed class CookieTarget : CleanTarget
{
    private readonly IReadOnlyList<CookieStore> _stores;

    public CookieTarget(bool trackersOnly)
        : this(trackersOnly, CookieStore.FindAll())
    {
    }

    internal CookieTarget(bool trackersOnly, IReadOnlyList<CookieStore> stores)
        : base(
            trackersOnly ? ("Spårare", "Trackers") : ("Alla kakor", "All cookies"),
            trackersOnly
                ? L.T("Kakor från kända annons- och spårningsföretag i Chrome, Edge, Brave och Firefox. Du förblir inloggad på dina vanliga sidor. Webbläsaren måste vara stängd.", "Cookies from known advertising and tracking companies in Chrome, Edge, Brave and Firefox. You stay signed in to your usual sites. The browser must be closed.")
                : L.T("Alla kakor i Chrome, Edge, Brave och Firefox. Obs! Du loggas ut från nästan alla webbplatser. Webbläsaren måste vara stängd.", "All cookies in Chrome, Edge, Brave and Firefox. Note! You will be signed out of almost all websites. The browser must be closed."),
            requiresAdmin: false,
            selectedByDefault: false,
            processNames: stores.Select(s => s.ProcessName).Distinct().ToList())
    {
        TrackersOnly = trackersOnly;
        _stores = stores;
    }

    public bool TrackersOnly { get; }

    public override bool IsAvailable => _stores.Count > 0;

    /// <summary>"Alla kakor" ska väljas på nytt varje gång, så att ingen loggas ut av misstag.</summary>
    public override bool RememberSelection => TrackersOnly;

    public override IReadOnlyList<string> Locations => _stores.Select(s => s.File).ToList();

    public override string CountText(int count) => count == 1 ? L.T("1 kaka", "1 cookie") : L.T($"{count:N0} kakor", $"{count:N0} cookies");

    public override ScanResult Scan(CancellationToken ct)
    {
        long count = 0;
        var (open, notes) = Split();
        foreach (var store in open)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                count += store.Hosts().Where(h => Matches(h.Host)).Sum(h => h.Count);
            }
            catch (IOException ex)
            {
                Log.Warning($"Kakorna i {store.Browser} kunde inte läsas: {ex.Message}");
                notes.Add(L.T($"{store.Browser} kunde inte läsas", $"{store.Browser} could not be read"));
            }
        }

        return new ScanResult(0, (int)Math.Min(count, int.MaxValue), Note: NoteText(notes));
    }

    public override CleanResult Clean(IProgress<int>? progress, CancellationToken ct)
    {
        int deleted = 0;
        int failed = 0;
        var (open, notes) = Split();
        foreach (var store in open)
        {
            if (ct.IsCancellationRequested)
            {
                break;
            }

            try
            {
                deleted += store.Delete(Matches);
                progress?.Report(deleted);
            }
            catch (IOException ex)
            {
                failed++;
                Log.Warning($"Kakorna i {store.Browser} kunde inte rensas: {ex.Message}");
                notes.Add(L.T($"{store.Browser} kunde inte rensas", $"{store.Browser} could not be cleaned"));
            }
        }

        return new CleanResult(0, deleted, failed + _stores.Count - open.Count, NoteText(notes));
    }

    /// <summary>Webbplatserna som har kakor, med flest först. För Detaljer.</summary>
    public IReadOnlyList<(string Host, string Browser, long Count)> Hosts()
    {
        var result = new List<(string, string, long)>();
        foreach (var store in Split().Open)
        {
            try
            {
                result.AddRange(store.Hosts()
                    .Where(h => Matches(h.Host))
                    .Select(h => (h.Host.TrimStart('.'), store.Browser, h.Count)));
            }
            catch (IOException ex)
            {
                Log.Warning($"Kakorna i {store.Browser} kunde inte läsas: {ex.Message}");
            }
        }

        return result
            .GroupBy(r => (r.Item1, r.Item2))
            .Select(g => (g.Key.Item1, g.Key.Item2, g.Sum(r => r.Item3)))
            .OrderByDescending(r => r.Item3)
            .ThenBy(r => r.Item1, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private bool Matches(string host) => !TrackersOnly || TrackerDomains.IsTracker(host);

    /// <summary>Delar upp i webbläsare som är stängda och (som text) de som är igång.</summary>
    private (List<CookieStore> Open, List<string> Notes) Split()
    {
        var running = RunningProcesses().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var notes = _stores
            .Where(s => running.Contains(s.ProcessName))
            .Select(s => L.T($"{s.Browser} är igång", $"{s.Browser} is running"))
            .Distinct()
            .ToList();
        return (_stores.Where(s => !running.Contains(s.ProcessName)).ToList(), notes);
    }

    private static string? NoteText(List<string> notes) =>
        notes.Count == 0 ? null : string.Join(", ", notes.Distinct());
}
