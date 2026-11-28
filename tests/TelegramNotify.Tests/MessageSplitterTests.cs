using TelegramNotify;
using Xunit;

namespace TelegramNotify.Tests;

public class MessageSplitterTests
{
    [Fact]
    public void ShortText_IsOnePart()
    {
        Assert.Equal(["hello"], MessageSplitter.Split("hello"));
    }

    [Fact]
    public void EmptyText_IsNoParts()
    {
        Assert.Empty(MessageSplitter.Split(""));
        Assert.Empty(MessageSplitter.Split(null));
    }

    [Fact]
    public void LongText_SplitsUnderTheLimit()
    {
        var text = string.Join("\n", Enumerable.Range(1, 1000).Select(i => $"line {i} " + new string('x', 10)));

        var parts = MessageSplitter.Split(text);

        Assert.True(parts.Count > 1);
        Assert.All(parts, part => Assert.True(part.Length <= 4000));
        Assert.Equal(
            text.Replace("\n", string.Empty).Length,
            parts.Sum(part => part.Replace("\n", string.Empty).Length));
    }

    [Fact]
    public void PrefersANewline()
    {
        var text = new string('a', 50) + "\n" + new string('b', 50);

        var parts = MessageSplitter.Split(text, 60);

        Assert.Equal(new string('a', 50), parts[0]);
    }

    [Fact]
    public void DoesNotSplitASurrogatePair()
    {
        var text = new string('a', 3999) + "😀" + new string('b', 10);

        var parts = MessageSplitter.Split(text, 4000);

        Assert.All(parts, part => Assert.False(char.IsHighSurrogate(part[^1])));
        Assert.Contains(parts, part => part.Contains("😀"));
    }

    [Fact]
    public void RejectsAnImpossibleLimit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MessageSplitter.Split("x", 0));
    }
}
