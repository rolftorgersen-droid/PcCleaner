using System.IO;
using System.Runtime.InteropServices;

namespace PcCleaner.Core;

/// <summary>Windows egna funktioner för papperskorgen och kända mappar.</summary>
public static class ShellFiles
{
    private const uint FoDelete = 0x3;
    private const ushort FofSilent = 0x4;
    private const ushort FofNoConfirmation = 0x10;
    private const ushort FofAllowUndo = 0x40;
    private const ushort FofNoErrorUi = 0x400;

    // Fråga hellre än att ta bort permanent om något är för stort för papperskorgen.
    private const ushort FofWantNukeWarning = 0x4000;

    private static readonly Guid DownloadsFolderId = new("374DE290-123F-4565-9164-39C4925E467B");

    /// <summary>
    /// Flyttar en fil eller mapp till papperskorgen, utan frågor eller dialogrutor.
    /// Returnerar false om det inte gick (t.ex. om filen används).
    /// </summary>
    public static bool MoveToRecycleBin(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return false;
        }

        var op = new SHFILEOPSTRUCT
        {
            wFunc = FoDelete,
            // Listan avslutas med två nolltecken; det andra läggs till vid anropet.
            pFrom = path + "\0",
            fFlags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi | FofWantNukeWarning,
        };

        int result = SHFileOperation(ref op);
        return result == 0 && !op.fAnyOperationsAborted && !File.Exists(path) && !Directory.Exists(path);
    }

    /// <summary>Mappen Hämtade filer, även om den har flyttats till en annan plats.</summary>
    public static string DownloadsFolder
    {
        get
        {
            try
            {
                if (SHGetKnownFolderPath(DownloadsFolderId, 0, IntPtr.Zero, out IntPtr pointer) == 0)
                {
                    try
                    {
                        string? path = Marshal.PtrToStringUni(pointer);
                        if (!string.IsNullOrWhiteSpace(path))
                        {
                            return path;
                        }
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(pointer);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Mappen Hämtade filer kunde inte läsas: {ex.Message}");
            }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
}
