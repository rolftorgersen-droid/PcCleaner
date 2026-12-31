using System.IO;
using System.Runtime.InteropServices;

namespace PcCleaner.Core.Startup;

/// <summary>En schemalagd uppgift som startar ett program vid inloggning.</summary>
public sealed record LogonTask(string Name, string Path, bool Enabled, string Command, string? ProgramFile);

/// <summary>
/// Schemalagda uppgifter som startar när en användare loggar in, via Windows
/// Schemaläggaren (COM). Windows egna uppgifter under \Microsoft visas inte.
/// </summary>
public static class ScheduledTasks
{
    private const int TaskEnumHidden = 1;
    private const int TriggerLogon = 9;
    private const int ActionExec = 0;

    public static IReadOnlyList<LogonTask> GetLogonTasks()
    {
        var list = new List<LogonTask>();
        try
        {
            dynamic service = CreateService();
            Walk((object)service.GetFolder("\\"), list);
        }
        catch (Exception ex)
        {
            Log.Warning($"Schemalagda uppgifter kunde inte läsas: {ex.Message}");
        }

        return list;
    }

    /// <summary>Slår på eller stänger av en uppgift. Kastar UnauthorizedAccessException utan behörighet.</summary>
    public static void SetEnabled(string taskPath, bool enabled)
    {
        try
        {
            dynamic service = CreateService();
            dynamic task = service.GetFolder("\\").GetTask(taskPath);
            task.Enabled = enabled;
        }
        catch (Exception ex) when (IsAccessDenied(ex))
        {
            throw new UnauthorizedAccessException(ex.Message, ex);
        }
    }

    /// <summary>Tar bort en uppgift. Kastar UnauthorizedAccessException utan behörighet.</summary>
    public static void Delete(string taskPath)
    {
        int split = taskPath.LastIndexOf('\\');
        string folderPath = split <= 0 ? "\\" : taskPath[..split];
        string name = taskPath[(split + 1)..];
        try
        {
            dynamic service = CreateService();
            service.GetFolder(folderPath).DeleteTask(name, 0);
        }
        catch (Exception ex) when (IsAccessDenied(ex))
        {
            throw new UnauthorizedAccessException(ex.Message, ex);
        }
    }

    private static dynamic CreateService()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service")
                   ?? throw new InvalidOperationException(L.T("Schemaläggaren finns inte.", "Task Scheduler is not available."));
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        return service;
    }

    private static void Walk(object folderObject, List<LogonTask> list)
    {
        dynamic folder = folderObject;
        string folderPath = folder.Path;
        if (folderPath.StartsWith(@"\Microsoft", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            dynamic tasks = folder.GetTasks(TaskEnumHidden);
            int count = tasks.Count;
            for (int i = 1; i <= count; i++)
            {
                try
                {
                    if (Read((object)tasks.Item(i)) is { } task)
                    {
                        list.Add(task);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning($"En schemalagd uppgift i {folderPath} kunde inte läsas: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"Uppgifterna i {folderPath} kunde inte läsas: {ex.Message}");
        }

        try
        {
            dynamic folders = folder.GetFolders(0);
            int count = folders.Count;
            for (int i = 1; i <= count; i++)
            {
                Walk((object)folders.Item(i), list);
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"Undermapparna i {folderPath} kunde inte läsas: {ex.Message}");
        }
    }

    private static LogonTask? Read(object taskObject)
    {
        dynamic task = taskObject;
        dynamic definition = task.Definition;

        bool atLogon = false;
        dynamic triggers = definition.Triggers;
        int triggerCount = triggers.Count;
        for (int i = 1; i <= triggerCount; i++)
        {
            int type = triggers.Item(i).Type;
            if (type == TriggerLogon)
            {
                atLogon = true;
                break;
            }
        }

        if (!atLogon)
        {
            return null;
        }

        string command = "";
        string? file = null;
        dynamic actions = definition.Actions;
        int actionCount = actions.Count;
        for (int i = 1; i <= actionCount; i++)
        {
            dynamic action = actions.Item(i);
            int type = action.Type;
            if (type != ActionExec)
            {
                continue;
            }

            string path = action.Path ?? "";
            string arguments = action.Arguments ?? "";
            file = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            command = path.Contains(' ') && !path.StartsWith('"') ? $"\"{path}\" {arguments}" : $"{path} {arguments}";
            break;
        }

        if (command.Length == 0)
        {
            return null;
        }

        string name = task.Name;
        string taskPath = task.Path;
        bool enabled = task.Enabled;
        return new LogonTask(name, taskPath, enabled, command.Trim(), file);
    }

    private static bool IsAccessDenied(Exception ex) =>
        ex is UnauthorizedAccessException ||
        (ex is COMException com && com.HResult == unchecked((int)0x80070005));

    /// <summary>Programfilen, om sökvägen är fullständig (annars kan den inte kontrolleras).</summary>
    public static bool IsMissing(string? file) =>
        file is not null && Path.IsPathFullyQualified(file) && !File.Exists(file);
}
