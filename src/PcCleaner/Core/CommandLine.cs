namespace PcCleaner.Core;

/// <summary>Tolkar kommandon som de står i registret.</summary>
public static class CommandLine
{
    /// <summary>
    /// Delar upp ett kommando i programfil och argument. Registret innehåller
    /// både citerade sökvägar ("C:\Program Files\x.exe" /a) och ociterade
    /// (C:\Program Files\x.exe /a), så båda måste hanteras.
    /// </summary>
    public static (string File, string Arguments) Split(string command)
    {
        command = command.Trim();

        if (command.StartsWith('"'))
        {
            int end = command.IndexOf('"', 1);
            return end < 0
                ? (command.Trim('"'), "")
                : (command[1..end], command[(end + 1)..].Trim());
        }

        int exe = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe >= 0)
        {
            int split = exe + ".exe".Length;
            return (command[..split], command[split..].Trim());
        }

        int space = command.IndexOf(' ');
        return space < 0
            ? (command, "")
            : (command[..space], command[(space + 1)..].Trim());
    }
}
