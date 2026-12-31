using PulseOffice.Foundation.Colors;
using System.Globalization;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Themes;
using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.Styles;

public interface ITextThemeApplier
{
    int Apply(TextDocument document, UndoStack history, ThemePalette palette);
}

public interface ITextTheme
{
    ThemePalette? Of(TextDocument document);
}

public sealed class TextTheme(IThemePalettes palettes) : ITextTheme
{
    public ThemePalette? Of(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var link = document.Styles.Character.Find(DefaultStyleNames.InternetLink)?.Character.Color;
        var headings = document.Styles.Paragraph.All.Where(style => style.Name.StartsWith(DefaultStyleNames.Heading, StringComparison.Ordinal)).Select(style => style.Character.Color).ToList();
        return palettes.All.FirstOrDefault(palette => Same(link, palette.Accent1) && headings.Any(color => Same(color, palette.HeadingColor)));
    }

    private bool Same(uint? color, string hex) => color is { } value && ArgbColor.FromRgbHex(hex) is { } wanted && wanted.Value == value;
}

public sealed class TextThemeApplier(IStyleEditing styles) : ITextThemeApplier
{
    public int Apply(TextDocument document, UndoStack history, ThemePalette palette)
    {
        var heading = Color(palette.HeadingColor);
        var accent = Color(palette.Accent1);
        var changed = 0;
        using (history.BeginTransaction("theme"))
        {
            var sheet = document.Styles;
            var before = sheet.DefaultCharacter;
            var after = before with { Font = palette.FontFamily };
            if (after != before)
            {
                sheet.DefaultCharacter = after;
                history.Push(new DelegateAction("theme-font", () => { sheet.DefaultCharacter = after; document.Raise(); }, () => { sheet.DefaultCharacter = before; document.Raise(); }));
                changed++;
            }
            foreach (var style in sheet.Paragraph.All.ToList())
            {
                uint? color = style.Name == DefaultStyleNames.Title || style.Name == DefaultStyleNames.Subtitle ? accent
                    : style.Name.StartsWith(DefaultStyleNames.Heading, StringComparison.Ordinal) ? heading
                    : null;
                if (color is null) continue;
                if (styles.Change(document, history, sheet.Paragraph, style.Name, target => target.Character = target.Character with { Color = color, Font = palette.FontFamily }, "theme")) changed++;
            }
            if (sheet.Character.Find(DefaultStyleNames.InternetLink) is null)
            {
                if (styles.Add(document, history, sheet.Character, new CharacterStyle(DefaultStyleNames.InternetLink) { Character = new CharacterProperties { Color = accent, Underline = true } }, "theme")) changed++;
            }
            else if (styles.Change(document, history, sheet.Character, DefaultStyleNames.InternetLink, target => target.Character = target.Character with { Color = accent }, "theme")) changed++;
            document.Raise();
        }
        return changed;
    }

    private uint Color(string hex) =>
        ArgbColor.FromRgbHex(hex)!.Value.Value;
}
