using System.Text.RegularExpressions;
using PulseOffice.Documents;
using PulseOffice.Documents.Fields;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed partial class DocxMailMergeCodec
{
    public const string ConnectionVariable = "PulseOffice.MergeConnection";

    public const string SelectionVariable = "PulseOffice.MergeSelection";

    private const string DataSourceName = "DSN=";

    private const string FileSourceName = "Data Source=";

    public W.MailMerge? Write(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.MergeSource is not { } source) return null;
        var merge = new W.MailMerge(
            new W.MainDocumentType { Val = new W.MailMergeDocumentValues(DocumentType(source.Kind)) },
            new W.LinkToQuery());
        if (source.IsFile)
        {
            merge.Append(
                new W.DataType { Val = new W.MailMergeDataValues(Spreadsheet(source.Database) ? "spreadsheet" : "textFile") },
                new W.ConnectString { Val = string.Empty },
                new W.Query { Val = "SELECT * FROM " + source.Database });
            return merge;
        }
        merge.Append(new W.DataType { Val = new W.MailMergeDataValues("odbc") });
        if (source.Database.Length > 0) merge.Append(new W.ConnectString { Val = DataSourceName + source.Database });
        merge.Append(new W.Query { Val = source.Type == MergeCommandType.Table ? "SELECT * FROM `" + source.Command + "`" : source.Command });
        return merge;
    }

    public void Read(W.MailMerge? merge, string? connection, TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (merge is null) return;
        var connect = merge.GetFirstChild<W.ConnectString>()?.Val?.Value ?? string.Empty;
        var query = merge.GetFirstChild<W.Query>()?.Val?.Value ?? string.Empty;
        if (connect.Length == 0 && query.Length == 0) return;
        var kind = Kind(merge.GetFirstChild<W.MainDocumentType>()?.Val?.InnerText);
        var table = WholeTable().Match(query);
        if (merge.GetFirstChild<W.DataType>()?.Val?.InnerText is "textFile" or "spreadsheet" && connection is not { Length: > 0 })
        {
            var path = table.Success ? table.Groups["table"].Value.Trim() : FilePath(connect);
            if (path.Length > 0)
            {
                document.MergeSource = new MailMergeSource(path, string.Empty, MergeCommandType.Table) { Kind = kind };
                return;
            }
        }
        document.MergeSource = new MailMergeSource(Database(connect), table.Success ? table.Groups["table"].Value : query, table.Success ? MergeCommandType.Table : MergeCommandType.Command)
        {
            ConnectionId = connection is { Length: > 0 } ? connection : null,
            Kind = kind,
        };
    }

    private string DocumentType(MergeDocumentKind kind) => kind switch
    {
        MergeDocumentKind.Labels => "mailingLabels",
        MergeDocumentKind.Envelopes => "envelopes",
        _ => "formLetters",
    };

    private MergeDocumentKind Kind(string? type) => type switch
    {
        "mailingLabels" => MergeDocumentKind.Labels,
        "envelopes" => MergeDocumentKind.Envelopes,
        _ => MergeDocumentKind.Letters,
    };

    private bool Spreadsheet(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".xlsx" or ".xlsm" or ".xls" or ".ods";

    private string FilePath(string connect)
    {
        foreach (var part in connect.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (part.StartsWith(FileSourceName, StringComparison.OrdinalIgnoreCase)) return part[FileSourceName.Length..].Trim();
        return string.Empty;
    }

    private string Database(string connect)
    {
        foreach (var part in connect.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (part.StartsWith(DataSourceName, StringComparison.OrdinalIgnoreCase)) return part[DataSourceName.Length..].Trim();
        return connect;
    }

    [GeneratedRegex(@"^\s*SELECT\s+\*\s+FROM\s+[`\[""]?(?<table>[^`\]""]+)[`\]""]?\s*;?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex WholeTable();
}
