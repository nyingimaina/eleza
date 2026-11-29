namespace Eleza;

/// <summary>
/// Everything the notifier needs. Only <see cref="BotToken"/> is required; the chat can be passed per message.
/// </summary>
public sealed record TelegramOptions
{
    public required string BotToken { get; init; }
    public long? ChatId { get; init; }
    public string BaseUrl { get; init; } = "https://api.telegram.org";
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);
    public int MaxAttempts { get; init; } = 4;
    public TimeSpan BaseRetryDelay { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(30);
    public string? ParseMode { get; init; }
    public bool Silent { get; init; }
    public int MaxMessageLength { get; init; } = MessageSplitter.DefaultMaxLength;
    public bool SplitLongMessages { get; init; } = true;
}

/// <summary>
/// Sends one logical message: splits it when needed, retries transient failures with a backoff (honouring Telegram's
/// rate-limit wait), and reports the failure kind. It never reads updates, so it cannot conflict with a bot reader.
/// </summary>
public sealed class TelegramNotifier
{
    private readonly ITelegramApi _api;
    private readonly TelegramOptions _options;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public TelegramNotifier(
        TelegramOptions options,
        ITelegramApi? api = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        if (string.IsNullOrWhiteSpace(options.BotToken))
            throw new ArgumentException("A bot token is required.", nameof(options));
        if (options.MaxAttempts < 1)
            throw new ArgumentOutOfRangeException(nameof(options), "MaxAttempts must be at least 1.");
        if (options.MaxMessageLength < 1)
            throw new ArgumentOutOfRangeException(nameof(options), "MaxMessageLength must be at least 1.");

        _options = options;
        _api = api ?? new TelegramHttpApi(options.BotToken, timeout: options.Timeout, baseUrl: options.BaseUrl);
        _delay = delay ?? ((delay, ct) => Task.Delay(delay, ct));
    }

    public Task<TelegramBot> GetMeAsync(CancellationToken ct = default) => _api.GetMeAsync(ct);

    public async Task<TelegramSendResult> SendAsync(
        string text,
        long? chatId = null,
        string? parseMode = null,
        bool? silent = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new TelegramException(TelegramFailure.BadRequest, "There is nothing to send.");

        var chat = chatId ?? _options.ChatId
            ?? throw new TelegramException(TelegramFailure.BadRequest,
                "No chat id was given. Set TELEGRAM_CHAT_ID or pass a chat id.");

        var max = Math.Min(_options.MaxMessageLength, MessageSplitter.TelegramLimit);
        IReadOnlyList<string> parts;
        if (_options.SplitLongMessages)
        {
            parts = MessageSplitter.Split(text, max);
        }
        else
        {
            if (text.Length > max)
                throw new TelegramException(TelegramFailure.BadRequest,
                    $"The message is {text.Length} characters; Telegram accepts at most {max}. Split it or allow splitting.");
            parts = [text];
        }

        var ids = new List<int>(parts.Count);
        foreach (var part in parts)
            ids.Add(await SendPartAsync(chat, part, parseMode ?? _options.ParseMode, silent ?? _options.Silent, ct));

        return new TelegramSendResult(chat, ids);
    }

    private async Task<int> SendPartAsync(long chatId, string text, string? parseMode, bool silent, CancellationToken ct)
    {
        var attempt = 0;
        while (true)
        {
            try
            {
                return await _api.SendMessageAsync(chatId, text, parseMode, silent, buttons: null, ct);
            }
            catch (TelegramException ex) when (ex.IsTransient && attempt + 1 < _options.MaxAttempts)
            {
                attempt++;
                var wait = ex.RetryAfter ?? Backoff(attempt);
                if (wait > _options.MaxRetryDelay) wait = _options.MaxRetryDelay;
                await _delay(wait, ct);
            }
        }
    }

    private TimeSpan Backoff(int attempt)
    {
        var shift = Math.Min(attempt - 1, 20);
        var ticks = _options.BaseRetryDelay.Ticks * (1L << shift);
        return TimeSpan.FromTicks(Math.Min(ticks, _options.MaxRetryDelay.Ticks));
    }
}
