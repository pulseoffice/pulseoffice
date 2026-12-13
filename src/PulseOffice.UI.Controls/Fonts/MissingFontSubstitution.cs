using Avalonia.Media;
using PulseOffice.Typography.Sources;

namespace PulseOffice.UI.Controls.Fonts;

public interface IMissingFontSubstitution
{
    void Apply();
}

public sealed class MissingFontSubstitution(FontFamilyMappingTable mappings, IFontSubstitutes substitutes, IInstalledFontNames installed) : IMissingFontSubstitution
{
    public void Apply()
    {
        var names = installed.Families.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var family in substitutes.Families)
        {
            if (names.Contains(family)) continue;
            if (substitutes.For(family).FirstOrDefault(names.Contains) is { } replacement) mappings.Substitute(family, new FontFamily(replacement));
        }
    }
}
