using PulseOffice.Platform;

namespace PulseOffice.Presentations.UI.Motion;

public interface ISoundFileImport
{
    Task<string?> ImportAsync(Presentation deck, ChosenFile file, CancellationToken ct = default);
}

public sealed class SoundFileImport(ISoundImport sounds) : ISoundFileImport
{
    public async Task<string?> ImportAsync(Presentation deck, ChosenFile file, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(file);
        await using var stream = await file.OpenRead(ct).ConfigureAwait(true);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(true)) > 0)
        {
            if (buffer.Length + read > sounds.LargestSoundBytes) return null;
            buffer.Write(chunk, 0, read);
        }
        return sounds.Import(deck, string.IsNullOrEmpty(file.Name) ? file.Path : file.Name, buffer.ToArray());
    }
}
