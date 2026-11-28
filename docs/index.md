# Documentation

Read in this order:

1. [README](../README.md) — what it is and the quick start.
2. [CLI](cli.md) — the complete command reference, environment, JSON and exit codes.
3. [Library](library.md) — the .NET API, retries, errors and testing.
4. [Integrating](integrating.md) — Rust, Python, shell, and the process rules for any host.
5. [Pitfalls](pitfalls.md) — the failures that are easy to cause and hard to see.

## The one-paragraph version

`telegram-notify` sends a message to one Telegram chat. It splits text Telegram would reject, retries failures that
may pass (network, rate limit, server), and stops on failures that will not (bad token, wrong chat, forbidden,
malformed message). It never reads updates, so it cannot steal messages from another reader of the same bot. The
library is `TelegramNotify`; the CLI is `telegram-notify`; the CLI is the stable surface for non-.NET hosts.
