using PulseOffice.Localization;
using PulseOffice.Platform;

namespace PulseOffice.Shell;

public interface IFileChooserFilters
{
    IReadOnlyList<FileFilter> WithAllSupported(IReadOnlyList<FileFilter> filters);
}

public sealed class FileChooserFilters(ITextCatalog texts) : IFileChooserFilters
{
    public IReadOnlyList<FileFilter> WithAllSupported(IReadOnlyList<FileFilter> filters)
    {
        var extensions = filters.SelectMany(filter => filter.Extensions).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return filters.Count < 2 ? filters : [new FileFilter(texts["dialog.open.allSupported"], extensions), .. filters];
    }
}
