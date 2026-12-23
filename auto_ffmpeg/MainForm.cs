namespace auto_ffmpeg;

using System.Drawing;
using System.Text;

public partial class MainForm : Form
{
    // ====== Theme ======
    static readonly Color BgColor      = Color.FromArgb(245, 246, 248);
    static readonly Color PanelColor   = Color.White;
    static readonly Color TextColor    = Color.FromArgb(31, 35, 40);
    static readonly Color MutedColor   = Color.FromArgb(107, 114, 128);
    static readonly Color AccentColor  = Color.FromArgb(37, 99, 235);
    static readonly Color AccentHover  = Color.FromArgb(29, 78, 216);
    static readonly Color BorderColor  = Color.FromArgb(229, 231, 235);
    static readonly Color DangerColor  = Color.FromArgb(220, 38, 38);
    static readonly Color LogBg        = Color.FromArgb(24, 26, 30);
    static readonly Color LogFg        = Color.FromArgb(220, 220, 220);
    static readonly Color ReadyColor   = Color.FromArgb(34, 197, 94);   // green
    static readonly Color BusyColor    = Color.FromArgb(245, 158, 11);  // amber

    // status column index in lvPairs (kept as a const so adding/removing columns is safe)
    const int ColStatus = 5;

    // ====== Common (bottom area) ======
    readonly CheckBox chkCopy     = new() { Text = "Dung stream copy (-c copy) - nhanh nhat", Checked = true, AutoSize = true };
    readonly CheckBox chkFallback = new() { Text = "Tu dong fallback AAC neu copy loi",        Checked = true, AutoSize = true };
    readonly TextBox  txtLog      = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle };
    readonly Label    lblStatus   = new() { AutoSize = true, Text = "San sang." };
    readonly Panel    statusDot   = new() { Width = 10, Height = 10, BackColor = ReadyColor };
    readonly ProgressBar progress = new() { Style = ProgressBarStyle.Blocks, Minimum = 0, Maximum = 100, Height = 18 };
    readonly Button   btnCancel   = new() { Text = "Huy", Width = 80, Height = 32, Visible = false };
    readonly StringBuilder _logBuf = new();
    readonly object _logLock = new();
    System.Windows.Forms.Timer _logTimer = null!;
    CancellationTokenSource? _cts;
    bool _hadError;
    bool _closeRequested;   // user closed the window mid-operation: cancel, let cleanup finish, then close

    // ====== Single tab ======
    readonly TextBox txtVideo     = new() { ReadOnly = true };
    readonly TextBox txtAudio     = new() { ReadOnly = true };
    readonly TextBox txtOutput    = new() { ReadOnly = true };
    readonly Button  btnPickVideo  = new() { Text = "Video..." };
    readonly Button  btnPickAudio  = new() { Text = "Audio..." };
    readonly Button  btnPickOutput = new() { Text = "Noi luu..." };
    readonly Button  btnRun        = new() { Text = "GHEP 1 CAP", Width = 180, Height = 38 };

    // ====== Batch tab ======
    readonly TextBox txtFolder      = new() { ReadOnly = true };
    readonly Button  btnPickFolder  = new() { Text = "Thu muc..." };
    readonly Button  btnScan        = new() { Text = "Quet cap trung ten", Width = 180, Height = 34 };
    readonly Button  btnBatchMerge  = new() { Text = "GHEP TAT CA", Width = 180, Height = 38 };
    readonly ListView lvPairs = new()
    {
        View = View.Details,
        CheckBoxes = true,
        FullRowSelect = true,
        GridLines = false,
        BorderStyle = BorderStyle.FixedSingle
    };

    // ====== Drive tab ======
    readonly TextBox txtDriveUrl       = new();
    readonly Button  btnDownloadDrive  = new() { Text = "TAI VE", Width = 180, Height = 38 };
    readonly Button  btnProbeProgressive = new() { Text = "Probe progressive (debug)", Width = 220, Height = 32 };
    readonly ComboBox cboBrowser       = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    readonly RadioButton rdoFast = new() { Text = "Nhanh (DASH qua trinh duyet)", AutoSize = true, Checked = true };
    readonly RadioButton rdoYtdlp = new() { Text = "Thuong (yt-dlp)", AutoSize = true };
    readonly TextBox txtChromeProfile  = new() { PlaceholderText = "mac dinh", Width = 140, Enabled = false };
    readonly TextBox txtCookiesFile    = new() { ReadOnly = true };
    readonly Button  btnPickCookies    = new() { Text = "cookies.txt..." };
    readonly CheckBox chkFastDownload  = new() { Text = "Tang toc (aria2c)", AutoSize = true, Checked = true };
    readonly TextBox txtDriveOutDir    = new() { ReadOnly = true, Text = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) };
    readonly Button  btnPickDriveOutDir = new() { Text = "Thu muc..." };

    // ====== HLS (m3u8) tab ======
    readonly TextBox txtHlsUrl = new();
    readonly RadioButton rdoHlsFfmpeg = new() { Text = "ffmpeg (nhanh, khong resume)", AutoSize = true, Checked = true };
    readonly RadioButton rdoHlsYtdlp = new() { Text = "yt-dlp (tu resume)", AutoSize = true };
    readonly TextBox txtReferer = new() { Text = "https://iframe.mediadelivery.net/" };
    readonly TextBox txtUserAgent = new() { Text = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/150.0.0.0 Safari/537.36" };
    readonly Button btnDownloadHls = new() { Text = "TAI VE", Width = 180, Height = 38 };

    Button[] ActionButtons => [btnRun, btnBatchMerge, btnDownloadDrive, btnProbeProgressive, btnScan, btnDownloadHls,
                                btnPickVideo, btnPickAudio, btnPickOutput, btnPickFolder, btnPickCookies, btnPickDriveOutDir,
                                btnMakeMeme, btnMemePreview, btnPickMemeVideo];

    public MainForm()
    {
        Text = "Auto FFmpeg Muxer";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 940;
        Height = 900;
        Font = new Font("Segoe UI", 10f);
        BackColor = BgColor;
        ForeColor = TextColor;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        // Style primary action buttons
        StylePrimary(btnRun);
        StylePrimary(btnBatchMerge);
        StylePrimary(btnDownloadDrive);
        StyleSecondary(btnScan);
        StyleSecondary(btnPickVideo);
        StyleSecondary(btnPickAudio);
        StyleSecondary(btnPickOutput);
        StyleSecondary(btnPickFolder);
        StyleSecondary(btnPickCookies);
        StyleSecondary(btnPickDriveOutDir);
        StyleSecondary(btnProbeProgressive);
        StylePrimary(btnDownloadHls);
        StyleDanger(btnCancel);

        // Log styling
        txtLog.BackColor = LogBg;
        txtLog.ForeColor = LogFg;
        txtLog.Font = new Font("Consolas", 9f);

        // ====== Header ======
        var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = PanelColor };
        var headerTitle = new Label
        {
            Text = "Auto FFmpeg Muxer",
            Font = new Font("Segoe UI Semibold", 15f, FontStyle.Bold),
            ForeColor = TextColor,
            AutoSize = true,
            Location = new Point(20, 14)
        };
        var headerSub = new Label
        {
            Text = "Ghep video + audio  -  Tai video tu Google Drive / m3u8  -  Che GIF / meme",
            Font = new Font("Segoe UI", 9f),
            ForeColor = MutedColor,
            AutoSize = true,
            Location = new Point(22, 50)
        };
        header.Controls.Add(headerTitle);
        header.Controls.Add(headerSub);
        var headerBorder = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = BorderColor };
        header.Controls.Add(headerBorder);

        // ====== Tabs ======
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(14, 8),
            SizeMode = TabSizeMode.Normal,
            ItemSize = new Size(0, 34)
        };
        var tabSingle = new TabPage("Ghep 1 cap") { AllowDrop = true, BackColor = BgColor, Padding = new Padding(14) };
        var tabBatch  = new TabPage("Ghep theo thu muc") { AllowDrop = true, BackColor = BgColor, Padding = new Padding(14) };
        var tabDrive  = new TabPage("Tai tu Google Drive") { BackColor = BgColor, Padding = new Padding(14) };
        var tabHls    = new TabPage("Tai m3u8 / HLS") { BackColor = BgColor, Padding = new Padding(14) };
        tabs.TabPages.Add(tabSingle);
        tabs.TabPages.Add(tabBatch);
        tabs.TabPages.Add(tabDrive);
        var tabMeme   = new TabPage("Che GIF / meme") { AllowDrop = true, BackColor = BgColor, Padding = new Padding(14) };
        tabs.TabPages.Add(tabHls);
        tabs.TabPages.Add(tabMeme);

        // ====== Single tab content ======
        tabSingle.Controls.Add(BuildCard(BuildSingleCard()));

        // ====== Batch tab content ======
        tabBatch.Controls.Add(BuildCard(BuildBatchCard()));

        // ====== Drive tab content ======
        tabDrive.Controls.Add(BuildCard(BuildDriveCard()));

        // ====== HLS tab content ======
        tabHls.Controls.Add(BuildCard(BuildHlsCard()));

        // ====== Meme tab content ======
        tabMeme.Controls.Add(BuildCard(BuildMemeCard()));

        // ====== Bottom shared area ======
        var bottom = new Panel { Dock = DockStyle.Fill, BackColor = BgColor, Padding = new Padding(14, 6, 14, 14) };

        var bottomCard = new Panel { Dock = DockStyle.Fill, BackColor = PanelColor, Padding = new Padding(16) };
        bottomCard.Paint += (s, e) => DrawCardBorder((Panel)s!, e);

        var bottomTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = PanelColor
        };
        bottomTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bottomTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bottomTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bottomTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bottomTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var optionsFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        optionsFlow.Controls.Add(chkCopy);
        optionsFlow.Controls.Add(new Label { Width = 16 });
        optionsFlow.Controls.Add(chkFallback);
        bottomTable.Controls.Add(optionsFlow, 0, 0);

        bottomTable.Controls.Add(MakeSectionLabel("Nhat ky"), 0, 1);

        var logHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 6) };
        txtLog.Dock = DockStyle.Fill;
        logHost.Controls.Add(txtLog);
        bottomTable.Controls.Add(logHost, 0, 2);

        var progressRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Height = 36, BackColor = PanelColor
        };
        progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        progress.Dock = DockStyle.Fill;
        progress.Margin = new Padding(0, 9, 8, 0);
        progressRow.Controls.Add(progress, 0, 0);
        progressRow.Controls.Add(btnCancel, 1, 0);
        bottomTable.Controls.Add(progressRow, 0, 3);

        var statusFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        statusDot.Margin = new Padding(0, 6, 8, 0);
        lblStatus.Font = new Font("Segoe UI", 9.5f);
        lblStatus.ForeColor = MutedColor;
        statusFlow.Controls.Add(statusDot);
        statusFlow.Controls.Add(lblStatus);
        bottomTable.Controls.Add(statusFlow, 0, 4);

        bottomCard.Controls.Add(bottomTable);
        bottom.Controls.Add(bottomCard);

        // ====== Root layout ======
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = BgColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 460));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.Dock = DockStyle.Fill;
        bottom.Dock = DockStyle.Fill;
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(tabs, 0, 1);
        root.Controls.Add(bottom, 0, 2);
        Controls.Add(root);

        WireEvents(tabSingle, tabBatch);
        WireMemeEvents(tabMeme);
        StartLogTimer();
    }

    // ====== UI builders ======

    Panel BuildSingleCard()
    {
        var grid = NewFormGrid(4);
        AddRow(grid, "File video",  txtVideo,  btnPickVideo);
        AddRow(grid, "File audio",  txtAudio,  btnPickAudio);
        AddRow(grid, "File xuat",   txtOutput, btnPickOutput);

        var actionFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Padding = new Padding(0, 14, 0, 0), BackColor = PanelColor };
        actionFlow.Controls.Add(btnRun);
        grid.SetColumnSpan(actionFlow, 3);
        grid.Controls.Add(actionFlow, 0, 3);
        grid.RowStyles[3] = new RowStyle(SizeType.Absolute, 60);

        return grid;
    }

    Panel BuildBatchCard()
    {
        var grid = NewFormGrid(3);
        AddRow(grid, "Thu muc nguon", txtFolder, btnPickFolder);

        var actionFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 4, 0, 8) };
        actionFlow.Controls.Add(btnScan);
        actionFlow.Controls.Add(new Label { Width = 8 });
        actionFlow.Controls.Add(btnBatchMerge);
        grid.SetColumnSpan(actionFlow, 3);
        grid.Controls.Add(actionFlow, 0, 1);

        lvPairs.Columns.Clear();
        lvPairs.Columns.Add("",                  28);
        lvPairs.Columns.Add("Ten co so",        260);
        lvPairs.Columns.Add("Video",             80);
        lvPairs.Columns.Add("Audio",             80);
        lvPairs.Columns.Add("Output",           200);
        lvPairs.Columns.Add("Trang thai",       140);
        lvPairs.Dock = DockStyle.Fill;
        var listHost = new Panel { Dock = DockStyle.Fill, Height = 150, Padding = new Padding(0, 4, 0, 0) };
        listHost.Controls.Add(lvPairs);
        grid.SetColumnSpan(listHost, 3);
        grid.Controls.Add(listHost, 0, 2);
        grid.RowStyles[2] = new RowStyle(SizeType.Percent, 100);

        return grid;
    }

    Panel BuildDriveCard()
    {
        var grid = NewFormGrid(6);
        AddRow(grid, "Link Drive", txtDriveUrl, null, row: 0);

        // method row
        var methodFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, BackColor = PanelColor };
        rdoFast.Margin = new Padding(0, 4, 16, 0);
        rdoYtdlp.Margin = new Padding(0, 4, 0, 0);
        methodFlow.Controls.Add(rdoFast);
        methodFlow.Controls.Add(rdoYtdlp);
        grid.Controls.Add(MakeLabel("Phuong thuc"), 0, 1);
        grid.SetColumnSpan(methodFlow, 2);
        grid.Controls.Add(methodFlow, 1, 1);

        // Cookies row
        var cookieFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, BackColor = PanelColor };
        cboBrowser.Items.AddRange(new object[] { "(Khong dung)", "Chrome", "Firefox", "Edge", "Brave" });
        cboBrowser.SelectedIndex = 0;
        cookieFlow.Controls.Add(cboBrowser);
        cookieFlow.Controls.Add(new Label { Text = "  Profile:", AutoSize = true, ForeColor = MutedColor, Padding = new Padding(0, 6, 4, 0) });
        cookieFlow.Controls.Add(txtChromeProfile);
        grid.Controls.Add(MakeLabel("Cookies trinh duyet"), 0, 2);
        grid.SetColumnSpan(cookieFlow, 2);
        grid.Controls.Add(cookieFlow, 1, 2);

        // cookies.txt
        var fileFlow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true, BackColor = PanelColor };
        fileFlow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fileFlow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        StyleInput(txtCookiesFile);
        txtCookiesFile.Dock = DockStyle.Fill;
        txtCookiesFile.Margin = new Padding(0, 0, 8, 0);
        fileFlow.Controls.Add(txtCookiesFile, 0, 0);
        fileFlow.Controls.Add(btnPickCookies, 1, 0);
        grid.Controls.Add(MakeLabel("Hoac file cookies"), 0, 3);
        grid.SetColumnSpan(fileFlow, 2);
        grid.Controls.Add(fileFlow, 1, 3);

        // output dir
        AddRow(grid, "Thu muc luu", txtDriveOutDir, btnPickDriveOutDir, row: 4);

        // action row: checkbox left (vertically centered), download + probe buttons right
        var actionRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = PanelColor, Padding = new Padding(0, 14, 0, 0) };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        chkFastDownload.Anchor = AnchorStyles.Left;
        var actionBtnFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, BackColor = PanelColor };
        actionBtnFlow.Controls.Add(btnProbeProgressive);
        actionBtnFlow.Controls.Add(new Label { Width = 8 });
        actionBtnFlow.Controls.Add(btnDownloadDrive);
        actionRow.Controls.Add(chkFastDownload, 0, 0);
        actionRow.Controls.Add(actionBtnFlow, 1, 0);
        grid.SetColumnSpan(actionRow, 3);
        grid.Controls.Add(actionRow, 0, 5);
        grid.RowStyles[5] = new RowStyle(SizeType.Absolute, 60);

        return grid;
    }

    Panel BuildHlsCard()
    {
        var grid = NewFormGrid(5);
        AddRow(grid, "Link m3u8", txtHlsUrl, null, row: 0);

        // method row
        var methodFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, BackColor = PanelColor };
        rdoHlsFfmpeg.Margin = new Padding(0, 4, 16, 0);
        rdoHlsYtdlp.Margin = new Padding(0, 4, 0, 0);
        methodFlow.Controls.Add(rdoHlsFfmpeg);
        methodFlow.Controls.Add(rdoHlsYtdlp);
        grid.Controls.Add(MakeLabel("Phuong thuc"), 0, 1);
        grid.SetColumnSpan(methodFlow, 2);
        grid.Controls.Add(methodFlow, 1, 1);

        AddRow(grid, "Referer", txtReferer, null, row: 2);
        AddRow(grid, "User-Agent", txtUserAgent, null, row: 3);

        var actionFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Padding = new Padding(0, 14, 0, 0), BackColor = PanelColor };
        actionFlow.Controls.Add(btnDownloadHls);
        grid.SetColumnSpan(actionFlow, 3);
        grid.Controls.Add(actionFlow, 0, 4);
        grid.RowStyles[4] = new RowStyle(SizeType.Absolute, 60);

        return grid;
    }

    TableLayoutPanel NewFormGrid(int rows)
    {
        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = rows,
            BackColor = PanelColor,
            Padding = new Padding(0)
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < rows; i++)
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return t;
    }

    int _autoRow;
    void AddRow(TableLayoutPanel grid, string label, TextBox input, Button? btn, int? row = null)
    {
        int r = row ?? _autoRow++;
        StyleInput(input);
        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(0, 4, 8, 8);
        grid.Controls.Add(MakeLabel(label), 0, r);
        grid.Controls.Add(input, 1, r);
        if (btn != null) grid.Controls.Add(btn, 2, r);
    }

    Panel BuildCard(Panel inner)
    {
        // resets the row counter for the next card built afterwards
        _autoRow = 0;
        var card = new Panel { Dock = DockStyle.Fill, BackColor = PanelColor, Padding = new Padding(18) };
        card.Paint += (s, e) => DrawCardBorder((Panel)s!, e);
        inner.Dock = DockStyle.Fill;
        card.Controls.Add(inner);
        return card;
    }

    static void DrawCardBorder(Panel p, PaintEventArgs e)
    {
        using var pen = new Pen(BorderColor);
        var r = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
        e.Graphics.DrawRectangle(pen, r);
    }

    static Label MakeLabel(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Width = 120,
        Height = 26,
        TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = MutedColor,
        Font = new Font("Segoe UI", 9.5f),
        Margin = new Padding(0, 6, 8, 8)
    };

    static Label MakeSectionLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = MutedColor,
        Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
        Margin = new Padding(0, 4, 0, 4)
    };

    static void StyleInput(TextBox tb)
    {
        tb.BorderStyle = BorderStyle.FixedSingle;
        tb.BackColor = Color.White;
        tb.Font = new Font("Segoe UI", 9.5f);
    }

    static void StylePrimary(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = AccentHover;
        b.BackColor = AccentColor;
        b.ForeColor = Color.White;
        b.Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
        if (b.Height < 34) b.Height = 38;
    }

    static void StyleSecondary(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = BorderColor;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(235, 238, 242);
        b.BackColor = Color.White;
        b.ForeColor = TextColor;
        b.Font = new Font("Segoe UI", 9.5f);
        b.Cursor = Cursors.Hand;
        b.Height = 30;
        if (b.Width < 110) b.Width = 120;
    }

    static void StyleDanger(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 28, 28);
        b.BackColor = DangerColor;
        b.ForeColor = Color.White;
        b.Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
    }

    void StartLogTimer()
    {
        _logTimer = new System.Windows.Forms.Timer { Interval = 150 };
        _logTimer.Tick += (_, _) =>
        {
            string s;
            lock (_logLock)
            {
                if (_logBuf.Length == 0) return;
                s = _logBuf.ToString();
                _logBuf.Clear();
            }
            txtLog.AppendText(s);
            txtLog.SelectionStart = txtLog.TextLength;
            txtLog.ScrollToCaret();
        };
        _logTimer.Start();
    }

    void WireEvents(TabPage tabSingle, TabPage tabBatch)
    {
        btnPickVideo.Click   += (_, _) => PickVideoSingle();
        btnPickAudio.Click   += (_, _) => PickFile(txtAudio, "Chon Audio", "Am thanh|*.m4a;*.mp3;*.aac;*.wav;*.flac;*.opus;*.ogg|Tat ca|*.*");
        btnPickOutput.Click  += (_, _) => PickSaveFile(txtOutput, "Noi luu", "MP4|*.mp4");
        btnRun.Click         += async (_, _) => await RunSingleAsync();
        btnPickFolder.Click  += (_, _) => PickFolder();
        btnScan.Click        += (_, _) => ScanPairs();
        btnBatchMerge.Click  += async (_, _) => await RunBatchAsync();
        btnDownloadDrive.Click += async (_, _) => await RunDriveDownloadAsync();
        btnProbeProgressive.Click += async (_, _) => await RunProbeProgressiveAsync();
        btnDownloadHls.Click += async (_, _) => await RunHlsDownloadAsync();
        btnCancel.Click      += (_, _) => _cts?.Cancel();
        cboBrowser.SelectedIndexChanged += (_, _) => txtChromeProfile.Enabled = cboBrowser.SelectedIndex > 0;
        btnPickCookies.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Title = "Chon file cookies", Filter = "Text|*.txt|Tat ca|*.*" };
            if (ofd.ShowDialog(this) == DialogResult.OK) txtCookiesFile.Text = ofd.FileName;
        };
        btnPickDriveOutDir.Click += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog { Description = "Chon thu muc luu video tai tu Drive" };
            if (fbd.ShowDialog(this) == DialogResult.OK) txtDriveOutDir.Text = fbd.SelectedPath;
        };

        tabSingle.DragEnter += (_, e) => { if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy; };
        tabSingle.DragDrop  += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files) return;
            foreach (var f in files)
            {
                var ext = Path.GetExtension(f).ToLower();
                if (FfmpegService.IsVideoExt(ext))
                {
                    txtVideo.Text = f;
                    SuggestOutputFor(f);
                }
                else if (FfmpegService.IsAudioExt(ext)) txtAudio.Text = f;
            }
        };

        tabBatch.DragEnter += (_, e) => { if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy; };
        tabBatch.DragDrop  += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths) return;
            var folder = paths.FirstOrDefault(p => Directory.Exists(p));
            if (folder != null) { txtFolder.Text = folder; ScanPairs(); }
        };
    }

    // ====== Helpers ======

    void PickFile(TextBox target, string title, string filter)
    {
        using var ofd = new OpenFileDialog { Title = title, Filter = filter };
        if (ofd.ShowDialog(this) == DialogResult.OK) target.Text = ofd.FileName;
    }

    void PickVideoSingle()
    {
        using var ofd = new OpenFileDialog { Title = "Chon Video", Filter = "MP4 Video|*.mp4|Tat ca|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        txtVideo.Text = ofd.FileName;
        SuggestOutputFor(ofd.FileName);
    }

    // fills the output path with "<video>_merged.mp4" when it is still empty
    void SuggestOutputFor(string videoPath)
    {
        if (!string.IsNullOrEmpty(txtOutput.Text)) return;
        var dir = Path.GetDirectoryName(videoPath)!;
        var name = Path.GetFileNameWithoutExtension(videoPath);
        txtOutput.Text = Path.Combine(dir, name + "_merged.mp4");
    }

    void PickSaveFile(TextBox target, string title, string filter)
    {
        using var sfd = new SaveFileDialog { Title = title, Filter = filter, DefaultExt = "mp4" };
        if (sfd.ShowDialog(this) == DialogResult.OK) target.Text = sfd.FileName;
    }

    void PickFolder()
    {
        using var fbd = new FolderBrowserDialog { Description = "Chon thu muc chua .mp4 va audio cung ten" };
        if (fbd.ShowDialog(this) == DialogResult.OK) txtFolder.Text = fbd.SelectedPath;
    }

    // Closing while ffmpeg/yt-dlp/aria2c run would orphan those processes and leave half-written
    // files. Cancel first, let the operation clean up, then close from SetProcessingState(false).
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_cts != null && !_closeRequested)
        {
            var answer = MessageBox.Show(this,
                "Dang xu ly. Thoat se huy tac vu hien tai va xoa file dang tai do.\nBan co chac muon thoat?",
                "Dang xu ly", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            e.Cancel = true;
            if (answer != DialogResult.Yes) return;

            _closeRequested = true;
            SetStatus("Dang huy de thoat...");
            _cts.Cancel();
            return;
        }
        base.OnFormClosing(e);
    }

    void SetProcessingState(bool isProcessing)
    {
        foreach (var btn in ActionButtons) btn.Enabled = !isProcessing;
        btnCancel.Visible = isProcessing;
        if (isProcessing)
        {
            _hadError = false;
            statusDot.BackColor = BusyColor;
            _cts = new CancellationTokenSource();
            progress.Value = 0;
        }
        else
        {
            // keep the red dot if the operation ended in error
            statusDot.BackColor = _hadError ? DangerColor : ReadyColor;
            _cts?.Dispose();
            _cts = null;
            if (_closeRequested) BeginInvoke(Close);
        }
    }

    void UpdateProgress(int percent)
    {
        if (InvokeRequired) Invoke(() => progress.Value = Math.Clamp(percent, 0, 100));
        else progress.Value = Math.Clamp(percent, 0, 100);
    }

    // first real % from yt-dlp flips the bar from marquee to a determinate value
    void OnDriveProgress(int percent)
    {
        if (InvokeRequired) { Invoke(() => OnDriveProgress(percent)); return; }
        if (progress.Style != ProgressBarStyle.Blocks) progress.Style = ProgressBarStyle.Blocks;
        progress.Value = Math.Clamp(percent, 0, 100);
    }

    void AppendLog(string line)
    {
        lock (_logLock) _logBuf.AppendLine(line);
    }

    // clears both the visible log and the pending buffer so a stale flush
    // from a previous run can't leak into the next one
    void ClearLog()
    {
        lock (_logLock) _logBuf.Clear();
        txtLog.Clear();
    }

    void ReportFailure(Exception ex)
    {
        SetStatus("Loi: " + ex.Message, error: true);
        AppendLog("[ERROR] " + ex);
    }

    void SetStatus(string text, bool error = false)
    {
        lblStatus.Text = text;
        lblStatus.ForeColor = error ? DangerColor : MutedColor;
        _hadError = error;
        if (error) statusDot.BackColor = DangerColor;
    }

    // ====== Single merge ======

    async Task RunSingleAsync()
    {
        var video = txtVideo.Text.Trim();
        var audio = txtAudio.Text.Trim();
        var output = txtOutput.Text.Trim();

        if (!File.Exists(video)) { MessageBox.Show(this, "Chua chon hoac khong tim thay video .mp4", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (!File.Exists(audio)) { MessageBox.Show(this, "Chua chon hoac khong tim thay file audio", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (string.IsNullOrWhiteSpace(output)) { MessageBox.Show(this, "Chua chon noi luu file xuat .mp4", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

        if (FfmpegService.ResolveFfmpegPath() is null)
        {
            MessageBox.Show(this, "Khong tim thay ffmpeg.\n- Dat ffmpeg.exe cung thu muc .exe cua ung dung, hoac\n- Them ffmpeg vao PATH.", "Thieu ffmpeg", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        ClearLog();
        SetProcessingState(true);
        SetStatus("Dang ghep 1 cap...");

        try
        {
            var ok = await FfmpegService.MergeAsync(video, audio, output,
                chkCopy.Checked, chkFallback.Checked, _cts!.Token,
                onProgress: UpdateProgress, onLog: AppendLog);

            progress.Value = 100;
            SetStatus(ok ? "Hoan tat!" : "Co loi khi ghep.", error: !ok);
            if (ok)
            {
                try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{output}\""); } catch { }
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("Da huy.");
            AppendLog("[INFO] Nguoi dung da huy.");
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally
        {
            SetProcessingState(false);
        }
    }

    // ====== Batch scan ======

    void ScanPairs()
    {
        lvPairs.Items.Clear();
        var dir = txtFolder.Text.Trim();
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            MessageBox.Show(this, "Chua chon thu muc hop le.", "Thong bao", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var files = Directory.EnumerateFiles(dir)
            .Where(p =>
            {
                var ext = Path.GetExtension(p).ToLower();
                return FfmpegService.IsVideoExt(ext) || FfmpegService.IsAudioExt(ext);
            })
            .ToList();

        var byBase = files.GroupBy(p => Path.GetFileNameWithoutExtension(p));
        int count = 0;
        foreach (var grp in byBase)
        {
            var vids = grp.Where(p => FfmpegService.IsVideoExt(Path.GetExtension(p).ToLower())).ToList();
            var auds = grp.Where(p => FfmpegService.IsAudioExt(Path.GetExtension(p).ToLower())).ToList();
            if (vids.Count == 0 || auds.Count == 0) continue;

            var audioPick = auds.OrderBy(p => FfmpegService.AudioExtPriority(Path.GetExtension(p))).First();
            var videoPick = vids.First();
            var output = Path.Combine(dir, grp.Key + "_merged.mp4");

            var item = new ListViewItem() { Checked = true };
            item.SubItems.Add(grp.Key);
            item.SubItems.Add(Path.GetExtension(videoPick).ToLower().TrimStart('.'));
            item.SubItems.Add(Path.GetExtension(audioPick).ToLower().TrimStart('.'));
            item.SubItems.Add(Path.GetFileName(output));
            item.SubItems.Add("Dang cho");
            item.Tag = new PairInfo { Video = videoPick, Audio = audioPick, Output = output, Basename = grp.Key };
            lvPairs.Items.Add(item);
            count++;
        }

        SetStatus(count > 0 ? $"Da tim thay {count} cap trung ten." : "Khong tim thay cap nao.");
    }

    // ====== Batch merge ======

    async Task RunBatchAsync()
    {
        if (lvPairs.Items.Count == 0)
        {
            MessageBox.Show(this, "Chua co cap nao de ghep. Hay bam 'Quet cap trung ten' truoc.", "Thong bao", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var selected = lvPairs.Items.Cast<ListViewItem>().Where(it => it.Checked).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "Ban chua tick chon cap nao.", "Thong bao", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (FfmpegService.ResolveFfmpegPath() is null)
        {
            MessageBox.Show(this, "Khong tim thay ffmpeg.", "Thieu ffmpeg", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        ClearLog();
        SetProcessingState(true);
        SetStatus($"Dang ghep {selected.Count} cap...");
        int totalPairs = selected.Count;
        int completedPairs = 0;
        int failedPairs = 0;

        try
        {
            foreach (var item in selected)
            {
                _cts!.Token.ThrowIfCancellationRequested();
                var info = (PairInfo)item.Tag!;
                SetStatus($"Dang ghep {completedPairs + 1}/{totalPairs}: {info.Basename}");
                item.SubItems[ColStatus].Text = "Dang xu ly...";

                int cp = completedPairs;
                bool ok;
                try
                {
                    ok = await FfmpegService.MergeAsync(
                        info.Video!, info.Audio!, info.Output!,
                        chkCopy.Checked, chkFallback.Checked, _cts!.Token,
                        onProgress: pct => UpdateProgress((cp * 100 + pct) / totalPairs),
                        onLog: AppendLog);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // one bad pair must not abort the rest of the batch
                    AppendLog($"[ERROR] {info.Basename}: {ex.Message}");
                    ok = false;
                }

                item.SubItems[ColStatus].Text = ok ? "OK" : "Loi";
                if (!ok) failedPairs++;
                completedPairs++;
                UpdateProgress(completedPairs * 100 / totalPairs);
            }

            SetStatus(failedPairs == 0
                    ? $"Hoan tat batch: {totalPairs}/{totalPairs} OK."
                    : $"Xong batch: {totalPairs - failedPairs} OK, {failedPairs} loi (xem log).",
                error: failedPairs > 0);
        }
        catch (OperationCanceledException)
        {
            SetStatus("Da huy batch.");
            AppendLog("[INFO] Nguoi dung da huy.");
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally
        {
            SetProcessingState(false);
        }
    }

    // ====== Drive download ======

    private async Task<bool> DownloadFastAsync(string url, string outDir, string? browser, CancellationToken ct)
    {
        var fileId = DriveLink.ExtractFileId(url);
        if (fileId is null) { AppendLog("[ERROR] Link Drive khong hop le."); return false; }

        SetStatus("Dang lay link video (WebView2)...");
        using var capturer = new GoogleVideoCapturer();
        var cap = await capturer.CaptureAsync(fileId, browser, ct, AppendLog);

        ct.ThrowIfCancellationRequested();

        if (cap is null)
        {
            AppendLog("[WARN] Khong bat duoc link nhanh, chuyen sang yt-dlp...");
            return await DriveDownloader.DownloadAsync(url, browser, txtChromeProfile.Text.Trim(),
                txtCookiesFile.Text.Trim(), chkFastDownload.Checked, outDir, ct, AppendLog, OnDriveProgress);
        }

        var videoTmp = FileUtil.GetUniquePath(Path.Combine(outDir, $"{cap.Title}.video.{cap.VideoExt}"));
        var audioTmp = FileUtil.GetUniquePath(Path.Combine(outDir, $"{cap.Title}.audio.{cap.AudioExt}"));
        var container = (cap.VideoExt == "mp4" && cap.AudioExt == "m4a") ? "mp4" : "mkv";
        // an existing file with the same title is kept: save as "Title (1).mp4" instead of overwriting
        var outPath  = FileUtil.GetUniquePath(Path.Combine(outDir, $"{cap.Title}.{container}"));
        if (!string.Equals(Path.GetFileName(outPath), $"{cap.Title}.{container}", StringComparison.OrdinalIgnoreCase))
            AppendLog($"[INFO] Da co file cung ten, se luu thanh: {Path.GetFileName(outPath)}");

        try
        {
            SetStatus("Dang tai video...");
            if (!await DownloadStreamFastAsync(cap.VideoUrl, videoTmp, capturer, ct))
            { AppendLog("[WARN] Tai video that bai, chuyen sang yt-dlp..."); return await FallbackYtdlpAsync(url, browser, outDir, ct); }
            SetStatus("Dang tai audio...");
            if (!await DownloadStreamFastAsync(cap.AudioUrl, audioTmp, capturer, ct))
            { AppendLog("[WARN] Tai audio that bai, chuyen sang yt-dlp..."); return await FallbackYtdlpAsync(url, browser, outDir, ct); }
            SetStatus("Dang ghep...");
            return await FfmpegService.MergeAsync(videoTmp, audioTmp, outPath, useCopy: true, fallbackAac: true, ct, OnDriveProgress, AppendLog);
        }
        finally
        {
            TryDeleteTemp(videoTmp);
            TryDeleteTemp(audioTmp);
        }
    }

    /// <summary>
    /// Download one captured stream FAST: parallel aria2c (16 connections, like IDM) using the browser
    /// session's cookies+UA to avoid 403 and googlevideo's single-connection throttle. Falls back to the
    /// proven single-connection browser download if aria2c is unavailable or rejected.
    /// </summary>
    private async Task<bool> DownloadStreamFastAsync(string streamUrl, string outPath, GoogleVideoCapturer capturer, CancellationToken ct)
    {
        // Drive videoplayback streams range by &range= QUERY PARAM (not HTTP Range header), so aria2c/IDM
        // get 403. Download via parallel &range= segments using the browser session's cookies+UA.
        var (cookieHeader, ua) = await capturer.GetSessionContextAsync(streamUrl);
        long.TryParse(DashStream.GetQueryParam(streamUrl, "clen"), out var clen);

        // 1) Fastest: parallel &range= via HttpClient (works for unrestricted files; cheap probe, fails
        //    fast on protected ones which validate client identity).
        AppendLog($"[INFO] Tai song song theo range ({DriveSegmentDownloader.SegmentParallelism} luong, clen={clen})...");
        if (clen > 0 && await DriveSegmentDownloader.DownloadAsync(streamUrl, outPath, clen, cookieHeader, ua, ct, AppendLog, OnDriveProgress))
            return true;

        // 2) Protected URLs (svpuc/vprv): parallel &range= routed THROUGH the browser network stack
        //    (only the real Chromium stack returns 200, not HttpClient/aria2c).
        AppendLog("[INFO] Thu tai song song qua trinh duyet (browser-ranged)...");
        if (clen > 0 && await capturer.DownloadViaBrowserRangedAsync(streamUrl, outPath, clen, ct, OnDriveProgress))
            return true;

        // 3) Last resort: single-stream browser download (works but googlevideo-throttled).
        AppendLog("[WARN] Tai song song that bai, chuyen sang tai 1 luong qua trinh duyet...");
        return await capturer.DownloadViaBrowserAsync(streamUrl, outPath, ct, OnDriveProgress);
    }

    private Task<bool> FallbackYtdlpAsync(string url, string? browser, string outDir, CancellationToken ct)
        => DriveDownloader.DownloadAsync(url, browser, txtChromeProfile.Text.Trim(),
            txtCookiesFile.Text.Trim(), chkFastDownload.Checked, outDir, ct, AppendLog, OnDriveProgress);

    private static void TryDeleteTemp(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }

    async Task RunProbeProgressiveAsync()
    {
        string url = txtDriveUrl.Text.Trim();
        if (string.IsNullOrEmpty(url))
        {
            MessageBox.Show(this, "Hay nhap link Google Drive truoc.", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var fileId = DriveLink.ExtractFileId(url);
        if (fileId is null) { MessageBox.Show(this, "Link Drive khong hop le.", "Loi", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

        ClearLog();
        SetProcessingState(true);
        progress.Style = ProgressBarStyle.Marquee;
        SetStatus("Dang probe progressive...");
        try
        {
            var browser = cboBrowser.SelectedIndex > 0 ? cboBrowser.SelectedItem?.ToString()?.ToLowerInvariant() : null;
            using var capturer = new GoogleVideoCapturer();
            var result = await capturer.ProbeProgressiveAsync(fileId, browser, _cts!.Token, AppendLog);
            SetStatus(result != null ? "Probe xong (xem log)." : "Probe khong bat duoc JSON.", error: result == null);
        }
        catch (OperationCanceledException)
        {
            SetStatus("Da huy probe.");
            AppendLog("[INFO] Nguoi dung da huy.");
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally
        {
            progress.Style = ProgressBarStyle.Blocks;
            SetProcessingState(false);
        }
    }

    async Task RunDriveDownloadAsync()
    {
        string url = txtDriveUrl.Text.Trim();
        if (string.IsNullOrEmpty(url))
        {
            MessageBox.Show(this, "Hay nhap link Google Drive truoc.", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string outDir = txtDriveOutDir.Text.Trim();
        if (string.IsNullOrWhiteSpace(outDir) || !Directory.Exists(outDir))
        {
            MessageBox.Show(this, "Chua chon thu muc luu hop le.", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Fast mode only needs yt-dlp as a fallback, but needs ffmpeg to merge video+audio;
        // yt-dlp mode needs yt-dlp itself.
        if (rdoFast.Checked && FfmpegService.ResolveFfmpegPath() is null)
        {
            MessageBox.Show(this, "Che do Nhanh can ffmpeg de ghep video + audio.\n- Dat ffmpeg.exe cung thu muc .exe cua ung dung, hoac\n- Them ffmpeg vao PATH.", "Thieu ffmpeg", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (!rdoFast.Checked && DriveDownloader.ResolveYtDlpPath() is null)
        {
            MessageBox.Show(this, "Khong tim thay yt-dlp.\n- Dat yt-dlp.exe cung thu muc .exe cua ung dung, hoac\n- Them yt-dlp vao PATH.", "Thieu yt-dlp", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        ClearLog();
        SetProcessingState(true);
        progress.Style = ProgressBarStyle.Marquee;
        SetStatus("Dang tai video tu Google Drive...");
        if (rdoFast.Checked && DriveDownloader.ResolveYtDlpPath() is null)
            AppendLog("[WARN] Khong co yt-dlp: neu che do Nhanh that bai se khong co phuong an du phong.");

        try
        {
            var browser = cboBrowser.SelectedIndex > 0 ? cboBrowser.SelectedItem?.ToString()?.ToLowerInvariant() : null;
            bool ok;
            if (rdoFast.Checked)
                ok = await DownloadFastAsync(url, outDir, browser, _cts!.Token);
            else
                ok = await DriveDownloader.DownloadAsync(
                    url, browser, txtChromeProfile.Text.Trim(),
                    txtCookiesFile.Text.Trim(),
                    chkFastDownload.Checked,
                    outDir,
                    _cts!.Token, onLog: AppendLog, onProgress: OnDriveProgress);

            SetStatus(ok ? "Tai hoan tat!" : "Loi khi tai.", error: !ok);
        }
        catch (OperationCanceledException)
        {
            SetStatus("Da huy tai.");
            AppendLog("[INFO] Nguoi dung da huy.");
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally
        {
            progress.Style = ProgressBarStyle.Blocks;
            SetProcessingState(false);
        }
    }

    async Task RunHlsDownloadAsync()
    {
        string url = txtHlsUrl.Text.Trim();
        if (string.IsNullOrEmpty(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Hay nhap link m3u8 hop le (bat dau bang http).", "Thieu du lieu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        bool useFfmpeg = rdoHlsFfmpeg.Checked;

        if (useFfmpeg && FfmpegService.ResolveFfmpegPath() is null)
        {
            MessageBox.Show(this, "Khong tim thay ffmpeg.\n- Dat ffmpeg.exe cung thu muc .exe cua ung dung, hoac\n- Them ffmpeg vao PATH.", "Thieu ffmpeg", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (!useFfmpeg && DriveDownloader.ResolveYtDlpPath() is null)
        {
            MessageBox.Show(this, "Khong tim thay yt-dlp.\n- Dat yt-dlp.exe cung thu muc .exe cua ung dung, hoac\n- Them yt-dlp vao PATH.", "Thieu yt-dlp", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string output;
        using (var sfd = new SaveFileDialog { Title = "Luu video m3u8", Filter = "MP4|*.mp4", DefaultExt = "mp4", FileName = "video.mp4" })
        {
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            output = sfd.FileName;
        }

        string referer = txtReferer.Text.Trim();
        string ua = txtUserAgent.Text.Trim();

        ClearLog();
        SetProcessingState(true);
        progress.Style = ProgressBarStyle.Marquee;
        SetStatus("Dang tai m3u8...");

        try
        {
            bool ok = useFfmpeg
                ? await FfmpegService.DownloadHlsAsync(url, output, referer, ua, _cts!.Token, OnDriveProgress, AppendLog)
                : await HlsDownloader.DownloadWithYtDlpAsync(url, output, referer, ua, _cts!.Token, AppendLog, OnDriveProgress);

            SetStatus(ok ? "Tai hoan tat!" : "Loi khi tai.", error: !ok);
            if (ok)
            {
                try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{output}\""); } catch { }
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("Da huy tai.");
            AppendLog("[INFO] Nguoi dung da huy.");
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally
        {
            progress.Style = ProgressBarStyle.Blocks;
            SetProcessingState(false);
        }
    }
}
