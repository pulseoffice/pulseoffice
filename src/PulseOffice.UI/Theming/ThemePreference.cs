using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using PulseOffice.Foundation.Modules;

namespace PulseOffice.UI.Theming;

public enum ThemePreference { System, Light, Dark, HighContrast }

public enum PaletteVariant { Light, Dark, HighContrast }

public interface IThemeService
{
    ThemePreference Preference { get; }

    bool IsDark { get; }

    PaletteVariant Variant { get; }

    void Apply(ThemePreference preference);

    event EventHandler? ThemeChanged;
}

public interface ISystemColors
{
    Avalonia.Platform.PlatformColorValues? Current { get; }

    event EventHandler<Avalonia.Platform.PlatformColorValues>? Changed;
}

public sealed class ApplicationSystemColors(Application application) : ISystemColors
{
    public Avalonia.Platform.PlatformColorValues? Current => application.PlatformSettings?.GetColorValues();

    public event EventHandler<Avalonia.Platform.PlatformColorValues>? Changed
    {
        add { if (application.PlatformSettings is { } platform) platform.ColorValuesChanged += value; }
        remove { if (application.PlatformSettings is { } platform) platform.ColorValuesChanged -= value; }
    }
}

public sealed class ThemeService : IThemeService, IDisposable
{
    private readonly Application _application;
    private readonly ISystemColors _system;
    private readonly ThemeVariant _highContrast = new("HighContrast", ThemeVariant.Dark);

    public ThemeService(Application application, ISystemColors? system = null)
    {
        _application = application;
        _system = system ?? new ApplicationSystemColors(application);
        _application.ActualThemeVariantChanged += OnVariantChanged;
        _system.Changed += OnSystemColorsChanged;
    }

    public void Dispose()
    {
        _application.ActualThemeVariantChanged -= OnVariantChanged;
        _system.Changed -= OnSystemColorsChanged;
    }

    private void OnSystemColorsChanged(object? sender, Avalonia.Platform.PlatformColorValues values)
    {
        if (Preference != ThemePreference.System) return;
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) Apply(ThemePreference.System);
        else Avalonia.Threading.Dispatcher.UIThread.Post(() => Apply(ThemePreference.System));
    }

    private ThemeVariant SystemVariant() =>
        _system.Current is not { } system ? ThemeVariant.Default
            : system.ContrastPreference == Avalonia.Platform.ColorContrastPreference.High ? _highContrast
            : system.ThemeVariant == Avalonia.Platform.PlatformThemeVariant.Dark ? ThemeVariant.Dark
            : ThemeVariant.Light;

    private void OnVariantChanged(object? sender, EventArgs e) => ThemeChanged?.Invoke(this, EventArgs.Empty);

    public ThemePreference Preference { get; private set; } = ThemePreference.System;

    public bool IsDark => _application.ActualThemeVariant is { } variant
        && (variant == ThemeVariant.Dark || variant.InheritVariant == ThemeVariant.Dark);

    public PaletteVariant Variant => _application.ActualThemeVariant == _highContrast
        ? PaletteVariant.HighContrast
        : IsDark ? PaletteVariant.Dark : PaletteVariant.Light;

    public event EventHandler? ThemeChanged;

    public void Apply(ThemePreference preference)
    {
        Preference = preference;

        _application.RequestedThemeVariant = preference switch
        {
            ThemePreference.Light => ThemeVariant.Light,
            ThemePreference.Dark => ThemeVariant.Dark,
            ThemePreference.HighContrast => _highContrast,
            _ => SystemVariant(),
        };

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}

public interface IAccentService
{
    ModuleKind ActiveModule { get; }

    void SetActiveModule(ModuleKind module);

    void SetModule(StyledElement scope, ModuleKind module);

    void Release(StyledElement scope);

    event EventHandler? AccentChanged;
}

public sealed class AccentService : IAccentService
{
    public const string AccentKey = "PulseAccent";
    public const string AccentTextKey = "PulseAccentText";
    public const string AccentSubtleKey = "PulseAccentSubtle";
    public const string FocusRingKey = "PulseFocusRing";
    public const string HeaderStrongKey = "PulseHeaderStrong";
    public const string HeaderCompanionKey = "PulseHeaderCompanion";
    public const string HeaderSoftKey = "PulseHeaderSoft";
    public const string HeaderLineKey = "PulseHeaderLine";
    public const string HeaderInkKey = "PulseHeaderInk";

    public static IReadOnlyList<string> AccentFilledControls { get; } =
    [
        "SliderTrackValueFill", "SliderThumbBackground", "CheckBoxCheckBackgroundFillChecked",
        "RadioButtonOuterEllipseCheckedStroke", "SystemControlHighlightAccentBrush",
    ];

    private sealed record Scope(ModuleKind Module, PaletteVariant Variant, IResourceProvider Resources);

    private readonly Application _application;
    private readonly IThemeService _theme;
    private readonly IAccentPalette _shades;
    private readonly IHeaderPalette _headers;
    private readonly Dictionary<StyledElement, Scope> _scopes = new(ReferenceEqualityComparer.Instance);
    private (ModuleKind Module, PaletteVariant Variant)? _applied;

    public AccentService(Application application, IThemeService theme, IAccentPalette shades, IHeaderPalette headers)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _shades = shades ?? throw new ArgumentNullException(nameof(shades));
        _headers = headers ?? throw new ArgumentNullException(nameof(headers));
        _theme.ThemeChanged += (_, _) =>
        {
            _applied = null;
            SetActiveModule(ActiveModule);
            foreach (var (element, scope) in _scopes.ToList()) SetModule(element, scope.Module);
        };
    }

    public ModuleKind ActiveModule { get; private set; } = ModuleKind.Shell;

    public event EventHandler? AccentChanged;

    public void SetActiveModule(ModuleKind module)
    {
        ActiveModule = module;
        var variant = _theme.Variant;
        if (_applied == (module, variant)) return;
        _applied = (module, variant);
        foreach (var (key, value) in Values(module, variant)) _application.Resources[key] = value;
        AccentChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetModule(StyledElement scope, ModuleKind module)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var variant = _theme.Variant;
        var known = _scopes.GetValueOrDefault(scope);
        if (known is not null && known.Module == module && known.Variant == variant) return;

        var values = Values(module, variant);
        var resources = new ResourceDictionary();
        foreach (var (key, value) in values) resources[key] = value;
        foreach (var key in AccentFilledControls) resources[key] = values[AccentKey];

        var merged = scope.Resources.MergedDictionaries;
        var at = known is null ? -1 : merged.IndexOf(known.Resources);
        if (at < 0) merged.Add(resources);
        else merged[at] = resources;
        _scopes[scope] = new Scope(module, variant, resources);
    }

    public void Release(StyledElement scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        _scopes.Remove(scope);
    }

    private Dictionary<string, object> Values(ModuleKind module, PaletteVariant variant)
    {
        var brand = Color.Parse(module == ModuleKind.Shell ? DesignTokens.ShellAccent : ModuleIdentity.For(module).AccentHex);
        var (accent, text) = _shades.For(brand, variant);
        var header = _headers.For(brand, variant);
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [AccentKey] = new SolidColorBrush(accent),
            [AccentTextKey] = new SolidColorBrush(text),
            [AccentSubtleKey] = new SolidColorBrush(accent, variant == PaletteVariant.Light ? DesignTokens.SubtleAccentOpacity : DesignTokens.SubtleAccentOpacityOnDark),
            [FocusRingKey] = new SolidColorBrush(FocusRing(module, variant, accent)),
            [HeaderStrongKey] = header.Strong,
            [HeaderCompanionKey] = header.Companion,
            [HeaderSoftKey] = header.Soft,
            [HeaderLineKey] = header.Line,
            [HeaderInkKey] = new SolidColorBrush(header.Ink),
            ["SystemAccentColor"] = accent,
            ["SystemAccentColorLight1"] = Shift(accent, 0.18),
            ["SystemAccentColorLight2"] = Shift(accent, 0.34),
            ["SystemAccentColorLight3"] = Shift(accent, 0.50),
            ["SystemAccentColorDark1"] = Shift(accent, -0.14),
            ["SystemAccentColorDark2"] = Shift(accent, -0.26),
            ["SystemAccentColorDark3"] = Shift(accent, -0.38),
        };
    }

    private static Color FocusRing(ModuleKind module, PaletteVariant variant, Color accent) => variant switch
    {
        PaletteVariant.HighContrast => Color.Parse(Palette.HighContrastFocus),
        _ when module == ModuleKind.Presentations => Palette.Colors(variant)[Palette.Keys.TextSecondary],
        _ => accent,
    };

    private static Color Shift(Color color, double amount)
    {
        var target = amount >= 0 ? 255.0 : 0.0;
        var weight = Math.Abs(amount);

        byte Mix(byte channel) => (byte)Math.Round(channel + (target - channel) * weight);

        return Color.FromArgb(color.A, Mix(color.R), Mix(color.G), Mix(color.B));
    }
}
