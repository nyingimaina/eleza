# Library reference

```csharp
using Eleza;

var notifier = new TelegramNotifier(new TelegramOptions
{
    BotToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")!,
    ChatId = 123456789,
});
```

## `TelegramOptions`

| Property | Default | Meaning |
|---|---|---|
| `BotToken` | required | The token from BotFather. |
| `ChatId` | null | Default chat; a call can override it. |
| `BaseUrl` | `https://api.telegram.org` | Bot API base; a proxy or a test double. |
| `Timeout` | 15 s | Per HTTP request. |
| `MaxAttempts` | 4 | Total attempts for transient failures. |
| `BaseRetryDelay` | 1 s | First backoff; doubles. |
| `MaxRetryDelay` | 30 s | Cap for backoff and `retry_after`. |
| `ParseMode` | null | `HTML`, `MarkdownV2`, `Markdown` or plain. |
| `Silent` | false | `disable_notification`. |
| `MaxMessageLength` | 4000 | Split threshold; capped at 4096. |
| `SplitLongMessages` | true | Split instead of failing. |

## `TelegramNotifier`

```csharp
Task<TelegramBot> GetMeAsync(CancellationToken ct = default);

Task<TelegramSendResult> SendAsync(
    string text,
    long? chatId = null,
    string? parseMode = null,
    bool? silent = null,
    CancellationToken ct = default);
```

`TelegramSendResult { ChatId, MessageIds, Parts }`. The per-call values override the options. A chat is required
from the call or the options.

## `TelegramSetup` and `TelegramConfigStore`

```csharp
var setup = new TelegramSetup();                 // default per-user config path
var bot = await setup.ValidateAsync(token);      // getMe, sends nothing
var config = await setup.PairAsync(              // waits for the first message
    token,
    progress: message => Console.WriteLine(message),
    timeout: TimeSpan.FromMinutes(3));
```

| Member | Meaning |
|---|---|
| `ValidateAsync(token)` | Asks Telegram who the token belongs to. |
| `PairAsync(token, progress, timeout)` | Validates, deletes a webhook, waits for a message, saves the chat, confirms. |
| `SaveKnown(token, chatId, botUsername)` | Non-interactive pair. |
| `Forget()` | Deletes the saved bot. |
| `Current` / `ConfigPath` | The saved config and the file path. |

`TelegramConfigStore` reads/writes a private JSON file:

```csharp
var store = new TelegramConfigStore();           // or a custom path
var saved = store.Load();                        // null when absent or damaged
store.Save(new TelegramConfig(token, chatId, botUsername));
store.Delete();
```

`TelegramConfig.MaskedToken` is safe to show. The file is restricted to the user (ACL on Windows, `0600` on Unix).

## Buttons, callbacks and polling

`ITelegramApi` is the seam:

```csharp
Task<int> SendMessageAsync(long chatId, string text, string? parseMode, bool silent,
    IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null, CancellationToken ct = default);

Task EditMessageAsync(long chatId, int messageId, string text,
    IReadOnlyList<IReadOnlyList<TelegramButton>>? buttons = null, CancellationToken ct = default);

Task AnswerCallbackAsync(string callbackId, string? text, bool alert, CancellationToken ct);

Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(int? offset, int timeoutSeconds, CancellationToken ct);
```

A question, built from the same pieces the CLI uses:

```csharp
var api = new TelegramHttpApi(token);
var rows = new IReadOnlyList<TelegramButton>[]
{
    new[] { new TelegramButton("Yes", "q:0"), new TelegramButton("No", "q:1") },
};
var messageId = await api.SendMessageAsync(chatId, "Deploy now?", null, false, rows);

int? offset = null;
while (true)
{
    var updates = await api.GetUpdatesAsync(offset, 10, ct);
    foreach (var update in updates.OrderBy(u => u.UpdateId))
    {
        offset = update.UpdateId + 1;
        if (update.Callback is { } press && press.ChatId == chatId && press.MessageId == messageId)
        {
            await api.AnswerCallbackAsync(press.Id, "✓", false, ct);
            await api.EditMessageAsync(chatId, messageId, "Answer: " + press.Data, null, ct);
            return press.Data;
        }
    }
}
```

There is no high-level `AskAsync` in the library: a host that already has a poll loop should own the dispatch. The
CLI's `ask` is the complete implementation for a one-shot process.

## Errors and retries

| Failure | Retried? | Wait |
|---|---|---|
| `Network` | yes | exponential from `BaseRetryDelay` |
| `RateLimited` | yes | `retry_after`, capped |
| `Server` (5xx) | yes | exponential |
| `InvalidToken`, `ChatNotFound`, `Forbidden`, `BadRequest` | no | — |

`TelegramException` has `Kind`, `RetryAfter` and `IsTransient`. Messages never contain the token; the token is in the
request URL, and those URLs are never included.

## Splitting

`MessageSplitter.Split(text, maxLength)`:

- hard limit 4096; default 4000;
- prefers the last newline before the cut;
- never cuts a surrogate pair;
- trims each part and drops empty parts;
- does not understand HTML/Markdown.

## Dependency injection

```csharp
services.AddSingleton(_ => new TelegramNotifier(new TelegramOptions
{
    BotToken = configuration["TELEGRAM_BOT_TOKEN"]
        ?? throw new InvalidOperationException("TELEGRAM_BOT_TOKEN is not set."),
    ChatId = long.Parse(configuration["TELEGRAM_CHAT_ID"]!),
}));
```

Reuse one notifier/`HttpClient`. `TelegramNotifier` is safe to call concurrently.

## Testing

Use a fake `ITelegramApi` and record sends, edits, answers and poll offsets. Do not call Telegram in unit tests.
The repository has 57 tests covering splitting, retries, error mapping, pairing, config storage, buttons, callbacks
and option parsing.

## What it does not do

- Read updates on its own (the host or CLI polls).
- Decide whether an action is allowed.
- Store the token encrypted.
- Edit/delete arbitrary messages beyond the helpers above.
- Guarantee exactly-once delivery.
