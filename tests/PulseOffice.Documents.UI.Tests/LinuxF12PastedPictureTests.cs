using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class LinuxF12PastedPictureTests
{
    private byte[] Png()
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(4, 4), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext()) context.FillRectangle(Brushes.Teal, new Rect(0, 0, 4, 4));
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }

    [Fact]
    public Task A_pasted_picture_leaves_the_caret_after_it_for_typing() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("ab");

        Assert.True(scene.Services.GetRequiredService<IFolioImages>().Paste(scene.Editor, Png(), null));

        Assert.Null(scene.Editor.SelectedObjectId);
        scene.Type("c");
        Assert.EndsWith("c", scene.Paragraphs[0]);
    }, CancellationToken.None);
}
