namespace TelegramNotify.Cli;

/// <summary>Hand-parsed arguments: no dependency, predictable errors, and flags that are easy to document.</summary>
public sealed record CliOptions
{
    public const string Version = "0.1.0";

    public string Command { get; init; } = string.Empty;
    public string? Text { get; init; }
    public bool Stdin { get; init; }
    public long? ChatId { get; init; }
    public string? Token { get; init; }
    public string? ParseMode { get; init; }
    public bool Silent { get; init; }
    public bool Json { get; init; }
    public bool DryRun { get; init; }
    public bool NoSplit { get; init; }
    public string BaseUrl { get; init; } = "https://api.telegram.org";
    public int MaxAttempts { get; init; } = 4;
    public int TimeoutSeconds { get; init; } = 15;
    public bool ShowHelp { get; init; }
    public bool ShowVersion { get; init; }
    public string? Error { get; init; }

    public static CliOptions Parse(string[] args)
    {
        var command = string.Empty;
        string? text = null, token = null, parseMode = null, baseUrl = null;
        long? chat = null;
        var stdin = false;
        var silent = false;
        var json = false;
        var dryRun = false;
        var noSplit = false;
        var help = false;
        var version = false;
        var maxAttempts = 4;
        var timeout = 15;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--help" or "-h" or "/?": help = true; continue;
                case "--version": version = true; continue;
                case "--stdin": stdin = true; continue;
                case "--silent": silent = true; continue;
                case "--json": json = true; continue;
                case "--dry-run": dryRun = true; continue;
                case "--no-split": noSplit = true; continue;
            }

            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                if (command.Length == 0) { command = arg; continue; }
                return Bad($"Unexpected argument '{arg}'.");
            }

            var (name, value) = Split(arg);
            if (value is null)
            {
                if (i + 1 >= args.Length) return Bad($"Option '{name}' needs a value.");
                value = args[++i];
            }

            switch (name)
            {
                case "--text": text = value; break;
                case "--token": token = value; break;
                case "--chat":
                    if (!long.TryParse(value, out var parsedChat)) return Bad("--chat must be a number (for example -1001234567890).");
                    chat = parsedChat;
                    break;
                case "--parse-mode":
                    parseMode = value.ToLowerInvariant() switch
                    {
                        "html" => "HTML",
                        "markdownv2" => "MarkdownV2",
                        "markdown" => "Markdown",
                        _ => null,
                    };
                    if (parseMode is null) return Bad("--parse-mode must be HTML, MarkdownV2 or Markdown.");
                    break;
                case "--base-url": baseUrl = value; break;
                case "--timeout":
                    if (!int.TryParse(value, out var parsedTimeout) || parsedTimeout < 1)
                        return Bad("--timeout must be a positive number of seconds.");
                    timeout = parsedTimeout;
                    break;
                case "--max-attempts":
                    if (!int.TryParse(value, out var parsedAttempts) || parsedAttempts is < 1 or > 10)
                        return Bad("--max-attempts must be between 1 and 10.");
                    maxAttempts = parsedAttempts;
                    break;
                default:
                    return Bad($"Unknown option '{name}'.");
            }
        }

        if (help || version) return new CliOptions { ShowHelp = help, ShowVersion = version };
        if (command is not ("send" or "check")) return Bad("Choose a command: send or check.");
        if (command == "send" && string.IsNullOrWhiteSpace(text) && !stdin)
            return Bad("send needs --text or --stdin.");

        return new CliOptions
        {
            Command = command,
            Text = text,
            Stdin = stdin,
            ChatId = chat,
            Token = token,
            ParseMode = parseMode,
            Silent = silent,
            Json = json,
            DryRun = dryRun,
            NoSplit = noSplit,
            BaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://api.telegram.org" : baseUrl,
            MaxAttempts = maxAttempts,
            TimeoutSeconds = timeout,
        };
    }

    private static (string Name, string? Value) Split(string arg)
    {
        var equals = arg.IndexOf('=');
        return equals < 0 ? (arg, null) : (arg[..equals], arg[(equals + 1)..]);
    }

    private static CliOptions Bad(string message) => new() { Error = message };

    public const string Help = """
        telegram-notify — send a message to a Telegram chat.

        Usage:
          telegram-notify send  (--text <text> | --stdin) [options]
          telegram-notify check [options]

        Commands:
          send     Send a message. Long text is split into parts Telegram accepts.
          check    Ask Telegram who the bot is (validates the token, sends nothing).

        Options:
          --text <text>          The message. Use --stdin to read it from standard input instead.
          --stdin                Read the message from standard input (wins over --text).
          --chat <id>            Chat id. Default: TELEGRAM_CHAT_ID.
          --token <token>        Bot token. Default: TELEGRAM_BOT_TOKEN.
          --parse-mode <mode>    HTML, MarkdownV2 or Markdown. Default: plain text.
          --silent               Deliver without a notification sound.
          --no-split             Refuse more than 4000 characters instead of splitting.
          --json                 Print a machine-readable result on stdout.
          --dry-run              Show what would be sent; never calls Telegram.
          --base-url <url>       Bot API base. Default: https://api.telegram.org
          --timeout <seconds>    Per-request timeout. Default: 15.
          --max-attempts <n>     Total attempts for transient failures (1–10). Default: 4.
          --help, -h             Show this help.
          --version              Show the version.

        Environment:
          TELEGRAM_BOT_TOKEN     Used when --token is absent.
          TELEGRAM_CHAT_ID       Used when --chat is absent.

        Exit codes:
          0  sent (or check succeeded)
          2  bad usage
          3  missing configuration (token or chat id)
          4  Telegram refused the message
          5  Telegram could not be reached

        Examples:
          telegram-notify send --text "Deploy finished"
          echo "Build failed" | telegram-notify send --stdin
          telegram-notify send --text "<b>Done</b>" --parse-mode HTML --json
          telegram-notify check --json
        """;
}
