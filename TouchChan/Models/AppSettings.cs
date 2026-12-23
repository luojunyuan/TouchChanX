using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TouchChan.Models;

public sealed record GameEntry(string Path, string Name)
{
    public DateTimeOffset? LastPlayedAt { get; init; }
    public bool External { get; init; }
    public bool HighDpi { get; init; } = true;
    public string? Arguments { get; init; }
    public string? WorkingDirectory { get; init; }
}

public sealed record ToolOptions(bool Tap = false, bool Gestures = false, bool Battery = false);
// Keep these values stable. Existing settings store the edge as an integer.
public enum DockEdge { Left = 0, Right = 1, Top = 2, Bottom = 3 }

internal readonly record struct AssistiveOptions(bool LegacyDot, bool Locked, bool ReduceMotion,
    double IdleOpacity, MenuChoice? DoubleTap, TouchMenus Menus);

public sealed record DotSettings
{
    public bool Locked { get; init; }
    public bool ReduceMotion { get; init; }
    public double IdleOpacity { get; init; } = .4;
    public string? DoubleTap { get; init; }
    public string[]? Menu { get; init; }
}

public sealed record DockPosition(DockEdge Side = DockEdge.Right, double Fraction = 0.75);

public sealed record AppSettings
{
    public GameEntry[] Games { get; init; } = [];
    public string ExternalLauncherPath { get; init; } = "";
    public string ExternalLauncherArgs { get; init; } = "";
    public string? SelectedPath { get; init; }
    public ToolOptions Tools { get; init; } = new();
    public bool LegacyDot { get; init; }
    public DotSettings Assistive { get; init; } = new();
    public DockPosition Dock { get; init; } = new();

    // Legacy global option, read only when importing the old library.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExternalLauncherEnabled { get; init; }

    public static AppSettings Load(string file)
    {
        try
        {
            if (File.Exists(file))
            {
                using var stream = File.OpenRead(file);
                return JsonSerializer.Deserialize(stream, SettingsJsonContext.Default.AppSettings) ?? new();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Debug.WriteLine(ex);
        }
        return new();
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + ".tmp";
        using (var stream = File.Create(temp))
            JsonSerializer.Serialize(stream, this, SettingsJsonContext.Default.AppSettings);
        File.Move(temp, file, overwrite: true);
    }
}

[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
