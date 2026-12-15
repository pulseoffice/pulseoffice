using Avalonia.Input;
using PulseOffice.Exchange;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.Platform.MacOS;
using PulseOffice.UI.Controls.Services;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ClipboardPackageNameTests(HeadlessDesktopSession headless)
{
    private sealed class Fixed(IRichClipboardFormats formats) : IRichClipboardFormatsProvider
    {
        public IRichClipboardFormats Current => formats;
    }

    [Fact]
    public Task Packages_are_published_and_read_under_their_standard_names() => headless.Session.Dispatch(async () =>
    {
        var transfers = new ExchangeDataTransfers(new Fixed(new LinuxClipboardFormats()));
        var written = transfers.Write([new ExchangeRepresentation(ExchangeFlavor.OpenDocument, new byte[] { 1, 2, 3 }) { MediaType = ExchangeMediaTypes.Spreadsheet }]);
        Assert.Contains(DataFormat.CreateBytesPlatformFormat(ExchangeMediaTypes.Spreadsheet), written.Formats);

        var foreign = new DataTransfer();
        var item = new DataTransferItem();
        item.Set(DataFormat.CreateBytesPlatformFormat(ExchangeMediaTypes.Text), new byte[] { 4, 5 });
        foreign.Add(item);
        var read = Assert.Single(await transfers.ReadAsync(foreign));
        Assert.Equal(ExchangeMediaTypes.Text, read.MediaType);
        Assert.Equal("org.oasis-open.opendocument.text", new MacClipboardFormats().StandardPackageFormat(ExchangeMediaTypes.Text));
    }, CancellationToken.None);
}
