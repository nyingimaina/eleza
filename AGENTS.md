# eleza — Repository Rules

Read this before changing code or docs.

## Documentation freshness (mandatory)

The CLI is a contract for non-.NET hosts. When behaviour changes, update the docs in the same commit.

- **CLI change** (flag, JSON shape, exit code): update `docs/cli.md`, `README.md`, `examples/`, `CHANGELOG.md`.
- **Setup/pairing/config change**: update `docs/setup.md`, `docs/pitfalls.md`, `README.md`.
- **Question/button/menu change**: update `docs/interactive.md`, `docs/cli.md`, `docs/pitfalls.md`.
- **Library change**: update `docs/library.md`, `README.md`, `CHANGELOG.md`.
- **Integration rule change**: update `docs/integrating.md`.
- **A new failure kind or retry rule**: update `docs/pitfalls.md` and `docs/library.md`.
- **A breaking CLI/JSON change**: bump the major version and call it out in `CHANGELOG.md`.

## Engineering

- TDD: write the failing test first, then the code, then run `dotnet test Eleza.slnx -c Debug`.
- `dotnet build Eleza.slnx -c Release` must pass.
- No SDK dependency in the library; the Bot API is plain `HttpClient`.
- Never print, log or include the token in an exception.
- Do not call Telegram in unit tests; use `ITelegramApi`.
- Keep retries bounded and never retry `InvalidToken`, `ChatNotFound`, `Forbidden` or `BadRequest`.
- Split before sending; never split a surrogate pair.
- Keep the CLI one-shot and dependency-free.

## Security

- Prefer `TELEGRAM_BOT_TOKEN` over `--token`.
- Never send secrets, credentials, source code or personal data; bot messages are not end-to-end encrypted.
- Redact tokens in any host that logs the environment or command line.
