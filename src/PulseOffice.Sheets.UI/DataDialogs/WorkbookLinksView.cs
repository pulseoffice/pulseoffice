using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.DataDialogs;

public enum WorkbookLinkAction { Update, ChangeSource, Break }

public sealed record WorkbookLinkChoice(WorkbookLinkAction Action, string Target, string? Replacement = null);

public sealed class WorkbookLinksView : LedgerDialogView
{
    private readonly IReadOnlyList<ExternalBookUse> _uses;
    private WorkbookLinkChoice? _choice;

    public WorkbookLinksView(LedgerDialogKit kit, IReadOnlyList<ExternalBookUse> uses, Func<CancellationToken, Task<string?>>? browse = null)
        : base(kit, "workbookLinks.explanation")
    {
        _uses = uses ?? throw new ArgumentNullException(nameof(uses));
        List = new ListBox { MaxHeight = 200, ItemsSource = uses.Select(Describe).ToList(), SelectedIndex = uses.Count > 0 ? 0 : -1 };
        Source = new TextBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        ChangeButton = new Button { Content = kit["workbookLinks.changeSource"] };
        BreakButton = new Button { Content = kit["workbookLinks.break"] };
        BrowseButton = new Button { Content = kit["workbookLinks.browse"], IsVisible = browse is not null };
        BrowseButton.Click += async (_, _) =>
        {
            if (browse is not null && await browse(CancellationToken.None).ConfigureAwait(true) is { Length: > 0 } chosen) Source.Text = chosen;
        };
        ChangeButton.Click += (_, _) => Choose(WorkbookLinkAction.ChangeSource);
        BreakButton.Click += (_, _) => Choose(WorkbookLinkAction.Break);
        List.SelectionChanged += (_, _) => Refresh();
        Source.TextChanged += (_, _) => Refresh();

        var links = Layout.AddSection(kit["workbookLinks.section.links"]);
        links.Add(null, uses.Count == 0 ? kit.Note(kit["workbookLinks.none"]) : List, DialogRowKind.Wide);
        var source = Layout.AddSection(kit["workbookLinks.section.source"]);
        var origin = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        origin.Children.Add(Source);
        Grid.SetColumn(BrowseButton, 1);
        origin.Children.Add(BrowseButton);
        source.Add(kit["workbookLinks.newSource"], origin);
        var buttons = new WrapPanel().Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);
        buttons.Children.Add(ChangeButton);
        buttons.Children.Add(BreakButton);
        source.Add(null, buttons, DialogRowKind.Indented);
        Finish("workbookLinks.update", source);
        Refresh();
    }

    public ListBox List { get; }

    public TextBox Source { get; }

    public Button ChangeButton { get; }

    public Button BreakButton { get; }

    public Button BrowseButton { get; }

    private string? Selected => List.SelectedIndex is var index and >= 0 && index < _uses.Count ? _uses[index].Target : null;

    protected override object? Result() => _choice ?? (Selected is { } target ? new WorkbookLinkChoice(WorkbookLinkAction.Update, target) : null);

    private void Choose(WorkbookLinkAction action)
    {
        if (Selected is not { } target) return;
        if (action == WorkbookLinkAction.ChangeSource && Source.Text?.Trim() is not { Length: > 0 }) return;
        _choice = new WorkbookLinkChoice(action, target, action == WorkbookLinkAction.ChangeSource ? Source.Text!.Trim() : null);
        Complete(_choice);
    }

    private string Describe(ExternalBookUse use) =>
        Kit.Texts.Format("workbookLinks.item", use.Target, string.Join(", ", use.Sheets), use.Formulas);

    private void Refresh()
    {
        var chosen = Selected is not null;
        ChangeButton.IsEnabled = chosen && Source.Text?.Trim() is { Length: > 0 };
        BreakButton.IsEnabled = chosen;
        Report(chosen ? null : Kit["workbookLinks.noneSelected"], chosen);
    }
}
