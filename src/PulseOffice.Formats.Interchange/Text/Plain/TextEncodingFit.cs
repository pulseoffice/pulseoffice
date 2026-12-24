using System.Text;

namespace PulseOffice.Formats.Interchange.Text.Plain;

public interface ITextEncodingFit
{
    Encoding ForWriting(Encoding chosen, bool preamble = true);

    int Unwritable(Encoding chosen, IEnumerable<string> texts);
}

public sealed class TextEncodingFit : ITextEncodingFit
{
    public const string Replacement = "?";

    public Encoding ForWriting(Encoding chosen, bool preamble = true)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        var encoding = preamble ? chosen : WithoutPreamble(chosen);
        if (IsUnicode(encoding)) return encoding;
        var strict = (Encoding)encoding.Clone();
        strict.EncoderFallback = new EncoderReplacementFallback(Replacement);
        return strict;
    }

    public int Unwritable(Encoding chosen, IEnumerable<string> texts)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(texts);
        if (IsUnicode(chosen)) return 0;
        var counter = new CountingFallback();
        var probe = (Encoding)chosen.Clone();
        probe.EncoderFallback = counter;
        foreach (var text in texts)
            if (text.Length > 0) probe.GetByteCount(text);
        return counter.Count;
    }

    private bool IsUnicode(Encoding encoding) => encoding.CodePage is 65001 or 1200 or 1201 or 12000 or 12001;

    private Encoding WithoutPreamble(Encoding encoding) => encoding.CodePage switch
    {
        65001 => new UTF8Encoding(false),
        1200 => new UnicodeEncoding(false, false),
        1201 => new UnicodeEncoding(true, false),
        12000 => new UTF32Encoding(false, false),
        12001 => new UTF32Encoding(true, false),
        _ => encoding,
    };

    private sealed class CountingFallback : EncoderFallback
    {
        public int Count { get; set; }

        public override int MaxCharCount => 1;

        public override EncoderFallbackBuffer CreateFallbackBuffer() => new Buffer(this);

        private sealed class Buffer(CountingFallback owner) : EncoderFallbackBuffer
        {
            private bool _pending;

            public override int Remaining => _pending ? 1 : 0;

            public override bool Fallback(char charUnknown, int index)
            {
                owner.Count++;
                _pending = true;
                return true;
            }

            public override bool Fallback(char charUnknownHigh, char charUnknownLow, int index)
            {
                owner.Count++;
                _pending = true;
                return true;
            }

            public override char GetNextChar()
            {
                if (!_pending) return '\0';
                _pending = false;
                return '?';
            }

            public override bool MovePrevious() => false;
        }
    }
}
