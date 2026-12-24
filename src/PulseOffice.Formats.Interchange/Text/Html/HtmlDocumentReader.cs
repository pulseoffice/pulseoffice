using CellVerticalAlign = PulseOffice.Documents.Blocks.CellVerticalAlign;
using System.Globalization;
using System.Text;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Formats.Interchange.Text.Assembly;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Interchange.Text.Html;

public sealed class HtmlDocumentReader(
    IHtmlTokenizer tokenizer,
    ICssDeclarations css,
    IHtmlCellBorders borders,
    ITextEncodingDetector detector,
    ICodePages codePages,
    IDirectFormatting direct,
    ITextDocumentFactory factory,
    ImageHeader header,
    PulseOffice.Documents.Editing.IListThreads threads) : ITextDocumentReader
{
    private const long MaximumBytes = 64L * 1024 * 1024;
    private const int DeclarationWindow = 4096;

    public ImportedTableCaps TableCaps { get; init; } = ImportedTableCaps.Default;

    public TextDocumentFormat Format => TextInterchangeFormats.Html;

    public bool CanRead(Stream stream)
    {
        var buffer = new byte[1024];
        var read = stream.Read(buffer, 0, buffer.Length);
        var head = detector.Decode(buffer[..read]).Text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        return head.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase)
               || head.StartsWith("<html", StringComparison.OrdinalIgnoreCase)
               || (head.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) && head.Contains("<html", StringComparison.OrdinalIgnoreCase));
    }

    public OperationResult<TextDocument> Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (buffer.Length + read > MaximumBytes)
                    return OperationResult<TextDocument>.Fail(Diagnostic.Error("HTML212", "The HTML file is too large to open."));
                buffer.Write(chunk, 0, read);
            }

            var document = factory.Create();
            var session = new HtmlReadSession(new TextDocumentAssembler(document, direct, TableCaps), css, borders, header);
            foreach (var token in tokenizer.Tokenize(Decode(buffer.ToArray()))) session.Accept(token);
            session.Finish();
            threads.Settle(document);
            return OperationResult<TextDocument>.Ok(document, session.Diagnostics);
        }
        catch (IOException exception)
        {
            return OperationResult<TextDocument>.Fail(Diagnostic.Error("HTML210", $"Reading the HTML file failed: {exception.Message}").With(exception.Message));
        }
    }

    private string Decode(byte[] data)
    {
        var detected = detector.Decode(data);
        if (detected.HadByteOrderMark || detected.Encoding is UnicodeEncoding or UTF32Encoding) return detected.Text;
        var head = Encoding.ASCII.GetString(data, 0, Math.Min(data.Length, DeclarationWindow));
        var at = head.IndexOf("charset", StringComparison.OrdinalIgnoreCase);
        if (at < 0) return detected.Text;
        var index = at + "charset".Length;
        while (index < head.Length && head[index] is ' ' or '\t' or '=' or '"' or '\'') index++;
        var start = index;
        while (index < head.Length && (char.IsAsciiLetterOrDigit(head[index]) || head[index] is '-' or '_' or '.' or ':')) index++;
        var name = head[start..index];
        if (name.Length == 0 || name.StartsWith("utf", StringComparison.OrdinalIgnoreCase) || codePages.Named(name) is not { } declared) return detected.Text;
        return declared.GetString(data);
    }
}

public sealed class XhtmlDocumentReader(HtmlDocumentReader html) : ITextDocumentReader
{
    public TextDocumentFormat Format => TextInterchangeFormats.Xhtml;

    public bool CanRead(Stream stream) => html.CanRead(stream);

    public OperationResult<TextDocument> Read(Stream stream) => html.Read(stream);
}
