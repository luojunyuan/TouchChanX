using System.IO;
using System.Runtime.InteropServices;
using WindowsShortcutFactory;

namespace TouchChan.Models;

internal static class GamePath
{
    public static bool IsExecutable(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
        File.Exists(path);

    public static GameEntry? Resolve(string path)
    {
        try
        {
            string? arguments = null, workingDirectory = null;
            if (string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase))
            {
                using var shortcut = WindowsShortcut.Load(Path.GetFullPath(path));
                path = Environment.ExpandEnvironmentVariables(shortcut.Path ?? "");
                arguments = Environment.ExpandEnvironmentVariables(shortcut.Arguments ?? "");
                workingDirectory = Environment.ExpandEnvironmentVariables(shortcut.WorkingDirectory ?? "");
            }

            if (!IsExecutable(path)) return null;
            return new GameEntry(Path.GetFullPath(path), Path.GetFileNameWithoutExtension(path))
            {
                Arguments = arguments,
                WorkingDirectory = workingDirectory
            };
        }
        catch (Exception ex) when (ex is IOException or COMException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
