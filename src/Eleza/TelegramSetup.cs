namespace Eleza;

/// <summary>
/// Pairs a bot the person created with BotFather: validates the token, removes any webhook so updates can be read,
/// waits for the person to send the bot a message, saves that chat, and sends a confirmation. The token is stored in
/// the private config file and never printed.
/// </summary>
public sealed class TelegramSetup
{
    private readonly TelegramConfigStore _store;
    private readonly Func<string, ITelegramApi> _apiFor;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public TelegramSetup(
        TelegramConfigStore? store = null,
        Func<string, ITelegramApi>? apiFor = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _store = store ?? new TelegramConfigStore();
        _apiFor = apiFor ?? (token => new TelegramHttpApi(token));
        _delay = delay ?? ((delay, ct) => Task.Delay(delay, ct));
    }

    public string ConfigPath => _store.FilePath;
    public TelegramConfig? Current => _store.Load();

    /// <summary>Asks Telegram who the token belongs to. Sends nothing.</summary>
    public Task<TelegramBot> ValidateAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new TelegramException(TelegramFailure.InvalidToken, "Paste the bot token from BotFather.");
        return _apiFor(token.Trim()).GetMeAsync(ct);
    }

    /// <summary>
    /// Waits for a message to the bot and pairs that chat. <paramref name="progress"/> is for a person; it can be
    /// null. <paramref name="timeout"/> defaults to three minutes.
    /// </summary>
    public async Task<TelegramConfig> PairAsync(
        string token,
        Action<string>? progress = null,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        var clean = (token ?? string.Empty).Trim();
        if (clean.Length == 0)
            throw new TelegramException(TelegramFailure.InvalidToken, "Paste the bot token from BotFather.");

        var api = _apiFor(clean);
        var bot = await api.GetMeAsync(ct);
        progress?.Invoke($"This is @{bot.Username}.");

        // A webhook and getUpdates cannot both be used. A setup pair needs getUpdates.
        await api.DeleteWebhookAsync(ct);
        progress?.Invoke($"Send any message to @{bot.Username} in Telegram. Waiting for it…");

        var deadline = DateTimeOffset.UtcNow + (timeout ?? TimeSpan.FromMinutes(3));
        int? offset = null;

        while (DateTimeOffset.UtcNow < deadline)
        {
            IReadOnlyList<TelegramUpdate> updates;
            try
            {
                updates = await api.GetUpdatesAsync(offset, 5, ct);
            }
            catch (TelegramException ex) when (ex.IsTransient)
            {
                await _delay(TimeSpan.FromSeconds(2), ct);
                continue;
            }

            foreach (var update in updates.OrderBy(item => item.UpdateId))
            {
                offset = update.UpdateId + 1;
                if (update.Message is not { ChatId: not 0 } message) continue;

                var config = new TelegramConfig(clean, message.ChatId, bot.Username);
                _store.Save(config);
                await api.SendMessageAsync(message.ChatId,
                    "✓ eleza is paired with this chat. You can close the setup window.",
                    null, false, buttons: null, ct);
                return config;
            }

            await _delay(TimeSpan.FromSeconds(1), ct);
        }

        throw new TelegramException(TelegramFailure.Other,
            "No message arrived. Send any message to the bot, then run setup again.");
    }

    /// <summary>For a non-interactive setup: the token and chat are already known.</summary>
    public TelegramConfig SaveKnown(string token, long chatId, string botUsername)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new TelegramException(TelegramFailure.InvalidToken, "Paste the bot token from BotFather.");
        if (chatId == 0)
            throw new TelegramException(TelegramFailure.BadRequest, "A chat id is required.");

        var config = new TelegramConfig(token.Trim(), chatId, botUsername);
        _store.Save(config);
        return config;
    }

    public void Forget() => _store.Delete();
}
