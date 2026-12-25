using Xunit;
using MTGDuel.Server.Logs;

namespace MTGDuel.Tests;

/// <summary>A match put by and gone on with at once: its log may still be held by the game that is stopping.</summary>
public sealed class LogFreeTests
{
    [Fact]
    public async Task A_log_somebody_is_writing_is_waited_for()
    {
        var path = Path.GetTempFileName();
        try
        {
            var writer = new StreamWriter(path, append: false);
            var waiting = Task.Run(() => GameLogWriter.WhenFree(path));
            await Task.Delay(300);
            Assert.False(waiting.IsCompleted);
            await writer.WriteAsync("the last word");
            await writer.DisposeAsync();
            await waiting.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("the last word", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_log_that_is_not_there_is_not_waited_for() => GameLogWriter.WhenFree(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
}
