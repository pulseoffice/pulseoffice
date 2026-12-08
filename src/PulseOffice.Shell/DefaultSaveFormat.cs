using PulseOffice.Settings;

namespace PulseOffice.Shell;

public interface IDefaultSaveFormat
{
    bool PrefersOfficeOpenXml { get; }
}

public sealed class SettingsDefaultSaveFormat(ISettingsService settings) : IDefaultSaveFormat
{
    private const string OfficeOpenXml = "ooxml";

    public bool PrefersOfficeOpenXml =>
        string.Equals(settings.Get<string>(ShellSettingKeys.DefaultFormat), OfficeOpenXml, StringComparison.Ordinal);
}

public sealed class FixedDefaultSaveFormat(bool prefersOfficeOpenXml) : IDefaultSaveFormat
{
    public bool PrefersOfficeOpenXml { get; } = prefersOfficeOpenXml;
}
