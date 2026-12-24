namespace PulseOffice.UI.Controls.Fonts;

public interface IFontSubstitutes
{
    IReadOnlyCollection<string> Families { get; }

    IReadOnlyList<string> For(string family);
}

public sealed class MetricCompatibleSubstitutes : IFontSubstitutes
{
    private readonly Dictionary<string, string[]> _table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Liberation Serif"] = ["Tinos", "Times New Roman", "Times", "Nimbus Roman", "Noto Serif", "DejaVu Serif"],
        ["Liberation Sans"] = ["Arimo", "Arial", "Helvetica", "Nimbus Sans", "Noto Sans", "DejaVu Sans"],
        ["Liberation Mono"] = ["Cousine", "Courier New", "Courier", "Nimbus Mono PS", "Noto Sans Mono", "DejaVu Sans Mono"],
        ["Times New Roman"] = ["Liberation Serif", "Tinos", "Times", "Nimbus Roman"],
        ["Times"] = ["Times New Roman", "Liberation Serif", "Tinos", "Nimbus Roman"],
        ["Arial"] = ["Liberation Sans", "Arimo", "Helvetica", "Nimbus Sans"],
        ["Helvetica"] = ["Arial", "Liberation Sans", "Arimo", "Nimbus Sans"],
        ["Arial Narrow"] = ["Liberation Sans Narrow", "Nimbus Sans Narrow"],
        ["Courier New"] = ["Liberation Mono", "Cousine", "Courier", "Nimbus Mono PS"],
        ["Courier"] = ["Courier New", "Liberation Mono", "Cousine", "Nimbus Mono PS"],
        ["Carlito"] = ["Calibri", "Liberation Sans", "Arimo", "Arial", "Helvetica", "Nimbus Sans"],
        ["Calibri"] = ["Carlito", "Liberation Sans", "Arimo", "Arial", "Helvetica", "Nimbus Sans"],
        ["Calibri Light"] = ["Carlito", "Calibri", "Liberation Sans", "Arimo", "Arial", "Helvetica", "Nimbus Sans"],
        ["Aptos"] = ["Carlito", "Calibri", "Liberation Sans", "Arimo", "Arial", "Helvetica", "Nimbus Sans"],
        ["Caladea"] = ["Cambria", "Liberation Serif", "Tinos", "Times New Roman", "Times", "Nimbus Roman"],
        ["Cambria"] = ["Caladea", "Liberation Serif", "Tinos", "Times New Roman", "Times", "Nimbus Roman"],
        ["Georgia"] = ["Gelasio", "Liberation Serif", "Tinos", "Noto Serif", "DejaVu Serif", "Times New Roman", "Times"],
        ["Verdana"] = ["DejaVu Sans", "Noto Sans", "Liberation Sans", "Arial", "Helvetica"],
        ["Trebuchet MS"] = ["Fira Sans", "Noto Sans", "Liberation Sans", "DejaVu Sans", "Arial", "Helvetica"],
    };

    public IReadOnlyCollection<string> Families => _table.Keys;

    public IReadOnlyList<string> For(string family) => _table.TryGetValue(family, out var list) ? list : [];
}
