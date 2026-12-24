namespace PulseOffice.Platform;

public sealed record SaveTarget(string Path, bool ReplacementConfirmed, FileFilter? Rival = null);

public interface ISaveTargetResolver
{
    SaveTarget Resolve(ChosenFile chosen, SaveFileRequest request);

    string WithFilter(string path, FileFilter filter);
}

public sealed class SaveTargetResolver(ISaveNameCorrection names) : ISaveTargetResolver
{
    public SaveTarget Resolve(ChosenFile chosen, SaveFileRequest request)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(request);

        if (request.Filters.Count == 0) return new SaveTarget(chosen.Path, chosen.ReplacementConfirmed);

        var initial = request.Filters[0];
        var selected = chosen.Filter ?? (request.Filters.Count == 1 || chosen.ExtensionPending ? initial : null);
        if (MacroFreeSibling(chosen.Path, request.Filters) is { } sibling) return new SaveTarget(sibling, false);
        if (chosen.ExtensionPending) return new SaveTarget(chosen.Path + Preferred(selected!), false);

        var path = names.Corrected(chosen.Path, request.Filters);
        var confirmed = chosen.ReplacementConfirmed && path == chosen.Path;
        var extension = Path.GetExtension(path);
        if (selected is null || Holds(selected, extension) || Preferred(selected).Length == 0) return new SaveTarget(path, confirmed);
        if (!request.Filters.Any(filter => Holds(filter, extension))) return new SaveTarget(path.TrimEnd('.') + Preferred(selected), false);
        if (Same(extension, Path.GetExtension(request.SuggestedName))) return new SaveTarget(WithFilter(path, selected), false);
        return Same(selected, initial)
            ? new SaveTarget(path, confirmed)
            : new SaveTarget(path, confirmed, selected);
    }

    private string? MacroFreeSibling(string path, IReadOnlyList<FileFilter> filters)
    {
        var extension = Path.GetExtension(path);
        if (extension.Length != 5 || char.ToLowerInvariant(extension[^1]) != 'm') return null;
        var sibling = extension[..^1] + "x";
        return filters.Any(filter => Holds(filter, extension)) || !filters.Any(filter => Holds(filter, sibling))
            ? null
            : Path.ChangeExtension(path, sibling);
    }

    public string WithFilter(string path, FileFilter filter) => Path.ChangeExtension(path, Preferred(filter));

    private string Preferred(FileFilter filter) =>
        filter.Extensions.Select(Normalized).FirstOrDefault(extension => extension.Length > 1 && !extension.Contains('*', StringComparison.Ordinal)) ?? string.Empty;

    private bool Holds(FileFilter filter, string extension) => filter.Extensions.Any(candidate => Same(Normalized(candidate), extension));

    private bool Same(FileFilter first, FileFilter second) => ReferenceEquals(first, second) || first.Name == second.Name;

    private bool Same(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private string Normalized(string extension) => "." + extension.TrimStart('*').TrimStart('.');
}
