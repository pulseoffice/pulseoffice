using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace PulseOffice.Architecture.Tests;

internal static class ParsedSources
{
    private static readonly Lazy<IReadOnlyList<(string Project, string Path, SyntaxNode Root)>> Parsed = new(ParseAll);

    public static IReadOnlyList<(string Project, string Path, SyntaxNode Root)> All => Parsed.Value;

    private static IReadOnlyList<(string Project, string Path, SyntaxNode Root)> ParseAll()
    {
        var sources = Folder();
        return [.. sources.EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !Within(file, "obj") && !Within(file, "bin"))
            .AsParallel()
            .Select(file => (
                Path.GetRelativePath(sources.FullName, file.FullName).Split(Path.DirectorySeparatorChar)[0],
                file.FullName,
                CSharpSyntaxTree.ParseText(File.ReadAllText(file.FullName), new CSharpParseOptions(LanguageVersion.Preview)).GetRoot()))];
    }

    private static bool Within(FileInfo file, string folder) =>
        file.FullName.Contains($"{Path.DirectorySeparatorChar}{folder}{Path.DirectorySeparatorChar}", StringComparison.Ordinal);

    private static DirectoryInfo Folder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return new DirectoryInfo(Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx"), "src"));
    }
}
