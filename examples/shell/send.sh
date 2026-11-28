#!/bin/sh
# Send one message through the CLI. Exits non-zero when Telegram refuses.
set -eu

text="${1:-Hello from telegram-notify}"

printf '%s' "$text" | telegram-notify send --stdin --json
