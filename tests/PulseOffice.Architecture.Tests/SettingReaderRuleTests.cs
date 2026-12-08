using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class SettingReaderRuleTests
{
    [Fact]
    public void Every_declared_setting_key_is_read_outside_its_declaration()
    {
        var texts = Sources().EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !file.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .AsParallel()
            .Select(file => File.ReadAllText(file.FullName))
            .Where(text => text.Contains("const string", StringComparison.Ordinal) || text.Contains("Setting", StringComparison.Ordinal))
            .ToList();
        var roots = texts.AsParallel()
            .Select(text => CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview)).GetRoot())
            .ToList();

        var constants = new Dictionary<string, ExpressionSyntax>(StringComparer.Ordinal);
        foreach (var field in roots.SelectMany(root => root.DescendantNodes().OfType<FieldDeclarationSyntax>())
            .Where(field => field.Modifiers.Any(SyntaxKind.ConstKeyword)))
            foreach (var variable in field.Declaration.Variables)
                if (variable.Initializer is { } initializer && field.Parent is TypeDeclarationSyntax type)
                    constants[$"{type.Identifier.Text}.{variable.Identifier.Text}"] = initializer.Value;

        var declared = roots.SelectMany(root => root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            .Where(type => type.BaseList?.Types.Any(baseType => baseType.Type.ToString().EndsWith("ISettingsProvider", StringComparison.Ordinal)) == true)
            .SelectMany(type => type.DescendantNodes().OfType<AssignmentExpressionSyntax>()
                .Where(assignment => assignment.Left is IdentifierNameSyntax { Identifier.Text: "Key" } && assignment.Parent is InitializerExpressionSyntax)
                .Select(assignment => Resolve(assignment.Right, type, constants)))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("general.language", declared);
        Assert.Contains("documents.defaultFormat", declared);

        var read = new HashSet<string>(StringComparer.Ordinal);
        foreach (var root in roots)
            foreach (var node in root.DescendantNodes().OfType<ExpressionSyntax>())
            {
                if (node is not (LiteralExpressionSyntax or MemberAccessExpressionSyntax or IdentifierNameSyntax)) continue;
                if (node.Parent is MemberAccessExpressionSyntax parent && (parent.Name == node || parent.Expression == node)) continue;
                if (node.Ancestors().Any(ancestor => ancestor is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax field } }
                    && field.Modifiers.Any(SyntaxKind.ConstKeyword))) continue;
                if (node.Parent is AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.Text: "Key" }, Parent: InitializerExpressionSyntax }) continue;
                if (node.FirstAncestorOrSelf<TypeDeclarationSyntax>() is { } type && Resolve(node, type, constants) is { } key && declared.Contains(key)) read.Add(key);
            }

        var unread = declared.Except(read).Order(StringComparer.Ordinal).ToList();
        Assert.True(unread.Count == 0, "Declared settings that nothing reads: " + string.Join(", ", unread));
    }

    private static string? Resolve(ExpressionSyntax expression, TypeDeclarationSyntax type, Dictionary<string, ExpressionSyntax> constants, int depth = 0)
    {
        if (depth > 8) return null;
        var name = expression switch
        {
            LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => null,
            MemberAccessExpressionSyntax access => $"{LastIdentifier(access.Expression)}.{access.Name.Identifier.Text}",
            IdentifierNameSyntax identifier => $"{type.Identifier.Text}.{identifier.Identifier.Text}",
            _ => null,
        };
        if (expression is LiteralExpressionSyntax text && text.IsKind(SyntaxKind.StringLiteralExpression)) return text.Token.ValueText;
        if (name is null || !constants.TryGetValue(name, out var value)) return null;
        var owner = value.FirstAncestorOrSelf<TypeDeclarationSyntax>() ?? type;
        return Resolve(value, owner, constants, depth + 1);
    }

    private static string? LastIdentifier(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
        _ => null,
    };

    private static DirectoryInfo Sources()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return new DirectoryInfo(Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx"), "src"));
    }
}
