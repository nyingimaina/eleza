using System.Text.Json;
using System.Text.Json.Serialization;
using TelegramNotify;
using TelegramNotify.Cli;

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
    Console.Out.WriteLine($"telegram-notify {CliOptions.Version}");
    return 0;
}

if (options.Error is not null) return Fail(options.Json, "Usage", options.Error, 2);

var token = Resolve(options.Token, "TELEGRAM_BOT_TOKEN");
if (string.IsNullOrWhiteSpace(token))
    return Fail(options.Json, "Config", "No bot token. Pass --token or set TELEGRAM_BOT_TOKEN.", 3);

var text = options.Stdin ? Console.In.ReadToEnd() : options.Text;
long? chat = options.ChatId;
if (chat is null && long.TryParse(Environment.GetEnvironmentVariable("TELEGRAM_CHAT_ID"), out var environmentChat))
    chat = environmentChat;

var telegram = new TelegramOptions
{
    BotToken = token,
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

    if (string.IsNullOrWhiteSpace(text)) return Fail(options.Json, "Usage", "There is nothing to send.", 2);
    if (chat is null) return Fail(options.Json, "Config", "No chat id. Pass --chat or set TELEGRAM_CHAT_ID.", 3);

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
catch (Exception ex)
{
    return Fail(options.Json, "Other", ex.Message, 4);
}

static string? Resolve(string? value, string variable) =>
    string.IsNullOrWhiteSpace(value) ? Environment.GetEnvironmentVariable(variable) : value;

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
