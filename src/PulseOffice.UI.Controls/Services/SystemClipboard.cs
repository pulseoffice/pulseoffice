using Avalonia.Platform.Storage;
using Avalonia.Input;
using Avalonia.Input.Platform;
using PulseOffice.Exchange;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Services;

public interface ISystemClipboardText
{
    Task<string?> GetTextAsync();

    Task SetTextAsync(string text);
}

public interface IExchangeDataTransfers
{
    DataTransfer Write(IReadOnlyList<ExchangeRepresentation> representations);

    Task<IReadOnlyList<ExchangeRepresentation>> ReadAsync(IAsyncDataTransfer transfer);

    Task<ExchangeRepresentation?> ReadNativeAsync(IAsyncDataTransfer transfer);
}

public interface IExchangeClipboardTargets
{
    IReadOnlyDictionary<string, byte[]> Targets(IReadOnlyList<ExchangeRepresentation> representations);
}

public sealed class ExchangeDataTransfers(IRichClipboardFormatsProvider formats) : IExchangeDataTransfers, IExchangeClipboardTargets
{
    public IReadOnlyDictionary<string, byte[]> Targets(IReadOnlyList<ExchangeRepresentation> representations)
    {
        ArgumentNullException.ThrowIfNull(representations);
        var names = formats.Current;
        var targets = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var representation in representations.Where(item => !item.IsDeferred && !item.Data.IsEmpty))
        {
            switch (representation.Flavor)
            {
                case ExchangeFlavor.Html:
                    targets[names.HtmlFormat] = names.EncodeHtml(representation.AsText());
                    break;
                case ExchangeFlavor.Rtf:
                    targets[names.RtfFormat] = names.EncodeRtf(representation.AsText());
                    break;
                case ExchangeFlavor.Png:
                    targets["image/png"] = representation.Data.ToArray();
                    break;
                case ExchangeFlavor.OpenDocument or ExchangeFlavor.OpenXml when representation.MediaType is { } mediaType:
                    targets[names.StandardPackageFormat(mediaType)] = representation.Data.ToArray();
                    break;
            }
        }
        return targets;
    }

    private readonly IReadOnlyList<string> _packages =
    [
        ExchangeMediaTypes.Spreadsheet, ExchangeMediaTypes.Text, ExchangeMediaTypes.Presentation,
        ExchangeMediaTypes.Workbook, ExchangeMediaTypes.WordDocument, ExchangeMediaTypes.Slides,
    ];

    private readonly HashSet<string> _pictureExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" };

    public DataTransfer Write(IReadOnlyList<ExchangeRepresentation> representations)
    {
        ArgumentNullException.ThrowIfNull(representations);
        var names = formats.Current;
        var item = new DataTransferItem();
        foreach (var representation in representations)
        {
            if (!representation.IsDeferred && representation.Data.IsEmpty) continue;
            switch (representation.Flavor)
            {
                case ExchangeFlavor.Text:
                    item.SetText(representation.AsText());
                    break;
                case ExchangeFlavor.Html:
                    item.Set(DataFormat.CreateBytesPlatformFormat(names.HtmlFormat), names.EncodeHtml(representation.AsText()));
                    break;
                case ExchangeFlavor.Rtf:
                    item.Set(DataFormat.CreateBytesPlatformFormat(names.RtfFormat), names.EncodeRtf(representation.AsText()));
                    break;
                case ExchangeFlavor.Png:
                    if (representation.IsDeferred) item.Set(DataFormat.Bitmap, () => Picture(representation));
                    else item.SetBitmap(Picture(representation));
                    break;
                case ExchangeFlavor.Native:
                    item.Set(DataFormat.CreateBytesApplicationFormat(names.NativeFormat), representation.Data.ToArray());
                    break;
                case ExchangeFlavor.OpenDocument or ExchangeFlavor.OpenXml when representation.MediaType is { } mediaType:
                    item.Set(DataFormat.CreateBytesApplicationFormat(names.PackageFormat(mediaType)), representation.Data.ToArray());
                    item.Set(DataFormat.CreateBytesPlatformFormat(names.StandardPackageFormat(mediaType)), representation.Data.ToArray());
                    break;
            }
        }
        var transfer = new DataTransfer();
        transfer.Add(item);
        return transfer;
    }

    public async Task<IReadOnlyList<ExchangeRepresentation>> ReadAsync(IAsyncDataTransfer transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        var names = formats.Current;
        var available = transfer.Formats;
        var result = new List<ExchangeRepresentation>();
        if (await ReadNativeAsync(transfer).ConfigureAwait(true) is { } native) result.Add(native);
        foreach (var mediaType in _packages)
        {
            var bytes = await PackageAsync(transfer, DataFormat.CreateBytesApplicationFormat(names.PackageFormat(mediaType))).ConfigureAwait(true)
                ?? await PackageAsync(transfer, DataFormat.CreateBytesPlatformFormat(names.StandardPackageFormat(mediaType))).ConfigureAwait(true);
            if (bytes is not null) result.Add(new ExchangeRepresentation(Flavor(mediaType), bytes) { MediaType = mediaType });
        }
        var html = DataFormat.CreateBytesPlatformFormat(names.HtmlFormat);
        if (available.Contains(html) && await transfer.TryGetValueAsync(html).ConfigureAwait(true) is { } htmlBytes && names.DecodeHtml(htmlBytes) is { Length: > 0 } markup)
            result.Add(ExchangeRepresentation.OfText(ExchangeFlavor.Html, markup));
        var rtf = DataFormat.CreateBytesPlatformFormat(names.RtfFormat);
        if (available.Contains(rtf) && await transfer.TryGetValueAsync(rtf).ConfigureAwait(true) is { } rtfBytes && names.DecodeRtf(rtfBytes) is { Length: > 0 } rich)
            result.Add(ExchangeRepresentation.OfText(ExchangeFlavor.Rtf, rich));
        if (available.Contains(DataFormat.Text) && await transfer.TryGetTextAsync().ConfigureAwait(true) is { Length: > 0 } text)
            result.Add(ExchangeRepresentation.OfText(ExchangeFlavor.Text, text));
        if (available.Contains(DataFormat.Bitmap) && await transfer.TryGetBitmapAsync().ConfigureAwait(true) is { } bitmap)
        {
            using var stream = new MemoryStream();
            bitmap.Save(stream, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            result.Add(new ExchangeRepresentation(ExchangeFlavor.Png, stream.ToArray()));
        }
        else if (available.Contains(DataFormat.File) && await PictureFileAsync(transfer).ConfigureAwait(true) is { } picture)
            result.Add(picture);
        return result;
    }

    private static async Task<byte[]?> PackageAsync(IAsyncDataTransfer transfer, DataFormat<byte[]> format) =>
        transfer.Formats.Contains(format) && await transfer.TryGetValueAsync(format).ConfigureAwait(true) is { Length: > 0 } bytes ? bytes : null;

    public async Task<ExchangeRepresentation?> ReadNativeAsync(IAsyncDataTransfer transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        var native = DataFormat.CreateBytesApplicationFormat(formats.Current.NativeFormat);
        return transfer.Formats.Contains(native) && await transfer.TryGetValueAsync(native).ConfigureAwait(true) is { Length: > 0 } bytes
            ? new ExchangeRepresentation(ExchangeFlavor.Native, bytes)
            : null;
    }

    private async Task<ExchangeRepresentation?> PictureFileAsync(IAsyncDataTransfer transfer)
    {
        if (await transfer.TryGetFilesAsync().ConfigureAwait(true) is not { } files) return null;
        foreach (var path in files.Select(file => file.TryGetLocalPath()).OfType<string>())
        {
            if (!_pictureExtensions.Contains(Path.GetExtension(path)) || !File.Exists(path)) continue;
            try
            {
                using var bitmap = new Avalonia.Media.Imaging.Bitmap(path);
                using var stream = new MemoryStream();
                bitmap.Save(stream, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                return new ExchangeRepresentation(ExchangeFlavor.Png, stream.ToArray());
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
            {
                continue;
            }
        }
        return null;
    }

    private Avalonia.Media.Imaging.Bitmap Picture(ExchangeRepresentation representation)
    {
        using var stream = new MemoryStream(representation.Data.ToArray());
        return new Avalonia.Media.Imaging.Bitmap(stream);
    }

    private ExchangeFlavor Flavor(string mediaType) =>
        mediaType.StartsWith("application/vnd.oasis", StringComparison.Ordinal) ? ExchangeFlavor.OpenDocument : ExchangeFlavor.OpenXml;
}

public sealed class SystemClipboard(Func<IClipboard?> clipboard, IExchangeDataTransfers transfers, IClipboardOwner? owner = null, IExchangeClipboardTargets? targets = null)
    : ISystemClipboardText, IExchangeClipboard
{
    private IReadOnlyList<ExchangeRepresentation>? _owned;

    public bool IsAvailable => clipboard() is not null;

    public async Task<string?> GetTextAsync() =>
        Owned() is { } owned ? owned.FirstOrDefault(item => item.Flavor == ExchangeFlavor.Text)?.AsText()
        : clipboard() is { } system ? await system.TryGetTextAsync().ConfigureAwait(true) : null;

    private IReadOnlyList<ExchangeRepresentation>? Owned() => owner is { Owns: true } ? _owned : null;

    public async Task SetTextAsync(string text)
    {
        if (clipboard() is { } system) await system.SetValueAsync(DataFormat.Text, text).ConfigureAwait(true);
        Own(text, [ExchangeRepresentation.OfText(ExchangeFlavor.Text, text)]);
    }

    private void Own(string? text, IReadOnlyList<ExchangeRepresentation> representations)
    {
        _owned = null;
        if (owner is not { IsAvailable: true } || string.IsNullOrEmpty(text)) return;
        owner.Own(text, targets?.Targets(representations) ?? new Dictionary<string, byte[]>());
        _owned = representations;
    }

    public async Task WriteAsync(IReadOnlyList<ExchangeRepresentation> representations, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(representations);
        if (clipboard() is { } system) await system.SetDataAsync(transfers.Write(representations)).ConfigureAwait(true);
        Own(representations.FirstOrDefault(item => item.Flavor == ExchangeFlavor.Text && !item.IsDeferred)?.AsText(), representations);
    }

    public async Task<IReadOnlyList<ExchangeRepresentation>> ReadAsync(CancellationToken ct = default)
    {
        if (Owned() is { } owned) return owned;
        if (clipboard() is not { } system) return [];
        using var data = await system.TryGetDataAsync().ConfigureAwait(true);
        return data is null ? [] : await transfers.ReadAsync(data).ConfigureAwait(true);
    }

    private static async Task<byte[]?> PackageAsync(IAsyncDataTransfer transfer, DataFormat<byte[]> format) =>
        transfer.Formats.Contains(format) && await transfer.TryGetValueAsync(format).ConfigureAwait(true) is { Length: > 0 } bytes ? bytes : null;

    public async Task<ExchangeRepresentation?> ReadNativeAsync(CancellationToken ct = default)
    {
        if (Owned() is { } owned) return owned.FirstOrDefault(item => item.Flavor == ExchangeFlavor.Native);
        if (clipboard() is not { } system) return null;
        using var data = await system.TryGetDataAsync().ConfigureAwait(true);
        return data is null ? null : await transfers.ReadNativeAsync(data).ConfigureAwait(true);
    }
}
