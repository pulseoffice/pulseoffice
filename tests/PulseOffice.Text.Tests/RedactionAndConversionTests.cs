using PulseOffice.Text.Redaction;
using PulseOffice.Text.Scripts;
using Xunit;

namespace PulseOffice.Text.Tests;

public sealed class RedactionAndConversionTests
{
    [Fact]
    public void UnModelloNonValidoOscuraTuttoInveceDiCadere()
    {
        var redactor = new TextRedactor();

        Assert.Equal(redactor.Mask, redactor.Redact("dato riservato", [new RedactionPattern("rotto", "([")]));
    }

    [Fact]
    public void LeParoleDellaTabellaSiLeggonoSenzaGliSpazi()
    {
        var folder = Path.Combine(PulseOffice.Testing.TestTemp.Root, Guid.NewGuid().ToString());
        Directory.CreateDirectory(folder);

        try
        {
            File.WriteAllText(Path.Combine(folder, "stc_word.dic"), "﻿万历 > 萬曆\n");

            var table = new FolderTextConversionTables(folder, new TextConversionTableReader())
                .For(TextConversionKind.SimplifiedToTraditional)!;

            Assert.Equal("萬曆", new TextConverter().Convert("万历", table));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData("Consegna il 12-05-2024 alle 10.30")]
    [InlineData("Importo 12.500 euro")]
    [InlineData("Data 2026-12-08 confermata")]
    [InlineData("Data 2026/12/08 confermata")]
    [InlineData("Data 08/12/2026 confermata")]
    [InlineData("Data 8.12.2026 confermata")]
    public void DateOrariEImportiNonSonoTelefoni(string text)
    {
        var redactor = new TextRedactor();

        Assert.Equal(text, redactor.Redact(text, redactor.Patterns.Where(pattern => pattern.Name == "phone")));
    }

    [Fact]
    public void UnNumeroDiTelefonoVieneOscurato()
    {
        var redactor = new TextRedactor();

        Assert.Equal($"Chiama {redactor.Mask}", redactor.Redact("Chiama 06 1234 5678", redactor.Patterns));
    }

    [Fact]
    public void UnNumeroInternazionaleSenzaSpaziVieneOscurato()
    {
        var redactor = new TextRedactor();

        Assert.Equal($"Tel. {redactor.Mask}.", redactor.Redact("Tel. +393331234567.", redactor.Patterns));
    }

    [Fact]
    public void ISegniDiRipetizioneSeguonoLaConversioneDeiKana()
    {
        var kana = new KanaConversion();

        Assert.Equal("\u3044\u309D", kana.ToHiragana("\u30A4\u30FD"));
        Assert.Equal("\u30A4\u30FE", kana.ToKatakana("\u3044\u309E"));
    }

    [Theory]
    [InlineData("+39 333 1234567")]
    [InlineData("+39 3331234567")]
    [InlineData("333 1234567")]
    [InlineData("+49 30 12345678")]
    [InlineData("030 12345678")]
    [InlineData("+33 1 23 45 67 89")]
    [InlineData("01 23 45 67 89")]
    [InlineData("+34 912 345 678")]
    [InlineData("+1 (555) 123-4567")]
    [InlineData("(555) 123-4567")]
    [InlineData("+44 20 7946 0958")]
    public void PhoneNumbersOfSeveralCountriesAreRedacted(string number)
    {
        var redactor = new TextRedactor();

        Assert.Equal($"Tel {redactor.Mask} ok", redactor.Redact($"Tel {number} ok", redactor.Patterns.Where(pattern => pattern.Name == "phone")));
    }
}
