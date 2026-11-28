# Pitfalls

These are the failures that cost the most time. Each one has a cause and a fix.

## Bot and chat

### `ChatNotFound` even though the chat id looks right

A bot cannot start a conversation. A person must press **Start** in the bot's chat first, or add the bot to the group
or channel. Until then Telegram answers `400 chat not found`.

Fix: open the bot in Telegram, press Start, then send again. For a channel, add the bot as an administrator with the
right to post.

### A chat id is a number, not a username

`--chat @my_channel` is not supported; the CLI takes a numeric id. Groups and channels are negative (`-100…`).
A private chat is positive.

Fix: send the bot a message and read `getUpdates`, or use a helper such as `@userinfobot`. Do not guess.

### The bot is in the group but cannot post

Telegram groups can restrict bots. A bot may need to be an administrator, or the group may forbid bots entirely.
`403 Forbidden` means the bot is blocked, removed, or lacks the right.

Fix: check the group's member list and permissions.

### The bot token is for the wrong bot

A token identifies one bot. A chat that started bot A is not reachable with bot B's token.

Fix: use one bot per application, and keep its token with that application.

## Token handling

### The token ends up in shell history or a process list

`--token` is convenient but visible to other local users and in history. Prefer `TELEGRAM_BOT_TOKEN`.

Fix: unset the shell variable when done; rotate the token in BotFather if it was exposed.

### The token is printed in a log

The library and CLI never print it, including on errors. Your host might log the environment or the command line.

Fix: never log the environment wholesale; redact `TELEGRAM_BOT_TOKEN`. Pass the message on stdin, not as an argument,
if the message can contain sensitive text.

### Revoking a token

`/revoke` in BotFather issues a new token and invalidates the old one. Update every host that uses it.

## The message

### Telegram rejects a long message

The hard limit is 4096 characters. The CLI splits at 4000 by default. `--no-split` turns the limit into an error.

Fix: allow splitting, or split into complete messages yourself.

### Splitting breaks HTML or Markdown

The splitter is text-aware, not markup-aware. It can cut `<b>` or a Markdown escape in half, and Telegram rejects the
part.

Fix: send plain text for long messages, or split formatted messages into complete messages before sending.

### MarkdownV2 needs escaping

`MarkdownV2` treats `_ * [ ] ( ) ~ ` > # + - = | { } . !` specially. Unescaped text is rejected.

Fix: prefer `HTML` (escape `&`, `<`, `>`), or plain text. Do not hand-build MarkdownV2 without an escaper.

### The message is empty

Telegram does not accept empty text. The CLI exits `2` before calling Telegram.

Fix: check the input; a command that produced no output should not send.

### A trailing newline changes the message

`echo` adds a newline; `printf '%s'` does not. The newline is part of the message.

Fix: use `printf '%s' "$(cat file)"` when the newline matters.

### Emoji are split in half

A naive `Substring` can cut a surrogate pair. `MessageSplitter` backs off one character when the cut would split one.

Fix: use the provided splitter, or check `char.IsHighSurrogate`.

## Delivery

### Duplicates after a timeout

A request can reach Telegram and the response can be lost. A retry then sends the message again. Delivery is
at-least-once.

Fix: put a stable id in the text (`Build 1234`) and dedupe on the receiving side, or accept duplicates.

### Rate limits

Telegram limits bots (about 30 messages per second overall and 20 per minute to one group). A burst gets `429` with
`retry_after`.

Fix: the notifier retries with that wait; do not add a second aggressive retry loop on top.

### Ordering is not guaranteed

Two concurrent sends can arrive in a different order. The notifier does not serialize calls.

Fix: send related messages from one task, or include a sequence number.

### Telegram is down

`5xx` is retried a few times, then reported as `Server`. A long outage needs a queue or a scheduler.

Fix: treat `5`/`Server` as retryable later; do not block a deployment on a notification.

### A dead notifier is silent

If the notifier stops working, nobody is told. A notification system needs a dead-man's switch.

Fix: send a daily heartbeat and alert when it stops, or monitor the sender's own logs.

## Readers and webhooks

### `409 Conflict` from `getUpdates`

A bot can have only one reader. Two long-pollers (or a webhook plus a poller) conflict.

The CLI never reads updates, so it cannot cause this. If you also run a reader elsewhere, keep it to one.

### A webhook blocks `getUpdates`

If a webhook is set, `getUpdates` fails with `409`. A send-only caller is unaffected; it does not read.

Fix: only delete the webhook if you intend to poll.

## Host and process

### The CLI is not on `PATH`

The error is usually "command not found" or a process start failure.

Fix: use an absolute path (`/opt/telegram-notify/telegram-notify`) or add its folder to `PATH`.

### Windows: `.exe` versus `.dll`

`telegram-notify` published self-contained is `telegram-notify.exe`. The framework-dependent build is
`telegram-notify.dll` and must run through `dotnet`.

Fix: point the host at the executable, or use `dotnet /path/telegram-notify.dll`.

### The child process hangs

If the host opens stdin and never closes it, the CLI waits for the rest of the message.

Fix: write the text, then close stdin. Read stdout and stderr concurrently; a full pipe can deadlock a process that is
waited on first.

### The host parses stderr as JSON

JSON goes to stdout. stderr is for people and contains the same error in words.

Fix: parse stdout, show stderr separately.

### Timeouts and zombies

A host that kills the CLI must kill the process tree and reap it, or the child lingers.

Fix: use a timeout, `Kill(entireProcessTree: true)`, and `WaitForExit`.

## Security and privacy

### Bot messages are not end-to-end encrypted

Telegram stores bot messages on its servers. Do not send credentials, private keys, source code or personal data.

### The message is logged by the host

The CLI does not log the message, but the host might. Treat notification text as sensitive.

### Shared machines

Another local user can read a command line (`ps`) and sometimes the environment. Prefer a service account and a
protected environment file.

## Operations

### Cron sends duplicates

A failing cron job that retries can send the same alert repeatedly. Add a state file or dedupe key.

### A retry storm

Many hosts retrying at once amplify an outage. Add jitter to your own retries; the library's backoff is per message.

### One bot for many unrelated apps

Rotating or revoking affects all of them, and a noisy app drowns the others. Use one bot per application.

### The chat is archived or muted

Delivery succeeds and nobody reads it. A notification is not an acknowledgement.

Fix: use a channel or group people actually watch, and test with `check` and a real message after setup.
