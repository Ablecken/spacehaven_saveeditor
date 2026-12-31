using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

/// <summary>The note in the top bar about aliens on the player's ships.</summary>
/// <param name="Text">The first ship.</param>
/// <param name="Others">The rest, or null when there is only one.</param>
public sealed record AlienWarning(string Text, string? Others, string Details)
{
    public static AlienWarning? For(IReadOnlyList<AlienReport> reports) => reports.Count == 0 ? null : new AlienWarning(
        $"Aliens on {Line(reports[0])}",
        reports.Count switch
        {
            1 => null,
            2 => $"Also on {Line(reports[1])}",
            var count => $"Also on {count - 1} other ships",
        },
        string.Join("\n\n", reports.Select(r => string.Join("\n", r.Details.Prepend(Line(r))))));

    private static string Line(AlienReport report) => $"{report.Ship}: {report.Summary}";
}
