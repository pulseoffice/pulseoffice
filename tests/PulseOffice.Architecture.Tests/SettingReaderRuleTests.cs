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
        var constants = ParsedSources.Containing("const string")
            .SelectMany(file => file.Root.DescendantNodes().OfType<FieldDeclarationSyntax>().Where(field => field.Modifiers.Any(SyntaxKind.ConstKeyword)))
            .SelectMany(field => field.Declaration.Variables
                .Where(variable => variable.Initializer is not null && field.Parent is TypeDeclarationSyntax)
                .Select(variable => (Name: $"{((TypeDeclarationSyntax)field.Parent!).Identifier.Text}.{variable.Identifier.Text}", variable.Initializer!.Value)))
            .AsSequential()
            .GroupBy(constant => constant.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.Ordinal);

        var declared = ParsedSources.Containing("ISettingsProvider").SelectMany(file => file.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            .Where(type => type.BaseList?.Types.Any(baseType => baseType.Type.ToString().EndsWith("ISettingsProvider", StringComparison.Ordinal)) == true)
            .SelectMany(type => type.DescendantNodes().OfType<AssignmentExpressionSyntax>()
                .Where(assignment => assignment.Left is IdentifierNameSyntax { Identifier.Text: "Key" } && assignment.Parent is InitializerExpressionSyntax)
                .Select(assignment => Resolve(assignment.Right, type, constants)))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("general.language", declared);
        Assert.Contains("documents.defaultFormat", declared);

        var naming = constants.Where(constant => constant.Value.FirstAncestorOrSelf<TypeDeclarationSyntax>() is { } owner && Resolve(constant.Value, owner, constants) is { } key && declared.Contains(key))
            .Select(constant => constant.Key).ToList();
        string[] names = [.. declared, .. naming, .. naming.Select(name => "const string " + name[(name.IndexOf('.', StringComparison.Ordinal) + 1)..]).Distinct(StringComparer.Ordinal)];
        var read = ParsedSources.Containing(names).SelectMany(file => Read(file.Root, declared, constants)).ToHashSet(StringComparer.Ordinal);

        var unread = declared.Except(read).Order(StringComparer.Ordinal).ToList();
        Assert.True(unread.Count == 0, "Declared settings that nothing reads: " + string.Join(", ", unread));
    }

    private static IEnumerable<string> Read(SyntaxNode root, HashSet<string> declared, Dictionary<string, ExpressionSyntax> constants)
    {
        foreach (var node in root.DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (node is not (LiteralExpressionSyntax or MemberAccessExpressionSyntax or IdentifierNameSyntax)) continue;
            if (node.Parent is MemberAccessExpressionSyntax parent && (parent.Name == node || parent.Expression == node)) continue;
            if (node.Ancestors().Any(ancestor => ancestor is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax field } }
                && field.Modifiers.Any(SyntaxKind.ConstKeyword))) continue;
            if (node.Parent is AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.Text: "Key" }, Parent: InitializerExpressionSyntax }) continue;
            if (node.FirstAncestorOrSelf<TypeDeclarationSyntax>() is { } type && Resolve(node, type, constants) is { } key && declared.Contains(key)) yield return key;
        }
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
}
