using PulseOffice.Localization;
using PulseOffice.Platform;

namespace PulseOffice.Shell;

public interface IBlankDocumentModel<out TModel>
    where TModel : class
{
    TModel Create();
}

public interface ILinkedDocumentCreator<TModel>
    where TModel : class
{
    Task<string?> CreateAsync(CancellationToken ct);
}

public sealed class LinkedDocumentCreator<TModel>(IModuleFormats<TModel> formats, IBlankDocumentModel<TModel> blank, IFileDialogService files, ITextCatalog texts) : ILinkedDocumentCreator<TModel>
    where TModel : class
{
    public async Task<string?> CreateAsync(CancellationToken ct)
    {
        var chosen = await files.SaveFileAsync(new SaveFileRequest(texts["link.newDocument.create"], texts["link.kind.newDocument"] + formats.NativeExtension, formats.WritableFilters), ct).ConfigureAwait(true);
        if (chosen is null) return null;
        await using (chosen.ConfigureAwait(true))
        {
            var writer = formats.WriterFor(chosen.Path) ?? formats.NativeWriter ?? throw new InvalidOperationException("No writer for the new linked document.");
            var stream = await chosen.OpenWrite(ct).ConfigureAwait(true);
            await using (stream.ConfigureAwait(true))
                if (!writer.Write(blank.Create(), stream).Succeeded) throw new IOException("The new linked document could not be written.");
            return chosen.Path;
        }
    }
}
