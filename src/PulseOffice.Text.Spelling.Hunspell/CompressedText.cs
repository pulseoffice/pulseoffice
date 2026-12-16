namespace PulseOffice.Text.Spelling.Hunspell;

public static class CompressedText
{
    public const string Suffix = ".gz";

    public static bool IsCompressed(string path) => path.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
}
