using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Eleza;
using Eleza.Cli;

var options = CliOptions.Parse(args);
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
};

if (options.ShowHelp)
{
    Console.Out.WriteLine(CliOptions.Help);
    return 0;
}

if (options.ShowVersion)
{
    Console.Out.WriteLine($"eleza {CliOptions.Version}");
    return 0;
}

if (options.Error is not null) return Fail(options.Json, "Usage", options.Error, 2);

var store = new TelegramConfigStore();
var saved = store.Load();

if (options.Command == "config")
{
    if (options.Json)
        WriteJson(new
        {
            configured = saved is { Paired: true },
            botUsername = saved?.BotUsername,
            chatId = saved?.ChatId,
            tokenMasked = saved?.MaskedToken,
            path = store.FilePath,
        });
    else if (saved is { Paired: true })
        Console.Out.WriteLine($"Paired with @{saved.BotUsername}, chat {saved.ChatId}, token {saved.MaskedToken}. Saved at {store.FilePath}.");
    else
        Console.Out.WriteLine($"No bot is saved. Run: eleza setup");
    return 0;
}

if (options.Command == "forget")
{
    store.Delete();
    if (options.Json) WriteJson(new { ok = true, path = store.FilePath });
    else Console.Out.WriteLine("Removed the saved bot from this computer. The token still works in Telegram; revoke it with /revoke in BotFather if needed.");
    return 0;
}

if (options.Command == "setup")
{
    var setup = new TelegramSetup(store);
    var token = string.IsNullOrWhiteSpace(options.Token) ? ReadSecret("Bot token: ") : options.Token.Trim();
    if (string.IsNullOrWhiteSpace(token)) return Fail(options.Json, "Config", "No bot token was entered.", 3);

    try
    {
        var bot = await setup.ValidateAsync(token);
        if (options.ChatId is { } knownChat)
        {
            setup.SaveKnown(token, knownChat, bot.Username);
            if (!options.NoTest)
            {
                var notifier = new TelegramNotifier(new TelegramOptions { BotToken = token, ChatId = knownChat });
                await notifier.SendAsync("✓ eleza is set up with this chat.");
            }
            if (options.Json)
                WriteJson(new { ok = true, bot = new { id = bot.Id, username = bot.Username }, chatId = knownChat, configPath = store.FilePath });
            else
                Console.Out.WriteLine($"Saved @{bot.Username} with chat {knownChat}. Config: {store.FilePath}");
            return 0;
        }

        Console.Error.WriteLine("Create your own bot:");
        Console.Error.WriteLine("  1. In Telegram, open @BotFather.");
        Console.Error.WriteLine("  2. Send /newbot and answer its two questions.");
        Console.Error.WriteLine("  3. Copy the token it gives you (it looks like 123456:ABC...).");
        Console.Error.WriteLine("The token is hidden while you type. It is saved in a private file on this computer.");
        Console.Error.WriteLine();

        var config = await setup.PairAsync(token, message => Console.Error.WriteLine(message), TimeSpan.FromSeconds(options.WaitSeconds));
        if (options.Json)
            WriteJson(new { ok = true, bot = new { id = bot.Id, username = bot.Username }, chatId = config.ChatId, configPath = store.FilePath });
        else
            Console.Out.WriteLine($"Paired @{bot.Username} with chat {config.ChatId}. Config: {store.FilePath}");
        return 0;
    }
    catch (TelegramException ex)
    {
        return Fail(options.Json, ex.Kind.ToString(), ex.Message, ex.Kind == TelegramFailure.Network ? 5 : 4, ex.RetryAfter);
    }
}

var resolvedToken = Resolve(options.Token, "TELEGRAM_BOT_TOKEN") ?? saved?.BotToken;
if (string.IsNullOrWhiteSpace(resolvedToken))
    return Fail(options.Json, "Config", "No bot token. Run setup, pass --token, or set TELEGRAM_BOT_TOKEN.", 3);

var text = options.Stdin ? Console.In.ReadToEnd() : options.Text;
long? chat = options.ChatId;
if (chat is null && long.TryParse(Environment.GetEnvironmentVariable("TELEGRAM_CHAT_ID"), out var environmentChat))
    chat = environmentChat;
chat ??= saved?.ChatId;

var telegram = new TelegramOptions
{
    BotToken = resolvedToken,
    ChatId = chat,
    BaseUrl = options.BaseUrl,
    Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
    MaxAttempts = options.MaxAttempts,
    ParseMode = options.ParseMode,
    Silent = options.Silent,
    SplitLongMessages = !options.NoSplit,
};

try
{
    if (options.Command == "check")
    {
        var bot = await new TelegramNotifier(telegram).GetMeAsync();
        if (options.Json) WriteJson(new { ok = true, bot = new { id = bot.Id, username = bot.Username } });
        else Console.Out.WriteLine($"Connected to @{bot.Username} (id {bot.Id}).");
        return 0;
    }

    if (options.Command == "ask")
    {
        if (chat is null) return Fail(options.Json, "Config", "No chat id. Run setup, pass --chat, or set TELEGRAM_CHAT_ID.", 3);
        return await AskAsync(resolvedToken, chat.Value, text ?? string.Empty, options);
    }

    if (options.Command == "serve")
    {
        if (chat is null) return Fail(options.Json, "Config", "No chat id. Run setup, pass --chat, or set TELEGRAM_CHAT_ID.", 3);
        return await ServeAsync(resolvedToken, chat.Value, options);
    }

    if (string.IsNullOrWhiteSpace(text)) return Fail(options.Json, "Usage", "There is nothing to send.", 2);
    if (chat is null) return Fail(options.Json, "Config", "No chat id. Run setup, pass --chat, or set TELEGRAM_CHAT_ID.", 3);

    if (options.DryRun)
    {
        var parts = options.NoSplit
            ? (text.Length <= MessageSplitter.DefaultMaxLength
                ? 1
                : throw new TelegramException(TelegramFailure.BadRequest,
                    $"The message is {text.Length} characters; Telegram accepts at most {MessageSplitter.DefaultMaxLength} when splitting is off."))
            : MessageSplitter.Split(text).Count;

        if (options.Json)
            WriteJson(new { ok = true, dryRun = true, chatId = chat, parts, characters = text.Length, parseMode = options.ParseMode, silent = options.Silent });
        else
            Console.Out.WriteLine($"Would send {parts} message(s) to {chat} ({text.Length} characters).");
        return 0;
    }

    var result = await new TelegramNotifier(telegram).SendAsync(text, chat, options.ParseMode, options.Silent);
    if (options.Json)
        WriteJson(new { ok = true, chatId = result.ChatId, parts = result.Parts, messageIds = result.MessageIds });
    else
        Console.Out.WriteLine($"Sent to {result.ChatId} in {result.Parts} message{(result.Parts == 1 ? "" : "s")}.");
    return 0;
}
catch (TelegramException ex)
{
    return Fail(options.Json, ex.Kind.ToString(), ex.Message, ex.Kind == TelegramFailure.Network ? 5 : 4, ex.RetryAfter);
}
catch (OperationCanceledException)
{
    // Ctrl+C is how serve is stopped; it is not a failure.
    if (!options.Json) Console.Out.WriteLine("Stopped.");
    return 0;
}
catch (Exception ex)
{
    return Fail(options.Json, "Other", ex.Message, 4);
}

static string? Resolve(string? value, string variable) =>
    string.IsNullOrWhiteSpace(value) ? Environment.GetEnvironmentVariable(variable) : value;

async Task<int> AskAsync(string token, long chatId, string question, CliOptions options)
{
    if (string.IsNullOrWhiteSpace(question))
        return Fail(options.Json, "Usage", "There is no question to ask.", 2);

    var api = new TelegramHttpApi(token, timeout: TimeSpan.FromSeconds(35));
    var buttons = options.Options
        .Select((label, index) => new[] { new TelegramButton(label, $"q:{index}") })
        .ToList();

    var messageId = await api.SendMessageAsync(chatId, question, options.ParseMode, options.Silent,
        buttons.Count > 0 ? buttons : null);

    var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(options.WaitSeconds);
    int? offset = null;

    while (DateTimeOffset.UtcNow < deadline)
    {
        var updates = await api.GetUpdatesAsync(offset, 5, CancellationToken.None);
        foreach (var update in updates.OrderBy(item => item.UpdateId))
        {
            offset = update.UpdateId + 1;

            if (update.Callback is { } callback && callback.ChatId == chatId && callback.MessageId == messageId
                && callback.Data is { } data && data.StartsWith("q:", StringComparison.Ordinal))
            {
                if (!int.TryParse(data[2..], out var index) || index < 0 || index >= options.Options.Count) continue;
                var label = options.Options[index];
                await api.AnswerCallbackAsync(callback.Id, $"✓ {label}", false, CancellationToken.None);
                await api.EditMessageAsync(chatId, messageId, $"{question}\n\n✓ Answer: {label}", null, CancellationToken.None);
                if (options.Json) WriteJson(new { ok = true, answer = new { kind = "option", index, label } });
                else Console.Out.WriteLine($"Answer: {label}");
                return 0;
            }

            if (options.FreeText && update.Message is { } message && message.ChatId == chatId
                && !string.IsNullOrWhiteSpace(message.Text) && !message.Text.StartsWith('/'))
            {
                await api.EditMessageAsync(chatId, messageId, $"{question}\n\n✓ Answer: {message.Text}", null, CancellationToken.None);
                if (options.Json) WriteJson(new { ok = true, answer = new { kind = "text", text = message.Text } });
                else Console.Out.WriteLine($"Answer: {message.Text}");
                return 0;
            }
        }

        await Task.Delay(1000);
    }

    return Fail(options.Json, "Other", "No answer arrived before the timeout.", 4);
}

async Task<int> ServeAsync(string token, long chatId, CliOptions options)
{
    var items = new List<(string Label, string Url)>();
    foreach (var raw in options.Buttons)
    {
        var equals = raw.IndexOf('=');
        if (equals <= 0 || equals == raw.Length - 1)
            return Fail(options.Json, "Usage", $"--button must be \"Label=URL\" (got '{raw}').", 2);
        var label = raw[..equals].Trim();
        var url = raw[(equals + 1)..].Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out _))
            return Fail(options.Json, "Usage", $"The URL for '{label}' is not absolute.", 2);
        items.Add((label, url));
    }

    var api = new TelegramHttpApi(token, timeout: TimeSpan.FromSeconds(35));
    await api.DeleteWebhookAsync(CancellationToken.None);

    var rows = items.Select((item, index) => new[] { new TelegramButton(item.Label, $"s:{index}") }).ToList();
    var menuText = string.IsNullOrWhiteSpace(options.Text) ? "Status" : options.Text!;
    var menuId = await api.SendMessageAsync(chatId, menuText, null, false, rows);

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    int? offset = null;

    while (!cts.IsCancellationRequested)
    {
        try
        {
            var updates = await api.GetUpdatesAsync(offset, 10, cts.Token);
            foreach (var update in updates.OrderBy(item => item.UpdateId))
            {
                offset = update.UpdateId + 1;

                if (update.Callback is { } callback && callback.ChatId == chatId && callback.MessageId == menuId
                    && callback.Data is { } data)
                {
                    if (data == "m")
                    {
                        await api.AnswerCallbackAsync(callback.Id, null, false, cts.Token);
                        await api.EditMessageAsync(chatId, menuId, menuText, rows, cts.Token);
                    }
                    else if (data.StartsWith("s:", StringComparison.Ordinal)
                             && int.TryParse(data[2..], out var index) && index >= 0 && index < items.Count)
                    {
                        var item = items[index];
                        await api.AnswerCallbackAsync(callback.Id, $"Reading {item.Label}…", false, cts.Token);
                        var body = await FetchAsync(http, item.Url, cts.Token);
                        await api.EditMessageAsync(chatId, menuId, $"{item.Label}\n\n{body}",
                            new[] { new[] { new TelegramButton("← Back", "m") } }, cts.Token);
                    }
                }
                else if (update.Message is { } message && message.ChatId == chatId
                         && (message.Text == "/status" || message.Text == "/start"))
                {
                    await api.SendMessageAsync(chatId, menuText, null, false, rows, cts.Token);
                }
            }

            await Task.Delay(1000, cts.Token);
        }
        catch (OperationCanceledException) { break; }
        catch (TelegramException ex) when (ex.IsTransient)
        {
            try { await Task.Delay(2000, cts.Token); }
            catch (OperationCanceledException) { break; }
        }
    }

    return 0;
}

async Task<string> FetchAsync(HttpClient http, string url, CancellationToken ct)
{
    try
    {
        var body = await http.GetStringAsync(url, ct);
        try
        {
            using var doc = JsonDocument.Parse(body);
            body = JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException) { /* not JSON: show it as it is */ }
        return body.Length <= 3500 ? body : body[..3499] + "…";
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
        return "Could not read it: " + ex.Message;
    }
}

string ReadSecret(string prompt)
{
    Console.Error.Write(prompt);
    if (Console.IsInputRedirected) return (Console.ReadLine() ?? string.Empty).Trim();

    var value = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) { Console.Error.WriteLine(); break; }
        if (key.Key == ConsoleKey.Backspace) { if (value.Length > 0) value.Length--; continue; }
        if (!char.IsControl(key.KeyChar)) value.Append(key.KeyChar);
    }
    return value.ToString().Trim();
}

int Fail(bool json, string kind, string message, int exitCode, TimeSpan? retryAfter = null)
{
    if (json)
        WriteJson(new
        {
            ok = false,
            error = new { kind, message, retryAfterSeconds = retryAfter?.TotalSeconds },
        });
    Console.Error.WriteLine(message);
    return exitCode;
}

void WriteJson(object value) => Console.Out.WriteLine(JsonSerializer.Serialize(value, jsonOptions));
