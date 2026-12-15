namespace PulseOffice.Foundation.Loading;

public enum DocumentLoadStage
{
    Reading,
    Parsing,
    Preparing,
    Presenting,
}

public readonly record struct DocumentLoadProgress(DocumentLoadStage Stage, double Fraction)
{
    public const double Unknown = -1;

    public bool IsKnown => Fraction >= 0;
}
