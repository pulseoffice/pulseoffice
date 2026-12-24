using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public enum ValidationKind
{
    Any, WholeNumber, Decimal, List, Date, Time, TextLength, Custom,
}

public enum ValidationOperator
{
    Between, NotBetween, Equal, NotEqual, Greater, Less, GreaterOrEqual, LessOrEqual,
}

public enum ValidationAlert { Stop, Warning, Information }

public sealed record DataValidation
{
    public required CellRange Range { get; init; }

    public ValidationKind Kind { get; init; } = ValidationKind.Any;

    public ValidationOperator Operator { get; init; } = ValidationOperator.Between;

    public string? FirstFormula { get; init; }

    public string? SecondFormula { get; init; }

    public IReadOnlyList<string> ListValues { get; init; } = [];

    public bool AllowBlank { get; init; } = true;

    public bool ShowDropdown { get; init; } = true;

    public bool SortDropdown { get; init; }

    public string? InputTitle { get; init; }

    public string? InputMessage { get; init; }

    public bool ShowInputMessage { get; init; } = true;

    public bool ShowErrorAlert { get; init; } = true;

    public ValidationAlert Alert { get; init; } = ValidationAlert.Stop;

    public string? ErrorTitle { get; init; }

    public string? ErrorMessage { get; init; }
}

public sealed record SheetProtection
{
    public bool IsEnabled { get; init; }

    public string? PasswordHash { get; init; }

    public bool AllowSelectLockedCells { get; init; } = true;

    public bool AllowSelectUnlockedCells { get; init; } = true;

    public bool AllowFormatCells { get; init; }

    public bool AllowInsertRows { get; init; }

    public bool AllowInsertColumns { get; init; }

    public bool AllowDeleteRows { get; init; }

    public bool AllowDeleteColumns { get; init; }

    public bool AllowSort { get; init; }

    public bool AllowFilter { get; init; }

    public bool AllowEditObjects { get; init; }

    public bool AllowFormatColumns { get; init; }

    public bool AllowFormatRows { get; init; }

    public bool AllowInsertHyperlinks { get; init; }

    public bool AllowPivotTables { get; init; }

    public bool AllowEditScenarios { get; init; }

    public IReadOnlyList<AllowedEditRange> AllowedRanges { get; init; } = [];

    public bool PermitsColumnFormat => !IsEnabled || AllowFormatColumns;

    public bool PermitsRowFormat => !IsEnabled || AllowFormatRows;

    public bool PermitsPivotTables => !IsEnabled || AllowPivotTables;

    public bool BlocksObjects => IsEnabled && !AllowEditObjects;

    public bool HidesFormulaOf(Styling.CellStyle style) => IsEnabled && (style.HideFormula || style.HideAll);

    public bool HidesContentOf(Styling.CellStyle style) => IsEnabled && style.HideAll;

    public bool Accepts(string? password) =>
        PasswordHash is null || (password is not null && PasswordKey.Parse(PasswordHash).Matches(password));

    public static readonly SheetProtection None = new();
}

public sealed record AllowedEditRange(string Title, IReadOnlyList<Addressing.CellRange> Ranges, string? PasswordHash = null)
{
    public bool Contains(Addressing.CellAddress address) => Ranges.Any(range => range.Contains(address));

    public bool Covers(Addressing.CellRange range) => Ranges.Any(own => own.Contains(range.Start) && own.Contains(range.End));

    public bool Accepts(string? password) =>
        PasswordHash is null || (password is not null && PasswordKey.Parse(PasswordHash).Matches(password));

    public bool Equals(AllowedEditRange? other) =>
        other is not null && Title == other.Title && PasswordHash == other.PasswordHash && Ranges.SequenceEqual(other.Ranges);

    public override int GetHashCode() => HashCode.Combine(Title, PasswordHash, Ranges.Count);
}
