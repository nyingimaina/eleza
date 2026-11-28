using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TelegramNotify;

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

    public async Task<int> SendMessageAsync(long chatId, string text, string? parseMode, bool silent, CancellationToken ct)
    {
        var payload = new JsonObject
        {
            ["chat_id"] = chatId,
            ["text"] = text,
            ["disable_web_page_preview"] = true,
            ["disable_notification"] = silent,
        };
        if (!string.IsNullOrWhiteSpace(parseMode)) payload["parse_mode"] = parseMode.Trim();

        using var doc = await CallAsync("sendMessage", payload, ct);
        return doc.RootElement.GetProperty("result").GetProperty("message_id").GetInt32();
    }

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
