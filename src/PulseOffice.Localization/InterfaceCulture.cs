using System.Globalization;
using PulseOffice.Foundation.Text;
using PulseOffice.Foundation.Languages;

namespace PulseOffice.Localization;

public interface IInterfaceCulture
{
    CultureInfo Culture { get; }
}

public sealed class InterfaceCulture(ITextCatalog texts, Func<CultureInfo> system, ILanguageTable languages, IPlainCultures plain) : IInterfaceCulture
{
    public InterfaceCulture(ITextCatalog texts, Func<CultureInfo> system) : this(texts, system, LanguageTable.Shared, new PlainCultures())
    {
    }

    public InterfaceCulture(ITextCatalog texts) : this(texts, () => CultureInfo.CurrentCulture)
    {
    }

    public CultureInfo Culture
    {
        get
        {
            var tag = texts.Language.Tag;
            var own = system();
            if (string.Equals(languages.For(own)?.Tag, tag, StringComparison.OrdinalIgnoreCase)) return plain.Of(own);
            return plain.Of(CultureInfo.GetCultureInfo(languages.Find(tag)?.Region ?? "en-US"));
        }
    }
}
