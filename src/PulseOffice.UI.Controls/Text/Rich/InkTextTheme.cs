using PulseOffice.Text.Rich;

namespace PulseOffice.UI.Controls.Text.Rich;

public sealed class InkTextTheme(ITextTheme? inner, uint ink, string font) : ITextTheme
{
    public uint Resolve(ColorRole role) => role is ColorRole.Text or ColorRole.Text2 || inner is null ? ink : inner.Resolve(role);

    public string MajorFont => inner?.MajorFont ?? font;

    public string MinorFont => inner?.MinorFont ?? font;
}
