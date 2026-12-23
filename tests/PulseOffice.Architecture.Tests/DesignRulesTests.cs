using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class DesignRulesTests
{
    private const int LineCeiling = 800;

    private static readonly Lazy<IReadOnlyList<(string Project, string Path, SyntaxNode Root)>> Parsed = new(ParseAll);

    private readonly IReadOnlyDictionary<string, string> oversizedTypes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["PulseOffice.Sheets.Engine:FunctionNameVocabulary"] = "table of function names in the five languages: data, not logic",
        ["PulseOffice.Desktop:PulseMenuLayout"] = "menu declaration: data",
        ["PulseOffice.Presentations.UI:SlideView"] = "to split: object gestures to share with Ledger and Folio (open since 2026-10, queued)",
        ["PulseOffice.Formats.Interchange:RtfReadSession"] = "to split by control-word groups (open since 2026-10, queued)",
    };

    private readonly IReadOnlyDictionary<string, string> statefulStaticClasses = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["PulseOffice.Desktop:Program"] = "process entry point",
        ["PulseOffice.Diagnostics:LogConfiguration"] = "logging started before the container (decision 14)",
        ["PulseOffice.Desktop:ServiceConfiguration"] = "composition root",
        ["PulseOffice.Desktop:PulseMenuLayout"] = "menu declaration",
        ["PulseOffice.Desktop:PulseRibbonLayout"] = "ribbon declaration",
        ["PulseOffice.Desktop:PulseRibbonDisplays"] = "ribbon display declaration",
        ["PulseOffice.Desktop:PulseContextLayout"] = "context menu declaration",
    };

    private readonly Regex duplicatedUnit = new("^(Emu|Twips?)Per(Twip|Point|Inch|Centimet(er|re))$", RegexOptions.CultureInvariant);

    [Fact]
    public void No_type_exceeds_the_line_ceiling_without_a_declared_reason()
    {
        var sizes = Parsed.Value
            .SelectMany(file => file.Root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>()
                .Where(type => type.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)
                .Select(type => (Key: $"{file.Project}:{type.Identifier.ValueText}", Lines: Lines(type))))
            .GroupBy(entry => entry.Key, entry => entry.Lines)
            .ToDictionary(group => group.Key, group => group.Sum());

        var unexplained = sizes.Where(size => size.Value > LineCeiling && !oversizedTypes.ContainsKey(size.Key))
            .Select(size => $"{size.Key} ({size.Value})").ToList();
        var stale = oversizedTypes.Keys.Where(key => !sizes.TryGetValue(key, out var lines) || lines <= LineCeiling).ToList();

        Assert.True(unexplained.Count == 0, "over the ceiling: " + string.Join("; ", unexplained));
        Assert.True(stale.Count == 0, "exceptions no longer needed: " + string.Join("; ", stale));
    }

    [Fact]
    public void Static_classes_hold_only_constants_extensions_registrations_or_pure_computations()
    {
        var found = Parsed.Value
            .SelectMany(file => file.Root.DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Where(type => type.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax && type.Modifiers.Any(SyntaxKind.StaticKeyword))
                .Where(type => !Admissible(type, file.Path) && !statefulStaticClasses.ContainsKey($"{file.Project}:{type.Identifier.ValueText}"))
                .Select(type => $"{file.Project}:{type.Identifier.ValueText}"))
            .ToList();

        Assert.True(found.Count == 0, string.Join("; ", found));
    }

    [Fact]
    public void Units_of_measure_come_from_Foundation_instead_of_being_redeclared()
    {
        var found = Parsed.Value
            .Where(file => file.Project != "PulseOffice.Foundation")
            .SelectMany(file => file.Root.DescendantNodes().OfType<FieldDeclarationSyntax>()
                .Where(field => field.Modifiers.Any(SyntaxKind.ConstKeyword))
                .SelectMany(field => field.Declaration.Variables)
                .Where(variable => duplicatedUnit.IsMatch(variable.Identifier.ValueText))
                .Select(variable => $"{Path.GetFileName(file.Path)}:{variable.Identifier.ValueText}"))
            .ToList();

        Assert.True(found.Count == 0, string.Join("; ", found));
    }

    private static bool Admissible(ClassDeclarationSyntax type, string path)
    {
        var name = type.Identifier.ValueText;
        if (name.EndsWith("ServiceCollectionExtensions", StringComparison.Ordinal) || name.EndsWith("Composition", StringComparison.Ordinal)
            || name.EndsWith("Registration", StringComparison.Ordinal) || name == "AssemblyMarker") return true;
        if (path.Contains($"{Path.DirectorySeparatorChar}Numerics{Path.DirectorySeparatorChar}", StringComparison.Ordinal)) return true;
        var methods = type.Members.OfType<MethodDeclarationSyntax>().ToList();
        return methods.All(method => IsExtension(method) || IsPrivateHelper(method) || IsPure(method));
    }

    private static bool IsExtension(MethodDeclarationSyntax method) =>
        method.ParameterList.Parameters.FirstOrDefault()?.Modifiers.Any(SyntaxKind.ThisKeyword) == true;

    private static bool IsPrivateHelper(MethodDeclarationSyntax method) =>
        !method.Modifiers.Any(SyntaxKind.PublicKeyword) && !method.Modifiers.Any(SyntaxKind.InternalKeyword);

    private static bool IsPure(MethodDeclarationSyntax method) =>
        !method.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>()
            .Any(creation => creation is ObjectCreationExpressionSyntax { Type: var type } && Collaborator().IsMatch(type.ToString()));

    private static Regex Collaborator() =>
        new("(Service|Factory|Engine|Reader|Writer|Mapper|Codec|Exporter|Importer|Renderer|Painter|Registry)$", RegexOptions.CultureInvariant);

    private static int Lines(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }

    private static IReadOnlyList<(string Project, string Path, SyntaxNode Root)> ParseAll()
    {
        var sources = Sources();
        return [.. sources.EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !file.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .AsParallel()
            .Select(file => (
                Path.GetRelativePath(sources.FullName, file.FullName).Split(Path.DirectorySeparatorChar)[0],
                file.FullName,
                CSharpSyntaxTree.ParseText(File.ReadAllText(file.FullName), new CSharpParseOptions(LanguageVersion.Preview)).GetRoot()))];
    }

    private static DirectoryInfo Sources()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return new DirectoryInfo(Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx"), "src"));
    }
}
