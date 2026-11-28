# Library reference

```csharp
using TelegramNotify;

var notifier = new TelegramNotifier(new TelegramOptions
{
    BotToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")!,
    ChatId = 123456789,
});

var result = await notifier.SendAsync("Deploy finished");
```

## `TelegramOptions`

| Property | Default | Meaning |
|---|---|---|
| `BotToken` | required | The token from BotFather. |
| `ChatId` | null | Default chat. A call can override it. |
| `BaseUrl` | `https://api.telegram.org` | Bot API base; useful for a proxy or a test double. |
| `Timeout` | 15 s | Per HTTP request. |
| `MaxAttempts` | 4 | Total attempts for transient failures. |
| `BaseRetryDelay` | 1 s | First backoff wait; doubles. |
| `MaxRetryDelay` | 30 s | Cap for backoff and for Telegram's `retry_after`. |
| `ParseMode` | null | `HTML`, `MarkdownV2`, `Markdown` or null for plain text. |
| `Silent` | false | `disable_notification`. |
| `MaxMessageLength` | 4000 | Split threshold; capped at Telegram's 4096. |
| `SplitLongMessages` | true | Split instead of failing. |

## `TelegramNotifier`

```csharp
public Task<TelegramBot> GetMeAsync(CancellationToken ct = default);

public Task<TelegramSendResult> SendAsync(
    string text,
    long? chatId = null,
    string? parseMode = null,
    bool? silent = null,
    CancellationToken ct = default);
```

`SendAsync` returns `TelegramSendResult { ChatId, MessageIds, Parts }`.

The per-call `chatId`, `parseMode` and `silent` override the options. The chat is required from one of the two.

## Splitting

`MessageSplitter.Split(text, maxLength)` is public if you want the same behaviour elsewhere:

- The hard limit is 4096; the default is 4000.
- It prefers the last newline before the cut.
- It never splits a surrogate pair (emoji).
- It trims trailing whitespace on each part and drops empty parts.
- It does not understand HTML or Markdown. A cut can break markup; send plain text for long messages, or split
  formatted messages into complete units yourself.

`SplitLongMessages = false` makes `SendAsync` throw `BadRequest` when the text is too long.

## Retries

| Failure | Retried? | Wait |
|---|---|---|
| `Network` | yes | exponential backoff from `BaseRetryDelay` |
| `RateLimited` | yes | Telegram's `retry_after`, capped at `MaxRetryDelay` |
| `Server` (5xx) | yes | exponential backoff |
| `InvalidToken` | no | — |
| `ChatNotFound` | no | — |
| `Forbidden` | no | — |
| `BadRequest` | no | — |

`MaxAttempts` counts the first attempt. Two attempts means one retry.

Delivery is at-least-once: a retry after a timeout can produce a duplicate. Add a dedupe key to the text (for
example a build id) if duplicates matter.

## Errors

```csharp
try
{
    await notifier.SendAsync("hi");
}
catch (TelegramException ex) when (ex.Kind == TelegramFailure.Network)
{
    // retry later
}
catch (TelegramException ex)
{
    // fix the token, chat, rights or message
}
```

`TelegramException` has `Kind`, `RetryAfter` (when Telegram named one) and `IsTransient`.

Messages are written for a person and never contain the token. The token is in the request URL, and those URLs are
never included in an exception.

## The API seam

`TelegramNotifier` talks to `ITelegramApi`:

```csharp
public interface ITelegramApi
{
    Task<TelegramBot> GetMeAsync(CancellationToken ct);
    Task<int> SendMessageAsync(long chatId, string text, string? parseMode, bool silent, CancellationToken ct);
    Task DeleteWebhookAsync(CancellationToken ct);
}
```

`TelegramHttpApi` is the real implementation (plain `HttpClient`, no SDK). Tests replace the seam:

```csharp
var api = new FakeTelegramApi();
var notifier = new TelegramNotifier(options, api, (delay, ct) => Task.CompletedTask);
```

The optional delay delegate keeps retry tests instant.

## Dependency injection

```csharp
services.AddSingleton(_ => new TelegramNotifier(new TelegramOptions
{
    BotToken = configuration["TELEGRAM_BOT_TOKEN"]
        ?? throw new InvalidOperationException("TELEGRAM_BOT_TOKEN is not set."),
    ChatId = long.Parse(configuration["TELEGRAM_CHAT_ID"]!),
}));
```

Reuse one `TelegramNotifier`/`HttpClient` for the life of the process. `TelegramNotifier` is safe to call
concurrently; the underlying `HttpClient` is designed for it.

## Cancellation

Pass a `CancellationToken` to stop a send or a retry wait. A cancelled send is not retried.

## What it does not do

- Read updates or run a webhook. Use the Bot API directly if you need replies.
- Edit or delete messages.
- Store a token. Configuration belongs to the host.
- Understand your markup. It sends exactly what you give it.

## Testing

Use a fake `ITelegramApi` and record calls. Do not call Telegram in unit tests: it needs a live token, is rate
limited, and makes tests non-deterministic. The repository has 37 tests covering splitting, retries, error mapping,
request shape and option parsing.
