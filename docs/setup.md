# Setting up your own bot

Eleza does not ship a shared bot. Each person or team creates a bot in Telegram, and Eleza pairs it with one chat.
That keeps messages, the token and the bot's identity under your control.

## 1. Create the bot

1. Open [@BotFather](https://t.me/BotFather) in Telegram.
2. Send `/newbot`.
3. Give it a display name (for example `ShipRight alerts`).
4. Give it a username ending in `bot` (for example `shipright_alerts_bot`).
5. Copy the token BotFather returns. It looks like `123456789:AA...`.

Rights and privacy:

- A bot can message a private chat only after the person has pressed **Start**.
- In a group, the bot must be a member; some groups also need it to be an administrator to post.
- A channel needs the bot as an administrator with the right to post.

## 2. Pair it

```bash
eleza setup
```

The flow:

1. It asks for the token. The token is hidden while you type and is never echoed.
2. It calls `getMe` and shows the bot's username, so a wrong token fails immediately.
3. It removes any webhook from that bot, because a webhook and `getUpdates` cannot both be used.
4. It asks you to send any message to the bot. Send `/start` or `hello`.
5. It reads that message, takes the chat id, saves the pair in a private file, and replies with a confirmation.

The result:

```text
Paired @shipright_alerts_bot with chat 123456789. Config: /home/me/.config/eleza/config.json
```

You can now use `eleza send`, `ask` and `serve` without passing a token or chat.

## 3. Non-interactive setup

For CI, a container or an unattended machine, pass both values:

```bash
eleza setup --token "$TELEGRAM_BOT_TOKEN" --chat "$TELEGRAM_CHAT_ID" --no-test
```

- It validates the token first.
- It saves the pair.
- `--no-test` skips the confirmation message; leave it off to receive one.

If the chat id is unknown, run the interactive `setup` once (or read `getUpdates` with the token) and then store the
result in your secret manager.

## 4. Where the configuration lives

| Platform | Path |
|---|---|
| Windows | `%APPDATA%\eleza\config.json` |
| Linux/macOS | `~/.config/eleza/config.json` |

The file contains the token, the chat id and the bot username. Eleza restricts it to the current user (ACL on
Windows, `0600` on Unix). It is not encrypted; protect the account.

Inspect it without revealing the token:

```bash
eleza config
# Paired with @shipright_alerts_bot, chat 123456789, token ••••AbCd. Saved at ...

eleza config --json
# {"configured":true,"botUsername":"shipright_alerts_bot","chatId":123456789,"tokenMasked":"••••AbCd","path":"..."}
```

Remove it:

```bash
eleza forget
```

`forget` deletes the local file. The token still works in Telegram; run `/revoke` in BotFather to invalidate it
everywhere, then create a new one and pair again.

## 5. Precedence

When a command needs a token or chat:

1. Command-line option (`--token`, `--chat`).
2. Environment (`TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID`).
3. The saved bot.

The saved bot is a default, not a lock. `--token`/`--chat` let one machine talk to several bots.

## 6. Several bots or several machines

- **Several bots:** pair one as the default, and pass `--token`/`--chat` for the others. There is one config file per
  user, so the last `setup` wins as the default.
- **Several machines:** run `setup` on each. A token can be used from more than one sender, but only one process may
  **read** updates (see [pitfalls](pitfalls.md#one-reader)). For a status menu, run exactly one `serve` per bot.

## 7. Verify without sending

```bash
eleza check
# Connected to @shipright_alerts_bot (id 123456789).
```

`check` calls `getMe` only. It is the right first command after rotating a token.

## Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `InvalidToken` | Wrong or revoked token | Copy the token again from BotFather; `/revoke` creates a new one |
| `ChatNotFound` | The bot was never started in that chat | Press Start in the bot, or add it to the group/channel |
| `Forbidden` | The bot is blocked or lacks rights | Unblock it, or make it a group/channel admin |
| Setup waits forever | No message was sent to the bot | Send `/start`; the default wait is 180 seconds (`--wait`) |
| `409 Conflict` | Another reader is polling the same bot | Stop the other `serve`/poller; one reader per bot |
| `getUpdates` fails after a webhook | A webhook is set | `setup`/`serve` remove it; or call `deleteWebhook` |
| The token was pasted into a shell | It may be in history | Clear history and `/revoke` the token |
