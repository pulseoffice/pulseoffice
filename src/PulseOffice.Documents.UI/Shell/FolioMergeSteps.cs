using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Localization;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Documents.UI.Shell;

public sealed record FolioMergePlan(MergeTarget Target, IReadOnlyList<int> Rows, string? NameColumn)
{
    public MergeSelection Selection { get; init; } = MergeSelection.All;
}

public sealed record FolioMergeRecipient(int Row, string Summary);

public abstract record MergePreviewBlock;

public sealed record MergePreviewLine(string Text) : MergePreviewBlock;

public sealed record MergePreviewTable(IReadOnlyList<IReadOnlyList<string>> Rows, bool Bordered) : MergePreviewBlock;

public interface IFolioMergeLetters
{
    IReadOnlyList<int> Starts(TextDocument document, MergeData data);

    IReadOnlyList<MergePreviewBlock> Blocks(TextDocument document, MergeData data, int row, int sequence, int maximum);
}

public sealed class FolioMergeLetters(IBlockTree tree, IMailMergeEngine engine) : IFolioMergeLetters
{
    public IReadOnlyList<int> Starts(TextDocument document, MergeData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return engine.Starts(document, data, [.. Enumerable.Range(0, data.Rows.Count)]);
    }

    public IReadOnlyList<MergePreviewBlock> Blocks(TextDocument document, MergeData data, int row, int sequence, int maximum)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(data);
        var letter = engine.Record(document, data, row, sequence);
        var blocks = new List<MergePreviewBlock>();
        foreach (var block in letter.Body.Blocks)
        {
            if (blocks.Count >= maximum) break;
            switch (block)
            {
                case ParagraphBlock paragraph:
                    if (!Hidden(paragraph)) blocks.Add(new MergePreviewLine(Shown(paragraph)));
                    break;
                case TableBlock table:
                    blocks.Add(new MergePreviewTable([.. table.Rows.Select(tableRow => (IReadOnlyList<string>)[.. tableRow.Cells.Select(cell =>
                        string.Join("\n", tree.Paragraphs(cell.Content).Where(paragraph => !Hidden(paragraph)).Select(Shown)))])], table.Direct?.BorderWidth is not 0));
                    break;
                default:
                    foreach (var paragraph in tree.Paragraphs(new BlockContainer([block])).Where(paragraph => !Hidden(paragraph)))
                        blocks.Add(new MergePreviewLine(Shown(paragraph)));
                    break;
            }
        }
        return blocks;
    }

    private static bool Hidden(ParagraphBlock paragraph) =>
        paragraph.Content.Runs.Any(run => run.Field == TextFieldKind.HiddenParagraph && run.Hidden == true);

    private static string Shown(ParagraphBlock paragraph) =>
        string.Concat(paragraph.Content.Runs.Where(run => run.Hidden != true).Select(run => run.Text)).ReplaceLineEndings(" ");
}

public sealed class FolioMergeSteps
{
    private const int PreviewLines = 14;

    private readonly TextDocument _document;
    private readonly MergeData _data;
    private readonly IFolioMergeLetters _letters;
    private readonly ITextCatalog _texts;
    private readonly IReadOnlyList<MergeTarget> _targets = [MergeTarget.SingleDocument, MergeTarget.OdtFiles, MergeTarget.DocxFiles, MergeTarget.PdfFiles, MergeTarget.SinglePdf, MergeTarget.Print];
    private readonly ExclusiveChoices _targetChoices = new();
    private readonly Control[] _steps;
    private readonly IReadOnlyList<string> _stepNames;
    private readonly StackPanel _letter = new() { Spacing = 3 };
    private readonly TextBlock _position = new();
    private readonly FolioMergeRecipientsStep _recipientsStep;
    private readonly ComboBox _naming;
    private int _record;
    private int _letterIndex;
    private readonly IReadOnlyList<int> _starts;

    public FolioMergeSteps(TextDocument document, MergeData data, IFolioMergeLetters letters, IMergeRecipients recipients, ITextCatalog texts, IIconCatalog? icons)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(letters);
        ArgumentNullException.ThrowIfNull(recipients);
        ArgumentNullException.ThrowIfNull(texts);
        _document = document;
        _data = data;
        _letters = letters;
        _texts = texts;
        _naming = new ComboBox { ItemsSource = new[] { texts["folio.mailMerge.naming.number"] }.Concat(data.Columns).ToList(), SelectedIndex = 0 }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(200));
        AutomationProperties.SetName(_naming, texts["folio.mailMerge.naming"]);

        _stepNames = [texts["folio.mailMerge.step.letters"], texts["folio.mailMerge.step.records"], texts["folio.mailMerge.step.output"]];
        _recipientsStep = new FolioMergeRecipientsStep(data, recipients, texts, document.MergeSelection);
        _steps = [RecordsStep(icons), _recipientsStep, OutputStep(icons)];
        _starts = letters.Starts(document, data);
        _steps[0].AttachedToVisualTree += (_, _) => ShowLetter(_letterIndex);
        ShowLetter(0);
    }

    public int Record => _record;

    public int StartRecord
    {
        init => ShowLetter(Math.Max(0, _starts.Count(start => start <= value) - 1));
    }

    public IReadOnlyList<string> Letter => [.. _letter.Children.OfType<TextBlock>().Select(line => line.Text ?? string.Empty)];

    public IReadOnlyList<ToggleButton> TargetTiles => _targetChoices.Items;

    public void ShowLetter(int letter)
    {
        _letterIndex = Math.Clamp(letter, 0, Math.Max(0, _starts.Count - 1));
        _record = _starts.Count == 0 ? 0 : _starts[_letterIndex];
        _position.Text = _texts.Format("folio.mailMerge.letterOf", Math.Min(_letterIndex + 1, _starts.Count), _starts.Count);
        _letter.Children.Clear();
        if (_starts.Count == 0) return;
        foreach (var block in _letters.Blocks(_document, _data, _record, _letterIndex, PreviewLines))
            _letter.Children.Add(block switch
            {
                MergePreviewTable table => PreviewTable(table),
                MergePreviewLine line => PreviewText(line.Text),
                _ => PreviewText(string.Empty),
            });
    }

    private TextBlock PreviewText(string text) =>
        new PulseOffice.UI.Controls.Text.HyphenatingTextBlock { Source = text.Length == 0 ? " " : text, Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap }.Sized(PulseOffice.UI.Controls.Text.HyphenatingTextBlock.FontSizeProperty, m => m.FontSizeSmall);

    private Border PreviewTable(MergePreviewTable table)
    {
        var columns = table.Rows.Count == 0 ? 0 : table.Rows.Max(row => row.Count);
        var grid = new Grid();
        for (var column = 0; column < columns; column++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var row = 0; row < table.Rows.Count; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var column = 0; column < table.Rows[row].Count; column++)
            {
                var cell = new Border { BorderThickness = table.Bordered ? new Thickness(0, 0, 1, 1) : default, BorderBrush = Brushes.Gray, Padding = new Thickness(2), Child = PreviewText(table.Rows[row][column]) };
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }
        }
        return new Border { BorderThickness = table.Bordered ? new Thickness(1, 1, 0, 0) : default, BorderBrush = Brushes.Gray, Margin = new Thickness(0, 2), Child = grid };
    }

    public IReadOnlyList<PulseOffice.UI.Controls.Panels.FlowStep> FlowSteps() =>
    [
        new(_stepNames[0], _steps[0]),
        new(_stepNames[1], _steps[1]) { Ready = () => Chosen.Count > 0 },
        new(_stepNames[2], _steps[2]) { Ready = () => Chosen.Count > 0 },
    ];

    public void ChooseTarget(MergeTarget target) => _targetChoices.Select(_targets.ToList().IndexOf(target), notify: true);

    public FolioMergePlan Plan()
    {
        var naming = Math.Max(0, _naming.SelectedIndex);
        return new FolioMergePlan(_targets[Math.Max(0, _targetChoices.Selected)], Chosen, naming == 0 ? null : _data.Columns[naming - 1]) { Selection = _recipientsStep.Selection };
    }

    public IReadOnlyList<int> Chosen => _recipientsStep.Chosen;

    public IReadOnlyList<int> Listed => _recipientsStep.Listed;

    public FolioMergeRecipientsStep Recipients => _recipientsStep;

    public void Exclude(int row, bool excluded) => _recipientsStep.Exclude(row, excluded);

    public void ApplyFilter(MergeFilter? filter) =>
        _recipientsStep.Apply(_recipientsStep.Selection with { Filter = filter ?? MergeFilter.None });

    private Control RecordsStep(IIconCatalog? icons)
    {
        var navigation = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        navigation.Children.Add(NavigationButton(icons, "folio.mailMerge.first", "command.folio.mailMerge.first.title", () => ShowLetter(0)));
        navigation.Children.Add(NavigationButton(icons, "folio.mailMerge.previous", "command.folio.mailMerge.previous.title", () => ShowLetter(_letterIndex - 1)));
        _position.VerticalAlignment = VerticalAlignment.Center;
        _position.Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingSmall, 0));
        _position.Sized(Avalonia.Layout.Layoutable.MinWidthProperty, m => m.Scaled(110));
        _position.TextAlignment = TextAlignment.Center;
        AutomationProperties.SetLiveSetting(_position, AutomationLiveSetting.Polite);
        navigation.Children.Add(_position);
        navigation.Children.Add(NavigationButton(icons, "folio.mailMerge.next", "command.folio.mailMerge.next.title", () => ShowLetter(_letterIndex + 1)));
        navigation.Children.Add(NavigationButton(icons, "folio.mailMerge.last", "command.folio.mailMerge.last.title", () => ShowLetter(int.MaxValue)));

        var paper = new Border
        {
            Background = Brushes.White,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 16),
            ClipToBounds = true,
            Child = _letter,
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 1, Blur = 6, Color = Color.FromArgb(0x30, 0, 0, 0) }),
        }.Sized(Border.HeightProperty, m => 300 * m.DialogScale).Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        AutomationProperties.SetName(paper, _texts["folio.mailMerge.letter"]);

        var left = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        left.Children.Add(new TextBlock { Text = _texts["folio.mailMerge.records.explanation"], TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        left.Children.Add(navigation);

        var sunken = new Border { Child = paper }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingLarge)).Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
        return new StackPanel { Children = { left, sunken } }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
    }

    private Control OutputStep(IIconCatalog? icons)
    {
        var list = new StackPanel { Spacing = 2 };
        foreach (var target in _targets)
        {
            var key = target.ToString().ToLowerInvariant();
            var face = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
            if (icons?.Find(target switch { MergeTarget.Print => "shell.file.print", MergeTarget.SingleDocument or MergeTarget.SinglePdf => "ui.file", _ => "ui.folder" }) is { } geometry)
                face.Children.Add(new IconView(geometry, m => m.IconSize + 4).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary));
            face.Children.Add(new TextBlock { Text = _texts["folio.mailMerge.target." + key], VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize));
            var tile = new ToggleButton
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                BorderThickness = new Thickness(0),
                Content = face,
            }
                .Sized(ToggleButton.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall))
                .Sized(ToggleButton.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
            tile.Classes.Add("iconChoice");
            _targetChoices.Add(tile, _texts["folio.mailMerge.target." + key]);
            list.Children.Add(tile);
        }
        _targetChoices.Select(0, notify: false);
        _targetChoices.Changed += (_, _) => _naming.IsEnabled = _targets[_targetChoices.Selected] is MergeTarget.OdtFiles or MergeTarget.DocxFiles or MergeTarget.PdfFiles;
        _naming.IsEnabled = false;

        var naming = new DialogSection(_texts["folio.mailMerge.files"]);
        naming.Add(_texts["folio.mailMerge.naming"], _naming, editorWidth: 220);

        var frame = new Border { Padding = new Thickness(4), BorderThickness = new Thickness(1), Child = list }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight + 2))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        AutomationProperties.SetName(list, _texts["folio.mailMerge.target"]);
        return new StackPanel
        {
            Children =
            {
                new TextBlock { Text = _texts["folio.mailMerge.run.explanation"], TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                frame,
                naming,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
    }

    private Button NavigationButton(IIconCatalog? icons, string icon, string labelKey, Action run)
    {
        var button = new Button
        {
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = icons?.Find(icon) is { } geometry
                ? new IconView(geometry, m => m.IconSize).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary)
                : new TextBlock { Text = _texts[labelKey] },
        }
            .Sized(Button.WidthProperty, m => m.ControlHeight)
            .Sized(Button.HeightProperty, m => m.ControlHeight);
        AutomationProperties.SetName(button, _texts[labelKey]);
        ToolTip.SetTip(button, _texts[labelKey]);
        button.Click += (_, _) => run();
        return button;
    }
}
