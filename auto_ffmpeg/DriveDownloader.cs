namespace auto_ffmpeg;

using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

public static class DriveDownloader
{
    // Matches yt-dlp progress lines like: "[download]  12.3% of 45.6MiB ..."
    private static readonly Regex DownloadPctRegex =
        new(@"\[download\]\s+(\d+(?:\.\d+)?)%", RegexOptions.Compiled);

    private static string? _cachedYtDlp;
    private static string? _cachedAria2c;

    public static string? ResolveYtDlpPath() => ResolveExe("yt-dlp", ref _cachedYtDlp);

    /// <summary>Locate aria2c.exe (bundled next to the app or on PATH). Null if unavailable.</summary>
    public static string? ResolveAria2cPath() => ResolveExe("aria2c", ref _cachedAria2c);

    private static string? ResolveExe(string name, ref string? cache)
    {
        if (cache != null && File.Exists(cache)) return cache;

        string local = Path.Combine(AppContext.BaseDirectory, name + ".exe");
        if (File.Exists(local)) return cache = local;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "where",
                Arguments = name,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            string? line = p?.StandardOutput.ReadLine();
            if (!string.IsNullOrWhiteSpace(line) && File.Exists(line))
                return cache = line;
        }
        catch { }
        return null;
    }

    /// <summary>
    /// Download from Google Drive using yt-dlp.
    /// Drive serves a single progressive stream, so no DASH format selection / merging.
    /// </summary>
    public static async Task<bool> DownloadAsync(
        string url,
        string? browser, string profile,
        string? cookiesFile,
        bool useAria2c,
        string outputDir,
        CancellationToken ct,
        Action<string>? onLog = null,
        Action<int>? onProgress = null)
    {
        var ytdlp = ResolveYtDlpPath();
        if (ytdlp is null)
        {
            onLog?.Invoke("[ERROR] Khong tim thay yt-dlp.exe. Hay dat yt-dlp.exe cung thu muc ung dung hoac them vao PATH.");
            return false;
        }

        var browserSpec = string.IsNullOrEmpty(browser)
            ? browser
            : string.IsNullOrEmpty(profile) ? browser : $"{browser}:{profile}";

        var args = new List<string>();
        if (!string.IsNullOrEmpty(cookiesFile) && File.Exists(cookiesFile))
            args.AddRange(["--cookies", cookiesFile]);
        else if (!string.IsNullOrEmpty(browserSpec))
            args.AddRange(["--cookies-from-browser", browserSpec]);

        // aria2c downloads in parallel segments (like IDM), bypassing Drive's single-connection throttle
        if (useAria2c)
        {
            var aria2c = ResolveAria2cPath();
            if (aria2c != null)
                args.AddRange(["--downloader", aria2c, "--downloader-args", "aria2c:-x 16 -s 16 -k 1M"]);
            else
                onLog?.Invoke("[WARN] Khong tim thay aria2c.exe, tai bang che do thuong (cham hon). Dat aria2c.exe cung thu muc ung dung de tang toc.");
        }

        // --newline forces yt-dlp to emit progress on separate lines so we can parse %
        args.AddRange(["--newline", url, "-o", "%(title)s.%(ext)s"]);
        var psi = ProcessUtil.StartInfo(ytdlp, args, workingDirectory: outputDir);

        // snapshot existing files so a cancel only deletes partials we created
        var filesBefore = SnapshotFiles(outputDir);

        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };

        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            onLog?.Invoke(e.Data);
            var m = DownloadPctRegex.Match(e.Data);
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
                onProgress?.Invoke((int)pct);
        };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) onLog?.Invoke(e.Data); };

        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        try
        {
            // WaitForExitAsync genuinely observes the token, unlike Task.Run(() => WaitForExit(), ct)
            await proc.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            await ProcessUtil.KillAndWaitAsync(proc);
            await CleanupPartialsAsync(outputDir, filesBefore, onLog);
            throw;
        }

        return proc.ExitCode == 0;
    }

    private static bool IsPartialFile(string name) =>
        name.Contains(".part", StringComparison.OrdinalIgnoreCase)   // .part and .part-FragN
        || name.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".temp", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Delete yt-dlp partial/temp files created during this download (those not present in filesBefore).
    /// Retries briefly since the killed process may still hold the file handle.
    /// </summary>
    internal static HashSet<string> SnapshotFiles(string dir)
    {
        try { return Directory.EnumerateFiles(dir).ToHashSet(StringComparer.OrdinalIgnoreCase); }
        catch { return new(StringComparer.OrdinalIgnoreCase); }
    }

    internal static async Task CleanupPartialsAsync(string dir, HashSet<string> filesBefore, Action<string>? onLog)
    {
        List<string> targets;
        try
        {
            targets = Directory.EnumerateFiles(dir)
                .Where(f => !filesBefore.Contains(f) && IsPartialFile(Path.GetFileName(f)))
                .ToList();
        }
        catch { return; }

        foreach (var f in targets)
            await FileUtil.TryDeleteAsync(f, onLog);
    }
}
