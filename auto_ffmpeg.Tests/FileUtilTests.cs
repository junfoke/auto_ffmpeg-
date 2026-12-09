using auto_ffmpeg;
using Xunit;

public class FileUtilTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "auto_ffmpeg_tests_" + Guid.NewGuid().ToString("N"));

    public FileUtilTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, recursive: true); } catch { } }

    [Fact]
    public void GetUniquePath_ReturnsSamePath_WhenFree()
    {
        var p = Path.Combine(_dir, "video.mp4");
        Assert.Equal(p, FileUtil.GetUniquePath(p));
    }

    [Fact]
    public void GetUniquePath_AppendsCounter_WhenTaken()
    {
        var p = Path.Combine(_dir, "video.mp4");
        File.WriteAllText(p, "x");
        File.WriteAllText(Path.Combine(_dir, "video (1).mp4"), "x");
        Assert.Equal(Path.Combine(_dir, "video (2).mp4"), FileUtil.GetUniquePath(p));
    }

    [Fact]
    public async Task TryDeleteAsync_RemovesFile_AndIgnoresMissing()
    {
        var p = Path.Combine(_dir, "partial.mp4");
        File.WriteAllText(p, "x");
        Assert.True(await FileUtil.TryDeleteAsync(p));
        Assert.False(File.Exists(p));
        Assert.True(await FileUtil.TryDeleteAsync(p)); // already gone = success
    }
}
