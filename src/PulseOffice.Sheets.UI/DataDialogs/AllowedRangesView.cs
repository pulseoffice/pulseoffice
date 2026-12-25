using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed record AllowedRangeDraft(string Title, IReadOnlyList<CellRange> Ranges, string? KeptPasswordHash, string? NewPassword);

public sealed class AllowedRangesView : LedgerDialogView
{
    private readonly List<AllowedRangeDraft> _drafts;
    private readonly bool _locked;
    private int _editing = -1;

    public AllowedRangesView(LedgerDialogKit kit, SheetProtection protection, string suggestedRange)
        : base(kit, "protect.ranges.explanation")
    {
        ArgumentNullException.ThrowIfNull(protection);
        _locked = protection.IsEnabled;
        _drafts = [.. protection.AllowedRanges.Select(range => new AllowedRangeDraft(range.Title, range.Ranges, range.PasswordHash, null))];

        List = new ListBox { MaxHeight = 180 };
        List.SelectionChanged += (_, _) => Pick();
        Remove = new Button { Content = kit["protect.ranges.remove"], IsEnabled = false };
        Remove.Click += (_, _) => RemoveSelected();
        TitleBox = new TextBox { Text = NextTitle(), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        RangeBox = new TextBox { Text = suggestedRange, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch }.HoldsCode();
        PasswordBox = new TextBox { PasswordChar = '•', HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        Save = new Button { Content = kit["protect.ranges.add"] };
        Save.Click += (_, _) => SaveEntry();

        var ranges = Layout.AddSection(kit["protect.ranges.section.list"]);
        ranges.Add(null, List, DialogRowKind.Wide);
        ranges.Add(null, Remove, DialogRowKind.Wide);
        var entry = Layout.AddSection(kit["protect.ranges.section.entry"]);
        entry.Add(kit["protect.ranges.title"], TitleBox);
        entry.Add(kit["protect.ranges.refersTo"], RangeBox);
        entry.Add(kit["protect.ranges.password"], PasswordBox);
        entry.Add(null, Save, DialogRowKind.Indented);
        if (_locked) entry.Add(null, kit.Note(kit["protect.ranges.locked"]), DialogRowKind.Wide);
        foreach (var editor in new Control[] { TitleBox, RangeBox, PasswordBox, Save, Remove }) editor.IsEnabled = !_locked && editor != Remove;
        Finish("protect.ranges.apply", entry);

        TitleBox.TextChanged += (_, _) => Refresh();
        RangeBox.TextChanged += (_, _) => Refresh();
        Fill();
        Refresh();
    }

    public ListBox List { get; }

    public Button Remove { get; }

    public TextBox TitleBox { get; }

    public TextBox RangeBox { get; }

    public TextBox PasswordBox { get; }

    public Button Save { get; }

    public IReadOnlyList<AllowedRangeDraft> Drafts => _drafts;

    protected override object? Result() => _locked ? null : _drafts.ToList();

    public static IReadOnlyList<CellRange>? ParseRanges(string? text)
    {
        var pieces = (text ?? string.Empty).Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (pieces.Length == 0) return null;
        var ranges = new List<CellRange>();
        foreach (var piece in pieces)
        {
            var bare = piece.TrimStart('=').Replace("$", string.Empty, StringComparison.Ordinal);
            if (CellRange.TryParseA1(bare, out var range)) ranges.Add(range);
            else if (CellAddress.TryParseA1(bare, out var cell)) ranges.Add(new CellRange(cell, cell));
            else return null;
        }
        return ranges;
    }

    public void SaveEntry()
    {
        if (_locked || EntryProblem() is not null || ParseRanges(RangeBox.Text) is not { } ranges) return;
        var title = TitleBox.Text!.Trim();
        var password = PasswordBox.Text is { Length: > 0 } typed ? typed : null;
        var kept = _editing >= 0 && password is null ? _drafts[_editing].KeptPasswordHash : null;
        var draft = new AllowedRangeDraft(title, ranges, kept, password);
        if (_editing >= 0) _drafts[_editing] = draft;
        else _drafts.Add(draft);
        _editing = -1;
        TitleBox.Text = NextTitle();
        PasswordBox.Text = string.Empty;
        Fill();
        Refresh();
    }

    private void RemoveSelected()
    {
        var index = List.SelectedIndex;
        if (_locked || index < 0) return;
        _drafts.RemoveAt(index);
        _editing = -1;
        Fill();
        Refresh();
    }

    private void Pick()
    {
        var index = List.SelectedIndex;
        Remove.IsEnabled = !_locked && index >= 0;
        if (index < 0 || index >= _drafts.Count) return;
        _editing = index;
        TitleBox.Text = _drafts[index].Title;
        RangeBox.Text = string.Join(";", _drafts[index].Ranges.Select(range => range.ToString()));
        PasswordBox.Text = string.Empty;
        Save.Content = Kit["protect.ranges.update"];
    }

    private void Fill()
    {
        List.ItemsSource = _drafts.Select(Describe).ToList();
        Save.Content = Kit["protect.ranges.add"];
        Remove.IsEnabled = false;
    }

    private string Describe(AllowedRangeDraft draft) =>
        string.Join("   ", new[] { draft.Title, string.Join(";", draft.Ranges.Select(range => range.ToString())),
            draft.KeptPasswordHash is not null || draft.NewPassword is not null ? Kit["protect.ranges.withPassword"] : string.Empty }.Where(part => part.Length > 0));

    private string NextTitle()
    {
        var number = 1;
        while (_drafts.Any(draft => string.Equals(draft.Title, Kit.Texts.Format("protect.ranges.defaultTitle", number), StringComparison.OrdinalIgnoreCase))) number++;
        return Kit.Texts.Format("protect.ranges.defaultTitle", number);
    }

    private string? EntryProblem()
    {
        var title = TitleBox.Text?.Trim() ?? string.Empty;
        if (title.Length == 0) return Kit["protect.ranges.noTitle"];
        if (_drafts.Where((_, index) => index != _editing).Any(draft => string.Equals(draft.Title, title, StringComparison.OrdinalIgnoreCase)))
            return Kit["protect.ranges.duplicateTitle"];
        return ParseRanges(RangeBox.Text) is null ? Kit["protect.ranges.badRange"] : null;
    }

    private void Refresh()
    {
        var problem = _locked ? null : EntryProblem();
        Save.IsEnabled = !_locked && problem is null;
        Report(problem, !_locked);
    }
}
