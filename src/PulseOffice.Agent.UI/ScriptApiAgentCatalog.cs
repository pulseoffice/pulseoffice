using PulseOffice.Agent.Hosting;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;

namespace PulseOffice.Agent.UI;

public sealed class ScriptApiAgentCatalog(IEnumerable<IScriptApiSection> sections, IAgentProtocolTexts texts) : IAgentScriptCatalog
{
    private readonly ScriptApiProvider _provider = new(sections, texts.Catalog);

    public ScriptApiCatalog Catalog => _provider.Catalog;
}
