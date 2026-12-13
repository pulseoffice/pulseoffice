using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PulseOffice.UI.Theming;

public interface IInterfaceFont
{
    FontFamily Family { get; }
}

public sealed class ThemeInterfaceFont : IInterfaceFont
{
    private const string ThemeKey = "ContentControlThemeFontFamily";

    public FontFamily Family =>
        Application.Current?.TryGetResource(ThemeKey, null, out var value) == true && value is FontFamily family
            ? family
            : FontFamily.Default;
}
