using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioPlacementNames
{
    string Key(WrapMode mode);

    string Key(HorizontalRelation relation);

    string Key(VerticalRelation relation);
}

public interface IFolioObjectDialogs
{

    Task<CaptionRequest?> CaptionAsync(string category, CancellationToken ct);

    Task<string?> LinkAsync(IReadOnlyList<AnchoredObject> targets, CancellationToken ct);
}

public sealed class FolioObjectDialogs(IFolioForms forms, ITextCatalog texts, ICaptions captions, IDialogService dialogs, ISequenceNumerals numerals) : IFolioObjectDialogs, IFolioPlacementNames
{
    private readonly IReadOnlyList<string> _captionSeparators = [": ", ". ", " – ", " — "];

    private readonly IReadOnlyList<string> _chapterSeparators = [".", "-", "–", ":"];

    private const int CaptionChapterLevels = 5;

    public async Task<CaptionRequest?> CaptionAsync(string category, CancellationToken ct)
    {
        var categories = captions.Categories;
        var formats = SequenceFormats.All;
        FormField[] fields =
        [
            new ChoiceField("category", texts["folio.caption.category"], [.. categories.Select(name => texts[$"folio.caption.category.{name.ToLowerInvariant()}"])], Math.Max(0, categories.ToList().IndexOf(category))),
            new ChoiceField("numbering", texts["folio.caption.numbering"], [.. formats.Select(format => string.Join(", ", Enumerable.Range(1, 3).Select(value => numerals.Format(value, format))))], 0),
            new ChoiceField("chapter", texts["folio.caption.chapter"], [texts["folio.caption.chapter.none"], .. Enumerable.Range(1, CaptionChapterLevels).Select(level => texts.Format("folio.caption.chapter.level", level))], 0),
            new ChoiceField("chapterSeparator", texts["folio.caption.chapterSeparator"], [.. _chapterSeparators], 0),
            new ChoiceField("separator", texts["folio.caption.separator"], [.. _captionSeparators.Select(separator => separator.Trim())], 0),
            new TextField("text", texts["folio.caption.text"]),
            new ChoiceField("position", texts["folio.caption.position"], [texts["folio.caption.below"], texts["folio.caption.above"]], category == "Table" ? 1 : 0),
        ];
        var view = new FormPromptView(texts["folio.caption.explanation"], fields, texts);
        var sample = new TextBlock { Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap, FontStyle = FontStyle.Italic }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(220));
        var picture = new Border { Background = new SolidColorBrush(Color.FromRgb(0xDB, 0xE4, 0xF0)), HorizontalAlignment = HorizontalAlignment.Center }.Sized(Border.HeightProperty, m => m.Scaled(64)).Sized(Border.WidthProperty, m => m.Scaled(120));
        var stack = new StackPanel { Spacing = 6, Margin = new Thickness(12) };
        CaptionRequest Request(IReadOnlyDictionary<string, object> values)
        {
            var chosen = categories[values.Choice("category", categories.Count)];
            var chapter = values.Choice("chapter", CaptionChapterLevels + 1);
            return new CaptionRequest(chosen, texts[$"folio.caption.category.{chosen.ToLowerInvariant()}"], values.Text("text").Trim(), values.Choice("position", 2) == 1)
            {
                NumberFormat = formats[values.Choice("numbering", formats.Count)],
                Separator = _captionSeparators[values.Choice("separator", _captionSeparators.Count)],
                ChapterLevel = chapter == 0 ? null : chapter,
                ChapterSeparator = _chapterSeparators[values.Choice("chapterSeparator", _chapterSeparators.Count)],
            };
        }
        void Refresh()
        {
            var request = Request(view.Values);
            var number = (request.ChapterLevel is null ? string.Empty : "1" + request.ChapterSeparator) + numerals.Format(1, request.NumberFormat);
            var label = request.Label + " " + number;
            sample.Text = request.Text.Length > 0 ? label + request.Separator + request.Text : label;
            stack.Children.Clear();
            if (request.Above) stack.Children.Add(sample);
            stack.Children.Add(picture);
            if (!request.Above) stack.Children.Add(sample);
        }
        Refresh();
        view.ValuesChanged += (_, _) => Refresh();
        view.Preview = new Border { Background = Brushes.White, Child = stack }.Sized(Border.MinWidthProperty, m => m.Scaled(200));
        return await dialogs.ShowAsync<Dictionary<string, object>>(view, new DialogOptions { TitleKey = "command.folio.object.caption.title" }, ct).ConfigureAwait(true) is { } values
            ? Request(values)
            : null;
    }

    public async Task<string?> LinkAsync(IReadOnlyList<AnchoredObject> targets, CancellationToken ct)
    {
        if (targets.Count == 0) return null;
        FormField[] fields =
        [
            new ChoiceField("target", texts["folio.object.link.target"], [.. targets.Select((target, index) => target.Name ?? texts.Format("folio.object.link.unnamed", index + 1))]),
        ];
        if (await forms.AskAsync("command.folio.object.link.title", "folio.object.link.explanation", fields, ct).ConfigureAwait(true) is not { } values) return null;
        return targets[values.Choice("target", targets.Count)].Id;
    }

    public string Key(ObjectAnchorKind kind) => kind switch
    {
        ObjectAnchorKind.Page => "page",
        ObjectAnchorKind.Character => "character",
        ObjectAnchorKind.AsCharacter => "asCharacter",
        _ => "paragraph",
    };

    public string Key(WrapMode mode) => mode switch
    {
        WrapMode.Left => "left",
        WrapMode.Right => "right",
        WrapMode.Parallel => "parallel",
        WrapMode.Through => "through",
        WrapMode.Optimal => "optimal",
        _ => "none",
    };

    public string Key(HorizontalRelation relation) => relation switch
    {
        HorizontalRelation.Column => "column",
        HorizontalRelation.PageArea => "pageArea",
        HorizontalRelation.Page => "page",
        HorizontalRelation.Margin => "margin",
        HorizontalRelation.EndMargin => "endMargin",
        HorizontalRelation.InsideMargin => "insideMargin",
        HorizontalRelation.OutsideMargin => "outsideMargin",
        HorizontalRelation.Character => "character",
        _ => "paragraph",
    };

    public string Key(VerticalRelation relation) => relation switch
    {
        VerticalRelation.ParagraphArea => "paragraphArea",
        VerticalRelation.PageArea => "pageArea",
        VerticalRelation.Page => "page",
        VerticalRelation.Margin => "topMargin",
        VerticalRelation.BottomMargin => "bottomMargin",
        VerticalRelation.InsideMargin => "insideMargin",
        VerticalRelation.OutsideMargin => "outsideMargin",
        VerticalRelation.Line => "line",
        _ => "paragraph",
    };
}
