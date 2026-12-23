namespace auto_ffmpeg;

using System.Globalization;
using System.Text;

public enum MemeFormat { Gif, Mp4 }

/// <summary>What to cut out of a video and how to turn it into a GIF / short mp4 meme.</summary>
public sealed record MemeOptions(
    string Input, double StartSec, double DurationSec, int Width, int Fps, double Speed,
    bool Reverse, bool Boomerang, string TopText, string BottomText, MemeFormat Format);

/// <summary>
/// Builds and runs ffmpeg commands that turn a video clip into a looping GIF (palettegen/paletteuse)
/// or a short silent mp4, with optional speed change, reverse, boomerang and meme captions.
/// </summary>
public static class MemeMaker
{
    /// <summary>reverse/boomerang buffer every frame in RAM, so the clip length is capped.</summary>
    public const double MaxDurationSec = 15;

    static string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public static double OutputDurationSec(MemeOptions o) => o.DurationSec / o.Speed * (o.Boomerang ? 2 : 1);

    /// <summary>Quote a Windows path for use as a filter option value: C:\a\b.txt -> 'C\:/a/b.txt'.</summary>
    public static string EscapeFilterPath(string path) =>
        "'" + path.Replace('\\', '/').Replace(":", "\\:").Replace("'", "'\\''") + "'";

    /// <summary>Impact for the classic meme look; Arial Bold when the text needs Vietnamese diacritics.</summary>
    public static string FontFileFor(string text, string fontsDir)
    {
        bool ascii = text.All(c => c < 128);
        string[] candidates = ascii ? ["impact.ttf", "arialbd.ttf", "arial.ttf"] : ["arialbd.ttf", "arial.ttf"];
        foreach (var name in candidates)
        {
            var p = Path.Combine(fontsDir, name);
            if (File.Exists(p)) return p;
        }
        return Path.Combine(fontsDir, candidates[0]);
    }

    /// <summary>Big for short captions, shrinking so long captions still fit the frame width.</summary>
    public static int FontSize(int width, string text)
    {
        int len = Math.Max(1, text.Length);
        // Impact is condensed; Arial Bold (used for non-ASCII text) is ~25% wider per character
        double perChar = text.All(c => c < 128) ? 1.7 : 1.35;
        double fit = width * perChar / len;
        return (int)Math.Clamp(fit, width / 18.0, width / 8.0);
    }

    static string DrawText(string textFile, string text, int width, string fontsDir, bool top)
    {
        int size = FontSize(width, text);
        int border = Math.Max(2, size / 12);
        string y = top ? "h*0.04" : "h-text_h-h*0.05";
        return $"drawtext=fontfile={EscapeFilterPath(FontFileFor(text, fontsDir))}" +
               $":textfile={EscapeFilterPath(textFile)}:expansion=none" +
               $":fontsize={size}:fontcolor=white:borderw={border}:bordercolor=black" +
               $":x=(w-text_w)/2:y={y}";
    }

    /// <summary>
    /// The -vf graph. Order: speed -> fps -> scale -> reverse -> boomerang -> captions -> encoder prep.
    /// preview=true keeps only scale + captions (for a single still frame).
    /// </summary>
    public static string BuildVideoFilter(MemeOptions o, string? topTextFile, string? bottomTextFile, string fontsDir, bool preview)
    {
        var sb = new StringBuilder();
        if (!preview)
            sb.Append($"setpts=(PTS-STARTPTS)/{Num(o.Speed)},fps={o.Fps},");
        sb.Append($"scale={o.Width}:-2:flags=lanczos");

        if (!preview)
        {
            if (o.Reverse) sb.Append(",reverse");
            if (o.Boomerang) sb.Append(",split[f][r];[r]reverse[rr];[f][rr]concat=n=2:v=1:a=0");
        }

        if (topTextFile != null && !string.IsNullOrWhiteSpace(o.TopText))
            sb.Append(',').Append(DrawText(topTextFile, o.TopText, o.Width, fontsDir, top: true));
        if (bottomTextFile != null && !string.IsNullOrWhiteSpace(o.BottomText))
            sb.Append(',').Append(DrawText(bottomTextFile, o.BottomText, o.Width, fontsDir, top: false));

        if (!preview)
        {
            if (o.Format == MemeFormat.Gif)
                sb.Append(",split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle");
            else
                sb.Append(",format=yuv420p");
        }
        return sb.ToString();
    }

    public static IReadOnlyList<string> BuildArgs(MemeOptions o, string output, string? topTextFile, string? bottomTextFile, string fontsDir)
    {
        var a = new List<string> { "-hide_banner", "-loglevel", "warning", "-progress", "pipe:1",
                                   "-ss", Num(o.StartSec), "-t", Num(o.DurationSec), "-i", o.Input,
                                   "-vf", BuildVideoFilter(o, topTextFile, bottomTextFile, fontsDir, preview: false),
                                   "-an" };
        if (o.Format == MemeFormat.Gif)
            a.AddRange(["-loop", "0"]);
        else
            a.AddRange(["-c:v", "libx264", "-crf", "20", "-preset", "veryfast", "-movflags", "+faststart"]);
        a.AddRange(["-y", output]);
        return a;
    }

    public static IReadOnlyList<string> BuildPreviewArgs(MemeOptions o, string pngOutput, string? topTextFile, string? bottomTextFile, string fontsDir) =>
    [
        "-hide_banner", "-loglevel", "error",
        "-ss", Num(o.StartSec), "-i", o.Input,
        "-vf", BuildVideoFilter(o, topTextFile, bottomTextFile, fontsDir, preview: true),
        "-frames:v", "1", "-y", pngOutput
    ];

    public static string SuggestOutputPath(string input, MemeFormat format)
    {
        var dir = Path.GetDirectoryName(input) ?? "";
        var name = Path.GetFileNameWithoutExtension(input);
        return FileUtil.GetUniquePath(Path.Combine(dir, name + "_meme" + (format == MemeFormat.Gif ? ".gif" : ".mp4")));
    }

    static string FontsDir => Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

    /// <summary>Captions go through temp text files so quotes, colons, % etc. need no filter escaping.</summary>
    static (string? top, string? bottom) WriteCaptionFiles(MemeOptions o)
    {
        static string? Write(string text, string tag)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var p = Path.Combine(Path.GetTempPath(), $"auto_ffmpeg_meme_{Guid.NewGuid():N}_{tag}.txt");
            File.WriteAllText(p, text.Trim().ToUpperInvariant(), new UTF8Encoding(false));
            return p;
        }
        return (Write(o.TopText, "top"), Write(o.BottomText, "bottom"));
    }

    static void DeleteQuietly(params string?[] paths)
    {
        foreach (var p in paths)
            if (p != null) try { File.Delete(p); } catch { }
    }

    public static async Task<bool> MakeAsync(MemeOptions o, string output, CancellationToken ct,
        Action<int>? onProgress = null, Action<string>? onLog = null)
    {
        var ffmpeg = FfmpegService.ResolveFfmpegPath();
        if (ffmpeg is null) return false;

        var (top, bottom) = WriteCaptionFiles(o);
        try
        {
            var args = BuildArgs(o, output, top, bottom, FontsDir);
            long durationUs = (long)(OutputDurationSec(o) * 1_000_000);
            return await FfmpegService.RunFfmpegAsync(ffmpeg, args, output, durationUs, ct, onProgress, onLog);
        }
        finally { DeleteQuietly(top, bottom); }
    }

    /// <summary>Render one still frame (with captions) to a temp png. Returns its bytes, or null on failure.</summary>
    public static async Task<byte[]?> RenderPreviewAsync(MemeOptions o, CancellationToken ct, Action<string>? onLog = null)
    {
        var ffmpeg = FfmpegService.ResolveFfmpegPath();
        if (ffmpeg is null) return null;

        var (top, bottom) = WriteCaptionFiles(o);
        var png = Path.Combine(Path.GetTempPath(), $"auto_ffmpeg_meme_{Guid.NewGuid():N}.png");
        try
        {
            var args = BuildPreviewArgs(o, png, top, bottom, FontsDir);
            bool ok = await FfmpegService.RunFfmpegAsync(ffmpeg, args, png, 0, ct, null, onLog);
            return ok && File.Exists(png) ? await File.ReadAllBytesAsync(png, ct) : null;
        }
        finally { DeleteQuietly(top, bottom, png); }
    }
}
