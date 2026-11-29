using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Eleza;

/// <summary>
/// The Telegram Bot API over plain <see cref="HttpClient"/>. No SDK, no background reader, no webhook: the library
/// only sends (and checks the bot), which is all a notification needs. The token never appears in an exception.
/// </summary>
public sealed class TelegramHttpApi : ITelegramApi
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _token;

    public TelegramHttpApi(string botToken, HttpClient? http = null, string baseUrl = "https://api.telegram.org", TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(botToken))
            throw new ArgumentException("A bot token is required.", nameof(botToken));

        _token = botToken.Trim();
        _baseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? "https://api.telegram.org" : baseUrl).TrimEnd('/');
        _http = http ?? new HttpClient { Timeout = timeout ?? TimeSpan.FromSeconds(15) };
    }

    public async Task<TelegramBot> GetMeAsync(CancellationToken ct)
    {
        using var doc = await CallAsync("getMe", null, ct);
        var result = doc.RootElement.GetProperty("result");
        var username = result.TryGetProperty("username", out var name) ? name.GetString() ?? string.Empty : string.Empty;
        return new TelegramBot(result.GetProperty("id").GetInt64(), username);
    }

    public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(int? offset, int timeoutSeconds, CancellationToken ct)
    {
        var payload = new JsonObject
        {
            ["timeout"] = Math.Clamp(timeoutSeconds, 0, 25),
            ["allowed_updates"] = new JsonArray("message", "callback_query"),
        };
        if (offset is { } value) payload["offset"] = value;

        using var doc = await CallAsync("getUpdates", payload, ct);
        var updates = new List<TelegramUpdate>();

        if (!doc.RootElement.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Array)
            return updates;

        foreach (var item in result.EnumerateArray())
        {
            var updateId = item.TryGetProperty("update_id", out var id) ? id.GetInt32() : 0;

            TelegramMessage? message = null;
            if (item.TryGetProperty("message", out var m))
            {
                var chatId = m.TryGetProperty("chat", out var chat) && chat.TryGetProperty("id", out var chatIdValue)
                    ? chatIdValue.GetInt64()
                    : 0;
                var messageId = m.TryGetProperty("message_id", out var messageIdValue) ? messageIdValue.GetInt32() : 0;
                var fromId = m.TryGetProperty("from", out var from) && from.TryGetProperty("id", out var fromIdValue)
                    ? fromIdValue.GetInt64()
                    : 0;
                var text = m.TryGetProperty("text", out var textValue) ? textValue.GetString() : null;
                message = new TelegramMessage(chatId, messageId, fromId, text);
            }

            TelegramCallback? callback = null;
            if (item.TryGetProperty("callback_query", out var cq) && cq.TryGetProperty("message", out var cm))
            {
                var callbackId = cq.TryGetProperty("id", out var cid) ? cid.GetString() ?? string.Empty : string.Empty;
                var chatId = cm.TryGetProperty("chat", out var cchat) && cchat.TryGetProperty("id", out var cchatId)
                    ? cchatId.GetInt64()
                    : 0;
                var messageId = cm.TryGetProperty("message_id", out var cmid) ? cmid.GetInt32() : 0;
                var fromId = cq.TryGetProperty("from", out var cfrom) && cfrom.TryGetProperty("id", out var cfromId)
                    ? cfromId.GetInt64()
                    : 0;
                var data = cq.TryGetProperty("data", out var cdata) ? cdata.GetString() : null;
                callback = new TelegramCallback(callbackId, chatId, messageId, fromId, data);
            }

            updates.Add(new TelegramUpdate(updateId, message, callback));
        }

        return updates;
    }

    public async Task<int> SendMessageAsync(
        long chatId,
        string text,
        string? parseMode,
        bool silent,
        IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null,
        CancellationToken ct = default)
    {
        var payload = new JsonObject
        {
            ["chat_id"] = chatId,
            ["text"] = text,
            ["disable_web_page_preview"] = true,
            ["disable_notification"] = silent,
        };
        if (!string.IsNullOrWhiteSpace(parseMode)) payload["parse_mode"] = parseMode.Trim();
        if (buttons is { Count: > 0 }) payload["reply_markup"] = Keyboard(buttons);

        using var doc = await CallAsync("sendMessage", payload, ct);
        return doc.RootElement.GetProperty("result").GetProperty("message_id").GetInt32();
    }

    public async Task EditMessageAsync(
        long chatId,
        int messageId,
        string text,
        IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null,
        CancellationToken ct = default)
    {
        var payload = new JsonObject
        {
            ["chat_id"] = chatId,
            ["message_id"] = messageId,
            ["text"] = text,
            // An empty keyboard removes the old buttons; omitting it would keep them.
            ["reply_markup"] = buttons is { Count: > 0 }
                ? Keyboard(buttons)
                : new JsonObject { ["inline_keyboard"] = new JsonArray() },
        };

        using var _ = await CallAsync("editMessageText", payload, ct);
    }

    public async Task AnswerCallbackAsync(string callbackId, string? text, bool alert, CancellationToken ct)
    {
        var payload = new JsonObject { ["callback_query_id"] = callbackId };
        if (!string.IsNullOrWhiteSpace(text)) payload["text"] = text;
        if (alert) payload["show_alert"] = true;

        using var _ = await CallAsync("answerCallbackQuery", payload, ct);
    }

    private static JsonObject Keyboard(IReadOnlyList<IReadOnlyList<TelegramButton>> buttons) => new()
    {
        ["inline_keyboard"] = new JsonArray(buttons.Select(row =>
            (JsonNode)new JsonArray(row.Select(button => (JsonNode)new JsonObject
            {
                ["text"] = button.Text,
                ["callback_data"] = button.CallbackData,
            }).ToArray())).ToArray()),
    };

    public async Task DeleteWebhookAsync(CancellationToken ct)
    {
        using var _ = await CallAsync("deleteWebhook", null, ct);
    }

    private async Task<JsonDocument> CallAsync(string method, JsonObject? payload, CancellationToken ct)
    {
        var url = $"{_baseUrl}/bot{_token}/{method}";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (payload is not null)
            request.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            // Never include the request URL: it contains the token.
            throw new TelegramException(TelegramFailure.Network,
                "Could not reach Telegram. Check the network connection and try again.");
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            var doc = Parse(body);

            if (!response.IsSuccessStatusCode)
            {
                var description = doc.RootElement.TryGetProperty("description", out var d) ? d.GetString() : null;
                var kind = KindOf(response.StatusCode, description);
                var retryAfter = RetryAfter(doc);
                throw new TelegramException(kind, Friendly(kind, description), retryAfter);
            }

            return doc;
        }
    }

    private static JsonDocument Parse(string body)
    {
        try { return JsonDocument.Parse(body); }
        catch (JsonException) { return JsonDocument.Parse("{}"); }
    }

    private static TelegramFailure KindOf(HttpStatusCode status, string? description) => (int)status switch
    {
        401 => TelegramFailure.InvalidToken,
        403 => TelegramFailure.Forbidden,
        400 when description?.Contains("chat not found", StringComparison.OrdinalIgnoreCase) == true => TelegramFailure.ChatNotFound,
        400 => TelegramFailure.BadRequest,
        429 => TelegramFailure.RateLimited,
        >= 500 => TelegramFailure.Server,
        _ => TelegramFailure.Other,
    };

    private static TimeSpan? RetryAfter(JsonDocument doc)
    {
        if (!doc.RootElement.TryGetProperty("parameters", out var parameters)) return null;
        if (!parameters.TryGetProperty("retry_after", out var value) || !value.TryGetInt32(out var seconds)) return null;
        return seconds <= 0 ? null : TimeSpan.FromSeconds(seconds);
    }

    private static string Friendly(TelegramFailure kind, string? description) => kind switch
    {
        TelegramFailure.InvalidToken => "Telegram does not accept this bot token. Check it in BotFather.",
        TelegramFailure.ChatNotFound => "That chat was not found. Check the chat id and start the bot in that chat first.",
        TelegramFailure.Forbidden => "The bot is not allowed to message that chat. Start the bot there, or check its admin rights.",
        TelegramFailure.RateLimited => "Telegram asked us to slow down. Try again shortly.",
        TelegramFailure.Server => "Telegram is having trouble. Try again shortly.",
        TelegramFailure.BadRequest => description ?? "Telegram rejected the message.",
        _ => description ?? "Telegram reported a problem.",
    };
}
