using TelegramNotify.Cli;
using Xunit;

namespace TelegramNotify.Tests;

public class CliOptionsTests
{
    [Fact]
    public void ParsesSend()
    {
        var options = CliOptions.Parse(["send", "--text", "hi", "--chat", "42", "--json"]);

        Assert.Null(options.Error);
        Assert.Equal("send", options.Command);
        Assert.Equal("hi", options.Text);
        Assert.Equal(42, options.ChatId);
        Assert.True(options.Json);
    }

    [Fact]
    public void SupportsEqualsSyntax()
    {
        var options = CliOptions.Parse(["send", "--text=hello", "--chat=-100123"]);

        Assert.Null(options.Error);
        Assert.Equal("hello", options.Text);
        Assert.Equal(-100123, options.ChatId);
    }

    [Fact]
    public void ParsesStdinAndFlags()
    {
        var options = CliOptions.Parse(["send", "--stdin", "--silent", "--dry-run", "--no-split"]);

        Assert.Null(options.Error);
        Assert.True(options.Stdin);
        Assert.True(options.Silent);
        Assert.True(options.DryRun);
        Assert.True(options.NoSplit);
    }

    [Fact]
    public void ParsesParseMode()
    {
        Assert.Equal("HTML", CliOptions.Parse(["send", "--text", "x", "--parse-mode", "html"]).ParseMode);
        Assert.Equal("MarkdownV2", CliOptions.Parse(["send", "--text", "x", "--parse-mode", "markdownv2"]).ParseMode);
    }

    [Fact]
    public void RejectsAnUnknownParseMode()
    {
        Assert.NotNull(CliOptions.Parse(["send", "--text", "x", "--parse-mode", "rtf"]).Error);
    }

    [Fact]
    public void SendWithoutTextIsAnError()
    {
        Assert.NotNull(CliOptions.Parse(["send"]).Error);
    }

    [Fact]
    public void CheckNeedsNoText()
    {
        var options = CliOptions.Parse(["check"]);

        Assert.Null(options.Error);
        Assert.Equal("check", options.Command);
    }

    [Fact]
    public void UnknownOptionIsAnError()
    {
        Assert.NotNull(CliOptions.Parse(["send", "--text", "x", "--nope"]).Error);
    }

    [Fact]
    public void BadChatIsAnError()
    {
        Assert.NotNull(CliOptions.Parse(["send", "--text", "x", "--chat", "abc"]).Error);
    }

    [Fact]
    public void HelpAndVersion()
    {
        Assert.True(CliOptions.Parse(["--help"]).ShowHelp);
        Assert.True(CliOptions.Parse(["--version"]).ShowVersion);
    }

    [Fact]
    public void RejectsACommandItDoesNotKnow()
    {
        Assert.NotNull(CliOptions.Parse(["explode"]).Error);
    }
}
