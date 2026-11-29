# Pitfalls

The failures that cost the most time. Each has a cause and a fix.

## Bot and chat

### `ChatNotFound` even though the id looks right

A bot cannot start a conversation. A person must press **Start**, or add the bot to the group/channel. Until then
Telegram answers `400 chat not found`.

Fix: open the bot, press Start, then pair/send again. For a channel, make the bot an administrator that can post.

### A chat id is a number, not a username

`--chat @my_channel` is not supported. Groups and channels are negative (`-100…`); a private chat is positive.

Fix: run `eleza setup` once (it discovers the chat), or read `getUpdates` with the token.

### The bot is in the group but cannot post

Groups can restrict bots; a bot may need to be an administrator. `403 Forbidden` means blocked, removed or lacking
rights.

### The token belongs to a different bot

A token identifies one bot. A chat that started bot A is not reachable with bot B's token.

Fix: one bot per application.

## Own-bot setup and config

### The setup waits forever

No message reached the bot. Send `/start` to the bot; the default wait is 180 seconds (`--wait`).

### The setup says `409 Conflict`

Another program is reading the same bot (a webhook does not cause 409; two pollers do). Stop the other reader, then
pair again.

### The token is in the shell history

`--token` is visible in history and process lists.

Fix: prefer `eleza setup` (saved, private config) or `TELEGRAM_BOT_TOKEN`; clear history and `/revoke` the token.

### The config file is readable by others

Eleza restricts the file to the user, but the folder or backup may not be. The token is stored in plain text.

Fix: protect the home directory and backups; rotate with `/revoke` if exposed.

### Pairing the wrong chat

`setup` takes the first message it sees. If several people message the bot, the wrong chat may be saved.

Fix: stop the bot, start a private chat with it, run setup, and send the message yourself. `eleza config` shows the
saved chat.

### Forgetting the bot does not revoke the token

`eleza forget` deletes the local file. The token still works in Telegram.

Fix: `/revoke` in BotFather, then pair the new token.

## The message

### Telegram rejects a long message

Hard limit 4096; the CLI splits at 4000. `--no-split` makes it an error.

### Splitting breaks HTML or Markdown

The splitter is text-aware, not markup-aware. It can cut a tag or an escape; Telegram rejects the part.

Fix: send plain text for long messages, or split formatted messages into complete messages.

### MarkdownV2 needs escaping

`_ * [ ] ( ) ~ ` > # + - = | { } . !` are special. Prefer `HTML` (escape `&`, `<`, `>`) or plain text.

### The message is empty

Telegram does not accept empty text. The CLI exits `2` before calling Telegram.

### A trailing newline changes the message

`echo` adds one; `printf '%s'` does not. Use `printf '%s' "$(cat file)"` when it matters.

### Emoji are split in half

A naive substring can cut a surrogate pair. `MessageSplitter` backs off; use it.

## Delivery

### Duplicates after a timeout

A request can reach Telegram and the response can be lost; a retry sends again. Delivery is at-least-once.

Fix: put a stable id in the text and dedupe on the receiving side, or accept duplicates.

### Rate limits

Telegram limits bots (about 30 messages/second overall, 20/minute to one group). A burst gets `429 retry_after`.

Fix: the notifier retries with that wait; do not add a second aggressive retry loop.

### Ordering is not guaranteed

Concurrent sends can arrive out of order. Send related messages from one task, or include a sequence number.

### Telegram is down

`5xx` is retried, then reported as `Server`. A long outage needs a queue.

### A dead notifier is silent

If Eleza stops, nobody is told.

Fix: send a daily heartbeat and alert when it stops, or monitor the sender's logs.

## Readers and webhooks

### `409 Conflict` from `getUpdates`

A bot can have only one reader. Two `eleza serve` processes, or a serve plus another poller, conflict. A send-only
`eleza send` never reads, so it does not conflict.

### A webhook blocks polling

A webhook and `getUpdates` cannot both be used. `setup` and `serve` remove the webhook at start; another program can
set it again.

## Questions and status menus

### A button press does nothing

The process that sent the question/menu is gone, or the button belongs to an older message. The press is ignored.

Fix: keep `serve` alive with a supervisor; ask again instead of reusing an old button.

### `ask` times out

No answer arrived within `--wait`. The message stays in the chat; a later press is not connected to the process.
Increase `--wait` or ask again.

### Free text goes to the wrong question

With several open questions, the first non-command message wins. Keep one free-text question at a time.

### The buttons are stale after a restart

`serve` sends a new menu on start, but old menus remain. Pressing an old one is ignored because its message id does
not match the current menu. Send `/status` for a fresh one.

### Editing is rate-limited

Do not edit a message in a tight loop; one edit per press is fine. Telegram may reject rapid edits.

### A status button leaks data

The chat is shared. Do not point buttons at endpoints that return secrets, personal data or internal tokens. Use a
read-only endpoint and redact.

### A status button changes state

Buttons fetch a URL. A GET must not deploy, delete or approve. Use `ask` with a confirmed, audited action for that.

### One bot, one reader

Do not run two `serve` processes for the same bot. A `send` is safe alongside a `serve`; a second reader is not.

### The bot is also a personal bridge

If the same token is used by a personal notification bridge that long-polls for replies (a chat bridge, a desktop
notifier, another bot framework), that bridge is a reader too. `ask` and `serve` then get
`409 Conflict: terminated by other getUpdates request`, and questions never receive an answer.

Fix: use a separate bot for interactive commands, or stop the bridge while a question is open. A send-only bridge
does not conflict.

## Host and process

### The CLI is not on `PATH`

Use an absolute path or add its folder to `PATH`.

### Windows: `.exe` versus `.dll`

A self-contained publish is `eleza.exe`; a framework-dependent build is `eleza.dll` and must run through `dotnet`.

### The child process hangs

Close stdin after writing; read stdout and stderr concurrently; set a timeout and kill the process tree.

### The host parses stderr as JSON

JSON goes to stdout; stderr is for people.

## Security and privacy

### Bot messages are not end-to-end encrypted

Do not send credentials, private keys, source code or personal data.

### Shared machines

Another local user can read a command line and sometimes the environment. Prefer a service account and a protected
env file.

## Operations

### Cron sends duplicates

A failing job that retries can repeat an alert. Add a state file or dedupe key.

### A retry storm

Many hosts retrying at once amplify an outage. Add jitter to your own retries.

### One bot for unrelated apps

A noisy app drowns the others and rotation affects all. Use one bot per application.

### A muted or archived chat

Delivery succeeds and nobody reads it. A notification is not an acknowledgement.
