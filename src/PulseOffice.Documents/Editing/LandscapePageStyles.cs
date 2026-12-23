using PulseOffice.Document.Commands;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Pages;

namespace PulseOffice.Documents.Editing;

public interface ILandscapePageStyles
{
    string Ensure(TextDocument document, UndoStack history, string currentPageStyle);
}

public sealed class LandscapePageStyles(IStyleEditing styles) : ILandscapePageStyles
{
    public string Ensure(TextDocument document, UndoStack history, string currentPageStyle)
    {
        if (document.Styles.Page.Find(currentPageStyle) is { Orientation: PageOrientation.Landscape }) return currentPageStyle;
        if (document.Styles.Page.Find(DefaultStyleNames.Landscape) is { Orientation: PageOrientation.Landscape }) return DefaultStyleNames.Landscape;
        var name = Free(document, DefaultStyleNames.Landscape);
        var source = document.Styles.Page.Find(currentPageStyle) ?? new PageStyle(currentPageStyle);
        var landscape = (PageStyle)source.CloneAs(name);
        landscape.Orientation = PageOrientation.Landscape;
        landscape.NextStyleName = null;
        styles.Add(document, history, document.Styles.Page, landscape, "landscape-style");
        return name;
    }

    private static string Free(TextDocument document, string name)
    {
        var candidate = name;
        for (var index = 2; document.Styles.Page.Contains(candidate); index++) candidate = $"{name} {index}";
        return candidate;
    }
}
