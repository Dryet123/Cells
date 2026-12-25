using System.Reflection;

namespace Cells.Core;

public static partial class AppPaths
{
    public static string DataDir { get; } = Init();
    public static string Settings => Path.Combine(DataDir, "settings.json");
    public static string Devices => Path.Combine(DataDir, "devices.json");
    public static string ScanReport => Path.Combine(DataDir, "scan.txt");
    public static bool IsCustom => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CELLS_DATA_DIR"));

    public static string Version => Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "0.0.0";

    // string.GetHashCode is randomized per process, so names shared between processes need their own hash.
    public static uint StableHash(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) h = (h ^ c) * 16777619;
        return h;
    }


    static string Init()
    {
        var dir = Environment.GetEnvironmentVariable("CELLS_DATA_DIR");
        if (string.IsNullOrWhiteSpace(dir))
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), OperatingSystem.IsWindows() ? "Cells" : "cells");
        Directory.CreateDirectory(dir);
        return dir;
    }
}

public static class Log
{
    static readonly object gate = new();
    static readonly HashSet<string> seen = [];

    // Polling repeats every minute, so the same failure is written once per run.
    public static void Error(Exception ex)
    {
        try
        {
            lock (gate)
            {
                if (!seen.Add(ex.GetType().Name + ex.Message + ex.StackTrace?.Split('\n')[0])) return;
                if (OperatingSystem.IsLinux()) Console.Error.WriteLine(ex);
                File.AppendAllText(Path.Combine(AppPaths.DataDir, "errors.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {ex}\n\n");
            }
        }
        catch { }
    }
}
