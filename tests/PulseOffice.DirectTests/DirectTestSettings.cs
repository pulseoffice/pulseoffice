namespace PulseOffice.DirectTests;

public sealed class DirectTestSettings
{
    public DirectTestSettings()
    {
        Repository = LocateRepository();
        DocumentsRoot = Variable("DIRECT_TESTS_DOCUMENTS") ?? Path.Combine(Repository, "tmp", "test-documents");
        RunFolder = Variable("DIRECT_TESTS_RUN")
            ?? Path.Combine(Repository, "tmp", "direct-test-runs", DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
        Category = List("DIRECT_TESTS_CATEGORY");
        Format = List("DIRECT_TESTS_FORMAT");
        Files = List("DIRECT_TESTS_FILES");
        Limit = int.TryParse(Variable("DIRECT_TESTS_LIMIT"), out var limit) ? limit : null;
        Apps = List("DIRECT_TESTS_APPS") ?? new HashSet<string>(["pulseoffice", "reference", "onlyoffice"]);
        DocumentSeconds = int.TryParse(Variable("DIRECT_TESTS_DOCUMENT_SECONDS"), out var seconds) ? seconds : 180;
        ScreenshotCap = int.TryParse(Variable("DIRECT_TESTS_SCREENSHOTS"), out var cap) ? cap : 6;
        PulseOfficeExecutable = Path.Combine(Repository, "src", "PulseOffice.Desktop", "bin", "Debug", "net10.0", "PulseOffice");
    }

    public string Repository { get; }

    public string DocumentsRoot { get; }

    public string RunFolder { get; }

    public IReadOnlySet<string>? Category { get; }

    public IReadOnlySet<string>? Format { get; }

    public IReadOnlySet<string>? Files { get; }

    public int? Limit { get; }

    public IReadOnlySet<string> Apps { get; }

    public int DocumentSeconds { get; }

    public int ScreenshotCap { get; }

    public string PulseOfficeExecutable { get; }

    public string ScreenSize => "1600x1000";

    private static string? Variable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

    private static HashSet<string>? List(string name) =>
        Variable(name) is { } value && value != "all"
            ? new HashSet<string>(value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal)
            : null;

    private static string LocateRepository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx");
    }
}
