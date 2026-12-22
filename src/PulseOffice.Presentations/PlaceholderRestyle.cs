using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IPlaceholderRestyle
{
    TextParagraph Restyled(TextParagraph paragraph, TextParagraph before, TextParagraph after);
}

public sealed class PlaceholderRestyle : IPlaceholderRestyle
{
    public TextParagraph Restyled(TextParagraph paragraph, TextParagraph before, TextParagraph after) => paragraph with
    {
        FontSize = paragraph.FontSize.Equals(before.FontSize) ? after.FontSize : paragraph.FontSize,
        Bold = paragraph.Bold == before.Bold ? after.Bold : paragraph.Bold,
        Italic = paragraph.Italic == before.Italic ? after.Italic : paragraph.Italic,
        Underline = paragraph.Underline == before.Underline ? after.Underline : paragraph.Underline,
        Strikethrough = paragraph.Strikethrough == before.Strikethrough ? after.Strikethrough : paragraph.Strikethrough,
        Color = paragraph.Color == before.Color ? after.Color : paragraph.Color,
        ColorRole = paragraph.ColorRole == before.ColorRole ? after.ColorRole : paragraph.ColorRole,
        Align = paragraph.Align == before.Align ? after.Align : paragraph.Align,
        MajorFont = paragraph.MajorFont == before.MajorFont ? after.MajorFont : paragraph.MajorFont,
        SpaceBefore = paragraph.SpaceBefore.Equals(before.SpaceBefore) ? after.SpaceBefore : paragraph.SpaceBefore,
        SpaceAfter = paragraph.SpaceAfter.Equals(before.SpaceAfter) ? after.SpaceAfter : paragraph.SpaceAfter,
        Bullet = paragraph.Bullet == before.Bullet ? after.Bullet : paragraph.Bullet,
        Numbered = paragraph.Numbered == before.Numbered ? after.Numbered : paragraph.Numbered,
    };
}
