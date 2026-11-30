namespace WingetManager.Application.Display;

/// <summary>
/// Parses the registry "DisplayIcon" value, which may be quoted, carry an icon index
/// (<c>"C:\App\app.exe",0</c>) and contain environment variables.
/// </summary>
public static class DisplayIconPath
{
    public static string? Parse(string? displayIcon)
    {
        if (string.IsNullOrWhiteSpace(displayIcon))
        {
            return null;
        }

        var value = Environment.ExpandEnvironmentVariables(displayIcon.Trim());

        if (value.StartsWith('"'))
        {
            var close = value.IndexOf('"', 1);
            value = close > 0 ? value[1..close] : value[1..];
        }
        else
        {
            var comma = value.LastIndexOf(',');
            if (comma > 1 && int.TryParse(value[(comma + 1)..].Trim(), out _))
            {
                value = value[..comma];
            }
        }

        value = value.Trim();
        return value.Length == 0 ? null : value;
    }
}
