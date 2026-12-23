using DocumentFormat.OpenXml.CustomProperties;
using DocumentFormat.OpenXml.VariantTypes;
using System.Globalization;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Document.Metadata;

namespace PulseOffice.Formats.OpenXml;

internal abstract class CustomValueCodec
{
    public abstract CustomPropertyKind Kind { get; }

    public abstract bool Write(CustomDocumentProperty property, string value);

    public abstract string? Read(CustomDocumentProperty property);
}

internal sealed class TextValueCodec : CustomValueCodec
{
    public override CustomPropertyKind Kind => CustomPropertyKind.Text;

    public override bool Write(CustomDocumentProperty property, string value)
    {
        property.VTLPWSTR = new VTLPWSTR(value);
        return true;
    }

    public override string? Read(CustomDocumentProperty property) => property.VTLPWSTR?.Text ?? property.VTBString?.Text;
}

internal sealed class NumberValueCodec : CustomValueCodec
{
    public override CustomPropertyKind Kind => CustomPropertyKind.Number;

    public override bool Write(CustomDocumentProperty property, string value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return false;
        if (number == Math.Floor(number) && number is >= int.MinValue and <= int.MaxValue)
            property.VTInt32 = new VTInt32(((int)number).ToString(CultureInfo.InvariantCulture));
        else
            property.VTDouble = new VTDouble(number.ToString("R", CultureInfo.InvariantCulture));
        return true;
    }

    public override string? Read(CustomDocumentProperty property) =>
        property.VTInt32?.Text ?? property.VTDouble?.Text ?? property.VTInt64?.Text ?? property.VTFloat?.Text
        ?? property.VTUnsignedInt32?.Text ?? property.VTDecimal?.Text;
}

internal sealed class BooleanValueCodec : CustomValueCodec
{
    public override CustomPropertyKind Kind => CustomPropertyKind.Boolean;

    public override bool Write(CustomDocumentProperty property, string value)
    {
        if (!bool.TryParse(value, out var flag)) return false;
        property.VTBool = new VTBool(flag ? "true" : "false");
        return true;
    }

    public override string? Read(CustomDocumentProperty property) =>
        property.VTBool?.Text is { } text ? (text is "1" or "true" ? "true" : "false") : null;
}

internal sealed class DateValueCodec : CustomValueCodec
{
    private readonly CustomPropertyValueText _values = new();

    public override CustomPropertyKind Kind => CustomPropertyKind.Date;

    public override bool Write(CustomDocumentProperty property, string value)
    {
        if (!_values.TryIso(value, out var moment)) return false;
        property.VTFileTime = new VTFileTime(moment.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        return true;
    }

    public override string? Read(CustomDocumentProperty property) =>
        property.VTFileTime?.Text is { } text
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
            ? moment.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)
            : property.VTDate?.Text;
}

public sealed class OoxmlCorePropertiesMapper
{
    private readonly IReadOnlyList<CustomValueCodec> _codecs =
        [new NumberValueCodec(), new BooleanValueCodec(), new DateValueCodec(), new TextValueCodec()];

    private readonly KeywordListText _keywords = new();

    private const string CustomFormatId = "{D5CDD505-2E9C-101B-9397-08002B2CF9AE}";
    private const string VariantTypes = "http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes";

    public void Write(OpenXmlPackage package, DocumentProperties properties)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(properties);

        WriteApplication(package, properties);
        if (properties.IsEmpty && properties.Created is null && properties.Author is null) return;

        XNamespace cp = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
        XNamespace dc = "http://purl.org/dc/elements/1.1/";
        XNamespace dcterms = "http://purl.org/dc/terms/";
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        var root = new XElement(cp + "coreProperties",
            new XAttribute(XNamespace.Xmlns + "cp", cp), new XAttribute(XNamespace.Xmlns + "dc", dc),
            new XAttribute(XNamespace.Xmlns + "dcterms", dcterms), new XAttribute(XNamespace.Xmlns + "xsi", xsi));
        void Add(XName name, string? value)
        {
            if (!string.IsNullOrEmpty(value)) root.Add(new XElement(name, value));
        }
        void Moment(XName name, DateTimeOffset? value)
        {
            if (value is { } moment)
                root.Add(new XElement(name, new XAttribute(xsi + "type", "dcterms:W3CDTF"), moment.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)));
        }
        Add(dc + "title", properties.Title);
        Add(dc + "subject", properties.Subject);
        Add(dc + "creator", properties.Author);
        Add(cp + "keywords", properties.Keywords.Count > 0 ? _keywords.Join(properties.Keywords) : null);
        Add(dc + "description", properties.Description);
        Add(cp + "lastModifiedBy", properties.LastModifiedBy);
        Add(cp + "revision", properties.EditingCycles > 0 ? properties.EditingCycles.ToString(CultureInfo.InvariantCulture) : null);
        Moment(dcterms + "created", properties.Created);
        Moment(dcterms + "modified", properties.Modified);
        Add(dc + "language", properties.Language);
        Add(cp + "category", properties.Category);
        Add(cp + "contentStatus", properties.ContentStatus);

        WriteCustom(package, properties);
        var part = AddCore(package);
        using var stream = part.GetStream(FileMode.Create, FileAccess.Write);
        new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root).Save(stream);
    }

    private CoreFilePropertiesPart AddCore(OpenXmlPackage package) => package switch
    {
        WordprocessingDocument word => word.CoreFilePropertiesPart ?? word.AddCoreFilePropertiesPart(),
        SpreadsheetDocument sheet => sheet.CoreFilePropertiesPart ?? sheet.AddCoreFilePropertiesPart(),
        PresentationDocument deck => deck.CoreFilePropertiesPart ?? deck.AddCoreFilePropertiesPart(),
        _ => throw new NotSupportedException(package.GetType().Name),
    };

    private ExtendedFilePropertiesPart? Extended(OpenXmlPackage package) => package switch
    {
        WordprocessingDocument word => word.ExtendedFilePropertiesPart,
        SpreadsheetDocument sheet => sheet.ExtendedFilePropertiesPart,
        PresentationDocument deck => deck.ExtendedFilePropertiesPart,
        _ => null,
    };

    private void WriteApplication(OpenXmlPackage package, DocumentProperties properties)
    {
        var part = Extended(package) ?? package switch
        {
            WordprocessingDocument word => word.AddExtendedFilePropertiesPart(),
            SpreadsheetDocument sheet => sheet.AddExtendedFilePropertiesPart(),
            PresentationDocument deck => deck.AddExtendedFilePropertiesPart(),
            _ => null,
        };
        if (part is null) return;
        var version = typeof(OoxmlCorePropertiesMapper).Assembly.GetName().Version ?? new Version(0, 0);
        part.Properties = new DocumentFormat.OpenXml.ExtendedProperties.Properties(
            new DocumentFormat.OpenXml.ExtendedProperties.Application("PulseOffice"),
            new DocumentFormat.OpenXml.ExtendedProperties.ApplicationVersion(string.Create(CultureInfo.InvariantCulture, $"{version.Major:00}.{version.Minor:0000}")));
        if (properties.Manager is { } manager) part.Properties.Append(new DocumentFormat.OpenXml.ExtendedProperties.Manager(manager));
        if (properties.Company is { } company) part.Properties.Append(new DocumentFormat.OpenXml.ExtendedProperties.Company(company));
        part.Properties.Save();
    }

    private void WriteCustom(OpenXmlPackage package, DocumentProperties properties)
    {
        if (properties.Custom.Count == 0) return;

        var root = new Properties();
        root.AddNamespaceDeclaration("vt", VariantTypes);

        var id = 2;
        foreach (var (name, value) in properties.Custom)
        {
            var property = new CustomDocumentProperty { FormatId = CustomFormatId, PropertyId = id++, Name = name };
            var kind = properties.KindOf(name);
            if (!_codecs.First(codec => codec.Kind == kind).Write(property, value))
                _codecs.First(codec => codec.Kind == CustomPropertyKind.Text).Write(property, value);
            root.Append(property);
        }

        var part = package.GetPartsOfType<CustomFilePropertiesPart>().FirstOrDefault()
            ?? package.AddNewPart<CustomFilePropertiesPart>();
        part.Properties = root;
        part.Properties.Save();
    }

    public void Read(OpenXmlPackage package, DocumentProperties properties)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(properties);

        var core = package.PackageProperties;

        properties.Title = core.Title;
        properties.Subject = core.Subject;
        properties.Description = core.Description;
        properties.Author = core.Creator;
        properties.LastModifiedBy = core.LastModifiedBy;
        properties.Language = core.Language is { Length: > 0 } language ? language : null;
        properties.Created = core.Created is { } created ? Utc(created) : null;
        properties.Modified = core.Modified is { } modified ? Utc(modified) : null;

        properties.Keywords.Clear();

        properties.Keywords.AddRange(_keywords.Split(core.Keywords));

        properties.EditingCycles = int.TryParse(core.Revision, NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision) && revision > 0
            ? revision
            : 0;

        properties.Category = core.Category is { Length: > 0 } category ? category : null;
        properties.ContentStatus = core.ContentStatus is { Length: > 0 } status ? status : null;
        var extended = Extended(package)?.Properties;
        properties.Company = extended?.Company?.Text is { Length: > 0 } company ? company : null;
        properties.Manager = extended?.Manager?.Text is { Length: > 0 } manager ? manager : null;

        properties.Custom.Clear();
        properties.CustomKinds.Clear();

        if (package.GetPartsOfType<CustomFilePropertiesPart>().FirstOrDefault()?.Properties is { } custom)
            foreach (var property in custom.Elements<CustomDocumentProperty>())
            {
                if (property.Name?.Value is not { Length: > 0 } name) continue;
                var read = _codecs.Select(codec => (codec.Kind, Value: codec.Read(property))).FirstOrDefault(pair => pair.Value is not null);
                properties.Custom[name] = read.Value ?? property.InnerText;
                if (read.Value is not null && read.Kind != CustomPropertyKind.Text) properties.CustomKinds[name] = read.Kind;
            }
    }

    private DateTimeOffset Utc(DateTime moment) =>
        new(moment.Kind == DateTimeKind.Local ? moment.ToUniversalTime() : DateTime.SpecifyKind(moment, DateTimeKind.Utc));
}
