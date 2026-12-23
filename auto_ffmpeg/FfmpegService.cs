namespace auto_ffmpeg;

using System.Diagnostics;
using System.Globalization;

public static class FfmpegService
{
    private static readonly string[] VideoExts = [".mp4"];
    private static readonly string[] AudioExts = [".m4a", ".mp3", ".aac", ".wav", ".flac", ".opus", ".ogg"];

    public static bool IsVideoExt(string ext) => VideoExts.Contains(ext.ToLower());
    public static bool IsAudioExt(string ext) => AudioExts.Contains(ext.ToLower());

    public static int AudioExtPriority(string ext) => ext.ToLower() switch
    {
        ".m4a" => 0,
        ".aac" => 1,
        ".mp3" => 2,
        ".wav" => 3,
        ".flac" => 4,
        ".opus" => 5,
        ".ogg" => 6,
        _ => 9
    };

    // Cache only a successful resolution; never cache a null so that the user
    // can drop ffmpeg.exe next to the app (or add it to PATH) and retry.
    private static string? _cachedFfmpeg;

    public static string? ResolveFfmpegPath()
    {
        if (_cachedFfmpeg != null && File.Exists(_cachedFfmpeg)) return _cachedFfmpeg;

        string local = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(local)) return _cachedFfmpeg = local;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "where",
                Arguments = "ffmpeg",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            string? line = p?.StandardOutput.ReadLine();
            if (!string.IsNullOrWhiteSpace(line) && File.Exists(line))
                return _cachedFfmpeg = line;
        }
        catch { }
        return null;
    }

    public static IReadOnlyList<string> BuildArgs(string video, string audio, string output, bool useCopy)
    {
        var a = new List<string> { "-hide_banner", "-loglevel", "warning", "-progress", "pipe:1",
                                   "-i", video, "-i", audio,
                                   "-map", "0:v:0", "-map", "1:a:0", "-c:v", "copy" };
        if (useCopy) a.AddRange(["-c:a", "copy"]);
        else a.AddRange(["-c:a", "aac", "-b:a", "192k"]);
        a.Add("-shortest");
        if (output.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) a.AddRange(["-movflags", "+faststart"]);
        a.AddRange(["-y", output]);
        return a;
    }

    private const string HlsAllowedExts = "ts,mp4,m4s,aac,mpegts,dts";

    // ffmpeg's -headers expects real CRLF-terminated header lines
    private const string CrLf = "\r\n";

    private static void AddHttpHeaderArgs(List<string> a, string referer, string userAgent)
    {
        if (!string.IsNullOrWhiteSpace(userAgent)) a.AddRange(["-user_agent", userAgent]);
        if (!string.IsNullOrWhiteSpace(referer)) a.AddRange(["-headers", "Referer: " + referer + CrLf]);
    }

    /// <summary>
    /// Build ffmpeg args to download an HLS (.m3u8) URL to an mp4 file, using the
    /// proven Bunny/mediadelivery parameters. referer/userAgent are omitted when empty.
    /// </summary>
    public static IReadOnlyList<string> BuildHlsArgs(string url, string output, string referer, string userAgent, bool withProgress)
    {
        var a = new List<string> { "-hide_banner", "-loglevel", "warning" };
        if (withProgress) a.AddRange(["-progress", "pipe:1"]);
        AddHttpHeaderArgs(a, referer, userAgent);
        a.AddRange(["-extension_picky", "0",
                    "-allowed_extensions", HlsAllowedExts, "-allowed_segment_extensions", HlsAllowedExts,
                    "-i", url,
                    "-c", "copy", "-bsf:a", "aac_adtstoasc",
                    "-y", output]);
        return a;
    }

    /// <summary>
    /// Run ffprobe to get duration in microseconds. Returns 0 on failure.
    /// </summary>
    public static Task<long> GetDurationUsAsync(string filePath) => ProbeDurationUsAsync([], filePath);

    /// <summary>
    /// ffprobe duration (µs) for an HLS URL, sending the same Referer/UA headers. 0 on failure.
    /// </summary>
    public static Task<long> GetHlsDurationUsAsync(string url, string referer, string userAgent)
    {
        var headerArgs = new List<string>();
        AddHttpHeaderArgs(headerArgs, referer, userAgent);
        return ProbeDurationUsAsync(headerArgs, url);
    }

    private static async Task<long> ProbeDurationUsAsync(IEnumerable<string> extraArgs, string input)
    {
        var ffprobePath = ResolveFfprobePath();
        if (ffprobePath is null) return 0;

        var args = new List<string> { "-v", "error" };
        args.AddRange(extraArgs);
        args.AddRange(["-show_entries", "format=duration", "-of", "csv=p=0", input]);

        try
        {
            using var p = Process.Start(ProcessUtil.StartInfo(ffprobePath, args));
            if (p is null) return 0;
            string? line = await p.StandardOutput.ReadLineAsync();
            await p.WaitForExitAsync();
            if (double.TryParse(line?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var secs))
                return (long)(secs * 1_000_000);
        }
        catch { }
        return 0;
    }

    /// <summary>
    /// Download an HLS (.m3u8) URL to mp4 via ffmpeg. Probes duration for real progress;
    /// falls back to indeterminate (no onProgress calls) when duration is unknown.
    /// </summary>
    public static async Task<bool> DownloadHlsAsync(
        string url, string output, string referer, string userAgent,
        CancellationToken ct,
        Action<int>? onProgress = null,
        Action<string>? onLog = null)
    {
        var ffmpegPath = ResolveFfmpegPath();
        if (ffmpegPath is null) return false;

        var dir = Path.GetDirectoryName(output);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        long durationUs = await GetHlsDurationUsAsync(url, referer, userAgent);
        if (durationUs == 0) onLog?.Invoke("[INFO] Khong lay duoc thoi luong, thanh tien trinh se chay khong xac dinh.");

        var args = BuildHlsArgs(url, output, referer, userAgent, withProgress: true);
        return await RunFfmpegAsync(ffmpegPath, args, output, durationUs, ct, onProgress, onLog);
    }

    private static string? ResolveFfprobePath()
    {
        // ffprobe is typically next to ffmpeg
        var ffmpeg = ResolveFfmpegPath();
        if (ffmpeg is null) return null;
        var dir = Path.GetDirectoryName(ffmpeg)!;
        var ffprobe = Path.Combine(dir, "ffprobe.exe");
        return File.Exists(ffprobe) ? ffprobe : null;
    }

    /// <summary>
    /// Merge video + audio. Tries copy first if useCopy=true, then falls back to AAC if fallbackAac=true.
    /// onProgress receives 0-100. onLog receives log lines.
    /// </summary>
    public static async Task<bool> MergeAsync(
        string video, string audio, string output,
        bool useCopy, bool fallbackAac,
        CancellationToken ct,
        Action<int>? onProgress = null,
        Action<string>? onLog = null)
    {
        var ffmpegPath = ResolveFfmpegPath();
        if (ffmpegPath is null) return false;

        Directory.CreateDirectory(Path.GetDirectoryName(output)!);

        long durationUs = await GetDurationUsAsync(video);

        if (useCopy)
        {
            var args = BuildArgs(video, audio, output, useCopy: true);
            var ok = await RunFfmpegAsync(ffmpegPath, args, output, durationUs, ct, onProgress, onLog);
            if (ok) return true;

            onLog?.Invoke("[WARN] -c copy that bai, thu fallback AAC...");
            if (!fallbackAac) return false;
        }

        // Fallback or direct AAC
        var aacArgs = BuildArgs(video, audio, output, useCopy: false);
        onProgress?.Invoke(0); // reset progress for retry
        return await RunFfmpegAsync(ffmpegPath, aacArgs, output, durationUs, ct, onProgress, onLog);
    }

    /// <summary>
    /// Run ffmpeg. The output file is deleted when ffmpeg fails or is cancelled, because a
    /// half-written mp4 (no moov atom) is unplayable and would otherwise look like a finished file.
    /// </summary>
    internal static async Task<bool> RunFfmpegAsync(
        string ffmpegPath, IReadOnlyList<string> arguments, string output, long durationUs,
        CancellationToken ct,
        Action<int>? onProgress, Action<string>? onLog)
    {
        var psi = ProcessUtil.StartInfo(ffmpegPath, arguments);

        using var p = new Process { StartInfo = psi, EnableRaisingEvents = true };

        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null) onLog?.Invoke(e.Data);
        };

        // stdout will contain -progress output (key=value lines)
        p.Start();
        p.BeginErrorReadLine();

        // Parse progress from stdout
        var stdoutTask = Task.Run(async () =>
        {
            while (!p.StandardOutput.EndOfStream)
            {
                var line = await p.StandardOutput.ReadLineAsync();
                if (line == null) break;

                if (durationUs > 0 && line.StartsWith("out_time_us="))
                {
                    var val = line.Substring("out_time_us=".Length);
                    if (long.TryParse(val, out var currentUs) && currentUs >= 0)
                    {
                        int pct = (int)Math.Min(100, currentUs * 100 / durationUs);
                        onProgress?.Invoke(pct);
                    }
                }
            }
        }, ct);

        try
        {
            // WaitForExitAsync genuinely observes the token, unlike Task.Run(() => WaitForExit(), ct)
            await p.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            await ProcessUtil.KillAndWaitAsync(p);
            await FileUtil.TryDeleteAsync(output, onLog);
            throw;
        }

        try { await stdoutTask; } catch (OperationCanceledException) { }
        if (p.ExitCode == 0) return true;

        await FileUtil.TryDeleteAsync(output, onLog);
        return false;
    }
}
