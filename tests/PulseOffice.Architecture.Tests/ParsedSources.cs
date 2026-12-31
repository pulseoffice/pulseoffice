using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PulseOffice.Architecture.Tests;

internal sealed class ParsedSource(string project, string path, string text)
{
    private readonly Lazy<SyntaxNode> _root = new(() => CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview)).GetRoot());

    public string Project { get; } = project;

    public string Path { get; } = path;

    public string Text { get; } = text;

    public SyntaxNode Root => _root.Value;

    public IEnumerable<T> TopLevel<T>() where T : BaseTypeDeclarationSyntax =>
        Root.DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<T>();
}

internal static class ParsedSources
{
    private static readonly Lazy<IReadOnlyList<ParsedSource>> Read = new(ReadAll);

    public static ParallelQuery<ParsedSource> All => Read.Value.AsParallel().AsOrdered();

    public static ParallelQuery<ParsedSource> Containing(params string[] words) =>
        All.Where(file => words.Any(word => file.Text.Contains(word, StringComparison.Ordinal)));

    private static IReadOnlyList<ParsedSource> ReadAll()
    {
        var sources = Folder();
        return [.. sources.EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !Within(file, "obj") && !Within(file, "bin"))
            .AsParallel()
            .Select(file => new ParsedSource(
                Path.GetRelativePath(sources.FullName, file.FullName).Split(Path.DirectorySeparatorChar)[0], file.FullName, File.ReadAllText(file.FullName)))];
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
