using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed partial class Round397TextRegisterTests
{
    private static Dictionary<string, string> Texts(string language)
    {
        var assembly = typeof(TextCatalog).Assembly;
        var name = assembly.GetManifestResourceNames().Single(resource => resource.EndsWith($".{language}.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    [GeneratedRegex(@"\b(Seleccione|Coloque|Elija|Haga|Abra|Pulse|Escriba|Introduzca|Compruebe|Instale|Guarde|Inténtelo|Vuelva|Asegúrese|Indique|Utilice|Añada|Cambie|Revise|Reinicie|Confirme|Inserte|Arrastre|Ciérrelo|Desactive|Pruebe|Copie|Quite|Defina|Escoja|Consulte|Marque|Desmarque|Repita|Acepte)\b")]
    private static partial Regex FormalImperative();

    [Fact]
    public void Spanish_addresses_the_user_with_tu()
    {
        var formal = Texts("es").Where(pair => FormalImperative().IsMatch(pair.Value)).Select(pair => pair.Key).ToList();

        Assert.Empty(formal);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void Unavailable_reasons_end_with_a_full_stop(string language)
    {
        var open = Texts(language)
            .Where(pair => pair.Key.StartsWith("palette.unavailable.", StringComparison.Ordinal) || pair.Key == "folio.table.needsTable")
            .Where(pair => !pair.Value.EndsWith('.'))
            .Select(pair => pair.Key)
            .ToList();

        Assert.Empty(open);
    }
}
