# Changelog

## [0.2.1] - 2026-11-29

### Fixed

- `serve` stops cleanly on Ctrl+C instead of reporting `A task was canceled.`
- Documents the `409 Conflict` caused by another reader of the same bot (for example a personal chat bridge).

## [0.2.0] - 2026-11-29

### Added

- **Renamed to Eleza**: library `Eleza` (`Eleza.Library`), CLI `eleza`.
- `eleza setup`: create and pair your own bot (validate token, remove webhook, discover the chat, confirm).
- `TelegramSetup` and `TelegramConfigStore`: a private per-user config, masked token, `forget`.
- `eleza ask`: a question with one inline button per option, optional free text, JSON answer, timeout.
- `eleza serve`: a status menu whose buttons fetch URLs, with a Back button and `/status`.
- Inline buttons, message edits and callback answers in the API seam.
- `eleza config` and `eleza forget`.
- Configuration precedence: option, environment, saved bot.
- 57 tests; expanded docs (setup, CLI, interactive, library, pitfalls, integrating).

## [0.1.0] - 2026-11-28

### Added

- `Eleza` library: `TelegramNotifier`, `TelegramOptions`, `MessageSplitter`, `TelegramHttpApi`, the
  `ITelegramApi` seam, `TelegramException` with failure kinds, retry with backoff and rate-limit waits.
- `eleza` CLI: `send` and `check`, stdin, `--json`, `--dry-run`, parse modes, silent delivery, exit codes.
- 37 tests covering splitting, retries, error mapping, request shape and option parsing.
- Documentation: README, CLI reference, library reference, integration guide, pitfalls.
- Rust and shell examples.
