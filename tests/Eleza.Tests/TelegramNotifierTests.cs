using Eleza;
using Xunit;

namespace Eleza.Tests;

public class TelegramNotifierTests
{
    private sealed class FakeApi : ITelegramApi
    {
        public List<(long ChatId, string Text, string? ParseMode, bool Silent)> Sent { get; } = [];
        public Queue<Exception> Failures { get; } = new();
        public TelegramBot Bot { get; set; } = new(7, "test_bot");

        public Task<TelegramBot> GetMeAsync(CancellationToken ct) => Task.FromResult(Bot);

        public Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(int? offset, int timeoutSeconds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TelegramUpdate>>([]);

        public Task<int> SendMessageAsync(long chatId, string text, string? parseMode, bool silent,
            IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null, CancellationToken ct = default)
        {
            if (Failures.Count > 0) throw Failures.Dequeue();
            Sent.Add((chatId, text, parseMode, silent));
            return Task.FromResult(100 + Sent.Count);
        }

        public Task EditMessageAsync(long chatId, int messageId, string text,
            IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task AnswerCallbackAsync(string callbackId, string? text, bool alert, CancellationToken ct) =>
            Task.CompletedTask;

        public Task DeleteWebhookAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private static TelegramOptions Options(long? chat = 42, int maxAttempts = 4) => new()
    {
        BotToken = "123:abc",
        ChatId = chat,
        MaxAttempts = maxAttempts,
        BaseRetryDelay = TimeSpan.FromSeconds(1),
        MaxRetryDelay = TimeSpan.FromSeconds(30),
    };

    private static (TelegramNotifier Notifier, FakeApi Api, List<TimeSpan> Waits) Create(
        TelegramOptions? options = null, FakeApi? api = null)
    {
        var fake = api ?? new FakeApi();
        var waits = new List<TimeSpan>();
        var notifier = new TelegramNotifier(options ?? Options(), fake, (delay, _) =>
        {
            waits.Add(delay);
            return Task.CompletedTask;
        });
        return (notifier, fake, waits);
    }

    [Fact]
    public async Task SendsOneMessage()
    {
        var (notifier, api, _) = Create();

        var result = await notifier.SendAsync("hello");

        Assert.Equal(42, result.ChatId);
        Assert.Single(result.MessageIds);
        Assert.Equal(("hello", (string?)null, false), (api.Sent[0].Text, api.Sent[0].ParseMode, api.Sent[0].Silent));
    }

    [Fact]
    public async Task SplitsLongText()
    {
        var (notifier, api, _) = Create();
        var text = new string('x', 9000);

        var result = await notifier.SendAsync(text);

        Assert.Equal(3, result.Parts);
        Assert.Equal(3, api.Sent.Count);
        Assert.All(api.Sent, message => Assert.True(message.Text.Length <= 4000));
    }

    [Fact]
    public async Task RefusesLongTextWhenSplittingIsOff()
    {
        var (notifier, _, _) = Create(Options() with { SplitLongMessages = false });

        await Assert.ThrowsAsync<TelegramException>(() => notifier.SendAsync(new string('x', 5000)));
    }

    [Fact]
    public async Task RetriesARateLimitAndHonoursTheWait()
    {
        var api = new FakeApi();
        api.Failures.Enqueue(new TelegramException(TelegramFailure.RateLimited, "slow down", TimeSpan.FromSeconds(7)));
        var (notifier, _, waits) = Create(api: api);

        await notifier.SendAsync("hello");

        Assert.Equal([TimeSpan.FromSeconds(7)], waits);
        Assert.Single(api.Sent);
    }

    [Fact]
    public async Task RetriesANetworkFailureWithBackoff()
    {
        var api = new FakeApi();
        api.Failures.Enqueue(new TelegramException(TelegramFailure.Network, "offline"));
        api.Failures.Enqueue(new TelegramException(TelegramFailure.Server, "500"));
        var (notifier, _, waits) = Create(api: api);

        await notifier.SendAsync("hello");

        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)], waits);
    }

    [Fact]
    public async Task DoesNotRetryAnInvalidToken()
    {
        var api = new FakeApi();
        api.Failures.Enqueue(new TelegramException(TelegramFailure.InvalidToken, "no"));
        var (notifier, _, waits) = Create(api: api);

        var error = await Assert.ThrowsAsync<TelegramException>(() => notifier.SendAsync("hello"));

        Assert.Equal(TelegramFailure.InvalidToken, error.Kind);
        Assert.Empty(waits);
    }

    [Fact]
    public async Task GivesUpAfterTheConfiguredAttempts()
    {
        var api = new FakeApi();
        for (var i = 0; i < 10; i++) api.Failures.Enqueue(new TelegramException(TelegramFailure.Network, "offline"));
        var (notifier, _, waits) = Create(Options(maxAttempts: 3), api);

        await Assert.ThrowsAsync<TelegramException>(() => notifier.SendAsync("hello"));

        Assert.Equal(2, waits.Count);
        Assert.Empty(api.Sent);
    }

    [Fact]
    public async Task UsesTheChatFromOptionsAndLetsTheCallOverrideIt()
    {
        var (notifier, api, _) = Create();

        await notifier.SendAsync("one");
        await notifier.SendAsync("two", chatId: -100123);

        Assert.Equal(42, api.Sent[0].ChatId);
        Assert.Equal(-100123, api.Sent[1].ChatId);
    }

    [Fact]
    public async Task RequiresAChat()
    {
        var (notifier, _, _) = Create(Options(chat: null));

        var error = await Assert.ThrowsAsync<TelegramException>(() => notifier.SendAsync("hello"));

        Assert.Equal(TelegramFailure.BadRequest, error.Kind);
    }

    [Fact]
    public async Task PassesParseModeAndSilent()
    {
        var (notifier, api, _) = Create();

        await notifier.SendAsync("<b>hi</b>", parseMode: "HTML", silent: true);

        Assert.Equal("HTML", api.Sent[0].ParseMode);
        Assert.True(api.Sent[0].Silent);
    }

    [Fact]
    public async Task ReportsTheBot()
    {
        var (notifier, _, _) = Create();

        var bot = await notifier.GetMeAsync();

        Assert.Equal(7, bot.Id);
        Assert.Equal("test_bot", bot.Username);
    }

    [Fact]
    public void RequiresAToken()
    {
        Assert.Throws<ArgumentException>(() => new TelegramNotifier(Options() with { BotToken = "" }));
    }
}
