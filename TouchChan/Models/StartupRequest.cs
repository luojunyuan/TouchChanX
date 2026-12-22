using System.IO;

namespace TouchChan.Models;

internal static class StartupRequest
{
    // Resolve relative paths in the invoking process, before forwarding to a different working directory.
    internal static string? GamePath(string[] arguments)
    {
        if (arguments.Length == 0) return null;
        if (arguments is not [var value] || string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['\r', '\n', '\0']) >= 0)
            throw new ArgumentException(Strings.GameArgumentHint);

        var path = value.Trim().Trim('"');
        if (path.StartsWith("touchchanx://launch/", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(path, UriKind.Absolute, out var uri))
            path = System.Web.HttpUtility.ParseQueryString(uri.Query)["path"] ?? "";

        if (path.IndexOfAny(['\r', '\n', '\0']) >= 0 ||
            !(path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(Strings.GameArgumentHint);
        return Path.GetFullPath(path);
    }
}
