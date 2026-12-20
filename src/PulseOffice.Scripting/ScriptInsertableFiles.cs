namespace PulseOffice.Scripting;

public interface IScriptInsertableFiles
{
    ScriptFile Image(string path);

    ScriptFile Media(string path);

    ScriptFile ChartData(string path);
}

public sealed class ScriptInsertableFiles(IScriptFileReader files) : IScriptInsertableFiles
{
    private const long LargestImageBytes = 64L * 1024 * 1024;

    private const long LargestMediaBytes = 512L * 1024 * 1024;

    private const long LargestChartDataBytes = 4L * 1024 * 1024;

    private readonly IReadOnlySet<string> _imageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".svg",
    };

    private readonly IReadOnlySet<string> _mediaExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".ogg", ".m4a", ".aac", ".flac", ".mp4", ".mov", ".m4v", ".webm", ".avi", ".mkv",
    };

    private readonly IReadOnlySet<string> _chartDataExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".csv", ".tsv", ".txt" };

    public ScriptFile Image(string path) => files.Read(path, _imageExtensions, LargestImageBytes);

    public ScriptFile Media(string path) => files.Read(path, _mediaExtensions, LargestMediaBytes);

    public ScriptFile ChartData(string path) => files.Read(path, _chartDataExtensions, LargestChartDataBytes);
}
