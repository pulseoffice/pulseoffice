using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed record SheetMoveChoice(int Position, bool Copy, string Name, int Book = 0);

public sealed class SheetMovePlan
{
    private readonly IWorksheetTabPolicy _names;

    public SheetMovePlan(IReadOnlyList<string> sheets, int source, IWorksheetTabPolicy names, string? arriving = null)
    {
        Sheets = sheets ?? throw new ArgumentNullException(nameof(sheets));
        Source = source;
        _names = names ?? throw new ArgumentNullException(nameof(names));
        Arriving = arriving;
    }

    public IReadOnlyList<string> Sheets { get; }

    public int Source { get; }

    public string? Arriving { get; }

    public string? SuggestedCopyName { get; init; }

    public bool Foreign => Arriving is not null;

    public string Moved(bool copy, string copyName) => copy ? copyName : Arriving ?? Sheets[Source];

    public IReadOnlyList<string> Result(int position, bool copy, string copyName)
    {
        var order = Sheets.ToList();
        var moved = Moved(copy, copyName);
        if (!copy && !Foreign) order.RemoveAt(Source);
        var at = copy || Foreign || position <= Source ? position : position - 1;
        order.Insert(Math.Clamp(at, 0, order.Count), moved);
        return order;
    }

    public string? NameProblem(string name, bool copy)
    {
        if (!copy && !Foreign) return null;
        var trimmed = copy ? name.Trim() : Arriving!;
        if (trimmed.Length == 0) return null;
        if (!_names.NameAllowed(trimmed)) return "sheet.name.invalid";
        return Sheets.Contains(trimmed, StringComparer.CurrentCultureIgnoreCase) ? "sheet.name.taken" : null;
    }
}

public sealed class SheetMoveView : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint
{
    private readonly LedgerDialogKit _kit;
    private SheetMovePlan _plan;
    private readonly IReadOnlyList<(string Title, SheetMovePlan Plan)> _books;
    private readonly string _ownSuggestion;
    private readonly WrapPanel _tabs = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _nameError;
    private readonly DialogRow _nameRow;

    public SheetMoveView(LedgerDialogKit kit, SheetMovePlan plan, string suggestedCopyName, IReadOnlyList<(string Title, SheetMovePlan Plan)>? books = null)
    {
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        _plan = plan ?? throw new ArgumentNullException(nameof(plan));
        _books = books is { Count: > 1 } ? books : [(string.Empty, plan)];
        _ownSuggestion = suggestedCopyName;

        Action = kit.Choices("sheet.move.action",
        [
            ("move", "sheet.position", "sheet.move.moveAction"),
            ("copy", "sort.level.copy", "sheet.move.copyAction"),
        ], 0, showLabels: true);

        Positions = new ListBox { MaxHeight = 200 };
        Book = new ComboBox
        {
            ItemsSource = (List<string>)[.. _books.Select(book => book.Title)],
            SelectedIndex = 0,
            IsVisible = _books.Count > 1,
        }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(220));
        AutomationProperties.SetName(Book, kit["sheet.move.book"]);
        FillPositions();
        AutomationProperties.SetName(Positions, kit["sheet.move.position"]);

        CopyName = new TextBox { PlaceholderText = suggestedCopyName }.Sized(TextBox.MinWidthProperty, m => m.Scaled(220));
        _nameError = kit.Note();
        _nameError.Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);

        var layout = new TwoPaneDialogLayout()
        {
            Header = new HelpTip(
                kit.Texts.Format("sheet.move.explanation", plan.Sheets[plan.Source]) + " " + kit["sheet.move.help"], kit.Texts, kit.Splitter),
            Preview = new StackPanel { Children = { kit.Caption("sheet.move.result"), _tabs } }.Sized(StackPanel.WidthProperty, m => m.Scaled(220)).Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
        };
        var what = layout.AddSection(kit["sheet.move.action"]);
        what.Add(null, Action, DialogRowKind.Wide);
        var where = layout.AddSection(kit["sheet.move.position"]);
        if (_books.Count > 1) where.Add(kit["sheet.move.book"], Book);
        where.Add(null, new PanelListFrame(Positions), DialogRowKind.Wide);
        _nameRow = where.Add(kit["sheet.move.name"], new StackPanel { Spacing = 2, Children = { CopyName, _nameError } });
        Layout = layout;
        Content = layout;

        Action.SelectionChanged += (_, _) => Refresh();
        Positions.SelectionChanged += (_, _) => Refresh();
        Book.SelectionChanged += (_, _) =>
        {
            _plan = _books[Math.Max(Book.SelectedIndex, 0)].Plan;
            CopyName.PlaceholderText = Suggested;
            FillPositions();
            Refresh();
        };
        CopyName.TextChanged += (_, _) => Refresh();

        Footer = new DialogFooter()
            .WithCancel(kit["dialog.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(kit["sheet.move.confirm"], () => Completed?.Invoke(this, Choice), out var confirm, primary: true);
        Confirm = confirm;
        Refresh();
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public double? PreferredWidth => Layout.SuggestedWidth;

    public TwoPaneDialogLayout Layout { get; }

    public IconChoiceGroup Action { get; }

    public ListBox Positions { get; }

    public ComboBox Book { get; }

    private void FillPositions()
    {
        Positions.ItemsSource = (List<string>)[.. _plan.Sheets.Select(name => _kit.Texts.Format("sheet.move.before", name)), _kit["sheet.move.last"]];
        Positions.SelectedIndex = _plan.Sheets.Count;
    }

    public TextBox CopyName { get; }

    private string Suggested => _plan.SuggestedCopyName ?? _ownSuggestion;

    private string ShownName => (CopyName.Text ?? string.Empty).Trim() is { Length: > 0 } typed ? typed : Suggested;

    public Button Confirm { get; }

    public IReadOnlyList<string> ResultTabs => [.. _tabs.Children.OfType<Border>().Select(tab => (tab.Child as TextBlock)?.Text ?? string.Empty)];

    public SheetMoveChoice Choice => new(Math.Max(Positions.SelectedIndex, 0), Action.SelectedIndex == 1, ShownName, Math.Max(Book.SelectedIndex, 0));

    private void Refresh()
    {
        var choice = Choice;
        _nameRow.IsVisible = choice.Copy;
        var problem = _plan.NameProblem(choice.Name, choice.Copy);
        _nameError.Text = problem is null ? string.Empty : _kit.Texts.Format(problem, choice.Name);
        _nameError.IsVisible = problem is not null;
        Confirm.IsEnabled = problem is null;

        var result = _plan.Result(choice.Position, choice.Copy, choice.Name);
        var moved = _plan.Moved(choice.Copy, choice.Name);
        _tabs.Children.Clear();
        foreach (var name in result)
        {
            var highlighted = name == moved;
            var tab = new Border
            {
                Padding = new Thickness(8, 3),
                Margin = new Thickness(0, 0, 2, 2),
                CornerRadius = new CornerRadius(0, 0, 4, 4),
                BorderThickness = new Thickness(1, 0, 1, highlighted ? 2 : 1),
                Child = new TextBlock { Text = name, FontWeight = highlighted ? FontWeight.SemiBold : FontWeight.Normal }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall),
            };
            tab.Themed(Border.BorderBrushProperty, highlighted ? "PulseAccent" : Palette.Keys.Border)
               .Themed(Border.BackgroundProperty, highlighted ? "PulseAccentSubtle" : Palette.Keys.Surface);
            _tabs.Children.Add(tab);
        }
    }
}
