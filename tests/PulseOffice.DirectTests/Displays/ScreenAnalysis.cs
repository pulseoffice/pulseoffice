using System.Globalization;

namespace PulseOffice.DirectTests.Displays;

public sealed record ScreenVerdict(double Deviation, int Colours, bool Blank);

public interface IScreenAnalysis
{
    Task<ScreenVerdict?> AnalyseAsync(string path, string? crop, CancellationToken ct);
}

public sealed class MagickScreenAnalysis(IProcessRunner runner) : IScreenAnalysis
{
    private const double BlankDeviation = 0.004;
    private const int BlankColours = 3;

    public async Task<ScreenVerdict?> AnalyseAsync(string path, string? crop, CancellationToken ct)
    {
        List<string> arguments = [path];
        if (crop is not null) arguments.AddRange(["-crop", crop, "+repage"]);
        arguments.AddRange(["-colorspace", "Gray", "-format", "%[fx:standard_deviation] %k", "info:"]);
        var result = await runner.RunAsync("magick", arguments, null, TimeSpan.FromSeconds(30), ct).ConfigureAwait(false);
        var parts = result.Output.Trim().Split(' ');
        if (result.ExitCode != 0 || parts.Length < 2
            || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var deviation)
            || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var colours))
            return null;
        return new ScreenVerdict(deviation, colours, deviation < BlankDeviation || colours < BlankColours);
    }
}
