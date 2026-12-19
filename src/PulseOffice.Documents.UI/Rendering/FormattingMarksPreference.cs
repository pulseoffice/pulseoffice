using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;

namespace PulseOffice.Documents.UI.Rendering;

public interface IFormattingMarksPreference
{
    bool Show { get; set; }

    event EventHandler? Changed;
}

public sealed class SessionFormattingMarksPreference : IFormattingMarksPreference
{
    public bool Show
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? Changed;
}

public sealed class FolioViewSettings : ISettingsProvider
{
    public const string FormattingMarks = "folio.view.formattingMarks";

    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        new()
        {
            Key = FormattingMarks,
            Kind = SettingKind.Boolean,
            DefaultValue = false,
            Category = "documents/text",
            Module = ModuleKind.Documents,
            Keywords = ["formatting marks", "pilcrow", "nonprinting", "paragraph mark", "tab", "space"],
        },
    ];
}

public sealed class SettingsFormattingMarksPreference : IFormattingMarksPreference
{
    private readonly ISettingsService _settings;

    public SettingsFormattingMarksPreference(ISettingsService settings)
    {
        _settings = settings;
        _settings.Changed += OnSettingChanged;
    }

    public bool Show
    {
        get => _settings.Get<bool>(FolioViewSettings.FormattingMarks);
        set
        {
            if (Show == value) return;
            _settings.Set(FolioViewSettings.FormattingMarks, value);
        }
    }

    public event EventHandler? Changed;

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (e.Key == FolioViewSettings.FormattingMarks) Changed?.Invoke(this, EventArgs.Empty);
    }
}
