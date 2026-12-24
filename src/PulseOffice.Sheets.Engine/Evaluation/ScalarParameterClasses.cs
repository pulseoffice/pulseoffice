using PulseOffice.Sheets.Engine.Evaluation.Functions;

namespace PulseOffice.Sheets.Engine.Evaluation;

public sealed class ScalarParameterClasses(IFunctionRegistry? functions = null)
{
    private static readonly int[] AllParameters = [];

    private readonly Dictionary<string, int[]> _scalarParameters = Declared();

    private static Dictionary<string, int[]> Declared()
    {
        var declared = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["IF"] = [0], ["VLOOKUP"] = [0, 2, 3], ["HLOOKUP"] = [0, 2, 3], ["MATCH"] = [0, 2], ["LOOKUP"] = [0],
            ["INDEX"] = [1, 2, 3], ["SUBTOTAL"] = [0], ["AGGREGATE"] = [0, 1], ["CHOOSE"] = [0], ["OFFSET"] = [1, 2, 3, 4],
            ["PERCENTILE"] = [1], ["PERCENTILE.INC"] = [1], ["PERCENTILE.EXC"] = [1], ["QUARTILE"] = [1], ["QUARTILE.INC"] = [1],
            ["QUARTILE.EXC"] = [1], ["PERCENTRANK"] = [1, 2], ["TRIMMEAN"] = [1], ["TEXTJOIN"] = [1], ["NPV"] = [0], ["IRR"] = [1],
            ["MIRR"] = [1, 2], ["XNPV"] = [0], ["XIRR"] = [2], ["RANK.AVG"] = [0, 2],
        };
        foreach (var name in new[]
                 {
                     "ADDRESS", "BASE", "CEILING", "CEILING.MATH", "CONVERT", "CUMIPMT", "CUMPRINC", "DATE", "DATEDIF", "DATEVALUE", "DAYS360",
                     "DB", "DDB", "DECIMAL", "DISC", "DOLLAR", "EDATE", "EFFECT", "EOMONTH", "ERF", "EXACT", "FIND", "FIXED", "FLOOR",
                     "FLOOR.MATH", "FV", "INTRATE", "IPMT", "ISPMT", "LEFT", "MID", "NOMINAL", "NORM.S.DIST", "NOT", "NPER", "NUMBERVALUE",
                     "PDURATION", "PMT", "PPMT", "PRICE", "PV", "RATE", "RECEIVED", "REPLACE", "REPT", "RIGHT", "ROMAN", "RRI", "SEARCH", "SLN",
                     "STANDARDIZE", "SUBSTITUTE", "SYD", "TBILLEQ", "TBILLPRICE", "TBILLYIELD", "TEXT", "TIME", "TIMEVALUE", "VALUE", "VDB",
                     "WEEKDAY", "WEEKNUM", "YEARFRAC", "YIELD",
                 })
            declared[name] = AllParameters;
        return declared;
    }

    public bool IsScalarParameter(string function, int index) =>
        _scalarParameters.TryGetValue(function, out var parameters)
            ? parameters.Length == 0 || parameters.Contains(index)
            : functions?.Find(function)?.IsScalarPosition(index) == true;
}
