# Rust example

A minimal caller that spawns `telegram-notify`, writes the message to stdin, and parses the JSON result.

## Build the CLI first

```bash
dotnet publish src/TelegramNotify.Cli -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -o publish/linux-x64
```

Then either put `publish/linux-x64/telegram-notify` on `PATH`, or point the example at it:

```bash
export TELEGRAM_NOTIFY_BIN="$PWD/publish/linux-x64/telegram-notify"
```

## Run

```bash
export TELEGRAM_BOT_TOKEN="123456:ABC..."
export TELEGRAM_CHAT_ID="123456789"
cd examples/rust
cargo run -- "Deploy finished"
```

## Rules this example follows

- Write stdin, then close it (the `ChildStdin` is dropped after `write_all`).
- Read stdout and stderr without blocking on one pipe first (`wait_with_output` does both).
- Treat a non-zero exit as a failure and show the JSON plus stderr.
- Pass the token by environment, not as an argument.
- Do not log the token.

## What to change in a real app

- Add a timeout and kill the process tree if it expires.
- Add a stable id to the text and dedupe on the receiving side (delivery is at-least-once).
- Keep one sender service if you send many messages; the CLI is one process per message.
- Do not retry `4` (Telegram refused); retry `5` (unreachable) with backoff.
