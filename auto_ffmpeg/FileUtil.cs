namespace auto_ffmpeg;

using System.Diagnostics;

public static class FileUtil
{
    /// <summary>
    /// Returns <paramref name="path"/> if no file exists there, otherwise "name (1).ext", "name (2).ext"...
    /// so a download never silently overwrites an existing file.
    /// </summary>
    public static string GetUniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path) ?? "";
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 1; ; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
        }
    }

    /// <summary>
    /// Delete a file, retrying briefly because a just-killed process may still hold the handle.
    /// Returns true if the file is gone (including when it never existed).
    /// </summary>
    public static async Task<bool> TryDeleteAsync(string path, Action<string>? onLog = null)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (!File.Exists(path)) return true;
                File.Delete(path);
                onLog?.Invoke($"[INFO] Da xoa file do dang: {Path.GetFileName(path)}");
                return true;
            }
            catch (IOException) when (attempt < 4) { await Task.Delay(200); }
            catch (UnauthorizedAccessException) when (attempt < 4) { await Task.Delay(200); }
            catch (Exception ex)
            {
                onLog?.Invoke($"[WARN] Khong xoa duoc {Path.GetFileName(path)}: {ex.Message}");
                return false;
            }
        }
        return false;
    }
}

public static class ProcessUtil
{
    /// <summary>
    /// Build a hidden, redirected ProcessStartInfo. Arguments go through ArgumentList so values
    /// containing spaces or double quotes (titles, URLs, user-typed UA/Referer) are escaped correctly.
    /// </summary>
    public static ProcessStartInfo StartInfo(string exe, IEnumerable<string> args, string? workingDirectory = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        if (workingDirectory != null) psi.WorkingDirectory = workingDirectory;
        foreach (var a in args) psi.ArgumentList.Add(a);
        return psi;
    }

    /// <summary>Kill the whole process tree and wait (bounded) for it to exit so its file handles are released.</summary>
    public static async Task KillAndWaitAsync(Process p)
    {
        try { p.Kill(entireProcessTree: true); } catch { }
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await p.WaitForExitAsync(timeout.Token);
        }
        catch { }
    }
}
