using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Editing;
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

public sealed class FolioObjectDialogs(IFolioForms forms, ITextCatalog texts, ICaptions captions, IDialogService dialogs) : IFolioObjectDialogs, IFolioPlacementNames
{
    public async Task<CaptionRequest?> CaptionAsync(string category, CancellationToken ct)
    {
        var categories = captions.Categories;
        FormField[] fields =
        [
            new ChoiceField("category", texts["folio.caption.category"], [.. categories.Select(name => texts[$"folio.caption.category.{name.ToLowerInvariant()}"])], Math.Max(0, categories.ToList().IndexOf(category))),
            new TextField("text", texts["folio.caption.text"]),
            new ChoiceField("position", texts["folio.caption.position"], [texts["folio.caption.below"], texts["folio.caption.above"]], category == "Table" ? 1 : 0),
        ];
        var view = new FormPromptView(texts["folio.caption.explanation"], fields, texts);
        var sample = new TextBlock { Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap, FontStyle = FontStyle.Italic, MaxWidth = 220 };
        var picture = new Border { Width = 120, Height = 64, Background = new SolidColorBrush(Color.FromRgb(0xDB, 0xE4, 0xF0)), HorizontalAlignment = HorizontalAlignment.Center };
        var stack = new StackPanel { Spacing = 6, Margin = new Thickness(12) };
        void Refresh()
        {
            var values = view.Values;
            var chosen = categories[values.Choice("category", categories.Count)];
            var label = texts[$"folio.caption.category.{chosen.ToLowerInvariant()}"] + " 1";
            sample.Text = values.Text("text").Trim() is { Length: > 0 } text ? texts.Format("folio.caption.sample", label, text) : label;
            stack.Children.Clear();
            if (values.Choice("position", 2) == 1) stack.Children.Add(sample);
            stack.Children.Add(picture);
            if (values.Choice("position", 2) == 0) stack.Children.Add(sample);
        }
        Refresh();
        view.ValuesChanged += (_, _) => Refresh();
        view.Preview = new Border { Background = Brushes.White, Child = stack, MinWidth = 200 };
        if (await dialogs.ShowAsync<Dictionary<string, object>>(view, new DialogOptions { TitleKey = "command.folio.object.caption.title" }, ct).ConfigureAwait(true) is not { } values) return null;
        var chosen = categories[values.Choice("category", categories.Count)];
        return new CaptionRequest(chosen, texts[$"folio.caption.category.{chosen.ToLowerInvariant()}"], values.Text("text").Trim(), values.Choice("position", 2) == 1);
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
