using Eleza;
using Xunit;

namespace Eleza.Tests;

public class TelegramConfigStoreTests
{
    private static (TelegramConfigStore Store, string Folder) Create()
    {
        var folder = Path.Combine(Path.GetTempPath(), "tg-config-" + Guid.NewGuid().ToString("N")[..8]);
        return (new TelegramConfigStore(Path.Combine(folder, "config.json")), folder);
    }

    [Fact]
    public void RoundTripsAndDeletes()
    {
        var (store, folder) = Create();
        try
        {
            Assert.Null(store.Load());

            store.Save(new TelegramConfig("123:abc", 42, "my_bot"));

            var loaded = store.Load();
            Assert.NotNull(loaded);
            Assert.Equal("123:abc", loaded!.BotToken);
            Assert.Equal(42, loaded.ChatId);
            Assert.Equal("my_bot", loaded.BotUsername);
            Assert.True(loaded.Paired);
            Assert.True(File.Exists(store.FilePath));

            store.Delete();
            Assert.Null(store.Load());
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void MasksTheToken()
    {
        Assert.Equal("••••cdef", new TelegramConfig("123:abcdef", 1, "b").MaskedToken);
        Assert.Equal("••••", new TelegramConfig("short", 1, "b").MaskedToken);
    }

    [Fact]
    public void ADamagedFileReadsAsNoConfig()
    {
        var folder = Path.Combine(Path.GetTempPath(), "tg-config-" + Guid.NewGuid().ToString("N")[..8]);
        var path = Path.Combine(folder, "config.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, "{not json");
            Assert.Null(new TelegramConfigStore(path).Load());
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void DefaultPathIsPerUser()
    {
        var path = TelegramConfigStore.DefaultPath();
        Assert.Contains("eleza", path);
        Assert.EndsWith("config.json", path);
    }
}
