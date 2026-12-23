namespace auto_ffmpeg;

using System.Diagnostics;
using System.Drawing;

// "Che GIF / meme" tab: cut a clip out of a video, add speed/reverse/boomerang + meme captions,
// export a looping GIF or a short silent mp4, and show the result right in the app.
public partial class MainForm
{
    static readonly string[] MemeVideoExts = [".mp4", ".mkv", ".webm", ".mov", ".avi", ".m4v", ".flv", ".ts"];

    readonly TextBox txtMemeVideo = new() { ReadOnly = true };
    readonly Button btnPickMemeVideo = new() { Text = "Video..." };
    readonly NumericUpDown numMemeStart = new() { DecimalPlaces = 1, Increment = 0.5m, Maximum = 100000, Width = 80 };
    readonly NumericUpDown numMemeDuration = new() { DecimalPlaces = 1, Increment = 0.5m, Minimum = 0.5m, Maximum = (decimal)MemeMaker.MaxDurationSec, Value = 3, Width = 70 };
    readonly Label lblMemeInfo = new() { AutoSize = true, Text = "" };
    readonly ComboBox cboMemeWidth = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
    readonly ComboBox cboMemeFps = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 55 };
    readonly ComboBox cboMemeSpeed = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 65 };
    readonly CheckBox chkMemeReverse = new() { Text = "Chay nguoc", AutoSize = true };
    readonly CheckBox chkMemeBoomerang = new() { Text = "Boomerang (xuoi roi nguoc)", AutoSize = true };
    readonly TextBox txtMemeTop = new() { PlaceholderText = "vd: KHI CODE CHAY LAN DAU" };
    readonly TextBox txtMemeBottom = new() { PlaceholderText = "vd: VA NO CHAY THAT" };
    readonly RadioButton rdoMemeGif = new() { Text = "GIF", AutoSize = true, Checked = true };
    readonly RadioButton rdoMemeMp4 = new() { Text = "MP4", AutoSize = true };
    readonly Button btnMemePreview = new() { Text = "Xem truoc", Width = 110, Height = 38 };
    readonly Button btnMakeMeme = new() { Text = "TAO MEME", Width = 160, Height = 38 };
    readonly PictureBox picMeme = new() { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(24, 26, 30), Cursor = Cursors.Hand };

    MemoryStream? _memeImageStream;   // GIF animation needs its source stream alive while shown
    string? _lastMemeOutput;
    long _memeVideoDurationUs;

    Panel BuildMemeCard()
    {
        StyleSecondary(btnPickMemeVideo);
        StyleSecondary(btnMemePreview);
        StylePrimary(btnMakeMeme);
        lblMemeInfo.ForeColor = MutedColor;
        lblMemeInfo.Padding = new Padding(8, 6, 0, 0);

        cboMemeWidth.Items.AddRange(["320", "480", "640"]); cboMemeWidth.SelectedIndex = 1;
        cboMemeFps.Items.AddRange(["10", "15", "20", "25"]); cboMemeFps.SelectedIndex = 1;
        cboMemeSpeed.Items.AddRange(["0.5x", "1x", "1.5x", "2x"]); cboMemeSpeed.SelectedIndex = 1;

        var grid = NewFormGrid(7);
        grid.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, 104);
        AddRow(grid, "Video", txtMemeVideo, btnPickMemeVideo, row: 0);

        grid.Controls.Add(MakeLabel("Doan cat"), 0, 1);
        AddSpanned(grid, 1, Flow(Muted("Tu"), numMemeStart, Muted("s,  dai"), numMemeDuration, Muted("s"), lblMemeInfo));

        grid.Controls.Add(MakeLabel("Co anh"), 0, 2);
        AddSpanned(grid, 2, Flow(Muted("Rong"), cboMemeWidth, Muted(" FPS"), cboMemeFps, Muted(" Toc do"), cboMemeSpeed));

        grid.Controls.Add(MakeLabel("Hieu ung"), 0, 3);
        chkMemeReverse.Margin = new Padding(0, 6, 16, 0);
        chkMemeBoomerang.Margin = new Padding(0, 6, 0, 0);
        AddSpanned(grid, 3, Flow(chkMemeReverse, chkMemeBoomerang));

        AddRow(grid, "Chu tren", txtMemeTop, null, row: 4);
        AddRow(grid, "Chu duoi", txtMemeBottom, null, row: 5);
        grid.SetColumnSpan(txtMemeTop, 2);
        grid.SetColumnSpan(txtMemeBottom, 2);

        var actionRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = PanelColor, Padding = new Padding(0, 8, 0, 0) };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        rdoMemeGif.Margin = new Padding(0, 10, 16, 0);
        rdoMemeMp4.Margin = new Padding(0, 10, 0, 0);
        var formatFlow = Flow(rdoMemeGif, rdoMemeMp4);
        var btnFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = PanelColor };
        btnFlow.Controls.Add(btnMemePreview);
        btnFlow.Controls.Add(btnMakeMeme);
        actionRow.Controls.Add(formatFlow, 0, 0);
        actionRow.Controls.Add(btnFlow, 1, 0);
        grid.SetColumnSpan(actionRow, 3);
        grid.Controls.Add(actionRow, 0, 6);

        // preview on the right
        var previewHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = PanelColor, Padding = new Padding(14, 0, 0, 0) };
        previewHost.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        previewHost.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        picMeme.Dock = DockStyle.Fill;
        previewHost.Controls.Add(picMeme, 0, 0);
        previewHost.Controls.Add(new Label
        {
            Text = "Keo tha video vao day.\nDouble-click anh de mo file.",
            AutoSize = true, ForeColor = MutedColor, Font = new Font("Segoe UI", 8.5f), Margin = new Padding(0, 4, 0, 0)
        }, 0, 1);

        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = PanelColor };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        split.Controls.Add(grid, 0, 0);
        split.Controls.Add(previewHost, 1, 0);
        return split;
    }

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var f = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, BackColor = PanelColor, Margin = new Padding(0, 2, 0, 4) };
        foreach (var c in controls)
        {
            if (c is NumericUpDown or ComboBox) c.Margin = new Padding(2, 2, 4, 0);
            f.Controls.Add(c);
        }
        return f;
    }

    static Label Muted(string text) => new() { Text = text, AutoSize = true, ForeColor = MutedColor, Padding = new Padding(0, 6, 0, 0) };

    static void AddSpanned(TableLayoutPanel grid, int row, Control c)
    {
        grid.SetColumnSpan(c, 2);
        grid.Controls.Add(c, 1, row);
    }

    void WireMemeEvents(TabPage tabMeme)
    {
        btnPickMemeVideo.Click += async (_, _) =>
        {
            using var ofd = new OpenFileDialog { Title = "Chon video", Filter = "Video|*" + string.Join(";*", MemeVideoExts) + "|Tat ca|*.*" };
            if (ofd.ShowDialog(this) == DialogResult.OK) await LoadMemeVideoAsync(ofd.FileName);
        };
        btnMemePreview.Click += async (_, _) => await RefreshMemePreviewAsync();
        btnMakeMeme.Click += async (_, _) => await RunMakeMemeAsync();
        picMeme.DoubleClick += (_, _) =>
        {
            if (_lastMemeOutput != null && File.Exists(_lastMemeOutput))
                try { Process.Start(new ProcessStartInfo(_lastMemeOutput) { UseShellExecute = true }); } catch { }
        };

        tabMeme.DragEnter += (_, e) => { if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy; };
        tabMeme.DragDrop += async (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files) return;
            var video = files.FirstOrDefault(f => MemeVideoExts.Contains(Path.GetExtension(f).ToLowerInvariant()));
            if (video != null) await LoadMemeVideoAsync(video);
        };
    }

    async Task LoadMemeVideoAsync(string path)
    {
        txtMemeVideo.Text = path;
        _lastMemeOutput = null;
        lblMemeInfo.Text = "dang doc...";
        _memeVideoDurationUs = await FfmpegService.GetDurationUsAsync(path);
        if (_memeVideoDurationUs > 0)
        {
            var secs = _memeVideoDurationUs / 1_000_000m;
            lblMemeInfo.Text = $"(video {TimeSpan.FromSeconds((double)secs):mm\\:ss\\.f})";
            numMemeStart.Maximum = Math.Max(0, secs - 0.1m);
            numMemeStart.Value = Math.Min(numMemeStart.Value, numMemeStart.Maximum);
        }
        else lblMemeInfo.Text = "";
        await RefreshMemePreviewAsync();
    }

    MemeOptions? CollectMemeOptions(bool showErrors)
    {
        string input = txtMemeVideo.Text;
        if (string.IsNullOrEmpty(input) || !File.Exists(input))
        {
            if (showErrors) MessageBox.Show(this, "Hay chon (hoac keo tha) 1 file video.", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        double start = (double)numMemeStart.Value;
        double duration = (double)numMemeDuration.Value;
        if (_memeVideoDurationUs > 0)
        {
            double total = _memeVideoDurationUs / 1_000_000.0;
            duration = Math.Min(duration, total - start);   // keeps the progress bar honest near the end
        }

        double speed = double.Parse(cboMemeSpeed.Text.TrimEnd('x'), System.Globalization.CultureInfo.InvariantCulture);
        return new MemeOptions(input, start, duration, int.Parse(cboMemeWidth.Text), int.Parse(cboMemeFps.Text), speed,
            chkMemeReverse.Checked, chkMemeBoomerang.Checked, txtMemeTop.Text, txtMemeBottom.Text,
            rdoMemeGif.Checked ? MemeFormat.Gif : MemeFormat.Mp4);
    }

    async Task RefreshMemePreviewAsync()
    {
        var o = CollectMemeOptions(showErrors: false);
        if (o is null || FfmpegService.ResolveFfmpegPath() is null) return;

        btnMemePreview.Enabled = false;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var png = await MemeMaker.RenderPreviewAsync(o, cts.Token, AppendLog);
            if (png != null) ShowMemeImage(png);
        }
        catch (Exception ex) { AppendLog("[WARN] Khong tao duoc anh xem truoc: " + ex.Message); }
        finally { btnMemePreview.Enabled = _cts == null; }
    }

    void ShowMemeImage(byte[] bytes)
    {
        var oldImage = picMeme.Image;
        var oldStream = _memeImageStream;
        _memeImageStream = new MemoryStream(bytes);
        picMeme.Image = Image.FromStream(_memeImageStream);
        oldImage?.Dispose();
        oldStream?.Dispose();
    }

    async Task RunMakeMemeAsync()
    {
        var o = CollectMemeOptions(showErrors: true);
        if (o is null) return;
        if (FfmpegService.ResolveFfmpegPath() is null)
        {
            MessageBox.Show(this, "Khong tim thay ffmpeg.\n- Dat ffmpeg.exe cung thu muc .exe cua ung dung, hoac\n- Them ffmpeg vao PATH.", "Thieu ffmpeg", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (o.DurationSec <= 0)
        {
            MessageBox.Show(this, "Diem bat dau nam ngoai do dai video.", "Sai doan cat", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string output = MemeMaker.SuggestOutputPath(o.Input, o.Format);

        ClearLog();
        SetProcessingState(true);
        SetStatus(o.Format == MemeFormat.Gif ? "Dang tao GIF..." : "Dang tao MP4...");
        AppendLog($"[INFO] Cat {o.StartSec:0.#}s -> {o.StartSec + o.DurationSec:0.#}s, rong {o.Width}px, {o.Fps} fps, toc do {o.Speed}x" +
                  (o.Reverse ? ", chay nguoc" : "") + (o.Boomerang ? ", boomerang" : ""));

        try
        {
            bool ok = await MemeMaker.MakeAsync(o, output, _cts!.Token, UpdateProgress, AppendLog);
            if (ok)
            {
                _lastMemeOutput = output;
                long size = new FileInfo(output).Length;
                AppendLog($"[OK] Da tao: {output} ({size / 1024.0 / 1024.0:0.00} MB)");
                SetStatus($"Xong! {Path.GetFileName(output)} - double-click anh de mo.");
                progress.Value = 100;
                if (o.Format == MemeFormat.Gif) ShowMemeImage(await File.ReadAllBytesAsync(output));
            }
            else
            {
                _hadError = true;
                SetStatus("Loi khi tao meme.", error: true);
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("Da huy.");
            AppendLog("[INFO] Nguoi dung da huy.");
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally { SetProcessingState(false); }
    }
}
