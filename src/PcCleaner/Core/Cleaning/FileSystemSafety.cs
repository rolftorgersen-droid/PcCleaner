using System.IO;
using System.Security;

namespace PcCleaner.Core.Cleaning;

/// <summary>Skyddsregler och felhantering för filsystemet.</summary>
internal static class FileSystemSafety
{
    /// <summary>Fel som är väntade när filer används av andra program eller saknar behörighet.</summary>
    public static bool IsExpected(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException;

    /// <summary>
    /// En mapp får bara rensas om den är en fullständig sökväg, finns, inte är
    /// en hel enhet (t.ex. C:\) och inte är en länk till någon annan plats.
    /// </summary>
    public static bool IsSafeRoot(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return false;
        }

        try
        {
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            string? driveRoot = Path.GetPathRoot(full);
            if (driveRoot is null ||
                string.Equals(full, Path.TrimEndingDirectorySeparator(driveRoot), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var info = new DirectoryInfo(full);
            return info.Exists && !info.Attributes.HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception ex) when (IsExpected(ex) || ex is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Går igenom en uppräkning och avslutar tyst om mappen försvinner eller
    /// blir oåtkomlig under tiden, i stället för att kasta ett fel.
    /// </summary>
    public static IEnumerable<T> Enumerate<T>(Func<IEnumerable<T>> source)
    {
        IEnumerator<T>? enumerator = null;
        try
        {
            enumerator = source().GetEnumerator();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Mappen gick inte att öppna; enumerator förblir null.
        }

        if (enumerator is null)
        {
            yield break;
        }

        using (enumerator)
        {
            while (true)
            {
                bool hasNext;
                T current = default!;
                try
                {
                    hasNext = enumerator.MoveNext();
                    if (hasNext)
                    {
                        current = enumerator.Current;
                    }
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    hasNext = false;
                }

                if (!hasNext)
                {
                    yield break;
                }

                yield return current;
            }
        }
    }
}
