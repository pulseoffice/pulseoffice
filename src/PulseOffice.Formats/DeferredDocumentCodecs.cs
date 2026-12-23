using PulseOffice.Documents;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Presentations;
using PulseOffice.Sheets;

namespace PulseOffice.Formats;

public abstract class DeferredDocumentReader<TDocument, TFormat, TReader>(TFormat format, Func<TReader> create)
    : IDocumentReader<TDocument, TFormat>
    where TFormat : IDocumentFormat
    where TReader : IDocumentReader<TDocument, TFormat>
{
    private readonly Lazy<TReader> _reader = new(create ?? throw new ArgumentNullException(nameof(create)));

    public TFormat Format { get; } = format;

    public bool IsCreated => _reader.IsValueCreated;

    public bool CanRead(Stream stream) => _reader.Value.CanRead(stream);

    public OperationResult<TDocument> Read(Stream stream) => _reader.Value.Read(stream);
}

public abstract class DeferredDocumentWriter<TDocument, TFormat, TWriter>(TFormat format, Func<TWriter> create)
    : IDocumentWriter<TDocument, TFormat>
    where TFormat : IDocumentFormat
    where TWriter : IDocumentWriter<TDocument, TFormat>
{
    private readonly Lazy<TWriter> _writer = new(create ?? throw new ArgumentNullException(nameof(create)));

    public TFormat Format { get; } = format;

    public bool IsCreated => _writer.IsValueCreated;

    public FidelityReport CheckFidelity(TDocument document) => _writer.Value.CheckFidelity(document);

    public OperationResult<bool> Write(TDocument document, Stream stream) => _writer.Value.Write(document, stream);
}

public sealed class DeferredSpreadsheetReader(SpreadsheetFormat format, Func<ISpreadsheetReader> create)
    : DeferredDocumentReader<Workbook, SpreadsheetFormat, ISpreadsheetReader>(format, create), ISpreadsheetReader;

public sealed class DeferredSpreadsheetWriter(SpreadsheetFormat format, Func<ISpreadsheetWriter> create)
    : DeferredDocumentWriter<Workbook, SpreadsheetFormat, ISpreadsheetWriter>(format, create), ISpreadsheetWriter;

public sealed class DeferredPresentationReader(PresentationFormat format, Func<IPresentationReader> create)
    : DeferredDocumentReader<Presentation, PresentationFormat, IPresentationReader>(format, create), IPresentationReader;

public sealed class DeferredPresentationWriter(PresentationFormat format, Func<IPresentationWriter> create)
    : DeferredDocumentWriter<Presentation, PresentationFormat, IPresentationWriter>(format, create), IPresentationWriter;

public sealed class DeferredTextDocumentReader(TextDocumentFormat format, Func<ITextDocumentReader> create)
    : DeferredDocumentReader<TextDocument, TextDocumentFormat, ITextDocumentReader>(format, create), ITextDocumentReader;

public sealed class DeferredTextDocumentWriter(TextDocumentFormat format, Func<ITextDocumentWriter> create)
    : DeferredDocumentWriter<TextDocument, TextDocumentFormat, ITextDocumentWriter>(format, create), ITextDocumentWriter;
