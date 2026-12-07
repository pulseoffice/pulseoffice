using System.IO.Packaging;

namespace PulseOffice.Formats.OpenXml;

public interface IOoxmlMediaPartPlacement
{
    void Place(Stream package, string folder);
}

public sealed class OoxmlMediaPartPlacement : IOoxmlMediaPartPlacement
{
    private const string SdkFolder = "/media/";
    private const string SdkName = "mediadata";

    private readonly MediaTypes _types = new();

    public void Place(Stream package, string folder)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentException.ThrowIfNullOrEmpty(folder);

        using var opened = Package.Open(package, FileMode.Open, FileAccess.ReadWrite);
        var parts = opened.GetParts().ToList();
        var misplaced = parts.Where(IsMisplaced).ToList();
        if (misplaced.Count == 0) return;

        var taken = new HashSet<string>(parts.Select(part => part.Uri.OriginalString), StringComparer.OrdinalIgnoreCase);
        var moved = new Dictionary<Uri, Uri>();
        var counter = 1;
        foreach (var part in misplaced)
        {
            var extension = _types.Extension(part.ContentType);
            string name;
            do name = $"/{folder.Trim('/')}/media{counter++}.{extension}";
            while (!taken.Add(name));

            var target = opened.CreatePart(new Uri(name, UriKind.Relative), part.ContentType, CompressionOption.Normal);
            using (var source = part.GetStream(FileMode.Open, FileAccess.Read))
            using (var destination = target.GetStream(FileMode.Create, FileAccess.Write))
                source.CopyTo(destination);
            moved[part.Uri] = target.Uri;
        }

        foreach (var source in opened.GetParts().ToList())
        {
            if (moved.ContainsKey(source.Uri) || PackUriHelper.IsRelationshipPartUri(source.Uri)) continue;
            foreach (var relationship in source.GetRelationships().ToList())
            {
                if (relationship.TargetMode != TargetMode.Internal) continue;
                var resolved = PackUriHelper.ResolvePartUri(source.Uri, relationship.TargetUri);
                if (!moved.TryGetValue(resolved, out var destination)) continue;
                source.DeleteRelationship(relationship.Id);
                source.CreateRelationship(PackUriHelper.GetRelativeUri(source.Uri, destination), TargetMode.Internal, relationship.RelationshipType, relationship.Id);
            }
        }

        foreach (var old in moved.Keys) opened.DeletePart(old);
    }

    private static bool IsMisplaced(PackagePart part) =>
        part.Uri.OriginalString.StartsWith(SdkFolder + SdkName, StringComparison.OrdinalIgnoreCase);
}
