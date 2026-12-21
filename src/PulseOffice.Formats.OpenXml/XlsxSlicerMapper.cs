using System.Globalization;
using System.Text;
using System.Xml.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Document.Slicers;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Pivot.Slicers;
using Workbook = PulseOffice.Sheets.Workbook;
using Worksheet = PulseOffice.Sheets.Worksheet;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxSlicerMapper
{
    private readonly XNamespace _x14 = "http://schemas.microsoft.com/office/spreadsheetml/2009/9/main";
    private readonly XNamespace _x15 = "http://schemas.microsoft.com/office/spreadsheetml/2010/11/main";
    private readonly XNamespace _main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private readonly XNamespace _r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PivotListExtension = "{A8765BA9-456A-4dab-B4F3-ACF838C121DE}";
    private const string TableListExtension = "{3A4CF648-6AED-40f4-86FF-DC5316D8AED3}";
    private const string TimelineListExtension = "{7E03D99C-DC04-49d9-9315-930204A7B6E9}";
    private const string PivotCachesExtension = "{BBE1A952-AA13-448e-AADC-164F8A28A991}";
    private const string TableCachesExtension = "{46BE6895-7355-4a93-B00E-2C351335B9C9}";
    private const string TimelineCachesExtension = "{D0CA8CA8-9F24-4464-BF8E-62219DCF47F9}";
    private const string TableCacheExtension = "{2F2917AC-EB37-4324-AD4E-5DD8C200BD13}";
    private const string HideEmptyExtension = "{470722E0-AACD-4C17-9CDC-17EF765DBC7E}";

    private readonly XlsxSlicerDrawing _drawing = new();
    private readonly SlicerFields _fields = new();
    private readonly SlicerSettling _settling = new();

    public void Write(WorkbookPart workbookPart, Workbook workbook, IReadOnlyDictionary<Worksheet, WorksheetPart> parts, XlsxWrittenPivots pivots)
    {
        ArgumentNullException.ThrowIfNull(workbookPart);
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(pivots);

        var slicers = new XlsxSlicerNames(workbook).Slicers;
        if (slicers.Count == 0) return;

        var sheetIds = workbookPart.Workbook!.Sheets!.Elements<Sheet>().ToDictionary(sheet => sheet.Name!.Value!, sheet => sheet.SheetId!.Value, StringComparer.OrdinalIgnoreCase);
        var tables = new XlsxTablePlanner().Plan(workbook);
        var fields = new XlsxPivotSlicedFields(workbook);
        var caches = new Dictionary<(Type, SlicerTarget), string>();
        var names = new List<string>();
        var references = new Dictionary<string, List<string>>();

        foreach (var slicer in slicers)
        {
            var key = (slicer.Content.GetType(), slicer.Content.Target);
            if (caches.ContainsKey(key)) continue;
            var cacheName = CacheName(slicer.Content is TimelineObject ? "NativeTimeline_" : "Slicer_", slicer.Content.Target.FieldName, names);
            caches[key] = cacheName;
            names.Add(cacheName);
            var (part, definition, extension) = slicer.Content switch
            {
                TimelineObject timeline => ((OpenXmlPart)workbookPart.AddNewPart<TimeLineCachePart>(), TimelineCache(timeline, cacheName, workbook, sheetIds, pivots, fields), TimelineCachesExtension),
                SlicerObject { Target.TableName: { } table } tabled => (workbookPart.AddNewPart<SlicerCachePart>(), TableCache(tabled, cacheName, tables, table), TableCachesExtension),
                SlicerObject pivoted => (workbookPart.AddNewPart<SlicerCachePart>(), PivotCache(pivoted, cacheName, workbook, sheetIds, pivots, fields), PivotCachesExtension),
                _ => throw new InvalidOperationException(slicer.Content.GetType().Name),
            };
            Save(part, definition);
            if (!references.TryGetValue(extension, out var known)) references[extension] = known = [];
            known.Add(workbookPart.GetIdOfPart(part));
        }

        foreach (var sheet in slicers.GroupBy(slicer => slicer.Sheet))
            WriteSheet(parts[sheet.Key], [.. sheet], content => caches[(content.GetType(), content.Target)]);
        Reference(workbookPart, references);
        Name(workbookPart.Workbook!, names);
    }

    private void WriteSheet(WorksheetPart part, IReadOnlyList<XlsxNamedSlicer> slicers, Func<DataFilterObject, string> cacheOf)
    {
        var worksheet = part.Worksheet!;
        var list = worksheet.GetFirstChild<WorksheetExtensionList>() ?? worksheet.AppendChild(new WorksheetExtensionList());
        var pivoted = slicers.Where(slicer => slicer.Content is SlicerObject { Target.TableName: null }).ToList();
        var tabled = slicers.Where(slicer => slicer.Content is SlicerObject { Target.TableName: not null }).ToList();
        var timelines = slicers.Where(slicer => slicer.Content is TimelineObject).ToList();
        foreach (var (group, uri) in new[] { (pivoted, PivotListExtension), (tabled, TableListExtension) })
        {
            if (group.Count == 0) continue;
            var slicersPart = part.AddNewPart<SlicersPart>();
            Save(slicersPart, new XElement(_x14 + "slicers", new XAttribute("xmlns", _x14), group.Select(slicer => Slicer(slicer, cacheOf(slicer.Content)))));
            list.AppendChild(new WorksheetExtension
            {
                Uri = uri,
                InnerXml = Text(new XElement(_x14 + "slicerList", new XAttribute(XNamespace.Xmlns + "x14", _x14), new XAttribute(XNamespace.Xmlns + "r", _r),
                    new XElement(_x14 + "slicer", new XAttribute(_r + "id", part.GetIdOfPart(slicersPart))))),
            });
        }

        if (timelines.Count == 0) return;
        var timelinePart = part.AddNewPart<TimeLinePart>();
        Save(timelinePart, new XElement(_x15 + "timelines", new XAttribute("xmlns", _x15), timelines.Select(slicer => Timeline(slicer, cacheOf(slicer.Content)))));
        list.AppendChild(new WorksheetExtension
        {
            Uri = TimelineListExtension,
            InnerXml = Text(new XElement(_x15 + "timelineRefs", new XAttribute(XNamespace.Xmlns + "x15", _x15), new XAttribute(XNamespace.Xmlns + "r", _r),
                new XElement(_x15 + "timelineRef", new XAttribute(_r + "id", part.GetIdOfPart(timelinePart))))),
        });
    }

    private void Reference(WorkbookPart workbookPart, Dictionary<string, List<string>> references)
    {
        var book = workbookPart.Workbook!;
        var list = book.GetFirstChild<WorkbookExtensionList>() ?? book.AppendChild(new WorkbookExtensionList());
        foreach (var (uri, ids) in references)
        {
            var (container, reference) = uri switch
            {
                TimelineCachesExtension => (_x15 + "timelineCacheRefs", _x15 + "timelineCacheRef"),
                TableCachesExtension => (_x15 + "slicerCaches", _x14 + "slicerCache"),
                _ => (_x14 + "slicerCaches", _x14 + "slicerCache"),
            };
            list.AppendChild(new WorkbookExtension
            {
                Uri = uri,
                InnerXml = Text(new XElement(container, new XAttribute(XNamespace.Xmlns + "x14", _x14), new XAttribute(XNamespace.Xmlns + "x15", _x15), new XAttribute(XNamespace.Xmlns + "r", _r),
                    ids.Select(id => new XElement(reference, new XAttribute(_r + "id", id))))),
            });
        }
    }

    private void Name(DocumentFormat.OpenXml.Spreadsheet.Workbook book, IReadOnlyList<string> names)
    {
        var defined = book.GetFirstChild<DefinedNames>() ?? book.InsertAfter(new DefinedNames(), book.GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.Sheets>()!);
        foreach (var name in names) defined.AppendChild(new DefinedName("#N/A") { Name = name });
    }

    private XElement Slicer(XlsxNamedSlicer named, string cache)
    {
        var slicer = (SlicerObject)named.Content;
        var element = new XElement(_x14 + "slicer",
            new XAttribute("name", named.Name),
            new XAttribute("cache", cache),
            new XAttribute("caption", slicer.Caption),
            slicer.FirstLine > 0 ? new XAttribute("startItem", slicer.FirstLine * slicer.Columns) : null,
            slicer.Columns != 1 ? new XAttribute("columnCount", slicer.Columns) : null,
            slicer.ShowCaption ? null : new XAttribute("showCaption", 0),
            new XAttribute("style", slicer.StyleName),
            new XAttribute("rowHeight", Emu.FromTwips(slicer.ButtonHeight).Value));
        return Restored(element, slicer, "object");
    }

    private XElement Timeline(XlsxNamedSlicer named, string cache)
    {
        var timeline = (TimelineObject)named.Content;
        var level = (int)timeline.Level;
        var element = new XElement(_x15 + "timeline",
            new XAttribute("name", named.Name),
            new XAttribute("cache", cache),
            new XAttribute("caption", timeline.Caption),
            timeline.ShowCaption ? null : new XAttribute("showHeader", 0),
            timeline.ShowSelection ? null : new XAttribute("showSelectionLabel", 0),
            timeline.ShowLevels ? null : new XAttribute("showTimeLevel", 0),
            timeline.ShowScrollbar ? null : new XAttribute("showHorizontalScrollbar", 0),
            new XAttribute("level", level),
            new XAttribute("selectionLevel", level),
            timeline.Scroll is { } scroll ? new XAttribute("scrollPosition", Moment(scroll)) : null,
            new XAttribute("style", timeline.StyleName));
        return Restored(element, timeline, "object");
    }

    private XElement PivotCache(SlicerObject slicer, string name, Workbook workbook, Dictionary<string, uint> sheetIds, XlsxWrittenPivots pivots, XlsxPivotSlicedFields fields)
    {
        var connected = Connected(slicer.Target, workbook, pivots, fields);
        var (first, written, field) = connected[0];
        var cacheField = written.CacheFieldOf(field)!.Value;
        var states = (_settling.ItemsOf(workbook).Of(workbook, slicer, _settling.Labels) ?? []).ToDictionary(item => item.Key, StringComparer.Ordinal);
        var items = cacheField.Keys.Select((key, at) => key is not null && states.TryGetValue(key, out var item)
            ? new XElement(_x14 + "i", new XAttribute("x", at), item.Selected ? new XAttribute("s", 1) : null, item.HasData ? null : new XAttribute("nd", 1))
            : new XElement(_x14 + "i", new XAttribute("x", at), slicer.IsFiltering ? null : new XAttribute("s", 1), new XAttribute("nd", 1))).ToList();
        var element = new XElement(_x14 + "slicerCacheDefinition",
            new XAttribute("xmlns", _x14),
            new XAttribute("name", name),
            new XAttribute("sourceName", cacheField.Name),
            PivotTables(_x14, connected.Where(entry => entry.Written.CacheId == written.CacheId).Select(entry => entry.Pivot), sheetIds),
            new XElement(_x14 + "data", new XElement(_x14 + "tabular",
                new XAttribute("pivotCacheId", written.CacheId),
                Order(slicer),
                new XElement(_x14 + "items", new XAttribute("count", items.Count), items))));
        var extensions = new XElement(_x14 + "extLst", HideEmpty(slicer), Apart([.. connected.Where(entry => entry.Written.CacheId != written.CacheId).Select(entry => entry.Pivot.Name)]));
        if (extensions.HasElements) element.Add(extensions);
        return Restored(element, slicer, "cache");
    }

    private XElement? Apart(IReadOnlyList<string> names) =>
        names.Count == 0 ? null : Extension(ApartExtension, new XElement(_pulse + "connections", new XAttribute(XNamespace.Xmlns + "pulsepivot", _pulse),
            names.Select(name => new XElement(_pulse + "pivot", new XAttribute("name", name)))));

    private const string ApartExtension = "{0E2C7B4D-6B1F-4B57-8F6A-5C6D2A9E3B14}";

    private readonly XNamespace _pulse = "urn:pulseoffice:pivot";

    private XElement TableCache(SlicerObject slicer, string name, XlsxTablePlan plan, string tableName)
    {
        var table = Enumerable.Range(0, int.MaxValue).Select(plan.For).SelectMany(planned => planned).First(planned => string.Equals(planned.Range.Name, tableName, StringComparison.OrdinalIgnoreCase));
        var column = table.Columns.ToList().IndexOf(slicer.Target.FieldName) + 1;
        var element = new XElement(_x14 + "slicerCacheDefinition",
            new XAttribute("xmlns", _x14),
            new XAttribute("name", name),
            new XAttribute("sourceName", slicer.Target.FieldName),
            new XElement(_x14 + "extLst",
                Extension(TableCacheExtension, new XElement(_x15 + "tableSlicerCache", new XAttribute(XNamespace.Xmlns + "x15", _x15),
                    new XAttribute("tableId", table.Id), new XAttribute("column", Math.Max(column, 1)), Order(slicer))),
                HideEmpty(slicer)));
        return Restored(element, slicer, "cache");
    }

    private XElement TimelineCache(TimelineObject timeline, string name, Workbook workbook, Dictionary<string, uint> sheetIds, XlsxWrittenPivots pivots, XlsxPivotSlicedFields fields)
    {
        var connected = Connected(timeline.Target, workbook, pivots, fields);
        var (first, written, _) = connected[0];
        var filtering = timeline is { SelectedFirst: not null, SelectedLast: not null };
        var element = new XElement(_x15 + "timelineCacheDefinition",
            new XAttribute("xmlns", _x15),
            new XAttribute("name", name),
            new XAttribute("sourceName", timeline.Target.FieldName),
            PivotTables(_x15, connected.Where(entry => entry.Written.CacheId == written.CacheId).Select(entry => entry.Pivot), sheetIds),
            new XElement(_x15 + "state",
                new XAttribute("minimalRefreshVersion", 6),
                new XAttribute("lastRefreshVersion", 6),
                new XAttribute("pivotCacheId", written.CacheId),
                new XAttribute("filterType", filtering ? "dateBetween" : "unknown"),
                filtering ? new XElement(_x15 + "selection", new XAttribute("startDate", Moment(timeline.SelectedFirst!.Value)), new XAttribute("endDate", Moment(timeline.SelectedLast!.Value))) : null,
                new XElement(_x15 + "bounds",
                    new XAttribute("startDate", Moment(new DateOnly(timeline.First.Year, 1, 1))),
                    new XAttribute("endDate", Moment(new DateOnly(Math.Min(timeline.Last.Year + 1, 9999), 1, 1))))));
        var extensions = new XElement(_x15 + "extLst", Apart([.. connected.Where(entry => entry.Written.CacheId != written.CacheId).Select(entry => entry.Pivot.Name)]));
        if (extensions.HasElements) element.Add(extensions);
        return Restored(element, timeline, "cache");
    }

    private List<(PivotDefinition Pivot, XlsxWrittenPivot Written, PulseOffice.Sheets.Pivot.PivotField Field)> Connected(SlicerTarget target, Workbook workbook, XlsxWrittenPivots pivots, XlsxPivotSlicedFields fields)
    {
        var connected = new List<(PivotDefinition, XlsxWrittenPivot, PulseOffice.Sheets.Pivot.PivotField)>();
        foreach (var pivot in workbook.Pivots.Where(pivot => target.PivotIds.Contains(pivot.Id)))
            if (pivots.Of(pivot.Id) is { } written && fields.Resolve(pivot, target) is { } field) connected.Add((pivot, written, field));
        return connected;
    }

    private XElement PivotTables(XNamespace space, IEnumerable<PivotDefinition> pivots, Dictionary<string, uint> sheetIds) =>
        new(space + "pivotTables", pivots.Select(pivot => new XElement(space + "pivotTable",
            new XAttribute("tabId", sheetIds[pivot.DestinationSheet]), new XAttribute("name", pivot.Name))));

    private object?[] Order(SlicerObject slicer) =>
    [
        slicer.SortDescending ? new XAttribute("sortOrder", "descending") : null,
        !slicer.DimItemsWithoutData ? new XAttribute("crossFilter", "none") : !slicer.ItemsWithoutDataLast ? new XAttribute("crossFilter", "showItemsWithNoData") : null,
    ];

    private XElement? HideEmpty(SlicerObject slicer) => slicer.HideItemsWithoutData
        ? Extension(HideEmptyExtension, new XElement(_x15 + "slicerCacheHideItemsWithNoData", new XAttribute(XNamespace.Xmlns + "x15", _x15)))
        : null;

    private XElement Extension(string uri, XElement content) =>
        new(_main + "ext", new XAttribute(XNamespace.Xmlns + "x", _main), new XAttribute("uri", uri), content);

    private string CacheName(string prefix, string field, IReadOnlyList<string> taken)
    {
        var name = new StringBuilder(prefix);
        foreach (var letter in field) name.Append(char.IsLetterOrDigit(letter) || letter is '_' or '.' ? letter : '_');
        var candidate = name.ToString();
        for (var number = 1; taken.Contains(candidate, StringComparer.OrdinalIgnoreCase); number++) candidate = name.ToString() + number.ToString(CultureInfo.InvariantCulture);
        return candidate;
    }

    private string Moment(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00";

    private XElement Restored(XElement element, DataFilterObject content, string kind)
    {
        if (content.ForeignSettings is not { Length: > 0 } text) return element;
        if (XElement.Parse(text).Element(kind) is not { } kept) return element;
        foreach (var attribute in kept.Attributes().Where(attribute => element.Attribute(attribute.Name) is null)) element.Add(new XAttribute(attribute));
        var extensions = kept.Elements().ToList();
        if (extensions.Count == 0) return element;
        var list = element.Elements().FirstOrDefault(child => child.Name.LocalName == "extLst");
        if (list is null) element.Add(list = new XElement(element.Name.Namespace + "extLst"));
        list.Add(extensions);
        return element;
    }

    private void Save(OpenXmlPart part, XElement root)
    {
        using var stream = new MemoryStream();
        new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root).Save(stream, SaveOptions.DisableFormatting);
        stream.Position = 0;
        part.FeedData(stream);
    }

    private string Text(XElement element) => element.ToString(SaveOptions.DisableFormatting);

    public int Read(WorkbookPart workbookPart, Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbookPart);
        ArgumentNullException.ThrowIfNull(workbook);
        var caches = workbookPart.GetPartsOfType<SlicerCachePart>().Cast<OpenXmlPart>().Concat(workbookPart.GetPartsOfType<TimeLineCachePart>())
            .Select(Load).OfType<XElement>()
            .Where(cache => cache.Attribute("name") is not null)
            .GroupBy(cache => cache.Attribute("name")!.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        if (caches.Count == 0) return 0;

        foreach (var name in workbook.DefinedNames.Where(name => caches.ContainsKey(name.Name)).ToList()) workbook.RemoveName(name.Name, name.Scope);

        var unread = 0;
        var follower = new SlicerFollower(_settling.ItemsOf(workbook));
        foreach (var sheet in workbookPart.Workbook?.Sheets?.Elements<Sheet>() ?? [])
        {
            if (sheet.Id?.Value is not { } id || !workbookPart.TryGetPartById(id, out var found) || found is not WorksheetPart part
                || workbook.FindSheet(sheet.Name?.Value ?? string.Empty) is not { } target) continue;
            var described = part.GetPartsOfType<SlicersPart>().Cast<OpenXmlPart>().Concat(part.GetPartsOfType<TimeLinePart>())
                .Select(Load).OfType<XElement>().SelectMany(root => root.Elements())
                .Where(element => element.Attribute("name") is not null)
                .GroupBy(element => (element.Name.LocalName == "timeline", element.Attribute("name")!.Value))
                .ToDictionary(group => group.Key, group => group.First());
            foreach (var drawn in _drawing.Read(part.DrawingsPart, target.Layout))
            {
                if (!described.TryGetValue((drawn.IsTimeline, drawn.Name), out var element)
                    || !caches.TryGetValue(element.Attribute("cache")?.Value ?? string.Empty, out var cache)
                    || TargetOf(cache, workbookPart, workbook) is not { } filterTarget)
                {
                    unread++;
                    continue;
                }

                DataFilterObject content = drawn.IsTimeline ? TimelineOf(element, cache, filterTarget) : SlicerOf(element, cache, filterTarget);
                content = content with { Title = drawn.Seed.Content.Title, Description = drawn.Seed.Content.Description, ForeignSettings = Foreign(element, cache) };
                target.Objects.Add(drawn.Seed with { Content = follower.Refreshed(workbook, content, _settling.Labels) });
            }
        }
        return unread;
    }

    private SlicerTarget? TargetOf(XElement cache, WorkbookPart workbookPart, Workbook workbook)
    {
        var source = cache.Attribute("sourceName")?.Value ?? string.Empty;
        if (cache.Descendants(_x15 + "tableSlicerCache").FirstOrDefault() is { } tabled)
        {
            var table = workbookPart.WorksheetParts.SelectMany(part => part.TableDefinitionParts).Select(part => part.Table)
                .FirstOrDefault(table => table?.Id?.Value.ToString(CultureInfo.InvariantCulture) == tabled.Attribute("tableId")?.Value);
            var name = table?.DisplayName?.Value ?? table?.Name?.Value;
            var column = table?.TableColumns?.Elements<TableColumn>().FirstOrDefault(column => column.Id?.Value.ToString(CultureInfo.InvariantCulture) == tabled.Attribute("column")?.Value)?.Name?.Value;
            return name is not null && workbook.DatabaseRanges.Find(name) is not null ? new SlicerTarget { FieldName = column ?? source, TableName = name } : null;
        }

        var names = workbookPart.Workbook!.Sheets!.Elements<Sheet>().ToDictionary(sheet => sheet.SheetId?.Value.ToString(CultureInfo.InvariantCulture) ?? string.Empty, sheet => sheet.Name?.Value);
        var connected = cache.Elements().Where(element => element.Name.LocalName == "pivotTables").Elements()
            .Select(entry => workbook.Pivots.FirstOrDefault(pivot => pivot.Name == entry.Attribute("name")?.Value
                && string.Equals(pivot.DestinationSheet, names.GetValueOrDefault(entry.Attribute("tabId")?.Value ?? string.Empty), StringComparison.OrdinalIgnoreCase)))
            .Concat(cache.Descendants(_pulse + "pivot").Select(entry => workbook.Pivots.FirstOrDefault(pivot => pivot.Name == entry.Attribute("name")?.Value)))
            .OfType<PivotDefinition>().Distinct().ToList();
        if (connected.Count == 0) return null;

        var candidates = connected.SelectMany(pivot => pivot.Fields).Where(field => !field.IsCalculated && field.Area != PulseOffice.Sheets.Pivot.PivotArea.Value).ToList();
        var chosen = candidates.FirstOrDefault(field => field.SourceName == source && Placeable(connected[0], field, source))
            ?? candidates.FirstOrDefault(field => field.IsGrouped && field.DisplayName == source);
        var target = new SlicerTarget { FieldName = chosen?.SourceName ?? source, Level = chosen is null ? string.Empty : _fields.LevelOf(chosen), PivotIds = [.. connected.Select(pivot => pivot.Id)] };
        return connected.Exists(pivot => new PivotSources().Open(workbook, pivot)?.Headers.Contains(target.FieldName) == true) ? target : null;
    }

    private bool Placeable(PivotDefinition pivot, PulseOffice.Sheets.Pivot.PivotField field, string source) =>
        field.DisplayName is null || field.DisplayName == source || !pivot.Fields.Any(known => known.SourceName == source && known.DisplayName is null && !ReferenceEquals(known, field));

    private SlicerObject SlicerOf(XElement element, XElement cache, SlicerTarget target)
    {
        var order = cache.Descendants().FirstOrDefault(child => child.Name.LocalName is "tabular" or "tableSlicerCache");
        var crossFilter = order?.Attribute("crossFilter")?.Value;
        var columns = Math.Clamp(Number(element, "columnCount") ?? 1, 1, 20000);
        return new SlicerObject
        {
            Id = element.Attribute("name")!.Value,
            Name = element.Attribute("name")!.Value,
            NaturalSize = SlicerObject.StandardSize,
            Target = target,
            Caption = element.Attribute("caption")?.Value ?? string.Empty,
            ShowCaption = Flag(element, "showCaption", true),
            StyleName = element.Attribute("style")?.Value is { Length: > 0 } style ? style : SlicerObject.DefaultStyle,
            Columns = columns,
            FirstLine = (Number(element, "startItem") ?? 0) / columns,
            ButtonHeight = Number(element, "rowHeight") is { } height and > 0 ? new Emu(height).ToTwips() : SlicerObject.StandardButtonHeight,
            SortDescending = order?.Attribute("sortOrder")?.Value == "descending",
            DimItemsWithoutData = crossFilter != "none",
            ItemsWithoutDataLast = crossFilter is null or "showItemsWithDataAtTop",
            HideItemsWithoutData = cache.Descendants(_x15 + "slicerCacheHideItemsWithNoData").Any(),
        };
    }

    private TimelineObject TimelineOf(XElement element, XElement cache, SlicerTarget target) => new()
    {
        Id = element.Attribute("name")!.Value,
        Name = element.Attribute("name")!.Value,
        NaturalSize = TimelineObject.StandardSize,
        Target = target with { Level = string.Empty },
        Caption = element.Attribute("caption")?.Value ?? string.Empty,
        ShowCaption = Flag(element, "showHeader", true),
        ShowSelection = Flag(element, "showSelectionLabel", true),
        ShowLevels = Flag(element, "showTimeLevel", true),
        ShowScrollbar = Flag(element, "showHorizontalScrollbar", true),
        Level = Number(element, "level") is { } level and >= 0 and <= 3 ? (TimelineLevel)level : TimelineLevel.Months,
        Scroll = DateTime.TryParse(element.Attribute("scrollPosition")?.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var scroll) ? DateOnly.FromDateTime(scroll) : null,
        StyleName = element.Attribute("style")?.Value is { Length: > 0 } style ? style : TimelineObject.DefaultStyle,
    };

    private readonly HashSet<string> _knownAttributes =
    [
        "name", "cache", "caption", "startItem", "columnCount", "showCaption", "style", "rowHeight", "showHeader", "showSelectionLabel",
        "showTimeLevel", "showHorizontalScrollbar", "level", "selectionLevel", "scrollPosition", "sourceName", "Ignorable",
    ];

    private readonly HashSet<string> _knownExtensions = new(StringComparer.OrdinalIgnoreCase) { TableCacheExtension, HideEmptyExtension, ApartExtension };

    private string? Foreign(XElement element, XElement cache)
    {
        var kept = new XElement("foreign", Unknown("object", element), Unknown("cache", cache));
        return kept.Elements().Any(part => part.HasAttributes || part.HasElements) ? Text(kept) : null;
    }

    private XElement Unknown(string kind, XElement element) => new(kind,
        element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration
            && (!_knownAttributes.Contains(attribute.Name.LocalName) || attribute.Name.LocalName == "level" && element.Name.LocalName == "slicer")),
        element.Elements().Where(child => child.Name.LocalName == "extLst").Elements().Where(extension => !_knownExtensions.Contains(extension.Attribute("uri")?.Value ?? string.Empty)));

    private int? Number(XElement element, string name) =>
        int.TryParse(element.Attribute(name)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    private bool Flag(XElement element, string name, bool standard) => element.Attribute(name)?.Value switch
    {
        "1" or "true" => true,
        "0" or "false" => false,
        _ => standard,
    };

    private XElement? Load(OpenXmlPart part)
    {
        using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
        try
        {
            return XDocument.Load(stream).Root;
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }
}
