#!/bin/sh
# Send one message through the CLI. Exits non-zero when Telegram refuses.
set -eu

text="${1:-Hello from eleza}"

printf '%s' "$text" | eleza send --stdin --json
