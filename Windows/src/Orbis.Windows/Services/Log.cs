using System;
using System.IO;

namespace Orbis.Windows.Services;

/// <summary>Tiny local debug log (never leaves the machine).</summary>
public static class Log
{
    public static string Path { get; } = JsonStore.AppData("debug.log");

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.AppendAllText(Path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}\n");
        }
        catch { }
    }
}