using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public abstract record FormField(string Key, string Label)
{
    public Func<IReadOnlyDictionary<string, object>, bool>? ShownWhen { get; init; }

    public string? Section { get; init; }
}

public sealed record FormSection(string? Title, IReadOnlyList<FormField> Fields)
{
    public IEnumerable<FormField> Declared => Fields.Select(declared => declared with { Section = Title ?? string.Empty });
}

public sealed record TextField(string Key, string Label, string Initial = "", string? Placeholder = null)
    : FormField(Key, Label)
{
    public bool Multiline { get; init; }

    public bool Secret { get; init; }

    public Func<IReadOnlyDictionary<string, object>, string?>? Problem { get; init; }
}

public sealed record NumberField(
    string Key, string Label, double Initial = 0, double Minimum = double.MinValue,
    double Maximum = double.MaxValue, double Step = 1) : FormField(Key, Label)
{
    public string? Unit { get; init; }

    public bool Integer { get; init; }

    public double? LargeStep { get; init; }

    public IReadOnlyList<double> Presets { get; init; } = [];

    public bool ShowSlider { get; init; }
}

public sealed record FormServices(IMeasureUnits Units, IMeasureLabelReader Labels, IHelpTextSplitter Help, IIconCatalog? Icons = null)
{
    public IAngleDialGeometry Angles { get; init; } = new AngleDialGeometry();

    public FormServices()
        : this(new MeasureUnits(), new HelpTextSplitter())
    {
    }

    public FormServices(IMeasureUnits units, IHelpTextSplitter help)
        : this(units, new MeasureLabelReader(units), help)
    {
    }
}

public sealed record ChoiceField(
    string Key, string Label, IReadOnlyList<string> Options, int Initial = 0) : FormField(Key, Label)
{
    public IReadOnlyList<string>? Descriptions { get; init; }
}

public sealed record DescribedChoice(string Label, string Description);

public sealed record FontField(string Key, string Label, string Initial, PulseOffice.UI.Controls.Fonts.IFontPickerFactory Fonts)
    : FormField(Key, Label)
{
    public string? Inherited { get; init; }
}

public sealed record PathField(string Key, string Label, string Initial, Func<CancellationToken, Task<string?>> Browse, string? Placeholder = null)
    : FormField(Key, Label);

public sealed record FormFieldEditor(Control Editor, Func<object> Read, bool Labelled = true)
{
    public Action<Action>? Observe { get; init; }

    public bool AlignTop { get; init; }

    public Func<Task<bool>>? ValidateAsync { get; init; }
}

public abstract record CustomFormField(string Key, string Label) : FormField(Key, Label)
{
    public abstract FormFieldEditor Create(ITextCatalog texts);
}

public sealed record CheckField(string Key, string Label, bool Initial = false) : FormField(Key, Label);

public sealed class FormPromptView : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint
{
    private readonly List<(FormField Field, Func<object> Read)> _fields = [];
    private readonly List<(Control Row, Func<IReadOnlyDictionary<string, object>, bool> Shown)> _conditional = [];
    private readonly List<(Control Row, Func<Task<bool>> ValidateAsync)> _validated = [];
    private readonly TwoPaneDialogLayout _layout;
    private readonly ITextCatalog _texts;
    private readonly FormServices _services;
    private readonly DialogFooter _footer;
    private bool _sizedByCaller;
    private bool _confirming;
    private readonly Button _confirm;

    public IReadOnlyList<FormField> Fields => [.. _fields.Select(entry => entry.Field)];

    public event EventHandler<object?>? Completed;

    public event EventHandler? ValuesChanged;

    public FormPromptView(
        string explanation, ITextCatalog texts, IReadOnlyList<FormSection> sections)
        : this(explanation, [.. (sections ?? throw new ArgumentNullException(nameof(sections))).SelectMany(section => section.Declared)], texts)
    {
    }

    public FormPromptView(
        string explanation, IReadOnlyList<FormField> fields, ITextCatalog texts, FormServices? services = null)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(texts);
        _texts = texts;
        _services = services ?? new FormServices();

        _layout = new TwoPaneDialogLayout() { Explanation = explanation };
        if (explanation.Length > 0)
        {
            _layout.Header = new HelpTip(explanation, texts, _services.Help);
        }
        AutomationProperties.SetName(_layout.PreviewHost, texts["form.preview"]);

        foreach (var group in new FormSectionGrouping(texts["form.section.options"]).Group(fields))
        {
            var section = _layout.AddSection(group.Title);
            if (group.Fields.All(field => field is CheckField)) section.SpaceRows(m => m.SpacingSmall);

            foreach (var field in group.Fields)
            {
                var row = section.Add(Build(field));
                if (field.ShownWhen is { } shown) _conditional.Add((row, shown));
            }
        }

        RefreshVisibility();

        _footer = new DialogFooter()
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["prompt.confirm"], () => _ = ConfirmAsync(), out _confirm, primary: true);

        Content = _layout;
    }

    public string ConfirmLabel
    {
        get => _confirm.Content as string ?? string.Empty;
        set => _confirm.Content = value;
    }

    public bool ShowButtons { get; set; } = true;

    public Control? Footer => ShowButtons ? _footer : null;

    public Control? Preview
    {
        get => _layout.Preview;
        set => _layout.Preview = value;
    }

    public TwoPaneDialogLayout Layout => _layout;

    public IReadOnlyDictionary<string, object> Values => Collect();

    public double? PreferredWidth => _sizedByCaller && Preview is null ? null : _layout.SuggestedWidth;

    public double? LeastWidth => _layout.SuggestedWidth;

    public double SuggestedWidth => _layout.SuggestedWidth;

    public async Task<bool> ValidateAsync()
    {
        foreach (var (row, validateAsync) in _validated)
            if (row.IsVisible && !await validateAsync().ConfigureAwait(true)) return false;

        return true;
    }

    private async Task ConfirmAsync()
    {
        if (_confirming) return;
        _confirming = true;
        try
        {
            if (await ValidateAsync().ConfigureAwait(true)) Completed?.Invoke(this, Collect());
        }
        finally
        {
            _confirming = false;
        }
    }

    private Dictionary<string, object> Collect() =>
        _fields.ToDictionary(entry => entry.Field.Key, entry => entry.Read());

    private void Touched()
    {
        RefreshVisibility();
        ValuesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshVisibility()
    {
        if (_conditional.Count == 0) return;

        var values = Collect();
        foreach (var (row, shown) in _conditional) row.IsVisible = shown(values);
        foreach (var section in _layout.Sections) section.IsVisible = section.Rows.Count == 0 || section.Rows.Any(row => row.IsVisible);
    }

    private DialogRow Build(FormField field)
    {
        switch (field)
        {
            case TextField text:
                var box = new TextBox
                {
                    Text = text.Initial,
                    PlaceholderText = text.Placeholder ?? string.Empty,
                    AcceptsReturn = text.Multiline,
                    TextWrapping = text.Multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    PasswordChar = text.Secret ? '\u2022' : default,
                    RevealPassword = false,
                };

                if (text.Multiline) box.MinHeight = 96;
                box.TextChanged += (_, _) => Touched();

                _fields.Add((field, () => box.Text ?? string.Empty));
                if (text.Problem is not { } problem)
                    return new DialogRow(field.Label, box, editorWidth: text.Multiline ? 320 : 240, alignTop: text.Multiline);

                var message = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }
                    .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);
                AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Assertive);
                var checkedRow = new DialogRow(field.Label, new StackPanel { Spacing = 4, Children = { box, message } }, editorWidth: 240, alignTop: true);
                box.TextChanged += (_, _) => message.IsVisible = false;
                _validated.Add((checkedRow, () =>
                {
                    var found = problem(Collect());
                    message.Text = found ?? string.Empty;
                    message.IsVisible = found is not null;
                    if (found is not null) box.Focus();
                    return Task.FromResult(found is null);
                }));
                return checkedRow;

            case PathField path:
                var pathBox = new TextBox
                {
                    Text = path.Initial,
                    PlaceholderText = path.Placeholder ?? string.Empty,
                }.HoldsCode();
                var browse = new Button { Content = _texts["form.browse"], VerticalAlignment = VerticalAlignment.Stretch };
                browse.Click += async (_, _) =>
                {
                    browse.IsEnabled = false;
                    try
                    {
                        if (await path.Browse(CancellationToken.None).ConfigureAwait(true) is { Length: > 0 } chosen)
                            pathBox.Text = chosen;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                        or InvalidOperationException or NotSupportedException or OperationCanceledException)
                    {
                    }
                    finally
                    {
                        browse.IsEnabled = true;
                    }
                };
                AutomationProperties.SetName(pathBox, field.Label);
                var pathRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
                Grid.SetColumn(browse, 1);
                pathRow.Children.Add(pathBox);
                pathRow.Children.Add(browse);

                pathBox.TextChanged += (_, _) => Touched();
                _fields.Add((field, () => pathBox.Text ?? string.Empty));
                return new DialogRow(field.Label, pathRow, editorWidth: 340);

            case NumberField number when MeasureUnitOf(number) is { } measured:
                var measure = new MeasureField(
                    new MeasureEntry(new MeasureOptions(measured.Symbol, number.Minimum, number.Maximum, number.Step)
                    {
                        Integer = number.Integer,
                        LargeStep = number.LargeStep,
                        Presets = number.Presets,
                        ShowSlider = number.ShowSlider,
                    }, _services.Units, System.Globalization.CultureInfo.CurrentCulture),
                    number.Initial, _texts, measured.Label, boxWidth: 80)
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                Control measureEditor = measure;
                if (measured.Symbol == "°" && number.Minimum >= -360 && number.Maximum <= 360 && number.Maximum > number.Minimum)
                    measureEditor = new AngleField(measure, _services.Angles, m => m.SpacingMedium, measured.Label) { HorizontalAlignment = HorizontalAlignment.Left };
                var measureRow = new DialogRow(measured.Label, measureEditor, editorWidth: Natural(measureEditor, 320));
                if (measureRow.Label is { } scrubbed) measure.AttachScrubber(scrubbed);
                measure.ValueCommitted += (_, _) => Touched();
                _fields.Add((field, () => measure.Read()));
                return measureRow;

            case NumberField number:
                var numberBox = new NumberBox(
                    new NumberEntry(new NumericBounds(number.Minimum, number.Maximum, number.Step), number.Integer, System.Globalization.CultureInfo.CurrentCulture),
                    number.Initial, unit: number.Unit, boxWidth: 96)
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                _fields.Add((field, () => numberBox.Read()));
                numberBox.ValueCommitted += (_, _) => Touched();
                return new DialogRow(field.Label, numberBox, editorWidth: 170);

            case ChoiceField choice:
                var combo = new ComboBox
                {
                    ItemsSource = choice.Options,
                    SelectedIndex = choice.Initial,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                if (choice.Descriptions is { } descriptions) Describe(combo, choice.Options, descriptions);

                _fields.Add((field, () => Math.Max(combo.SelectedIndex, 0)));
                combo.SelectionChanged += (_, _) => Touched();
                return new DialogRow(field.Label, combo, editorWidth: ChoiceWidth(choice));

            case FontField font:
                var picker = font.Fonts.Create(font.Initial);
                picker.Inherited = font.Inherited;
                _fields.Add((field, () => picker.Family));
                picker.FamilyChanged += (_, _) => Touched();
                return new DialogRow(field.Label, picker, editorWidth: 240);

            case CheckField check:
                var caption = new TextBlock
                {
                    Text = field.Label,
                    TextWrapping = TextWrapping.Wrap,
                }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
                var toggle = new CheckBox
                {
                    IsChecked = check.Initial,
                    Content = caption,
                };
                AutomationProperties.SetName(toggle, field.Label);

                _fields.Add((field, () => toggle.IsChecked == true));
                toggle.IsCheckedChanged += (_, _) => Touched();

                return new DialogRow(null, toggle, DialogRowKind.Indented, editorWidth: Math.Min(360, CaptionWidth(field.Label) + CheckGlyphAllowance));

            case CustomFormField custom:
                var built = custom.Create(_texts);
                _fields.Add((field, built.Read));
                built.Observe?.Invoke(Touched);
                _sizedByCaller = true;
                var builtRow = built.Labelled
                    ? new DialogRow(field.Label, built.Editor, editorWidth: Natural(built.Editor, 420), alignTop: built.AlignTop)
                    : new DialogRow(null, built.Editor, DialogRowKind.Wide, editorWidth: Natural(built.Editor, 560));
                if (built.ValidateAsync is { } validateAsync) _validated.Add((builtRow, validateAsync));
                return builtRow;

            default:
                return new DialogRow(field.Label, new TextBlock());
        }
    }

    private LabelledUnit? MeasureUnitOf(NumberField number) =>
        number.Unit is { Length: > 0 } unit
            ? new LabelledUnit(_services.Labels.Read(number.Label) is { } named && named.Symbol == unit ? named.Label : number.Label, unit)
            : _services.Labels.Read(number.Label);

    private static void Describe(ComboBox combo, IReadOnlyList<string> options, IReadOnlyList<string> descriptions)
    {
        var selected = combo.SelectedIndex;
        combo.ItemsSource = options.Select((label, index) => new DescribedChoice(label, index < descriptions.Count ? descriptions[index] : string.Empty)).ToList();
        combo.SelectedIndex = selected;
        combo.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<DescribedChoice>((entry, _) => entry is null ? new Panel() : DescribedRow(entry), supportsRecycling: false);
        combo.SelectionBoxItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<DescribedChoice>((entry, _) => new TextBlock { Text = entry?.Label ?? string.Empty }, supportsRecycling: false);
    }

    private static Control DescribedRow(DescribedChoice entry)
    {
        var row = new StackPanel { Spacing = 1, Children = { new TextBlock { Text = entry.Label }.Sized(TextBlock.FontSizeProperty, m => m.FontSize) } };
        if (entry.Description.Length > 0)
        {
            row.Children.Add(new TextBlock { Text = entry.Description, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(360)).Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        }

        AutomationProperties.SetHelpText(row, entry.Description);
        return row;
    }

    private static double ChoiceWidth(ChoiceField choice)
    {
        var longest = choice.Options.Count == 0 ? 0 : choice.Options.Max(option => option.Length);
        return Math.Clamp(longest * DialogLayoutMeasures.CharacterWidth + 48, DialogLayoutMeasures.MinimumEditorWidth, 320);
    }

    private const double CheckGlyphAllowance = 36;

    private static double CaptionWidth(string caption) =>
        Math.Clamp(caption.Length * DialogLayoutMeasures.CharacterWidth, DialogLayoutMeasures.MinimumEditorWidth, 360 - CheckGlyphAllowance);

    private static double Natural(Control control, double cap)
    {
        if (control is Choices.INaturalWidth { NaturalWidth: > 0 } natural)
            return Math.Clamp(natural.NaturalWidth, DialogLayoutMeasures.MinimumEditorWidth, DialogLayoutMeasures.WidestEditor);

        control.Measure(Size.Infinity);
        return Math.Clamp(control.DesiredSize.Width, DialogLayoutMeasures.MinimumEditorWidth, cap);
    }
}
