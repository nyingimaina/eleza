# CLI reference

Install a self-contained build from the [releases page](https://github.com/nyingimaina/eleza/releases)
(`eleza-linux-x64`, `eleza-win-x64.exe`) or publish your own:

```bash
dotnet publish src/Eleza.Cli -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish/linux-x64
```

```text
eleza setup [--token <token>] [--chat <id>] [--no-test] [--wait <seconds>]
eleza send  (--text <text> | --stdin) [options]
eleza ask   (--text <question> | --stdin) --option <label> [--option <label> ...] [--free-text] [--wait <seconds>]
eleza serve --button "Label=URL" [--button ...] [--text "<menu title>"]
eleza check [options]
eleza config
eleza forget
eleza --help
eleza --version
```

Human text goes to stdout by default. `--json` makes stdout one JSON object. Errors also go to stderr.

## Commands

### `setup`

Creates/pairs your own bot.

- With only `--token` (or no token, prompting hidden input), it calls `getMe`, removes a webhook, waits for a message
  to the bot, saves that chat and sends a confirmation.
- With `--token` and `--chat`, it validates the token, saves the pair, and sends a confirmation unless `--no-test`.
- `--wait <seconds>` bounds the wait for the first message (10–600, default 180).

### `send`

Sends one message. Long text is split at 4000 characters (preferring a newline, never cutting a surrogate pair).
`--stdin` reads the message from standard input and wins over `--text`.

### `ask`

Sends a question with one inline button per `--option` and waits for an answer.

- `--free-text` also accepts a typed message as the answer. While the question is open, the next non-command message
  from the chat is the answer.
- `--wait` bounds the wait (10–600, default 180).
- The question is edited to show the choice and the buttons are removed.
- JSON: `{"ok":true,"answer":{"kind":"option","index":0,"label":"Yes"}}` or
  `{"ok":true,"answer":{"kind":"text","text":"..."}}`.
- No answer is exit `4`.

### `serve`

Runs a status menu.

- One button per `--button "Label=URL"`; the URL must be absolute.
- A press fetches the URL, pretty-prints JSON, caps at 3500 characters, and edits the menu message with the result
  and a **← Back** button. **← Back** restores the menu.
- `/status` or `/start` sends a fresh menu.
- It removes any webhook at start. One `serve` per bot: it is the only reader.
- `--text` is the menu title (default `Status`).
- Runs until `Ctrl+C`; use a process supervisor.

### `check`

Calls `getMe`; sends nothing. Use it after rotating a token. It needs only a token.

### `config`

Shows the saved bot: username, chat id, masked token and the config path. `--json` for machines.

### `forget`

Deletes the saved bot from this computer. The token still exists in Telegram; `/revoke` invalidates it.

## Options

| Option | Default | Notes |
|---|---|---|
| `--text <text>` | — | Message or question. |
| `--stdin` | off | Read from stdin; wins over `--text`. |
| `--chat <id>` | saved bot, then `TELEGRAM_CHAT_ID` | Numeric; groups/channels are negative. |
| `--token <token>` | saved bot, then `TELEGRAM_BOT_TOKEN` | Prefer the saved bot or the env var. |
| `--option <label>` | — | `ask`: one answer button; repeat. |
| `--button "Label=URL"` | — | `serve`: one status button; repeat. |
| `--free-text` | off | `ask`: accept a typed answer. |
| `--parse-mode <mode>` | plain text | `HTML`, `MarkdownV2`, `Markdown`. |
| `--silent` | off | `disable_notification`. |
| `--no-split` | off | Refuse >4000 characters instead of splitting. |
| `--no-test` | off | `setup`: skip the confirmation message with `--chat`. |
| `--wait <seconds>` | 180 | `setup`/`ask` wait; 10–600. |
| `--json` | off | One JSON object on stdout. |
| `--dry-run` | off | Describe the send; never calls Telegram. |
| `--base-url <url>` | `https://api.telegram.org` | Proxy or test double. |
| `--timeout <seconds>` | 15 | Per HTTP request. `serve` uses a longer one internally. |
| `--max-attempts <n>` | 4 | Transient attempts, 1–10. |
| `--help`, `-h` | — | Help. |
| `--version` | — | Version. |

## Configuration

1. Command-line option.
2. Environment (`TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID`).
3. The saved bot.

The saved bot is written by `setup` to:

- Windows: `%APPDATA%\eleza\config.json`
- Linux/macOS: `~/.config/eleza/config.json`

It is restricted to the current user and contains the token in plain text; protect the account. `config` shows the
token masked. `forget` removes the file.

## Output

Success:

```json
{"ok":true,"chatId":123456789,"parts":2,"messageIds":[42,43]}
{"ok":true,"bot":{"id":7,"username":"my_bot"}}
{"ok":true,"answer":{"kind":"option","index":0,"label":"Yes"}}
{"ok":true,"dryRun":true,"chatId":123,"parts":1,"characters":18,"silent":false}
```

Failure:

```json
{"ok":false,"error":{"kind":"ChatNotFound","message":"That chat was not found. ..."}}
```

Kinds: `InvalidToken`, `ChatNotFound`, `Forbidden`, `BadRequest`, `RateLimited`, `Network`, `Server`, `Other`,
`Usage`, `Config`.

## Exit codes

| Code | Meaning |
|---|---|
| `0` | Sent, paired, answered, or check succeeded |
| `2` | Bad usage (a caller bug) |
| `3` | Missing token or chat id (configuration) |
| `4` | Telegram refused, or no answer before the timeout |
| `5` | Telegram unreachable (retry later) |

## Retries

`Network`, `Server` and `RateLimited` are retried up to `--max-attempts` with exponential backoff; a rate limit uses
Telegram's `retry_after`. `InvalidToken`, `ChatNotFound`, `Forbidden` and `BadRequest` are not retried. Delivery is
at-least-once: a retry after a timeout can duplicate a message.

## Examples

```bash
# pair your own bot
eleza setup

# send
eleza send --text "Deploy finished"
printf '%s' "$(cat report.txt)" | eleza send --stdin --silent

# ask
eleza ask --text "Deploy now?" --option "Yes" --option "No" --json
eleza ask --text "Anything to add?" --free-text --wait 300

# status menu
eleza serve --text "ShipRight status" \
  --button "Health=http://127.0.0.1:5300/api/health" \
  --button "Projects=http://127.0.0.1:5300/api/projects"

# inspect / remove
eleza config --json
eleza check --json
eleza forget
```

## Security

- Prefer the saved bot or env over `--token`; arguments are visible in a process list.
- The token is never printed, including on errors.
- Do not point `serve` buttons at endpoints that change state or return secrets.
- Bot messages are not end-to-end encrypted.
- Revoke a leaked token with `/revoke` in BotFather.
