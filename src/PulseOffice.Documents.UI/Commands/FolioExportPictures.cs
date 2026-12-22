using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Assets;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioExportPictures
{
    TextDocument AsPictures(TextDocument document);
}

public sealed class FolioExportPictures(IEmbeddedObjectPicture pictures, ITextCultures cultures) : IFolioExportPictures
{
    public TextDocument AsPictures(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var drawn = document.Objects.All.Where(item => item.Content is EmbeddedContent { Value: not RasterImageObject }).ToList();
        if (drawn.Count == 0) return document;
        var copy = document.Clone();
        var culture = cultures.For(document.Language);
        foreach (var item in drawn)
        {
            if (copy.Objects.Find(item.Id) is not { Content: EmbeddedContent content } target) continue;
            if (pictures.Png(content.Value, target.Size, culture) is not { } png) continue;
            var picture = new RasterImageObject
            {
                Id = content.Value.Id,
                Name = content.Value.Name,
                Title = content.Value.Title,
                Description = content.Value.Description,
                NaturalSize = target.Size,
                Data = png,
                MediaType = "image/png",
            };
            copy.Objects.Exchange(target.CopyAs(target.Id, target.Anchor, content.With(picture)));
        }
        return copy;
    }
}
