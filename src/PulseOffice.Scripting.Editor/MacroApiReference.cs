using System.Text;
using PulseOffice.Foundation.Modules;

namespace PulseOffice.Scripting.Editor;

public interface IMacroApiReference
{
    string Markdown(ScriptApiCatalog catalog);
}

public sealed class MacroApiReference : IMacroApiReference
{
    private static readonly (ModuleKind Module, string Heading)[] Modules =
    [
        (ModuleKind.Shell, "Shared (every module)"),
        (ModuleKind.Sheets, "Ledger"),
        (ModuleKind.Documents, "Folio"),
        (ModuleKind.Presentations, "Deck"),
    ];

    public string Markdown(ScriptApiCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var text = new StringBuilder();
        text.Append("# Macro API reference\n\n");
        text.Append("Generated from `ScriptApiCatalog` by `MacroApiReference`; `ScriptApiCatalogTests` fails when this file and the catalog differ. ");
        text.Append("Rerun the test with `PULSEOFFICE_WRITE_MACRO_API=1` to rewrite it. Every member is available to JavaScript and Python macros ");
        text.Append("with the same name and arguments, and to the MCP agent as a generated tool.\n\n");
        text.Append("Markers: **reads** (no change to the document), **destructive** (asks for confirmation from the agent), ");
        text.Append("**outside history** (not an undo step). Diagnostic members are inspection readers that may return large JSON; they are listed in their own section of each family.\n");

        foreach (var (module, heading) in Modules)
        {
            var roots = catalog.Roots.Where(root => root.Module == module && !root.IsAlias).ToList();
            if (roots.Count == 0) continue;
            text.Append("\n## ").Append(heading).Append('\n');
            foreach (var root in roots)
            {
                text.Append("\n### `").Append(root.Name).Append("` (").Append(root.TypeName).Append(")\n\n");
                text.Append(root.Documentation).Append('\n');
                Members(text, root.Members.Where(member => !member.IsDiagnostic));
                var diagnostics = root.Members.Where(member => member.IsDiagnostic).ToList();
                if (diagnostics.Count == 0) continue;
                text.Append("\n#### Diagnostic\n");
                Members(text, diagnostics);
            }
        }

        return text.ToString();
    }

    private static void Members(StringBuilder text, IEnumerable<ApiSymbol> members)
    {
        foreach (var member in members)
        {
            text.Append("\n- `").Append(member.Signature).Append('`');
            var flags = Flags(member);
            if (flags.Length > 0) text.Append(" (").Append(flags).Append(')');
            text.Append(": ").Append(member.Documentation).Append('\n');
            foreach (var parameter in member.Parameters)
                text.Append("  - `").Append(parameter.Name).Append("`: ").Append(parameter.Documentation).Append('\n');
            text.Append("  - Example: `").Append(member.Example).Append("`\n");
        }
    }

    private static string Flags(ApiSymbol member) => string.Join(", ", new[]
    {
        member.IsReadOnly ? "reads" : null,
        member.IsDestructive ? "destructive" : null,
        member.IsOutsideHistory ? "outside history" : null,
    }.Where(flag => flag is not null));
}
