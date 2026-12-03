using System.Globalization;
using ArenaMonitor.Services;

namespace ArenaMonitor.Components.Shared;

public static class Fmt
{
    public static string Percent(double x, int decimals = 1) => (x * 100).ToString("F" + decimals, CultureInfo.InvariantCulture) + "%";

    public static string Duration(TimeSpan time) =>
        time.TotalMinutes < 1 ? $"{time.TotalSeconds:F0} s"
        : time.TotalHours < 1 ? $"{time.TotalMinutes:F0} min"
        : time.TotalDays < 1 ? $"{(int)time.TotalHours} h {time.Minutes} min"
        : $"{(int)time.TotalDays} d {time.Hours} h";

    public static string Ago(DateTime utc) => Duration(DateTime.UtcNow - utc) + " ago";

    public static string Local(DateTime utc) => utc.ToLocalTime().ToString("ddd d MMM, HH:mm", CultureInfo.InvariantCulture);

    public static string Number(double x) => x.ToString("N0", CultureInfo.InvariantCulture);

    public static (string Css, string Text) Status(RunStatus status) => status switch
    {
        RunStatus.Running => ("running", "Running"),
        RunStatus.Finished => ("neutral", "Finished"),
        RunStatus.StoppedEarly => ("neutral", "Stopped early (settled)"),
        _ => ("serious", "Ended without finishing"),
    };

    /// <summary>"search,rollouts=12" as its kind and its own settings.</summary>
    public static (string Kind, string Settings) Agent(string spec)
    {
        var comma = spec.IndexOf(',');
        return comma < 0 ? (spec, "") : (spec[..comma], spec[(comma + 1)..].Replace(",", ", "));
    }
}
