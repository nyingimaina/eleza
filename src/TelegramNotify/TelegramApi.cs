namespace TelegramNotify;

/// <summary>The bot behind the token, as Telegram describes it.</summary>
public sealed record TelegramBot(long Id, string Username);

/// <summary>What was delivered: the chat and one message id per part.</summary>
public sealed record TelegramSendResult(long ChatId, IReadOnlyList<int> MessageIds)
{
    public int Parts => MessageIds.Count;
}

/// <summary>The few kinds of failure a caller can act on, instead of parsing Telegram's strings.</summary>
public enum TelegramFailure
{
    /// <summary>Telegram does not accept the bot token.</summary>
    InvalidToken,

    /// <summary>The chat id is wrong, or the bot has never been started in that chat.</summary>
    ChatNotFound,

    /// <summary>The bot is blocked, removed, or lacks the right to post there.</summary>
    Forbidden,

    /// <summary>Telegram rejected the request itself (bad markup, empty text, and so on).</summary>
    BadRequest,

    /// <summary>Telegram asked the sender to slow down.</summary>
    RateLimited,

    /// <summary>Telegram could not be reached (network, DNS, timeout).</summary>
    Network,

    /// <summary>Telegram had a server-side problem.</summary>
    Server,

    Other,
}

/// <summary>A failure with a kind that says whether retrying can help.</summary>
public sealed class TelegramException(TelegramFailure kind, string message, TimeSpan? retryAfter = null)
    : Exception(message)
{
    public TelegramFailure Kind { get; } = kind;

    /// <summary>When Telegram named a wait (rate limits), that wait. Otherwise null.</summary>
    public TimeSpan? RetryAfter { get; } = retryAfter;

    /// <summary>True for failures that may pass on their own.</summary>
    public bool IsTransient => Kind is TelegramFailure.Network or TelegramFailure.RateLimited or TelegramFailure.Server;
}

/// <summary>
/// The small seam the notifier needs. Tests replace it; the real implementation uses the Bot HTTP API.
/// Keeping this interface tiny is what lets the library stay independent of a Telegram SDK.
/// </summary>
public interface ITelegramApi
{
    Task<TelegramBot> GetMeAsync(CancellationToken ct);
    Task<int> SendMessageAsync(long chatId, string text, string? parseMode, bool silent, CancellationToken ct);
    Task DeleteWebhookAsync(CancellationToken ct);
}
