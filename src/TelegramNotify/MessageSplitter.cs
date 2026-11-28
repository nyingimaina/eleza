namespace TelegramNotify;

/// <summary>
/// Splits text into parts Telegram accepts. It prefers a newline, never splits a surrogate pair, and never returns an
/// empty part. Telegram's hard limit is 4096 characters; the default here is 4000 for a little headroom.
/// </summary>
public static class MessageSplitter
{
    public const int TelegramLimit = 4096;
    public const int DefaultMaxLength = 4000;

    public static IReadOnlyList<string> Split(string? text, int maxLength = DefaultMaxLength)
    {
        if (string.IsNullOrEmpty(text)) return [];
        if (maxLength < 1) throw new ArgumentOutOfRangeException(nameof(maxLength), "The maximum length must be at least 1.");

        var limit = Math.Min(maxLength, TelegramLimit);
        if (text.Length <= limit) return [text];

        var parts = new List<string>();
        var remaining = text;

        while (remaining.Length > limit)
        {
            var cut = remaining.LastIndexOf('\n', limit - 1, limit);
            if (cut <= 0) cut = limit;

            // Do not cut between the two halves of a surrogate pair.
            if (cut > 0 && cut < remaining.Length && char.IsHighSurrogate(remaining[cut - 1])) cut--;
            if (cut <= 0) cut = limit;

            var part = remaining[..cut].TrimEnd();
            if (part.Length > 0) parts.Add(part);
            remaining = remaining[cut..].TrimStart('\n');
        }

        if (remaining.Length > 0) parts.Add(remaining);
        return parts;
    }
}
