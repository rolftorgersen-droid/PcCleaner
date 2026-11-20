using System.IO;

namespace PcCleaner.Core.SystemTools;

/// <summary>Enheten där Windows är installerat, oftast C:.</summary>
public static class SystemDrive
{
    /// <summary>T.ex. "C:\".</summary>
    public static string Root => Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";

    /// <summary>T.ex. "C:".</summary>
    public static string Letter => Root.TrimEnd('\\');

    public static long FreeSpace()
    {
        try
        {
            return new DriveInfo(Root).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
