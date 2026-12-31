using System.Runtime.InteropServices;

namespace PcCleaner.Core.Cleaning;

/// <summary>Papperskorgen på alla enheter, via Windows egna funktioner.</summary>
public sealed class RecycleBinTarget : CleanTarget
{
    private const uint SherbNoConfirmation = 0x1;
    private const uint SherbNoProgressUi = 0x2;
    private const uint SherbNoSound = 0x4;

    // Windows svarar med det här när papperskorgen redan är tom.
    private const int EUnexpected = unchecked((int)0x8000FFFF);

    public RecycleBinTarget()
        : base(
            ("Papperskorgen", "Recycle Bin"),
            L.T("Filer du redan har slängt. De går inte att återställa efter rensningen.", "Files you have already thrown away. They cannot be restored after cleaning."),
            requiresAdmin: false,
            selectedByDefault: true)
    {
    }

    public override IReadOnlyList<string> Locations => [L.T("Papperskorgen på alla enheter", "The Recycle Bin on all drives")];

    public override ScanResult Scan(CancellationToken ct)
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        int hr = SHQueryRecycleBin(null, ref info);
        if (hr != 0)
        {
            return new ScanResult(0, 0);
        }

        return new ScanResult(info.i64Size, (int)Math.Min(info.i64NumItems, int.MaxValue));
    }

    public override CleanResult Clean(IProgress<int>? progress, CancellationToken ct)
    {
        var before = Scan(ct);
        if (before.Files == 0)
        {
            return new CleanResult(0, 0, 0);
        }

        int hr = SHEmptyRecycleBin(IntPtr.Zero, null, SherbNoConfirmation | SherbNoProgressUi | SherbNoSound);
        if (hr != 0 && hr != EUnexpected)
        {
            return new CleanResult(0, 0, before.Files);
        }

        var after = Scan(CancellationToken.None);
        return new CleanResult(
            Math.Max(0, before.Bytes - after.Bytes),
            Math.Max(0, before.Files - after.Files),
            after.Files);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);
}
