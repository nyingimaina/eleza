# Eleza documentation

Eleza is a standalone Telegram layer: a .NET library and an `eleza` CLI. It sends messages, pairs a bot you create,
asks questions with buttons, and serves a status menu. It owns transport, retries, splitting, pairing and a private
config; the host owns prompts, decisions and status endpoints.

## Reading order

1. [README](../README.md) — what it is and the quick start.
2. [Setup](setup.md) — create and pair your own bot.
3. [CLI](cli.md) — every command, flag, JSON shape and exit code.
4. [Interactive](interactive.md) — questions, buttons and the status menu.
5. [Library](library.md) — the .NET API, retries, errors and testing.
6. [Integrating](integrating.md) — Rust, Python, Go, shell and process rules.
7. [Pitfalls](pitfalls.md) — the failures that are easy to cause and hard to see.

## What Eleza does not do

- It does not decide whether a deploy, a rollback or a security fix is allowed.
- It does not host a shared bot; each person creates one.
- It does not store the token encrypted; the config file is restricted to the user.
- It does not retry a refused message (`InvalidToken`, `ChatNotFound`, `Forbidden`, `BadRequest`).
- It does not guarantee exactly-once delivery.

## Ground rules

- No Telegram SDK in the library; the Bot API is plain `HttpClient`.
- The token is never printed, logged or put in an exception.
- One reader per bot; send-only callers never read.
- Tests use a fake `ITelegramApi`; they never call Telegram.
- Long messages are split; a surrogate pair is never cut.
