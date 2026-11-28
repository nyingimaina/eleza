# Changelog

## [0.1.0] - 2026-11-28

### Added

- `TelegramNotify` library: `TelegramNotifier`, `TelegramOptions`, `MessageSplitter`, `TelegramHttpApi`, the
  `ITelegramApi` seam, `TelegramException` with failure kinds, retry with backoff and rate-limit waits.
- `telegram-notify` CLI: `send` and `check`, stdin, `--json`, `--dry-run`, parse modes, silent delivery, exit codes.
- 37 tests covering splitting, retries, error mapping, request shape and option parsing.
- Documentation: README, CLI reference, library reference, integration guide, pitfalls.
- Rust and shell examples.
