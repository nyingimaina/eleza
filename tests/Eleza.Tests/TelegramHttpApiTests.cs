using System.Net;
using System.Text;
using System.Text.Json;
using Eleza;
using Xunit;

namespace Eleza.Tests;

public class TelegramHttpApiTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Uri = request.RequestUri;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return respond(request);
        }
    }

    private static (TelegramHttpApi Api, Handler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new Handler(respond);
        return (new TelegramHttpApi("123:secret", new HttpClient(handler)), handler);
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task SendsChatIdAndText()
    {
        var (api, handler) = Create(_ => Json("""{"ok":true,"result":{"message_id":42}}"""));

        var id = await api.SendMessageAsync(42, "hello", null, false, buttons: null, ct: default);

        Assert.Equal(42, id);
        var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal(42, body.RootElement.GetProperty("chat_id").GetInt64());
        Assert.Equal("hello", body.RootElement.GetProperty("text").GetString());
        Assert.True(body.RootElement.GetProperty("disable_web_page_preview").GetBoolean());
        Assert.Contains("/bot123:secret/sendMessage", handler.Uri!.ToString());
    }

    [Fact]
    public async Task SendsParseModeAndSilent()
    {
        var (api, handler) = Create(_ => Json("""{"ok":true,"result":{"message_id":1}}"""));

        await api.SendMessageAsync(42, "<b>hi</b>", "HTML", true, buttons: null, ct: default);

        var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("HTML", body.RootElement.GetProperty("parse_mode").GetString());
        Assert.True(body.RootElement.GetProperty("disable_notification").GetBoolean());
    }

    [Fact]
    public async Task MapsAnInvalidTokenWithoutLeakingIt()
    {
        var (api, _) = Create(_ => Json("""{"ok":false,"description":"Unauthorized"}""", HttpStatusCode.Unauthorized));

        var error = await Assert.ThrowsAsync<TelegramException>(() => api.GetMeAsync(default));

        Assert.Equal(TelegramFailure.InvalidToken, error.Kind);
        Assert.DoesNotContain("123:secret", error.Message);
    }

    [Fact]
    public async Task MapsARateLimitAndItsWait()
    {
        var (api, _) = Create(_ => Json(
            """{"ok":false,"description":"Too Many Requests","parameters":{"retry_after":9}}""",
            HttpStatusCode.TooManyRequests));

        var error = await Assert.ThrowsAsync<TelegramException>(() => api.SendMessageAsync(42, "hi", null, false, buttons: null, ct: default));

        Assert.Equal(TelegramFailure.RateLimited, error.Kind);
        Assert.Equal(TimeSpan.FromSeconds(9), error.RetryAfter);
    }

    [Fact]
    public async Task MapsAChatThatWasNotFound()
    {
        var (api, _) = Create(_ => Json(
            """{"ok":false,"description":"Bad Request: chat not found"}""",
            HttpStatusCode.BadRequest));

        var error = await Assert.ThrowsAsync<TelegramException>(() => api.SendMessageAsync(42, "hi", null, false, buttons: null, ct: default));

        Assert.Equal(TelegramFailure.ChatNotFound, error.Kind);
    }

    [Fact]
    public async Task MapsANetworkFailureWithoutLeakingTheToken()
    {
        var (api, _) = Create(_ => throw new HttpRequestException("the network is down"));

        var error = await Assert.ThrowsAsync<TelegramException>(() => api.GetMeAsync(default));

        Assert.Equal(TelegramFailure.Network, error.Kind);
        Assert.DoesNotContain("123:secret", error.Message);
    }

    [Fact]
    public async Task ReadsTheBot()
    {
        var (api, _) = Create(_ => Json("""{"ok":true,"result":{"id":7,"username":"test_bot"}}"""));

        var bot = await api.GetMeAsync(default);

        Assert.Equal(7, bot.Id);
        Assert.Equal("test_bot", bot.Username);
    }

    [Fact]
    public async Task ReadsACallback()
    {
        var (api, _) = Create(_ => Json(
            """{"ok":true,"result":[{"update_id":3,"callback_query":{"id":"cb","from":{"id":42},"data":"q:0","message":{"message_id":5,"chat":{"id":42}}}}]}"""));

        var updates = await api.GetUpdatesAsync(null, 5, default);

        Assert.Single(updates);
        Assert.Equal("q:0", updates[0].Callback!.Data);
        Assert.Equal(5, updates[0].Callback!.MessageId);
    }

    [Fact]
    public async Task EditsAMessageAndAnswersACallback()
    {
        var (api, handler) = Create(_ => Json("""{"ok":true,"result":{}}"""));

        await api.EditMessageAsync(42, 5, "changed", new[] { new[] { new TelegramButton("Back", "m") } }, default);
        Assert.Contains("editMessageText", handler.Uri!.ToString());
        Assert.Contains("\"message_id\":5", handler.Body);
        Assert.Contains("Back", handler.Body);

        await api.AnswerCallbackAsync("cb", "done", true, default);
        Assert.Contains("answerCallbackQuery", handler.Uri!.ToString());
        Assert.Contains("\"show_alert\":true", handler.Body);
    }

    [Fact]
    public async Task ReadsUpdates()
    {
        var (api, _) = Create(_ => Json(
            """{"ok":true,"result":[{"update_id":9,"message":{"message_id":3,"chat":{"id":42},"from":{"id":42},"text":"hi"}}]}"""));

        var updates = await api.GetUpdatesAsync(null, 5, default);

        Assert.Single(updates);
        Assert.Equal(9, updates[0].UpdateId);
        Assert.Equal(42, updates[0].Message!.ChatId);
        Assert.Equal("hi", updates[0].Message.Text);
    }

    [Fact]
    public async Task DeletesTheWebhook()
    {
        var (api, handler) = Create(_ => Json("""{"ok":true,"result":true}"""));

        await api.DeleteWebhookAsync(default);

        Assert.Contains("/deleteWebhook", handler.Uri!.ToString());
    }
}
