namespace PulseOffice.Formulas;

public static class FormulaFrame
{
    private const double Margin = 2;

    private const double SideBearing = 0.1;

    public static double Inset(double fontSize) => Margin + (fontSize * SideBearing);
}
