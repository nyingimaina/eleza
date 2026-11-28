# CLI reference

```text
telegram-notify send  (--text <text> | --stdin) [options]
telegram-notify check [options]
telegram-notify --help
telegram-notify --version
```

The CLI is the stable surface for non-.NET hosts. It writes human text to stdout by default, or one JSON object
when `--json` is given. Errors also go to stderr, so a shell can show them while a program parses stdout.

## Commands

### `send`

Sends one logical message. If it is longer than 4000 characters it is split into several Telegram messages, and the
result lists every message id.

- `--text <text>` supplies the message.
- `--stdin` reads the message from standard input. It wins over `--text`.
- Empty or whitespace-only input is a usage error (`2`).

### `check`

Calls Telegram's `getMe` and prints the bot's id and username. It sends nothing and does not need a chat id. Use it
to validate a token after rotating it or when a send fails with `InvalidToken`.

## Options

| Option | Default | Notes |
|---|---|---|
| `--text <text>` | — | The message. |
| `--stdin` | off | Read from stdin; wins over `--text`. |
| `--chat <id>` | `TELEGRAM_CHAT_ID` | Numeric chat id. Groups/channels are negative. |
| `--token <token>` | `TELEGRAM_BOT_TOKEN` | Prefer the env var; an argument can appear in a process list. |
| `--parse-mode <mode>` | plain text | `HTML`, `MarkdownV2` or `Markdown` (case-insensitive). |
| `--silent` | off | `disable_notification`; no sound/vibration. |
| `--no-split` | off | Refuse more than 4000 characters instead of splitting. |
| `--json` | off | One JSON object on stdout. |
| `--dry-run` | off | Resolve and describe the send; never calls Telegram. |
| `--base-url <url>` | `https://api.telegram.org` | For a proxy or test double. |
| `--timeout <seconds>` | `15` | Per HTTP request. |
| `--max-attempts <n>` | `4` | Total attempts for transient failures, 1–10. |
| `--help`, `-h` | — | Print help. |
| `--version` | — | Print the version. |

## Precedence

1. Command-line option.
2. Environment variable (`TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID`).
3. Error.

There is no config file. A file with a token tends to be copied, committed or backed up; the environment is easier to
control per process.

## Chat ids

A chat id is a number:

- A private chat: a positive number.
- A group or supergroup: a negative number, often `-100…`.
- A channel: a negative number.

A bot can only message a chat it has been started in (or, for a channel, added to with the right rights). If the chat
id is right but the bot was never started there, Telegram replies `400 chat not found` and the CLI exits `4` with
`ChatNotFound`.

To discover the id, send the bot a message and read `getUpdates` with a token, or add a helper bot such as
`@userinfobot`. Do not guess ids.

## Input

- `--text` is passed as one argument. Very large messages are better sent with `--stdin`, which avoids shell argument
  limits.
- `--stdin` reads the whole stream as UTF-8. A trailing newline is kept as part of the message unless you trim it:

  ```bash
  printf '%s' "$(cat report.txt)" | telegram-notify send --stdin
  ```

- An empty message is refused. Telegram does not accept an empty `text`.

## Output

### Human (default)

```text
Sent to 123456789 in 2 messages.
Connected to @my_bot (id 123456789).
Would send 1 message(s) to 123456789 (18 characters).
```

### `--json`

Success:

```json
{"ok":true,"chatId":123456789,"parts":2,"messageIds":[42,43]}
```

Dry run:

```json
{"ok":true,"dryRun":true,"chatId":123456789,"parts":1,"characters":18,"silent":false}
```

Check:

```json
{"ok":true,"bot":{"id":123456789,"username":"my_bot"}}
```

Failure:

```json
{"ok":false,"error":{"kind":"ChatNotFound","message":"That chat was not found. Check the chat id and start the bot in that chat first."}}
```

Rate limit adds the wait:

```json
{"ok":false,"error":{"kind":"RateLimited","message":"Telegram asked us to slow down. Try again shortly.","retryAfterSeconds":9}}
```

`kind` is one of `InvalidToken`, `ChatNotFound`, `Forbidden`, `BadRequest`, `RateLimited`, `Network`, `Server`,
`Other`, or `Usage`/`Config` for local mistakes.

The token is never printed.

## Exit codes

| Code | Meaning |
|---|---|
| `0` | Sent, or `check` succeeded. |
| `2` | Bad usage: unknown option, missing text, bad number, unknown command. |
| `3` | Missing configuration: no token or no chat id. |
| `4` | Telegram refused the message (token, chat, rights, markup, rate limit after retries, server). |
| `5` | Telegram could not be reached (network, DNS, timeout). |

A caller should treat `5` as retryable later, `4` as "fix the configuration or message", and `2`/`3` as a bug in the
caller.

## Parse modes

Telegram parses markup only when `parse_mode` is set.

- `HTML` accepts a small tag set (`<b>`, `<i>`, `<u>`, `<s>`, `<code>`, `<pre>`, `<a href="…">`). Escape `&`, `<` and
  `>` in ordinary text.
- `MarkdownV2` requires escaping many characters (`_ * [ ] ( ) ~ ` > # + - = | { } . !`). Prefer HTML unless you
  already have a Markdown renderer that escapes correctly.
- Plain text (the default) is safest for logs, alerts and anything generated.

Splitting happens on the raw string. Splitting HTML or Markdown can cut a tag or an entity in half; if the message is
long and formatted, split it into separate complete messages yourself, or send plain text.

## Long messages

Telegram's hard limit is 4096 characters. The CLI splits at 4000 by default, preferring a newline, and never splits a
surrogate pair (emoji). `--no-split` turns that into an error instead.

Each part is a separate Telegram message. The result's `parts` and `messageIds` tell you how many arrived. There is
no transaction: a failure on part 3 means parts 1–2 were already delivered.

## Retries

Transient failures are retried up to `--max-attempts`:

- `Network` and `Server`: exponential backoff from 1 second, capped at 30 seconds.
- `RateLimited`: Telegram's `retry_after`, capped at 30 seconds.

`InvalidToken`, `ChatNotFound`, `Forbidden` and `BadRequest` are not retried.

A retry after a timeout can deliver the same message twice. Treat delivery as at-least-once, not exactly-once.

## Examples

```bash
# simple
telegram-notify send --text "Deploy finished"

# from a file, without the trailing newline
printf '%s' "$(cat report.txt)" | telegram-notify send --stdin

# silent, formatted, machine-readable
telegram-notify send --text "<b>Done</b>" --parse-mode HTML --silent --json

# check a token without sending
telegram-notify check --json

# fail the shell script when Telegram refuses
telegram-notify send --text "backup failed" || exit 1

# use jq
telegram-notify send --text "hi" --json | jq -r '.messageIds[]'
```

PowerShell:

```powershell
$env:TELEGRAM_BOT_TOKEN = "..."
$env:TELEGRAM_CHAT_ID = "123456789"
"Deploy finished" | telegram-notify send --stdin
```

CI (GitHub Actions):

```yaml
- name: Notify
  env:
    TELEGRAM_BOT_TOKEN: ${{ secrets.TELEGRAM_BOT_TOKEN }}
    TELEGRAM_CHAT_ID: ${{ secrets.TELEGRAM_CHAT_ID }}
  run: telegram-notify send --text "Build ${{ github.run_number }} finished"
```

## Security

- Prefer the environment over `--token`; arguments are visible to other local users and in shell history.
- Do not log the token. The CLI does not.
- Do not send secrets, credentials, source code or personal data; bot messages are not end-to-end encrypted.
- Revoke a leaked token with `/revoke` in BotFather.
