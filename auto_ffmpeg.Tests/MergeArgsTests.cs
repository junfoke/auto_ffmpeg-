using auto_ffmpeg;
using Xunit;

public class MergeArgsTests
{
    const string V = @"C:\in\bai 1.mp4";
    const string A = @"C:\in\bai 1.m4a";

    static string? After(IReadOnlyList<string> args, string flag)
    {
        int i = args.ToList().IndexOf(flag);
        return i >= 0 && i + 1 < args.Count ? args[i + 1] : null;
    }

    [Fact]
    public void BuildArgs_CopyMode_CopiesBothStreams()
    {
        var a = FfmpegService.BuildArgs(V, A, @"C:\out\x.mp4", useCopy: true);
        Assert.Equal("copy", After(a, "-c:v"));
        Assert.Equal("copy", After(a, "-c:a"));
        Assert.DoesNotContain("-b:a", a);
    }

    [Fact]
    public void BuildArgs_AacMode_ReencodesAudioOnly()
    {
        var a = FfmpegService.BuildArgs(V, A, @"C:\out\x.mp4", useCopy: false);
        Assert.Equal("copy", After(a, "-c:v"));
        Assert.Equal("aac", After(a, "-c:a"));
        Assert.Equal("192k", After(a, "-b:a"));
    }

    [Fact]
    public void BuildArgs_InputsInOrder_OutputLast()
    {
        var a = FfmpegService.BuildArgs(V, A, @"C:\out\x.mp4", useCopy: true);
        var inputs = a.Select((s, i) => (s, i)).Where(t => t.s == "-i").Select(t => a[t.i + 1]).ToList();
        Assert.Equal([V, A], inputs);
        Assert.Equal(@"C:\out\x.mp4", a[^1]);
    }

    [Fact]
    public void BuildArgs_FaststartOnlyForMp4()
    {
        Assert.Equal("+faststart", After(FfmpegService.BuildArgs(V, A, @"C:\out\x.MP4", true), "-movflags"));
        Assert.DoesNotContain("-movflags", FfmpegService.BuildArgs(V, A, @"C:\out\x.mkv", true));
    }
}
