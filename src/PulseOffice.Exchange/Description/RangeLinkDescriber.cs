using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using PulseOffice.Document.Embedding;

namespace PulseOffice.Exchange.Description;

public interface IRangeLinkDescriber
{
    string Json(IReadOnlyList<LinkedRange> links);

    LinkedRange Refreshing(IReadOnlyList<LinkedRange> links, double number, string refresh);
}

public sealed class RangeLinkDescriber : IRangeLinkDescriber
{
    private readonly JsonSerializerOptions _options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string Json(IReadOnlyList<LinkedRange> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        return JsonSerializer.Serialize(links.Select((entry, index) => new
        {
            number = index + 1,
            source = entry.Link.Source,
            sheet = entry.Link.Sheet,
            range = entry.Link.Range,
            form = entry.Form == RangeLinkForm.Picture ? "picture" : "table",
            refresh = entry.Link.Refresh.Token,
        }), _options);
    }

    public LinkedRange Refreshing(IReadOnlyList<LinkedRange> links, double number, string refresh)
    {
        ArgumentNullException.ThrowIfNull(links);
        if (!(number >= 1 && number <= links.Count) || number != Math.Floor(number))
            throw new ArgumentOutOfRangeException(nameof(number), string.Create(CultureInfo.InvariantCulture, $"There is no range link {number}: the document has {links.Count}."));
        var token = (refresh ?? string.Empty).Trim().ToLowerInvariant();
        var chosen = RangeLinkRefresh.Parse(token);
        if (chosen.Token != token) throw new ArgumentException($"The refresh is \"manual\", \"open\" or a number of minutes from {RangeLinkRefresh.ShortestMinutes} to {RangeLinkRefresh.LongestMinutes}.", nameof(refresh));
        var link = links[(int)number - 1];
        return link with { Link = link.Link with { Refresh = chosen } };
    }
}
