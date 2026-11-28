using System.Text.Json.Serialization;

namespace PulseOffice.DirectTests.Results;

[JsonConverter(typeof(JsonStringEnumConverter<CheckStatus>))]
public enum CheckStatus
{
    Pass,
    Fail,
    Unverifiable,
}

public sealed record CheckResult(string Name, CheckStatus Status, string Expected, string Actual, string? Id = null, string? Location = null);

public sealed class AppRun(string app)
{
    public string App { get; } = app;

    public bool Opened { get; set; }

    public List<CheckResult> Checks { get; } = [];

    public List<string> Screenshots { get; } = [];

    public List<string> Notes { get; } = [];

    public double Seconds { get; set; }

    public bool Passed => Opened && Checks.All(check => check.Status != CheckStatus.Fail);

    public void Check(string name, bool passed, object? expected, object? actual, string? id = null, string? location = null) =>
        Checks.Add(new CheckResult(name, passed ? CheckStatus.Pass : CheckStatus.Fail, Show(expected), Show(actual), id, location));

    public void Unverifiable(string name, object? expected, string reason, string? id = null, string? location = null) =>
        Checks.Add(new CheckResult(name, CheckStatus.Unverifiable, Show(expected), reason, id, location));

    private static string Show(object? value) => value switch
    {
        null => "",
        string text => text,
        System.Collections.IEnumerable items => "[" + string.Join(", ", items.Cast<object?>()) + "]",
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "",
    };
}

public sealed record DocumentResult(
    string File,
    string Group,
    string Category,
    string Format,
    string? Producer,
    IReadOnlyList<AppRun> Apps);
