namespace TouchChan.Models;

/// <summary>The path and argument template always change as a pair.</summary>
internal sealed record LauncherSettings(string Path, string Arguments)
{
    internal static LauncherSettings From(AppSettings state) => new(state.ExternalLauncherPath ?? "",
        string.IsNullOrWhiteSpace(state.ExternalLauncherArgs)
            ? ExternalLauncherConfiguration.GamePathPlaceholder : state.ExternalLauncherArgs);

    public bool IsValid => ExternalLauncherConfiguration.IsValid(Path, Arguments);
    public string FormatArguments(string game) => Arguments.Replace(
        ExternalLauncherConfiguration.GamePathPlaceholder, $"\"{game}\"", StringComparison.Ordinal);
}
