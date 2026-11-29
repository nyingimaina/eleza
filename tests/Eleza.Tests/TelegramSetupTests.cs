using Eleza;
using Xunit;

namespace Eleza.Tests;

public class TelegramSetupTests
{
    private sealed class FakeApi : ITelegramApi
    {
        public Queue<IReadOnlyList<TelegramUpdate>> Updates { get; } = new();
        public List<(long ChatId, string Text)> Sent { get; } = [];
        public int WebhooksDeleted { get; private set; }
        public TelegramBot Bot { get; set; } = new(7, "my_bot");

        public Task<TelegramBot> GetMeAsync(CancellationToken ct) => Task.FromResult(Bot);

        public Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(int? offset, int timeoutSeconds, CancellationToken ct) =>
            Task.FromResult(Updates.Count > 0 ? Updates.Dequeue() : (IReadOnlyList<TelegramUpdate>)[]);

        public Task<int> SendMessageAsync(long chatId, string text, string? parseMode, bool silent,
            IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null, CancellationToken ct = default)
        {
            Sent.Add((chatId, text));
            return Task.FromResult(Sent.Count);
        }

        public Task EditMessageAsync(long chatId, int messageId, string text,
            IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task AnswerCallbackAsync(string callbackId, string? text, bool alert, CancellationToken ct) =>
            Task.CompletedTask;

        public Task DeleteWebhookAsync(CancellationToken ct)
        {
            WebhooksDeleted++;
            return Task.CompletedTask;
        }
    }

    private static (TelegramSetup Setup, FakeApi Api, TelegramConfigStore Store, string Folder) Create()
    {
        var folder = Path.Combine(Path.GetTempPath(), "tg-setup-" + Guid.NewGuid().ToString("N")[..8]);
        var store = new TelegramConfigStore(Path.Combine(folder, "config.json"));
        var api = new FakeApi();
        var setup = new TelegramSetup(store, _ => api, (_, _) => Task.CompletedTask);
        return (setup, api, store, folder);
    }

    [Fact]
    public async Task Pair_SavesTheChatAndConfirms()
    {
        var (setup, api, store, folder) = Create();
        try
        {
            api.Updates.Enqueue([new TelegramUpdate(1, new TelegramMessage(42, 10, 42, "hello"), null)]);

            var config = await setup.PairAsync("123:abc", timeout: TimeSpan.FromSeconds(10));

            Assert.Equal(42, config.ChatId);
            Assert.Equal("my_bot", config.BotUsername);
            Assert.Equal(1, api.WebhooksDeleted);
            Assert.Contains(api.Sent, sent => sent.ChatId == 42 && sent.Text.Contains("paired"));
            Assert.Equal(42, store.Load()!.ChatId);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task Pair_WithNoMessage_TimesOut()
    {
        var (setup, _, _, folder) = Create();
        try
        {
            var error = await Assert.ThrowsAsync<TelegramException>(
                () => setup.PairAsync("123:abc", timeout: TimeSpan.Zero));

            Assert.Contains("No message", error.Message);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task Validate_ReturnsTheBot()
    {
        var (setup, _, _, folder) = Create();
        try
        {
            var bot = await setup.ValidateAsync("123:abc");
            Assert.Equal("my_bot", bot.Username);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void SaveKnown_WritesTheConfig_AndForgetRemovesIt()
    {
        var (setup, _, store, folder) = Create();
        try
        {
            var config = setup.SaveKnown("123:abc", -100123, "my_bot");
            Assert.Equal(-100123, config.ChatId);
            Assert.NotNull(store.Load());

            setup.Forget();
            Assert.Null(store.Load());
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task AnEmptyTokenIsRejected()
    {
        var (setup, _, _, folder) = Create();
        try
        {
            await Assert.ThrowsAsync<TelegramException>(() => setup.ValidateAsync(""));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
