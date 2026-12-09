using auto_ffmpeg;
using Xunit;

public class HlsArgsTests
{
    const string Url = "https://vz.example.net/id/1080p/video.m3u8";
    const string Out = @"C:\Videos\video_1080p.mp4";
    const string Ref = "https://iframe.mediadelivery.net/";
    const string Ua  = "Mozilla/5.0 Chrome/150";

    // value that immediately follows a flag in the argument list
    static string? After(IReadOnlyList<string> args, string flag)
    {
        int i = args.ToList().IndexOf(flag);
        return i >= 0 && i + 1 < args.Count ? args[i + 1] : null;
    }

    [Fact]
    public void BuildHlsArgs_ContainsCoreCopyAndBitstreamFilter()
    {
        var a = FfmpegService.BuildHlsArgs(Url, Out, Ref, Ua, withProgress: true);
        Assert.Equal("copy", After(a, "-c"));
        Assert.Equal("aac_adtstoasc", After(a, "-bsf:a"));
    }

    [Fact]
    public void BuildHlsArgs_ContainsAllowedExtensions()
    {
        var a = FfmpegService.BuildHlsArgs(Url, Out, Ref, Ua, withProgress: true);
        Assert.Equal("0", After(a, "-extension_picky"));
        Assert.Equal("ts,mp4,m4s,aac,mpegts,dts", After(a, "-allowed_extensions"));
        Assert.Equal("ts,mp4,m4s,aac,mpegts,dts", After(a, "-allowed_segment_extensions"));
    }

    [Fact]
    public void BuildHlsArgs_RefererHeaderEndsWithRealCrlf()
    {
        var a = FfmpegService.BuildHlsArgs(Url, Out, Ref, Ua, withProgress: true);
        Assert.Equal("Referer: https://iframe.mediadelivery.net/\r\n", After(a, "-headers"));
    }

    [Fact]
    public void BuildHlsArgs_IncludesUserAgent()
    {
        var a = FfmpegService.BuildHlsArgs(Url, Out, Ref, Ua, withProgress: true);
        Assert.Equal(Ua, After(a, "-user_agent"));
    }

    [Fact]
    public void BuildHlsArgs_EmptyRefererOmitsHeaders()
    {
        var a = FfmpegService.BuildHlsArgs(Url, Out, "", Ua, withProgress: true);
        Assert.DoesNotContain("-headers", a);
    }

    [Fact]
    public void BuildHlsArgs_EmptyUserAgentOmitsUserAgent()
    {
        var a = FfmpegService.BuildHlsArgs(Url, Out, Ref, "", withProgress: true);
        Assert.DoesNotContain("-user_agent", a);
    }

    [Fact]
    public void BuildHlsArgs_ProgressFlagTogglesWithParameter()
    {
        Assert.Equal("pipe:1", After(FfmpegService.BuildHlsArgs(Url, Out, Ref, Ua, withProgress: true), "-progress"));
        Assert.DoesNotContain("-progress", FfmpegService.BuildHlsArgs(Url, Out, Ref, Ua, withProgress: false));
    }

    [Fact]
    public void BuildHlsArgs_UrlIsInputAndOutputIsLast()
    {
        var a = FfmpegService.BuildHlsArgs(Url, Out, Ref, Ua, withProgress: true);
        Assert.Equal(Url, After(a, "-i"));
        Assert.Equal(Out, a[^1]);
    }

    [Fact]
    public void BuildHlsArgs_ValuesWithQuotesStayAsSingleArgument()
    {
        // a user-typed UA containing a double quote must not split/break the command line
        const string weirdUa = "Agent \"x\" 1.0";
        var a = FfmpegService.BuildHlsArgs(Url, Out, Ref, weirdUa, withProgress: false);
        Assert.Equal(weirdUa, After(a, "-user_agent"));
    }
}
