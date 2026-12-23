using auto_ffmpeg;
using Xunit;

public class MemeArgsTests
{
    const string In = @"C:\Videos\clip.mp4";
    const string Out = @"C:\Videos\clip_meme.gif";
    const string Fonts = @"C:\Windows\Fonts";

    static MemeOptions Opts(
        double start = 3, double dur = 4, int width = 480, int fps = 15, double speed = 1,
        bool reverse = false, bool boomerang = false, string top = "", string bottom = "",
        MemeFormat format = MemeFormat.Gif)
        => new(In, start, dur, width, fps, speed, reverse, boomerang, top, bottom, format);

    static string? After(IReadOnlyList<string> args, string flag)
    {
        int i = args.ToList().IndexOf(flag);
        return i >= 0 && i + 1 < args.Count ? args[i + 1] : null;
    }

    [Fact]
    public void BuildArgs_SeeksAndTrimsBeforeInput()
    {
        var a = MemeMaker.BuildArgs(Opts(start: 3.5, dur: 4), Out, null, null, Fonts);
        Assert.Equal("3.5", After(a, "-ss"));
        Assert.Equal("4", After(a, "-t"));
        Assert.True(a.ToList().IndexOf("-ss") < a.ToList().IndexOf("-i"));
        Assert.Equal(In, After(a, "-i"));
        Assert.Equal(Out, a[^1]);
        Assert.Contains("-an", a);
    }

    [Fact]
    public void Gif_UsesPaletteAndLoopsForever()
    {
        var a = MemeMaker.BuildArgs(Opts(), Out, null, null, Fonts);
        var vf = After(a, "-vf")!;
        Assert.Contains("palettegen", vf);
        Assert.Contains("paletteuse", vf);
        Assert.Equal("0", After(a, "-loop"));
        Assert.DoesNotContain("libx264", a);
    }

    [Fact]
    public void Mp4_UsesX264Yuv420p()
    {
        var a = MemeMaker.BuildArgs(Opts(format: MemeFormat.Mp4), @"C:\o.mp4", null, null, Fonts);
        Assert.Equal("libx264", After(a, "-c:v"));
        Assert.Contains("format=yuv420p", After(a, "-vf"));
        Assert.DoesNotContain("palettegen", After(a, "-vf"));
    }

    [Fact]
    public void Filter_HasSpeedFpsAndScale()
    {
        var vf = MemeMaker.BuildVideoFilter(Opts(speed: 2, fps: 12, width: 320), null, null, Fonts, preview: false);
        Assert.StartsWith("setpts=(PTS-STARTPTS)/2,fps=12,scale=320:-2:flags=lanczos", vf);
    }

    [Fact]
    public void Filter_SpeedUsesInvariantDecimal()
    {
        var vf = MemeMaker.BuildVideoFilter(Opts(speed: 0.5), null, null, Fonts, preview: false);
        Assert.Contains("/0.5,", vf);
    }

    [Fact]
    public void Filter_ReverseAndBoomerang()
    {
        Assert.DoesNotContain("reverse", MemeMaker.BuildVideoFilter(Opts(), null, null, Fonts, false));
        Assert.Contains(",reverse", MemeMaker.BuildVideoFilter(Opts(reverse: true), null, null, Fonts, false));

        var boom = MemeMaker.BuildVideoFilter(Opts(boomerang: true), null, null, Fonts, false);
        Assert.Contains("split[f][r];[r]reverse[rr];[f][rr]concat=n=2:v=1:a=0", boom);
    }

    [Fact]
    public void Filter_CaptionsComeAfterBoomerangAndUseTextFile()
    {
        var vf = MemeMaker.BuildVideoFilter(Opts(boomerang: true, top: "HELLO", bottom: "WORLD"),
            @"C:\Temp\top.txt", @"C:\Temp\bot.txt", Fonts, preview: false);
        int concat = vf.IndexOf("concat");
        int top = vf.IndexOf("textfile='C\\:/Temp/top.txt'");
        int bot = vf.IndexOf("textfile='C\\:/Temp/bot.txt'");
        Assert.True(concat >= 0 && top > concat && bot > top, vf);
        Assert.Contains("expansion=none", vf);
        Assert.Contains("fontfile='C\\:/Windows/Fonts/impact.ttf'", vf);
    }

    [Fact]
    public void Preview_HasScaleAndCaptionsButNoTimeFilters()
    {
        var vf = MemeMaker.BuildVideoFilter(Opts(reverse: true, boomerang: true, speed: 2, top: "HI"),
            @"C:\Temp\top.txt", null, Fonts, preview: true);
        Assert.StartsWith("scale=480:-2", vf);
        Assert.DoesNotContain("reverse", vf);
        Assert.DoesNotContain("setpts", vf);
        Assert.Contains("drawtext", vf);
    }

    [Fact]
    public void PreviewArgs_GrabsOneFrame()
    {
        var a = MemeMaker.BuildPreviewArgs(Opts(start: 7), @"C:\Temp\p.png", null, null, Fonts);
        Assert.Equal("7", After(a, "-ss"));
        Assert.Equal("1", After(a, "-frames:v"));
        Assert.Equal(@"C:\Temp\p.png", a[^1]);
    }

    [Theory]
    [InlineData("HELLO", "impact.ttf")]
    [InlineData("CHÀO CÁC BẠN", "arialbd.ttf")]
    public void FontFile_FallsBackToArialForVietnamese(string text, string expected)
    {
        Assert.EndsWith(expected, MemeMaker.FontFileFor(text, Fonts));
    }

    [Fact]
    public void FontSize_ShrinksForLongText()
    {
        int shortSize = MemeMaker.FontSize(480, "HI");
        int longSize = MemeMaker.FontSize(480, "THIS IS A VERY LONG CAPTION FOR A MEME");
        Assert.True(shortSize > longSize);
        Assert.True(shortSize <= 480 / 8);
        Assert.True(longSize >= 480 / 18);
    }

    [Fact]
    public void EscapeFilterPath_ConvertsSlashesAndColon()
    {
        Assert.Equal("'C\\:/a b/c.txt'", MemeMaker.EscapeFilterPath(@"C:\a b\c.txt"));
    }

    [Fact]
    public void OutputDuration_AccountsForSpeedAndBoomerang()
    {
        Assert.Equal(4, MemeMaker.OutputDurationSec(Opts(dur: 4)));
        Assert.Equal(2, MemeMaker.OutputDurationSec(Opts(dur: 4, speed: 2)));
        Assert.Equal(4, MemeMaker.OutputDurationSec(Opts(dur: 4, speed: 2, boomerang: true)));
    }

    [Fact]
    public void SuggestOutputPath_UsesFormatExtension()
    {
        Assert.EndsWith("clip_meme.gif", MemeMaker.SuggestOutputPath(@"C:\nonexistent_dir_x\clip.mp4", MemeFormat.Gif));
        Assert.EndsWith("clip_meme.mp4", MemeMaker.SuggestOutputPath(@"C:\nonexistent_dir_x\clip.mp4", MemeFormat.Mp4));
    }
}
