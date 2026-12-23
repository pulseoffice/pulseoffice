namespace PulseOffice.Document.Metadata;

public enum CustomPropertyKind { Text, Number, Boolean, Date }

public sealed class DocumentProperties
{
    public string? Title { get; set; }

    public string? Subject { get; set; }

    public string? Description { get; set; }

    public string? Author { get; set; }

    public string? LastModifiedBy { get; set; }

    public List<string> Keywords { get; } = [];

    public DateTimeOffset? Created { get; set; }

    public DateTimeOffset? Modified { get; set; }

    public string? Generator { get; set; }

    public string? Language { get; set; }

    public int EditingCycles { get; set; }

    public string? Company { get; set; }

    public string? Manager { get; set; }

    public string? Category { get; set; }

    public string? ContentStatus { get; set; }

    public static IReadOnlyList<string> OrganizationNames { get; } = ["Company", "Manager", "Category", "ContentStatus"];

    public string? Organization(string name) => name.Trim().ToUpperInvariant() switch
    {
        "COMPANY" => Company,
        "MANAGER" => Manager,
        "CATEGORY" => Category,
        "CONTENTSTATUS" => ContentStatus,
        _ => null,
    };

    public bool SetOrganization(string name, string? value)
    {
        var shown = string.IsNullOrEmpty(value) ? null : value;
        switch (name.Trim().ToUpperInvariant())
        {
            case "COMPANY": Company = shown; return true;
            case "MANAGER": Manager = shown; return true;
            case "CATEGORY": Category = shown; return true;
            case "CONTENTSTATUS": ContentStatus = shown; return true;
            default: return false;
        }
    }

    public Dictionary<string, string> Custom { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, CustomPropertyKind> CustomKinds { get; } = new(StringComparer.Ordinal);

    public CustomPropertyKind KindOf(string name) => CustomKinds.GetValueOrDefault(name, CustomPropertyKind.Text);

    public bool IsEmpty =>
        Title is null && Subject is null && Description is null && Author is null && Language is null
        && Company is null && Manager is null && Category is null && ContentStatus is null
        && Keywords.Count == 0 && Custom.Count == 0;

    public void CopyFrom(DocumentProperties other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Title = other.Title;
        Subject = other.Subject;
        Description = other.Description;
        Author = other.Author;
        LastModifiedBy = other.LastModifiedBy;
        Created = other.Created;
        Modified = other.Modified;
        Generator = other.Generator;
        Language = other.Language;
        EditingCycles = other.EditingCycles;
        Company = other.Company;
        Manager = other.Manager;
        Category = other.Category;
        ContentStatus = other.ContentStatus;

        Keywords.Clear();
        Keywords.AddRange(other.Keywords);

        Custom.Clear();
        foreach (var (key, value) in other.Custom) Custom[key] = value;

        CustomKinds.Clear();
        foreach (var (key, kind) in other.CustomKinds) CustomKinds[key] = kind;
    }

    public void MarkSaved(string generator, string? author)
    {
        Generator = generator;
        Modified = DateTimeOffset.Now;
        Created ??= Modified;
        EditingCycles++;

        if (author is { Length: > 0 })
        {
            Author ??= author;
            LastModifiedBy = author;
        }
    }
}
