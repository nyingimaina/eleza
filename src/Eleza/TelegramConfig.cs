using System.Diagnostics;
using System.Text.Json;

namespace Eleza;

/// <summary>A paired bot: the token, the one chat that may talk to it, and the bot's username.</summary>
public sealed record TelegramConfig(string BotToken, long ChatId, string BotUsername)
{
    public bool Paired => !string.IsNullOrWhiteSpace(BotToken) && ChatId != 0;

    /// <summary>The token with all but the last four characters hidden.</summary>
    public string MaskedToken => BotToken.Length <= 8 ? "••••" : "••••" + BotToken[^4..];
}

/// <summary>
/// The paired bot on this computer. It lives in a file only this user can read; it is never logged and the token is
/// shown masked everywhere.
/// </summary>
public sealed class TelegramConfigStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public string FilePath { get; }

    public TelegramConfigStore(string? path = null) => FilePath = path ?? DefaultPath();

    public static string DefaultPath() => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "eleza", "config.json")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "eleza", "config.json");

    public TelegramConfig? Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<TelegramConfig>(File.ReadAllText(FilePath))
                : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Save(TelegramConfig config)
    {
        var folder = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrWhiteSpace(folder)) Directory.CreateDirectory(folder);

        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(config, Json));
        File.Move(temp, FilePath, overwrite: true);
        Restrict(FilePath);
    }

    public void Delete()
    {
        try { File.Delete(FilePath); } catch (IOException) { /* already gone or locked */ }
    }

    /// <summary>Best effort: make the file readable by this user only.</summary>
    public static void Restrict(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var user = Environment.UserName;
                using var process = Process.Start(new ProcessStartInfo("icacls", $"\"{path}\" /inheritance:r /grant:r \"{user}:F\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                });
                process?.WaitForExit(5000);
            }
            else
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }
        catch (Exception ex) when (ex is IOException or global::System.ComponentModel.Win32Exception or UnauthorizedAccessException or InvalidOperationException)
        {
            /* privacy is best effort: the folder permissions still apply */
        }
    }
}
