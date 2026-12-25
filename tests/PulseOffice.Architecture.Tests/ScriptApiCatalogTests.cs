using System.Reflection;
using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using PulseOffice.Presentations.UI.Scripting;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.UI;
using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class ScriptApiCatalogTests
{
    private static readonly IReadOnlyDictionary<string, Type> Facades = new Dictionary<string, Type>
    {
        ["app"] = typeof(AppFacade),
        ["deck"] = typeof(DeckFacade),
        ["doc"] = typeof(PulseOffice.Sheets.UI.Scripting.DocumentFacade),
        ["sheet"] = typeof(PulseOffice.Sheets.UI.Scripting.SheetFacade),
        ["pivot"] = typeof(PulseOffice.Sheets.UI.Scripting.PivotFacade),
        ["slicers"] = typeof(PulseOffice.Sheets.UI.Scripting.SlicerFacade),
        ["page"] = typeof(PulseOffice.Sheets.UI.Scripting.PrintFacade),
        ["rules"] = typeof(PulseOffice.Sheets.UI.Scripting.FormatRuleFacade),
        ["validation"] = typeof(PulseOffice.Sheets.UI.Scripting.ValidationFacade),
        ["filter"] = typeof(PulseOffice.Sheets.UI.Scripting.FilterFacade),
        ["scenarios"] = typeof(PulseOffice.Sheets.UI.Scripting.ScenarioFacade),
        ["solver"] = typeof(PulseOffice.Sheets.UI.Scripting.SolverFacade),
        ["book"] = typeof(PulseOffice.Sheets.UI.Scripting.BookFacade),
        ["cells"] = typeof(PulseOffice.Sheets.UI.Scripting.CellsFacade),
        ["objects"] = typeof(PulseOffice.Sheets.UI.Scripting.ObjectsFacade),
        ["comments"] = typeof(PulseOffice.Sheets.UI.Scripting.CommentsFacade),
        ["files"] = typeof(PulseOffice.Scripting.ScriptFilesFacade),
    };

    private static IEnumerable<ApiRootSpec> Roots() =>
        new IScriptApiSection[] { new ShellScriptApi(), new SheetScriptApi(), new DeckScriptApi(), new PulseOffice.Documents.UI.Scripting.FolioScriptApi() }
            .SelectMany(section => section.Roots);

    [Fact]
    public void OgniMembroDichiaratoEsisteNellaFacciataConLaStessaArieta()
    {
        var problems = new List<string>();
        foreach (var root in Roots())
        {
            var facade = root.Module == PulseOffice.Foundation.Modules.ModuleKind.Documents
                ? typeof(PulseOffice.Documents.UI.Scripting.FolioFacade)
                : Assert.Contains(root.Name, Facades);
            foreach (var member in root.Members)
            {
                if (member.Signature.Contains('('))
                {
                    var arity = member.Parameters.Length;
                    var found = facade!.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .Any(method => method.Name == member.Member && method.GetParameters().Length == arity);
                    if (!found) problems.Add($"{root.Name}.{member.Member}/{arity}");
                }
                else if (facade!.GetProperty(member.Member, BindingFlags.Public | BindingFlags.Instance) is null)
                {
                    problems.Add($"{root.Name}.{member.Member}");
                }
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void LaDocumentazioneDellApiETradottaNelleCinqueLingue()
    {
        var keys = new HashSet<string>();
        foreach (var root in Roots())
        {
            var type = root.Type.ToLowerInvariant();
            keys.Add($"api.{type}.summary");
            foreach (var member in root.Members)
            {
                keys.Add($"api.{type}.{member.Member}.summary");
                foreach (var parameter in member.Parameters)
                    keys.Add($"api.param.{parameter.Split(':', 2)[1]}");
            }
        }

        var catalog = new TextCatalog(UiLanguage.English);
        var missing = new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag))
            .SelectMany(language => keys.Except(catalog.KeysIn(language)).Select(key => $"{language}:{key}"))
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void Every_member_has_a_short_title_in_the_five_languages_for_undo_labels_and_confirmations()
    {
        var keys = Roots().SelectMany(root => root.Members.Select(member => $"api.{root.Type.ToLowerInvariant()}.{member.Member}.title")).ToHashSet();
        var catalog = new TextCatalog(UiLanguage.English);
        var missing = new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag))
            .SelectMany(language => keys.Except(catalog.KeysIn(language)).Select(key => $"{language}:{key}"))
            .ToList();

        Assert.Empty(missing);
        var api = new ScriptApiProvider([new SheetScriptApi()], new TextCatalog(UiLanguage.Italian));
        var write = api.Catalog.Roots.Single(root => root.Name == "sheet").Members.Single(member => member.Name == "Write");
        Assert.Equal("Scrivi cella", write.Title);
        Assert.True(write.Title!.Length <= 40);
    }

    [Fact]
    public void Every_object_has_a_localized_title_for_its_properties_tool()
    {
        var keys = Roots().Select(root => $"api.{root.Type.ToLowerInvariant()}.readProperties.title").ToHashSet();
        var catalog = new TextCatalog(UiLanguage.English);
        var missing = new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag))
            .SelectMany(language => keys.Except(catalog.KeysIn(language)).Select(key => $"{language}:{key}"))
            .ToList();

        Assert.Empty(missing);
        var api = new ScriptApiProvider([new SheetScriptApi()], new TextCatalog(UiLanguage.Italian));
        Assert.Equal("Leggi proprietà del foglio", api.Catalog.Roots.Single(root => root.Name == "sheet").Title);
    }

    [Fact]
    public void LaDescrizioneDellApiSegueIlCambioDiLingua()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var api = new ScriptApiProvider([new ShellScriptApi()], texts);
        var documentation = new ScriptDocumentation(api);

        var italian = documentation.Topics(PulseOffice.Foundation.Modules.ModuleKind.Sheets)[0].Summary;
        texts.Use(UiLanguage.German);
        var german = documentation.Topics(PulseOffice.Foundation.Modules.ModuleKind.Sheets)[0].Summary;

        Assert.Equal(new TextCatalog(UiLanguage.Italian)["api.application.summary"], italian);
        Assert.Equal(new TextCatalog(UiLanguage.German)["api.application.summary"], german);
        Assert.Equal(german, api.Catalog.Roots[0].Documentation);
    }

    [Fact]
    public void Diagnostic_members_come_after_every_documented_member()
    {
        var catalog = new ScriptApiCatalog();
        ApiSymbol Root(string name) => new()
        {
            Name = name,
            Kind = ApiSymbolKind.Class,
            QualifiedName = name,
            Module = PulseOffice.Foundation.Modules.ModuleKind.Sheets,
            Members =
            [
                new ApiSymbol { Kind = ApiSymbolKind.Method, Name = "Info", QualifiedName = name + ".Info", IsDiagnostic = true },
                new ApiSymbol { Kind = ApiSymbolKind.Property, Name = "Value", QualifiedName = name + ".Value" },
            ],
        };
        catalog.Register(Root("first"));
        catalog.Register(Root("second"));

        var titles = new ScriptDocumentation(new FixedApi(catalog)).Topics(PulseOffice.Foundation.Modules.ModuleKind.Sheets).Select(topic => topic.Title);

        Assert.Equal(["first", "first.Value", "second", "second.Value", "first.Info", "second.Info"], titles);
    }

    private sealed class FixedApi(ScriptApiCatalog catalog) : IScriptApiProvider
    {
        public ScriptApiCatalog Catalog => catalog;
    }

    [Theory]
    [InlineData("it")]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void IlTestoDiAppendParagraphNonEDescrittoComeTestoCercato(UiLanguage language)
    {
        var texts = new TextCatalog(language);
        var api = new ScriptApiProvider([new PulseOffice.Documents.UI.Scripting.FolioScriptApi()], texts);
        var doc = api.Catalog.Roots.Single(root => root.Name == "doc");
        string Text(string member) => doc.Members.Single(m => m.Name == member).Parameters.Single(p => p.Name == "text").Documentation!;

        var searched = Text("Find");
        Assert.NotEqual(searched, Text("AppendParagraph"));
        Assert.NotEqual(searched, Text("SetParagraph"));
        Assert.NotEqual(searched, Text("InsertText"));
        Assert.NotEqual(searched, Text("SetCell"));
        Assert.Equal(texts["api.param.paragraphText"], Text("AppendParagraph"));
        Assert.Equal(texts["api.param.replacement"], doc.Members.Single(m => m.Name == "Replace").Parameters.Single(p => p.Name == "replacement").Documentation);
    }

    private static ScriptApiCatalog Catalog(UiLanguage language) =>
        new ScriptApiProvider(
            [new ShellScriptApi(), new SheetScriptApi(), new DeckScriptApi(), new PulseOffice.Documents.UI.Scripting.FolioScriptApi()],
            new TextCatalog(language)).Catalog;

    [Fact]
    public void Every_diagnostic_member_is_read_only()
    {
        var writing = Roots().SelectMany(root => root.Members.Where(member => member.Diagnostic && !member.Reads)
            .Select(member => $"{root.Name}.{member.Member}")).ToList();

        Assert.Empty(writing);
        Assert.Contains(Roots(), root => root.Members.Any(member => member.Diagnostic));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void Every_member_is_documented_with_parameters_and_an_example(UiLanguage language)
    {
        var problems = Catalog(language).Roots.SelectMany(root => root.Members.SelectMany(member =>
        {
            var name = $"{root.Module}:{root.Name}.{member.Name}";
            var missing = new List<string>();
            if (string.IsNullOrWhiteSpace(member.Documentation) || member.Documentation.StartsWith("api.", StringComparison.Ordinal)) missing.Add($"{name} description");
            if (string.IsNullOrWhiteSpace(member.Example)) missing.Add($"{name} example");
            if (string.IsNullOrWhiteSpace(member.TypeName)) missing.Add($"{name} return type");
            missing.AddRange(member.Parameters.Where(parameter => string.IsNullOrWhiteSpace(parameter.Documentation) || parameter.Documentation.StartsWith("api.", StringComparison.Ordinal))
                .Select(parameter => $"{name}({parameter.Name})"));
            return missing;
        })).ToList();

        Assert.Empty(problems);
        var texts = new TextCatalog(language);
        Assert.False(string.IsNullOrWhiteSpace(texts["macro.diagnostic"]));
        Assert.False(string.IsNullOrWhiteSpace(texts["macro.diagnostic.note"]));
        Assert.False(string.IsNullOrWhiteSpace(texts["macro.example"]));
    }

    [Fact]
    public void Every_member_completes_in_javascript_and_python_with_diagnostics_last()
    {
        var catalog = Catalog(UiLanguage.English);
        var javascript = new PulseOffice.Scripting.JavaScript.JavaScriptEngine();
        var python = new PulseOffice.Scripting.PythonLanguage();
        var problems = new List<string>();
        foreach (var root in catalog.Roots.Where(root => !root.IsAlias))
        {
            var module = root.Module == PulseOffice.Foundation.Modules.ModuleKind.Shell ? PulseOffice.Foundation.Modules.ModuleKind.Sheets : root.Module;
            var source = root.Name + ".";
            var position = new PulseOffice.Scripting.ScriptPosition(1, source.Length + 1);
            foreach (var (language, items) in new[]
            {
                ("javascript", javascript.Complete(source, position, catalog, module)),
                ("python", python.Complete(source, position, catalog, module)),
            })
            {
                var labels = items.Select(item => item.Label).ToList();
                problems.AddRange(root.Members.Where(member => !labels.Contains(member.Name)).Select(member => $"{language}:{root.Name}.{member.Name}"));
                var firstDiagnostic = items.ToList().FindIndex(item => item.IsDiagnostic);
                if (firstDiagnostic >= 0 && items.Skip(firstDiagnostic).Any(item => !item.IsDiagnostic)) problems.Add($"{language}:{root.Name} order");
                if (items.Any(item => string.IsNullOrEmpty(item.Documentation))) problems.Add($"{language}:{root.Name} documentation");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void The_macro_api_reference_matches_the_catalog()
    {
        var expected = new MacroApiReference().Markdown(Catalog(UiLanguage.English));
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        var path = Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx"), "docs", "macro-api.md");
        if (Environment.GetEnvironmentVariable("PULSEOFFICE_WRITE_MACRO_API") == "1") File.WriteAllText(path, expected);

        Assert.Equal(expected, File.Exists(path) ? File.ReadAllText(path) : string.Empty);
    }

    [Fact]
    public void Round402_property_signatures_name_their_type_once()
    {
        var doubled = Catalog(UiLanguage.English).Roots.SelectMany(root => root.Members)
            .Where(member => member.Kind == PulseOffice.Scripting.ApiSymbolKind.Property && member.Signature != $"{member.Name}: {member.TypeName}")
            .Select(member => member.Signature).ToList();

        Assert.Empty(doubled);
    }
}
