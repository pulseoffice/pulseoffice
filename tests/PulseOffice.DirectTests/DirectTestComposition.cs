using PulseOffice.DirectTests.Apps;
using PulseOffice.DirectTests.Displays;
using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests;

public sealed class DirectTestComposition
{
    public DirectTestComposition()
    {
        Settings = new DirectTestSettings();
        var processes = new ProcessRunner();
        var displays = new XvfbDisplayFactory(processes, Settings);
        var screens = new MagickScreenAnalysis(processes);
        Catalog = new ManifestCatalog(Settings);
        var probes = new ReaderProbeVerifier(new JsonPathReader());
        IAppRunner[] runners =
        [
            new PulseOfficeRunner(Settings, processes, displays, screens, new McpAgentConnector(),
                [new FolioContentVerifier(new FolioDetailVerifier(), probes), new LedgerContentVerifier(probes), new DeckContentVerifier(new DeckDetailVerifier(), probes)]),
            new ExternalAppRunner(new ExternalApp("reference", 102, "org.libreoffice.LibreOffice",
                ["--command=libreoffice"], ["-env:UserInstallation=file://{profile}", "--norestore", "--nologo", "--nofirststartwizard"],
                TimeSpan.FromSeconds(60)), Settings, processes, displays, screens),
            new ExternalAppRunner(new ExternalApp("onlyoffice", 103, "org.onlyoffice.desktopeditors", [], [],
                TimeSpan.FromSeconds(75)), Settings, processes, displays, screens),
        ];
        Battery = new DocumentBattery(Settings, runners, new JsonResultWriter(Settings));
    }

    public DirectTestSettings Settings { get; }

    public IManifestCatalog Catalog { get; }

    public IDocumentBattery Battery { get; }
}
