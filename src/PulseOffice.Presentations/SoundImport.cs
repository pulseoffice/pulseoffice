namespace PulseOffice.Presentations;

public interface ISoundImport
{
    long LargestSoundBytes { get; }

    string? Import(Presentation deck, string fileName, byte[] data);
}

public sealed class SoundImport(SoundTypes types) : ISoundImport
{
    public long LargestSoundBytes => 64L * 1024 * 1024;

    public string? Import(Presentation deck, string fileName, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length == 0 || data.Length > LargestSoundBytes) return null;
        if (deck.Sounds.All.FirstOrDefault(sound => sound.Data.AsSpan().SequenceEqual(data)) is { } same) return same.Path;
        var mimeType = types.MimeTypeOf(fileName);
        var extension = types.ExtensionOf(mimeType);
        var stem = new string([.. Path.GetFileNameWithoutExtension(fileName).Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_')]);
        var path = stem.Trim('_').Length == 0 || deck.Sounds.Find($"Media/{stem}.{extension}") is not null
            ? deck.Sounds.NextPath(extension)
            : $"Media/{stem}.{extension}";
        deck.Sounds.Add(new EmbeddedSound(path, mimeType, data));
        return path;
    }
}
