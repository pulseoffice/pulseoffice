namespace PulseOffice.UI.Controls.Text;

public static class WrappablePath
{
    private const string NoBreak = "\u2060";
    private const string BreakHere = "\u200B";

    public static string Of(string? path) => (path ?? string.Empty)
        .Replace(":", ":" + NoBreak, StringComparison.Ordinal)
        .Replace("\\", "\\" + BreakHere, StringComparison.Ordinal)
        .Replace("/", "/" + BreakHere, StringComparison.Ordinal);
}
