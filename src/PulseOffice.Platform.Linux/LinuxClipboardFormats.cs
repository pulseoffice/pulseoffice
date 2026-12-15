using PulseOffice.Platform;

namespace PulseOffice.Platform.Linux;

public sealed class LinuxClipboardFormats() : NamedClipboardFormats("text/html", "text/rtf")
{
    public override IReadOnlyList<string> Latin1TextFormats => ["STRING"];
}
