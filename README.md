# Eleza

Eleza is a standalone Telegram layer for any application: a **.NET library** and a **CLI**. It sends messages,
creates and pairs **your own bot**, asks questions with inline buttons, and serves a small status menu — with no
Telegram SDK dependency and no shared bot.

- **Library:** `Eleza` (`Eleza.Library`, namespace `Eleza`).
- **CLI:** `eleza` — use it from Rust, Python, Go, shell, CI or a systemd unit.
- **Bot:** each person (or team) creates their own with BotFather; `eleza setup` pairs it.

## Why Eleza

It was extracted from the Telegram layer used by DevTeam, keeping the parts that matter and dropping the rest:

- a tiny `ITelegramApi` seam, so tests never call Telegram;
- failure kinds you can act on (`InvalidToken`, `ChatNotFound`, `Forbidden`, `BadRequest`, `RateLimited`,
  `Network`, `Server`);
- retries with backoff and Telegram's `retry_after`;
- message splitting that never cuts a surrogate pair;
- a guided **own-bot** setup and a private per-user config;
- inline buttons for questions and status, plus a long-poll reader.

It does **not** include DevTeam's project/branch/approval domain types. Eleza is a transport; the host owns the
questions and the status endpoints.

## Features

| Feature | Where |
|---|---|
| Send a message, split long text, retry transient failures | library + `eleza send` |
| Create and pair your own bot, discover the chat | `eleza setup`, `TelegramSetup` |
| Private per-user config, masked token, `forget` | `eleza config` / `eleza forget`, `TelegramConfigStore` |
| Ask a question with one button per option, or free text | `eleza ask` |
| Status menu with quick buttons that fetch URLs | `eleza serve` |
| Validate a token without sending | `eleza check` |
| Use from Rust/Python/Go/shell | the CLI and its JSON/exit codes |

## Download

Self-contained single-file builds (no .NET needed) are on the
[releases page](https://github.com/nyingimaina/eleza/releases):

| Platform | Asset |
|---|---|
| Linux x64 | `eleza-linux-x64` |
| Windows x64 | `eleza-win-x64.exe` |

Verify with `SHA256SUMS`, then `chmod +x eleza-linux-x64` and put it on `PATH` as `eleza`.

## Build and test

```bash
dotnet build Eleza.slnx -c Release
dotnet test  Eleza.slnx -c Release
```

Publish the CLI as one self-contained file:

```bash
dotnet publish src/Eleza.Cli -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish/linux-x64
# or win-x64, osx-arm64, osx-x64
```

## Create your own bot

1. In Telegram, open [@BotFather](https://t.me/BotFather).
2. Send `/newbot`, choose a name and a username.
3. Copy the token (it looks like `123456:ABC...`).
4. Run:

   ```bash
   eleza setup
   ```

   Paste the token when asked (it is hidden). Then send any message to your new bot. Eleza reads that first
   message, discovers the chat, saves it privately, and replies with a confirmation.

The token never comes from a shared bot and is never printed. It is stored in:

- Windows: `%APPDATA%\eleza\config.json`
- Linux/macOS: `~/.config/eleza/config.json`

The file is restricted to your user. `eleza config` shows the bot and a masked token. `eleza forget` removes it.

For scripts, skip the prompt:

```bash
eleza setup --token "$TELEGRAM_BOT_TOKEN" --chat "$TELEGRAM_CHAT_ID" --no-test
```

## CLI at a glance

```text
eleza setup [--token <token>] [--chat <id>] [--no-test] [--wait <seconds>]
eleza send  (--text <text> | --stdin) [options]
eleza ask   (--text <question> | --stdin) --option <label> [--option <label> ...] [--free-text]
eleza serve --button "Label=URL" [--button ...] [--text "<menu title>"]
eleza check [options]
eleza config
eleza forget
```

Examples:

```bash
eleza send --text "Deploy finished"
echo "Build failed" | eleza send --stdin

# ask a question; get the answer on stdout as JSON
eleza ask --text "Deploy now?" --option "Yes" --option "No" --json

# a question that also accepts a typed answer
eleza ask --text "Anything to add?" --free-text --wait 300

# a status menu; each button fetches a URL
eleza serve --text "ShipRight status" \
  --button "Health=http://127.0.0.1:5300/api/health" \
  --button "Projects=http://127.0.0.1:5300/api/projects" \
  --button "Builds=http://127.0.0.1:5300/api/builds"
```

`ask` prints, for example:

```json
{"ok":true,"answer":{"kind":"option","index":0,"label":"Yes"}}
{"ok":true,"answer":{"kind":"text","text":"ship it after lunch"}}
```

Exit codes: `0` success, `2` usage, `3` configuration, `4` Telegram refused / no answer, `5` unreachable.

## Library

```csharp
using Eleza;

var notifier = new TelegramNotifier(new TelegramOptions
{
    BotToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")!,
    ChatId = 123456789,
    ParseMode = "HTML",
});

var result = await notifier.SendAsync("<b>Deploy finished</b>");
Console.WriteLine($"{result.Parts} message(s): {string.Join(", ", result.MessageIds)}");
```

Pairing:

```csharp
var setup = new TelegramSetup();
var bot = await setup.ValidateAsync(token);
var config = await setup.PairAsync(token, Console.WriteLine);
```

See [docs/library.md](docs/library.md).

## From another language

Spawn the CLI and read JSON:

```rust
let mut child = Command::new("eleza")
    .args(["send", "--json", "--stdin"])
    .stdin(Stdio::piped())
    .stdout(Stdio::piped())
    .spawn()?;
child.stdin.take().unwrap().write_all(b"Deploy finished")?;
let output = child.wait_with_output()?;
let result: serde_json::Value = serde_json::from_slice(&output.stdout)?;
```

Full examples: [examples/rust](examples/rust), [examples/shell](examples/shell).

## Security

- Prefer `TELEGRAM_BOT_TOKEN` or `eleza setup` over `--token`; arguments are visible in process lists.
- Eleza never prints the token, including on errors.
- Telegram bots are not end-to-end encrypted. Do not send secrets, credentials, source code or personal data.
- Use one bot per application; revoke a leaked token with `/revoke` in BotFather.

## Pitfalls

Read [docs/pitfalls.md](docs/pitfalls.md). The big ones:

- The bot must be started in the chat, or Telegram returns `ChatNotFound`.
- A chat id is a number; groups/channels are negative (`-100…`).
- One bot can have only one update reader; do not run two `eleza serve` processes on the same bot.
- `ask` and `serve` read updates, so a webhook must be removed (`setup` does that; `serve` also does).
- 4096 characters is the hard limit; splitting can break HTML/Markdown.
- A retry after a timeout can deliver the same message twice.
- `serve` buttons carry a URL; do not point them at an endpoint that changes state.

## Documentation

- [docs/index.md](docs/index.md) — reading order.
- [docs/setup.md](docs/setup.md) — create and pair your own bot.
- [docs/cli.md](docs/cli.md) — every command, flag, JSON shape and exit code.
- [docs/interactive.md](docs/interactive.md) — questions, buttons and the status menu.
- [docs/library.md](docs/library.md) — the .NET API.
- [docs/integrating.md](docs/integrating.md) — Rust/Python/Go/shell and process rules.
- [docs/pitfalls.md](docs/pitfalls.md) — what bites.
