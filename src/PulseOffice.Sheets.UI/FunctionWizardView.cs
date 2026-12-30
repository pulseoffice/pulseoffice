using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI;

public sealed class FunctionWizardView : UserControl, IDialogContent, PulseOffice.UI.Controls.IDialogFooterOwner
{
    private readonly SearchFolding _folding = new();

    private readonly IReadOnlyList<FunctionDefinition> _functions;
    private readonly ITextCatalog _texts;

    public IFunctionSignatures Signatures { get; set; } = new FunctionSignatures();

    public IFunctionArgumentNames ArgumentNames { get; set; } = new FunctionArgumentNames();

    public IFunctionDescriptions Descriptions { get; set; } = new FunctionDescriptions();

    public Func<string, string?>? Evaluate { get; set; }

    private string ArgumentLabel(int index) => Chosen is { } function && Signatures.ArgumentName(function.Name, index) is { Length: > 0 } name
        ? ArgumentNames.Localize(name, Language)
        : _texts.Format("functions.argument", index + 1);

    private readonly ListBox _categories = new();
    private readonly ListBox _list = new();
    private Button? _confirm;
    private readonly TextBox _search = new();
    private readonly TextBlock _description = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _signature = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _arguments = new() { Spacing = 4 };
    private readonly TextBlock _preview = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _value = new() { TextWrapping = TextWrapping.Wrap };

    private const double CategoryRowFrame = 40;

    private readonly List<TextBox> _argumentBoxes = [];
    private List<FunctionDefinition> _shown = [];

    public event EventHandler<object?>? Completed;

    public Avalonia.Controls.Control? Footer { get; private set; }

    private readonly IFormulaLocalization _localization;

    private readonly IFunctionCategoryLooks _looks;
    private readonly PulseOffice.UI.Icons.IIconCatalog _icons;

    public FunctionWizardView(
        IFunctionRegistry registry, ITextCatalog texts, IFormulaLocalization localization, IFunctionCategoryLooks looks, PulseOffice.UI.Icons.IIconCatalog icons)
    {
        _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        ArgumentNullException.ThrowIfNull(registry);
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));

        _functions = [.. registry.All.OrderBy(function => function.Name, StringComparer.Ordinal)];
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        Content = Build(registry);
        Reload();
    }

    private Control Build(IFunctionRegistry registry)
    {
        Footer = new PulseOffice.UI.Controls.DialogFooter()
            .WithCancel(_texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(_texts["prompt.confirm"], () => { if (Chosen is not null) Completed?.Invoke(this, Formula()); }, out _confirm, primary: true);

        _search.PlaceholderText = _texts["functions.search"];
        _search.TextChanged += (_, _) => Reload();

        _categories.ItemsSource = _looks.Entries(registry.Categories,
            category => category is null ? _functions.Count : _functions.Count(function => function.Category == category));
        _categories.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<FunctionCategoryEntry?>((entry, _) => entry is null ? new Panel() : CategoryRow(entry), supportsRecycling: false);

        _categories.SelectedIndex = 0;
        _categories.Classes.Add("compact");
        _categories.SelectionChanged += (_, _) => Reload();

        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string?>((name, _) => FunctionRow(name ?? string.Empty), supportsRecycling: false);
        _list.Classes.Add("compact");
        _list.SelectionChanged += (_, _) => Describe();

        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
        }.SizedColumns(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{CategoriesWidth(InterfaceMetrics.GetCurrent(this))},190,*")).Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);

        _search.Sized(TextBox.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingMedium));
        Grid.SetColumnSpan(_search, 3);

        var categories = Column(_texts["functions.categories"], Plate(_categories));
        var functions = Column(_texts["functions.list"], Plate(_list));
        var detail = Detail();

        Grid.SetRow(categories, 1);
        Grid.SetRow(functions, 1);
        Grid.SetRow(detail, 1);

        Grid.SetColumn(categories, 0);
        Grid.SetColumn(functions, 1);
        Grid.SetColumn(detail, 2);

        layout.Children.Add(_search);
        layout.Children.Add(categories);
        layout.Children.Add(functions);
        layout.Children.Add(detail);

        return new PulseOffice.UI.Controls.Dialogs.PreferredHeight(layout, 360);
    }

    public IReadOnlyList<FunctionCategoryEntry> Categories => _categories.ItemsSource as IReadOnlyList<FunctionCategoryEntry> ?? [];

    public void SelectCategory(int index) => _categories.SelectedIndex = index;

    public int ShownCount => _shown.Count;

    public string DescriptionText => _description.Text ?? string.Empty;

    public string ValueText => _value.Text ?? string.Empty;

    public void Search(string text) => _search.Text = text;

    public void FillArgument(int index, string text)
    {
        if (index < _argumentBoxes.Count) _argumentBoxes[index].Text = text;
    }

    private double CategoriesWidth(PulseOffice.UI.Theming.DesignTokens.Metrics metrics)
    {
        var widths = new PulseOffice.UI.Controls.Text.LabelWidth(new ThemeInterfaceFont());
        var widest = Categories.Select(entry => widths.Of(entry.Label, metrics.FontSize)
            + widths.Of(entry.Count.ToString(System.Globalization.CultureInfo.CurrentCulture), metrics.FontSizeSmall)).DefaultIfEmpty(0).Max();
        return Math.Clamp(Math.Ceiling(widest + metrics.IconSize * 0.85 + 2 * metrics.SpacingSmall + CategoryRowFrame), 198, 300);
    }

    private Control CategoryRow(FunctionCategoryEntry entry)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        if (_icons.Find(entry.Icon) is { } icon)
            row.Children.Add(new PulseOffice.UI.Controls.IconView(icon, m => m.IconSize * 0.85) { VerticalAlignment = VerticalAlignment.Center });
        var label = new TextBlock { Text = entry.Label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(label, entry.Label);
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        var count = new TextBlock
        {
            Text = entry.Count.ToString(System.Globalization.CultureInfo.CurrentCulture),
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(count, 2);
        row.Children.Add(count);
        Avalonia.Automation.AutomationProperties.SetName(row, entry.Label);
        return row;
    }

    private Control Detail()
    {
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*,Auto,Auto") };

        _signature.FontWeight = FontWeight.SemiBold;
        _signature.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        _signature.HoldsCode();
        _signature.FontFamily = new FontFamily("Menlo, Consolas, monospace");

        var signaturePlate = new Border
        {
            Child = _signature,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        signaturePlate.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);

        _description.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _description.Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        _description.ClipToBounds = false;
        _description.Sized(TextBlock.LineHeightProperty, m => m.FontSizeSmall * 1.5);
        _description.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var argumentsCaption = Caption(_texts["functions.arguments"]);
        argumentsCaption.Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, m.SpacingSmall / 2));

        _preview.HoldsCode();
        _preview.FontFamily = new FontFamily("Menlo, Consolas, monospace");
        _preview.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);

        _value.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _value.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var previewPlate = new Border
        {
            Child = new StackPanel { Children = { _preview, _value } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall / 2),
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        previewPlate.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);

        var resultCaption = Caption(_texts["functions.result"]);
        resultCaption.Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, m.SpacingSmall / 2));

        var scroller = new ScrollViewer
        {
            Content = _arguments,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        var caption = Caption(_texts["functions.list"]);
        caption.Opacity = 0;

        Grid.SetRow(caption, 0);
        Grid.SetRow(signaturePlate, 1);
        Grid.SetRow(_description, 2);
        Grid.SetRow(argumentsCaption, 3);
        Grid.SetRow(scroller, 4);
        Grid.SetRow(resultCaption, 5);
        Grid.SetRow(previewPlate, 6);

        layout.Children.Add(caption);
        layout.Children.Add(signaturePlate);
        layout.Children.Add(_description);
        layout.Children.Add(argumentsCaption);
        layout.Children.Add(scroller);
        layout.Children.Add(resultCaption);
        layout.Children.Add(previewPlate);

        return layout;
    }

    private static Control FunctionRow(string name)
    {
        var row = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(row, name);
        return row;
    }

    private Control Column(string caption, Control content)
    {
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };

        var title = Caption(caption);

        Grid.SetRow(title, 0);
        Grid.SetRow(content, 1);

        layout.Children.Add(title);
        layout.Children.Add(content);

        return layout;
    }

    private Control Plate(Control content)
    {
        var plate = new Border
        {
            Child = content,
            BorderThickness = new Thickness(1),
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        plate.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        plate.Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        if (content is ListBox list)
        {
            list.BorderThickness = default;
            list.Background = Brushes.Transparent;
        }

        return plate;
    }

    private TextBlock Caption(string text) =>
        new TextBlock
        {
            Text = HeadingCase.Capitals(text),
        }.Spaced()
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall / 2))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private void Reload()
    {
        var query = _folding.Query(_search.Text);

        var category = (_categories.SelectedItem as FunctionCategoryEntry)?.Category;

        _shown = [.. _functions
            .Where(function => category is null || function.Category == category)
            .Where(function => query.Finds(function.Name)
                || query.Finds(Shown(function))
                || query.Finds(function.Description))
            .OrderBy(function => Closeness(Shown(function), query))
            .ThenBy(Shown, StringComparer.CurrentCultureIgnoreCase)];

        _list.ItemsSource = _shown.Select(Shown).ToList();
        _list.SelectedIndex = _shown.Count > 0 ? 0 : -1;

        Describe();
    }

    private static int Closeness(string name, ISearchQuery query) =>
        query.IsEmpty || query.Is(name) ? 0
        : query.Begins(name) ? 1
        : query.Finds(name) ? 2
        : 3;

    private FunctionDefinition? Chosen =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _shown.Count ? _shown[_list.SelectedIndex] : null;

    private void Describe()
    {
        _arguments.Children.Clear();
        _argumentBoxes.Clear();
        if (_confirm is not null) _confirm.IsEnabled = Chosen is not null;

        if (Chosen is not { } function)
        {
            _signature.Text = _texts["functions.choose"];
            _description.Text = _texts["functions.none"];
            _preview.Text = string.Empty;
            _value.Text = string.Empty;
            return;
        }

        var slots = function.MaxArguments is int.MaxValue or > 6
            ? Math.Max(Math.Max(function.MinArguments, 3), Signatures.Arguments(function.Name).Count)
            : function.MaxArguments;

        _signature.Text = $"{Shown(function)}({string.Join(ArgumentSeparator,
            Enumerable.Range(0, slots).Select(ArgumentLabel))})";

        _description.Text = Descriptions.Describe(function.Name, Language) ?? function.Description ?? _texts.Format("functions.category", CategoryLabel(function.Category));

        for (var index = 0; index < slots; index++)
        {
            var box = new TextBox().Sized(TextBox.MinHeightProperty, m => m.ControlHeight).HoldsCode();
            Avalonia.Automation.AutomationProperties.SetName(box, ArgumentLabel(index));
            box.TextChanged += (_, _) => UpdatePreview();

            _argumentBoxes.Add(box);
            _arguments.Children.Add(Named(ArgumentLabel(index), box));
        }

        if (slots == 0) _arguments.Children.Add(new TextBlock
        {
            Text = "—",
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        UpdatePreview();
    }

    private Grid Named(string label, TextBox box)
    {
        var name = new TextBlock
        {
            Text = label,
            TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        ToolTip.SetTip(name, label);
        Grid.SetColumn(box, 1);
        return new Grid { Children = { name, box } }.SizedColumns("110,*").Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
    }

    private string CategoryLabel(string category) =>
        Categories.FirstOrDefault(entry => entry.Category == category)?.Label ?? category;

    private void UpdatePreview()
    {
        var formula = Formula();
        _preview.Text = formula;
        _value.Text = formula.Length > 0 && Evaluate?.Invoke(formula) is { } value
            ? _texts.Format("functions.value", value)
            : string.Empty;
    }

    private string Formula()
    {
        if (Chosen is not { } function) return string.Empty;

        var arguments = _argumentBoxes
            .Select(box => box.Text?.Trim() ?? string.Empty)
            .ToList();

        while (arguments.Count > 0 && arguments[^1].Length == 0) arguments.RemoveAt(arguments.Count - 1);

        return $"={Shown(function)}({string.Join(ArgumentSeparator, arguments)})";
    }

    private string Language => _texts.Language.Tag;

    private string ArgumentSeparator => _localization.Punctuation(Language).Argument + " ";

    private string Shown(FunctionDefinition function) => _localization.FunctionName(function.Name, Language);
}
