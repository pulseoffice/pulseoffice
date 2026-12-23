using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Fields;

public interface IMergeFieldText
{
    TextParagraph Paragraph(string line, IReadOnlyCollection<string> columns);
}

public sealed class MergeFieldText(IMergePlaceholder placeholder) : IMergeFieldText
{
    public TextParagraph Paragraph(string line, IReadOnlyCollection<string> columns)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(columns);
        var runs = new List<TextRun>();
        var index = 0;
        while (index < line.Length)
        {
            var open = line.IndexOf('«', index);
            var close = open < 0 ? -1 : line.IndexOf('»', open + 1);
            var name = close < 0 ? null : line[(open + 1)..close].Trim();
            var column = name is null ? null : columns.FirstOrDefault(candidate => string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase));
            if (column is null)
            {
                var end = close < 0 ? line.Length : close + 1;
                runs.Add(new TextRun(line[index..end]));
                index = end;
                continue;
            }
            if (open > index) runs.Add(new TextRun(line[index..open]));
            runs.Add(new TextRun(placeholder.For(column)) { Field = TextFieldKind.Database, FieldArgument = column });
            index = close + 1;
        }
        var merged = runs.Aggregate(new List<TextRun>(), (list, run) =>
        {
            if (list.Count > 0 && run.Field == TextFieldKind.None && list[^1].Field == TextFieldKind.None) list[^1] = list[^1] with { Text = list[^1].Text + run.Text };
            else list.Add(run);
            return list;
        });
        return new TextParagraph(string.Concat(merged.Select(run => run.Text))).WithRuns(merged);
    }
}
