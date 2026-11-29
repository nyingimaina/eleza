# Questions, buttons and the status menu

Eleza can do more than send. `ask` sends a question with one button per option and waits for the answer. `serve`
runs a small menu whose buttons fetch a URL and show the result. Both are one-shot processes with a clear JSON or
exit-code result.

## `ask`

```bash
eleza ask --text "Deploy now?" --option "Yes" --option "No" --json
```

What happens:

1. The question is sent to the paired chat with one inline button per `--option`.
2. Eleza long-polls for updates from that bot.
3. A press on a button is answered (the spinner stops), the question is edited to show the choice, and the command
   prints the answer.
4. `--free-text` also accepts a typed message from the chat as the answer. While the question is open, the next
   non-command message from that chat is taken as the answer.
5. `--wait <seconds>` bounds the wait (10–600, default 180). No answer is exit code `4`.

JSON:

```json
{"ok":true,"answer":{"kind":"option","index":0,"label":"Yes"}}
{"ok":true,"answer":{"kind":"text","text":"ship it after lunch"}}
```

If the process exits before an answer, the question stays in the chat. That is deliberate: a person may answer
later, and a later `ask` would see that press as stale and ignore it. Do not reuse a button from an old question.

### Options and free text

- At least one `--option`, or `--free-text`.
- `--option` may be repeated; each becomes a row with one button.
- Keep labels short (Telegram's button budget); the callback data is `q:<index>` and is not your label.
- `--free-text` accepts any non-command message. If several questions are open at once, do not use free text; the
  first message wins and the second question may never receive an answer.

### When to use it

Good for a deliberate, human decision: deploy now or later, retry a failed build, approve a security fix. Bad for
high-volume questions; each one ties up a process and a reader.

If another program long-polls the same bot (a personal chat bridge, another bot framework), it is a competing reader:
`ask` fails with `409 Conflict` and no answer arrives. Use a separate bot for interactive questions.

## `serve`

```bash
eleza serve --text "ShipRight status" \
  --button "Health=http://127.0.0.1:5300/api/health" \
  --button "Projects=http://127.0.0.1:5300/api/projects" \
  --button "Builds=http://127.0.0.1:5300/api/builds"
```

What happens:

1. It removes any webhook (a webhook blocks `getUpdates`).
2. It sends one menu message with a button per `--button`.
3. It long-polls for updates. A press fetches that button's URL, pretty-prints a JSON body, caps the text at 3500
   characters, and edits the menu message to show the result with a **← Back** button.
4. **← Back** restores the menu.
5. Sending `/status` or `/start` in the chat sends a fresh menu message.
6. `Ctrl+C` stops it.

The label is everything before the first `=`, the URL everything after. The URL must be absolute. A failed fetch is
shown in the message, not thrown.

### Example: ShipRight

On the same machine as ShipRight:

```ini
# /etc/systemd/system/eleza-status.service
[Unit]
Description=Eleza status menu
After=network.target shipright-staging.service

[Service]
Type=simple
EnvironmentFile=/home/ubuntu/shipright-staging/telegram.env
ExecStart=/home/ubuntu/shipright-staging/bin/eleza serve --text "ShipRight status" \
  --button "Health=http://127.0.0.1:5300/api/health" \
  --button "Projects=http://127.0.0.1:5300/api/projects" \
  --button "Builds=http://127.0.0.1:5300/api/builds" \
  --button "Release hello=http://127.0.0.1:5300/api/jit/hello/releases"
Restart=on-failure
RestartSec=5

[Install]
WantedBy=multi-user.target
```

`EnvironmentFile` supplies `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID`. Only one `serve` may run per bot; a
send-only `eleza send` does not read, so it does not conflict.

### Status buttons are read-only by design

A button fetches a URL. Point it at a GET that changes nothing. Do not use `serve` for deploy/rollback buttons
unless the endpoint is authenticated, confirmed and audited; the bot chat is not an authorisation boundary.

## Building blocks (library)

The CLI uses these directly; a host can too:

- `TelegramHttpApi.SendMessageAsync(chatId, text, parseMode, silent, buttons, ct)` — `buttons` is rows of
  `TelegramButton(Text, CallbackData)`.
- `TelegramHttpApi.EditMessageAsync(chatId, messageId, text, buttons, ct)` — an empty keyboard removes the buttons.
- `TelegramHttpApi.AnswerCallbackAsync(callbackId, text, alert, ct)` — stops the client spinner.
- `TelegramHttpApi.GetUpdatesAsync(offset, timeoutSeconds, ct)` — returns `TelegramUpdate` with `Message` and/or
  `Callback`.
- `TelegramSetup` — token validation and chat pairing.

For a long-running host, run one poll loop and dispatch by `Callback.Data`. Do not start a second reader.

## Pitfalls

- **One reader per bot.** Two `serve` processes, or a `serve` plus another `getUpdates` loop, get `409 Conflict` and
  lose updates.
- **Webhooks block polling.** `serve` removes the webhook at start; if another program sets one, polling fails.
- **Callback data is not your label.** It is what Telegram sends back; it must be stable and short.
- **Editing is rate-limited.** Do not edit a message in a tight loop; one edit per press is fine.
- **Old buttons still exist.** A press on an old menu or question is ignored by the current process. Restart the
  menu (or ask again) instead of reusing it.
- **Free text has no correlation.** With several questions open, the first message wins. Keep one free-text
  question at a time.
- **A status endpoint can leak.** The chat is shared; do not fetch URLs that return secrets or personal data.
- **The menu process must stay up.** If it dies, the buttons do nothing until it restarts. Use systemd with
  `Restart=on-failure`.
- **The question may outlive the process.** `ask` exiting on timeout does not remove the message. The person can
  still press it; the press is simply no longer connected to a waiting process.
