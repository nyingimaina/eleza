using Eleza.Cli;
using Xunit;

namespace Eleza.Tests;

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
    public void ParsesSetup()
    {
        var options = CliOptions.Parse(["setup", "--token", "123:abc", "--chat", "42", "--no-test", "--wait", "60"]);

        Assert.Null(options.Error);
        Assert.Equal("setup", options.Command);
        Assert.Equal("123:abc", options.Token);
        Assert.Equal(42, options.ChatId);
        Assert.True(options.NoTest);
        Assert.Equal(60, options.WaitSeconds);
    }

    [Fact]
    public void SetupNeedsNoText()
    {
        Assert.Null(CliOptions.Parse(["setup"]).Error);
    }

    [Fact]
    public void ParsesForgetAndConfig()
    {
        Assert.Equal("forget", CliOptions.Parse(["forget"]).Command);
        Assert.Equal("config", CliOptions.Parse(["config"]).Command);
        Assert.Null(CliOptions.Parse(["config", "--json"]).Error);
    }

    [Fact]
    public void RejectsABadWait()
    {
        Assert.NotNull(CliOptions.Parse(["setup", "--wait", "5"]).Error);
    }

    [Fact]
    public void ParsesAsk()
    {
        var options = CliOptions.Parse(["ask", "--text", "Deploy?", "--option", "Yes", "--option", "No", "--free-text"]);

        Assert.Null(options.Error);
        Assert.Equal("ask", options.Command);
        Assert.Equal(2, options.Options.Count);
        Assert.True(options.FreeText);
    }

    [Fact]
    public void AskNeedsAChoice()
    {
        Assert.NotNull(CliOptions.Parse(["ask", "--text", "Deploy?"]).Error);
    }

    [Fact]
    public void ParsesServe()
    {
        var options = CliOptions.Parse([
            "serve",
            "--button", "Health=http://127.0.0.1/api/health",
            "--button", "Projects=http://127.0.0.1/api/projects",
        ]);

        Assert.Null(options.Error);
        Assert.Equal("serve", options.Command);
        Assert.Equal(2, options.Buttons.Count);
    }

    [Fact]
    public void ServeNeedsAButton()
    {
        Assert.NotNull(CliOptions.Parse(["serve"]).Error);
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
