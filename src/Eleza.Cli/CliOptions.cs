namespace Eleza.Cli;

/// <summary>Hand-parsed arguments: no dependency, predictable errors, and flags that are easy to document.</summary>
public sealed record CliOptions
{
    public const string Version = "0.2.0";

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
    public bool NoTest { get; init; }
    public bool FreeText { get; init; }
    public List<string> Options { get; init; } = [];
    public List<string> Buttons { get; init; } = [];
    public int WaitSeconds { get; init; } = 180;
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
        var noTest = false;
        var freeText = false;
        var choices = new List<string>();
        var buttons = new List<string>();
        var help = false;
        var version = false;
        var maxAttempts = 4;
        var timeout = 15;
        var wait = 180;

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
                case "--no-test": noTest = true; continue;
                case "--free-text": freeText = true; continue;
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
                case "--option": choices.Add(value); break;
                case "--button": buttons.Add(value); break;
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
                case "--wait":
                    if (!int.TryParse(value, out var parsedWait) || parsedWait is < 10 or > 600)
                        return Bad("--wait must be between 10 and 600 seconds.");
                    wait = parsedWait;
                    break;
                default:
                    return Bad($"Unknown option '{name}'.");
            }
        }

        if (help || version) return new CliOptions { ShowHelp = help, ShowVersion = version };
        if (command is not ("send" or "check" or "setup" or "forget" or "config" or "ask" or "serve"))
            return Bad("Choose a command: send, check, setup, forget, config, ask or serve.");
        if (command == "send" && string.IsNullOrWhiteSpace(text) && !stdin)
            return Bad("send needs --text or --stdin.");
        if (command == "ask" && string.IsNullOrWhiteSpace(text) && !stdin)
            return Bad("ask needs --text or --stdin.");
        if (command == "ask" && choices.Count == 0 && !freeText)
            return Bad("ask needs at least one --option or --free-text.");
        if (command == "serve" && buttons.Count == 0)
            return Bad("serve needs at least one --button \"Label=URL\".");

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
            NoTest = noTest,
            FreeText = freeText,
            Options = choices,
            Buttons = buttons,
            WaitSeconds = wait,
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
        eleza — send messages, ask questions and show status from Telegram, with a bot you create.

        Usage:
          eleza setup [--token <token>] [--chat <id>] [--no-test] [--wait <seconds>]
          eleza send  (--text <text> | --stdin) [options]
          eleza ask   (--text <question> | --stdin) --option <label> [--option <label> ...] [--free-text] [--wait <seconds>]
          eleza serve --button "Label=URL" [--button ...] [--text "<menu title>"]
          eleza check [options]
          eleza config
          eleza forget

        Commands:
          setup    Create/pair your own bot. With only --token it waits for a message to discover the chat.
                   With --token and --chat it saves the pair directly.
          send     Send a message. Long text is split into parts Telegram accepts.
          ask      Send a question with one button per --option, then wait for the answer. --free-text
                   also accepts a typed message as the answer. Prints the answer as JSON with --json.
          serve    Run a status menu. Each --button fetches its URL and shows the result; /status re-sends
                   the menu. One process reads the bot, so do not run two serves on the same bot.
          check    Ask Telegram who the bot is (validates the token, sends nothing).
          config   Show the saved bot, with the token masked.
          forget   Remove the saved bot from this computer.

        Options:
          --text <text>          The message or question. Use --stdin to read it from standard input instead.
          --stdin                Read the message/question from standard input (wins over --text).
          --chat <id>            Chat id. Default: the saved bot, then TELEGRAM_CHAT_ID.
          --token <token>        Bot token. Default: the saved bot, then TELEGRAM_BOT_TOKEN.
          --option <label>       ask: one answer button. Repeat for each option (at least one).
          --button "Label=URL"   serve: one status button. Repeat for each endpoint.
          --free-text            ask: accept a typed message as the answer as well.
          --parse-mode <mode>    HTML, MarkdownV2 or Markdown. Default: plain text.
          --silent               Deliver without a notification sound.
          --no-split             Refuse more than 4000 characters instead of splitting.
          --no-test              setup: do not send a confirmation/test message with --chat.
          --wait <seconds>       setup/ask: how long to wait (10–600, default 180).
          --json                 Print a machine-readable result on stdout.
          --dry-run              Show what would be sent; never calls Telegram.
          --base-url <url>       Bot API base. Default: https://api.telegram.org
          --timeout <seconds>    Per-request timeout. Default: 15.
          --max-attempts <n>     Total attempts for transient failures (1–10). Default: 4.
          --help, -h             Show this help.
          --version              Show the version.

        Configuration:
          A paired bot is saved in a private file:
            Windows: %APPDATA%\eleza\config.json
            Linux/macOS: ~/.config/eleza/config.json
          Precedence: command-line option, then environment, then the saved bot.

        Environment:
          TELEGRAM_BOT_TOKEN     Used when neither --token nor a saved bot is present.
          TELEGRAM_CHAT_ID       Used when neither --chat nor a saved bot is present.

        Exit codes:
          0  sent, paired, answered or check succeeded
          2  bad usage
          3  missing configuration (token or chat id)
          4  Telegram refused, or no answer before the timeout
          5  Telegram could not be reached

        Examples:
          eleza setup
          eleza setup --token "123:ABC" --chat 123456789 --no-test
          eleza send --text "Deploy finished"
          echo "Build failed" | eleza send --stdin
          eleza ask --text "Deploy now?" --option "Yes" --option "No" --json
          eleza ask --text "Anything to add?" --free-text --wait 300
          eleza serve --text "ShipRight status" \
            --button "Health=http://127.0.0.1:5300/api/health" \
            --button "Projects=http://127.0.0.1:5300/api/projects"
          eleza config --json
          eleza forget
        """;
}
