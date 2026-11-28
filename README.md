# telegram-notify

A small Telegram notifier for .NET, and a CLI that any language can call. It sends a message to a chat, splits long
text, retries transient failures, and reports failures with a kind you can act on. It does not read updates, run a
webhook, or keep a background loop.

- **Library:** `TelegramNotify` — one `TelegramNotifier`, one `TelegramOptions`, no SDK dependency.
- **CLI:** `telegram-notify` — `send` and `check`, JSON output, exit codes, stdin support.
- **Works from:** C#, F#, PowerShell, Bash, Rust, Python, Go, anything that can start a process.

## Why this exists

It was extracted from the Telegram channel used by DevTeam, keeping the parts that matter for a notification:
a tiny `ITelegramApi` seam, clear failure kinds (`InvalidToken`, `ChatNotFound`, `Forbidden`, `BadRequest`,
`RateLimited`, `Network`, `Server`), rate-limit waits, retry with backoff, and message splitting. Everything that was
specific to DevTeam's decision cards, chats and settings was left behind.

## Build and test

```bash
dotnet build TelegramNotify.slnx -c Release
dotnet test  TelegramNotify.slnx -c Release
```

Publish the CLI as one self-contained file:

```bash
dotnet publish src/TelegramNotify.Cli -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish/linux-x64
# or win-x64, osx-arm64, osx-x64
```

## Quick start

1. Create a bot with [@BotFather](https://t.me/BotFather), then start a chat with it.
2. Put the token and chat id in the environment:

   ```bash
   export TELEGRAM_BOT_TOKEN="123456:ABC..."
   export TELEGRAM_CHAT_ID="123456789"
   ```

3. Check the token without sending anything:

   ```bash
   telegram-notify check
   # Connected to @my_bot (id 123456789).
   ```

4. Send:

   ```bash
   telegram-notify send --text "Deploy finished"
   echo "Build failed" | telegram-notify send --stdin
   ```

## CLI at a glance

```text
telegram-notify send  (--text <text> | --stdin) [options]
telegram-notify check [options]
```

| Option | Meaning |
|---|---|
| `--text <text>` | The message. |
| `--stdin` | Read the message from standard input (wins over `--text`). |
| `--chat <id>` | Chat id. Default `TELEGRAM_CHAT_ID`. |
| `--token <token>` | Bot token. Default `TELEGRAM_BOT_TOKEN`. Prefer the env var. |
| `--parse-mode <mode>` | `HTML`, `MarkdownV2` or `Markdown`. Default plain text. |
| `--silent` | Deliver without a notification sound. |
| `--no-split` | Refuse more than 4000 characters instead of splitting. |
| `--json` | Print a machine-readable result on stdout. |
| `--dry-run` | Show what would be sent; never calls Telegram. |
| `--base-url <url>` | Bot API base. Default `https://api.telegram.org`. |
| `--timeout <seconds>` | Per-request timeout. Default 15. |
| `--max-attempts <n>` | Total attempts for transient failures (1–10). Default 4. |

Exit codes: `0` sent, `2` usage, `3` configuration, `4` Telegram refused, `5` Telegram unreachable.

Machine-readable output:

```json
{"ok":true,"chatId":123456789,"parts":1,"messageIds":[42]}
{"ok":false,"error":{"kind":"RateLimited","message":"Telegram asked us to slow down. Try again shortly.","retryAfterSeconds":9}}
```

## Library at a glance

```csharp
using TelegramNotify;

var notifier = new TelegramNotifier(new TelegramOptions
{
    BotToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")!,
    ChatId = 123456789,
    ParseMode = "HTML",
});

var result = await notifier.SendAsync("<b>Deploy finished</b>");
Console.WriteLine($"{result.Parts} message(s): {string.Join(", ", result.MessageIds)}");
```

See [docs/library.md](docs/library.md) for options, errors, retries and testing.

## From Rust, Python, Go or anything else

Spawn the CLI, write the text to stdin, read JSON from stdout:

```rust
let mut child = Command::new("telegram-notify")
    .args(["send", "--json", "--stdin"])
    .stdin(Stdio::piped())
    .stdout(Stdio::piped())
    .spawn()?;
child.stdin.take().unwrap().write_all(b"Deploy finished")?;
let output = child.wait_with_output()?;
let result: serde_json::Value = serde_json::from_slice(&output.stdout)?;
```

The full example is in [examples/rust](examples/rust).

## Security

- The token is a secret. Prefer `TELEGRAM_BOT_TOKEN` over `--token`, which can appear in a process list or shell
  history.
- The library and CLI never print the token, including in errors. The request URL contains it, so those URLs are
  never included in an exception.
- Telegram bots are not end-to-end encrypted. Do not send secrets, credentials, source code or personal data.
- Use a bot of its own for each application, and revoke a leaked token with `/revoke` in BotFather.

## Pitfalls

Read [docs/pitfalls.md](docs/pitfalls.md) before wiring this into production. The big ones:

- The bot must be started in the chat first, or Telegram returns `ChatNotFound`.
- A chat id is a number; groups and channels are negative (`-100…`).
- One bot can have only one update reader. This CLI never reads updates, so it does not conflict with one.
- 4096 characters is the hard limit; splitting can break HTML/Markdown markup.
- A retry after a timeout can deliver the same message twice.

## Documentation

- [docs/index.md](docs/index.md) — reading order.
- [docs/cli.md](docs/cli.md) — every flag, env var, JSON shape and example.
- [docs/library.md](docs/library.md) — the .NET API and testing.
- [docs/pitfalls.md](docs/pitfalls.md) — the things that bite.
- [docs/integrating.md](docs/integrating.md) — non-.NET hosts and process rules.
- [examples/rust](examples/rust) — a persistent Rust caller.
