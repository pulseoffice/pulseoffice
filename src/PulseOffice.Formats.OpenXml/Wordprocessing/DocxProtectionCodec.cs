using DocumentFormat.OpenXml;
using PulseOffice.Documents;
using PulseOffice.Documents.Protection;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxProtectionCodec
{
    public W.DocumentProtection? Write(TextDocument document)
    {
        var protection = document.Protection;
        var restriction = protection.IsActive ? protection.Restriction : document.Changes.ProtectionKey is not null ? DocumentRestriction.TrackedChanges : DocumentRestriction.None;
        if (restriction == DocumentRestriction.None) return null;
        var element = new W.DocumentProtection
        {
            Edit = restriction switch
            {
                DocumentRestriction.ReadOnly => W.DocumentProtectionValues.ReadOnly,
                DocumentRestriction.Comments => W.DocumentProtectionValues.Comments,
                DocumentRestriction.Forms => W.DocumentProtectionValues.Forms,
                _ => W.DocumentProtectionValues.TrackedChanges,
            },
            Enforcement = OnOffValue.FromBoolean(true),
        };
        var wordKey = protection.IsActive ? protection.Key?.ForWord : document.Changes.WordProtectionKey;
        if (wordKey is { IsLegacyWord: true } legacy)
        {
            element.CryptographicProviderType = W.CryptProviderValues.RsaFull;
            element.CryptographicAlgorithmClass = W.CryptAlgorithmClassValues.Hash;
            element.CryptographicAlgorithmType = W.CryptAlgorithmValues.TypeAny;
            element.CryptographicAlgorithmSid = LegacySid(legacy.Algorithm[ProtectionKey.LegacyPrefix.Length..]);
            element.CryptographicSpinCount = (uint)Math.Max(0, legacy.SpinCount);
            element.Hash = Convert.ToBase64String(legacy.Hash);
            element.Salt = Convert.ToBase64String(legacy.Salt);
        }
        else if (wordKey is { } key)
        {
            element.AlgorithmName = key.Algorithm;
            element.HashValue = Convert.ToBase64String(key.Hash);
            element.SaltValue = Convert.ToBase64String(key.Salt);
            element.SpinCount = key.SpinCount;
        }
        return element;
    }

    public void Read(W.DocumentProtection? element, TextDocument document)
    {
        if (element is null || !(element.Enforcement?.Value ?? false) || element.Edit?.Value is not { } edit) return;
        var restriction = edit == W.DocumentProtectionValues.ReadOnly ? DocumentRestriction.ReadOnly
            : edit == W.DocumentProtectionValues.Comments ? DocumentRestriction.Comments
            : edit == W.DocumentProtectionValues.Forms ? DocumentRestriction.Forms
            : edit == W.DocumentProtectionValues.TrackedChanges ? DocumentRestriction.TrackedChanges
            : DocumentRestriction.None;
        if (restriction == DocumentRestriction.None) return;
        ProtectionKey? key = null;
        if (element.AlgorithmName?.Value is { Length: > 0 } algorithm && element.HashValue?.Value is { Length: > 0 } hash)
        {
            try
            {
                key = new ProtectionKey(algorithm, Convert.FromBase64String(hash))
                {
                    Salt = element.SaltValue?.Value is { Length: > 0 } salt ? Convert.FromBase64String(salt) : [],
                    SpinCount = element.SpinCount?.Value is { } spin ? (int)Math.Min(spin, int.MaxValue) : 0,
                };
            }
            catch (FormatException)
            {
                key = null;
            }
        }
        key ??= LegacyKey(element);
        document.Protection = new DocumentProtection(restriction, key);
        if (restriction == DocumentRestriction.TrackedChanges) document.Changes.IsRecording = true;
    }

    private static ProtectionKey? LegacyKey(W.DocumentProtection element)
    {
        if (element.Hash?.Value is not { Length: > 0 } hash || LegacyAlgorithm(element.CryptographicAlgorithmSid?.Value ?? 4) is not { } algorithm) return null;
        try
        {
            return new ProtectionKey(ProtectionKey.LegacyPrefix + algorithm, Convert.FromBase64String(hash))
            {
                Salt = element.Salt?.Value is { Length: > 0 } salt ? Convert.FromBase64String(salt) : [],
                SpinCount = element.CryptographicSpinCount?.Value is { } spin ? (int)Math.Min(spin, int.MaxValue) : 0,
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string? LegacyAlgorithm(int sid) => sid switch
    {
        4 => "SHA-1",
        12 => "SHA-256",
        13 => "SHA-384",
        14 => "SHA-512",
        _ => null,
    };

    private static int LegacySid(string algorithm) => algorithm switch
    {
        "SHA-256" => 12,
        "SHA-384" => 13,
        "SHA-512" => 14,
        _ => 4,
    };
}
