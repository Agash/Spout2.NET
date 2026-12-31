using System.Text;

namespace Spout2.NET.Protocol;

// Spout keeps names as ANSI text in slots of 256 bytes and names its kernel objects through the A functions, which
// convert with the system's code page. The strings here go to the W functions, which is the same kernel name.
internal static class SpoutName
{
    // A slot, with the terminator.
    public const int SlotLength = 256;

    public const string RegistryMap = "SpoutSenderNames";
    public const string ActiveSenderMap = "ActiveSenderName";

    private static readonly Encoding _ansi = CreateAnsi(EncoderFallback.ExceptionFallback);

    // For text that only describes: characters the code page does not have become '?'.
    private static readonly Encoding _lossyAnsi = CreateAnsi(EncoderFallback.ReplacementFallback);

    // On a system whose code page is UTF-8, every name fits it.
    public static bool HoldsEveryCharacter => _ansi.CodePage == Encoding.UTF8.CodePage;

    public static string AccessMutex(string sender) => sender + "_SpoutAccessMutex";

    public static string CountSemaphore(string sender) => sender + "_Count_Semaphore";

    public static string SyncEvent(string sender) => sender + "_Sync_Event";

    // The map is the sender's buffer of data in Spout 2.007, and its frame in 2.006's memory share.
    public static string DataMap(string sender) => sender + "_map";

    // Refuses a name that does not fit a slot, or that other applications would see altered.
    public static void Validate(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        int length;
        try
        {
            length = _ansi.GetByteCount(name);
        }
        catch (EncoderFallbackException error)
        {
            throw new ArgumentException(
                "The name has characters the system's code page does not have.",
                nameof(name),
                error
            );
        }

        if (length >= SlotLength)
        {
            throw new ArgumentException(
                $"The name of a Spout sender is at most {SlotLength - 1} bytes in the system's code page.",
                nameof(name)
            );
        }

        if (name.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "The name of a Spout sender cannot contain NUL.",
                nameof(name)
            );
        }
    }

    // The text in a slot, or null in an empty one.
    public static string? Read(ReadOnlySpan<byte> slot)
    {
        ReadOnlySpan<byte> text = Text(slot);
        return text.IsEmpty ? null : _ansi.GetString(text);
    }

    // Whether a slot holds this name, without a string for it.
    public static bool Holds(ReadOnlySpan<byte> slot, string name)
    {
        Span<byte> encoded = stackalloc byte[SlotLength];
        return _lossyAnsi.TryGetBytes(name, encoded, out int written)
            && Text(slot).SequenceEqual(encoded[..written]);
    }

    // Writes a name that was validated.
    public static void Write(string name, Span<byte> slot)
    {
        slot.Clear();
        _ = _ansi.GetBytes(name, slot[..^1]);
    }

    // Writes text that describes, cut to fit.
    public static void WriteDescription(string text, Span<byte> slot)
    {
        slot.Clear();
        _lossyAnsi.GetEncoder().Convert(text, slot[..^1], flush: true, out _, out _, out _);
    }

    // The registry is sorted as a std::set<std::string> is: byte by byte.
    public static int CompareBytes(string left, string right) =>
        _ansi.GetBytes(left).AsSpan().SequenceCompareTo(_ansi.GetBytes(right));

    private static ReadOnlySpan<byte> Text(ReadOnlySpan<byte> slot)
    {
        int end = slot.IndexOf((byte)0);
        return end < 0 ? slot : slot[..end];
    }

    private static Encoding CreateAnsi(EncoderFallback fallback)
    {
        // 0 is the system's code page. The provider does not carry UTF-8, which it can be set to.
        int codePage = CodePagesEncodingProvider.Instance.GetEncoding(0)?.CodePage
            ?? Encoding.UTF8.CodePage;
        EncodingProvider? provider =
            codePage == Encoding.UTF8.CodePage ? null : CodePagesEncodingProvider.Instance;
        return provider?.GetEncoding(codePage, fallback, DecoderFallback.ReplacementFallback)
            ?? Encoding.GetEncoding(codePage, fallback, DecoderFallback.ReplacementFallback);
    }
}
