using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace GtaSaLauncher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "gta_launcher_error.txt"), e.Exception.ToString()); } catch { }
            Application.Exit();
        };
        Application.Run(new MainForm());
    }
}

internal sealed class AppConfig
{
    public string GamePath { get; set; } = "";
}

internal sealed class MainForm : Form
{
    private const string AppTitle = "GTA San Andreas Launcher";
    private const string Version = "v1.0.0";
    private const float W = 860f, H = 520f;

    // ---------- palette ----------
    private static readonly Color BgTop = Color.FromArgb(15, 20, 18);
    private static readonly Color BgBottom = Color.FromArgb(5, 7, 6);
    private static readonly Color CardFill = Color.FromArgb(15, 22, 18);
    private static readonly Color CardLine = Color.FromArgb(34, 48, 39);
    private static readonly Color Lime = Color.FromArgb(163, 230, 53);
    private static readonly Color LimeBright = Color.FromArgb(206, 250, 110);
    private static readonly Color LimeDark = Color.FromArgb(70, 150, 38);
    private static readonly Color TextMain = Color.FromArgb(236, 241, 236);
    private static readonly Color TextDim = Color.FromArgb(139, 151, 140);
    private static readonly Color TextMute = Color.FromArgb(96, 108, 99);
    private static readonly Color Danger = Color.FromArgb(248, 113, 113);
    private static readonly Color CloseRed = Color.FromArgb(196, 43, 28);

    // ---------- state ----------
    private readonly string _configPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GtaSaLauncher", "config.json");

    private string _gamePath = "";
    private string _hover = "";
    private string _pressed = "";
    private bool _busy;
    private bool _dotOn = true;
    private int _modCount;
    private float _s = 1f;
    private System.Windows.Forms.Timer _dotTimer = null!;

    // logical rectangles
    private static readonly RectangleF RClose = new(814, 18, 32, 28);
    private static readonly RectangleF RMin = new(778, 18, 32, 28);
    private static readonly RectangleF RPlay = new(40, 286, 780, 80);
    private static readonly RectangleF RFolder = new(40, 388, 250, 50);
    private static readonly RectangleF RChange = new(305, 388, 250, 50);
    private static readonly RectangleF RExit = new(570, 388, 250, 50);
    private static readonly RectangleF RCard = new(40, 168, 780, 94);

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, int wParam, int lParam);

    private static FontFamily _brandFamily = null!;

    public MainForm()
    {
        Text = AppTitle;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = true;
        BackColor = BgBottom;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        KeyPreview = true;

        try { _brandFamily = new FontFamily("Segoe UI Black"); }
        catch { _brandFamily = new FontFamily("Arial Black"); }

        _s = DeviceDpi / 96f;
        ClientSize = new Size((int)Math.Round(W * _s), (int)Math.Round(H * _s));
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        _dotTimer = new System.Windows.Forms.Timer { Interval = 650 };
        _dotTimer.Tick += (_, _) => { _dotOn = !_dotOn; Invalidate(); };
        _dotTimer.Start();

        LoadConfig();
        ResolveGamePath();
        RefreshSizes();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int pref = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
        }
        catch { }
        UpdateRegion();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        _s = DeviceDpi / 96f;
        ClientSize = new Size((int)Math.Round(W * _s), (int)Math.Round(H * _s));
        UpdateRegion();
        Invalidate();
    }

    private void UpdateRegion()
    {
        using var path = RoundRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 20 * _s);
        Region = new Region(path);
    }

    private void RefreshSizes()
    {
        UpdateRegion();
        Invalidate();
    }

    // ---------------- config / game detection ----------------

    private static bool IsValidGameDir(string dir)
        => !string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, "gta_sa.exe"));

    private string ExePath => Path.Combine(_gamePath, "gta_sa.exe");

    private void LoadConfig()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(_configPath));
                if (cfg != null && !string.IsNullOrWhiteSpace(cfg.GamePath))
                    _gamePath = cfg.GamePath.TrimEnd('\\', '/');
            }
        }
        catch { }
    }

    private void SaveConfig()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
            File.WriteAllText(_configPath, JsonSerializer.Serialize(
                new AppConfig { GamePath = _gamePath },
                new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void ResolveGamePath()
    {
        if (IsValidGameDir(_gamePath)) { LoadModInfo(); return; }

        var candidates = new List<string>
        {
            Application.StartupPath,
            @"D:\GTA_SA_CLEAN\GTA San Andreas",
            @"D:\GTA San Andreas",
            @"C:\Program Files (x86)\Rockstar Games\GTA San Andreas",
            @"C:\Program Files\Rockstar Games\GTA San Andreas",
            Environment.CurrentDirectory,
            Path.GetDirectoryName(Environment.CurrentDirectory) ?? ""
        };

        foreach (var dir in candidates)
        {
            if (!string.IsNullOrWhiteSpace(dir) && IsValidGameDir(dir))
            {
                _gamePath = dir;
                SaveConfig();
                LoadModInfo();
                return;
            }
        }

        if (string.IsNullOrWhiteSpace(_gamePath))
            _gamePath = "";
    }

    private void LoadModInfo()
    {
        _modCount = 0;
        try
        {
            string ml = Path.Combine(_gamePath, "modloader");
            if (Directory.Exists(ml))
                _modCount = Directory.GetDirectories(ml)
                    .Count(d => !Path.GetFileName(d).StartsWith("."));
        }
        catch { }
    }

    // ---------------- input ----------------

    private PointF Loc(Point p) => new(p.X / _s, p.Y / _s);

    private string HitTest(float x, float y)
    {
        if (RClose.Contains(x, y)) return "close";
        if (RMin.Contains(x, y)) return "min";
        if (RPlay.Contains(x, y)) return "play";
        if (RFolder.Contains(x, y)) return "folder";
        if (RChange.Contains(x, y)) return "change";
        if (RExit.Contains(x, y)) return "exit";
        return "";
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = Loc(e.Location);
        string h = HitTest(p.X, p.Y);
        if (h != _hover)
        {
            _hover = h;
            Cursor = h == "" ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover != "") { _hover = ""; Cursor = Cursors.Default; Invalidate(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var p = Loc(e.Location);
        string h = HitTest(p.X, p.Y);
        if (h != "")
        {
            _pressed = h;
            Invalidate();
        }
        else if (p.Y < 130 || p.Y > 480)
        {
            // drag window by header/footer empty space
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        string was = _pressed;
        _pressed = "";
        Invalidate();
        if (was == "") return;

        var p = Loc(e.Location);
        if (HitTest(p.X, p.Y) != was) return;

        switch (was)
        {
            case "close":
            case "exit":
                Close();
                break;
            case "min":
                WindowState = FormWindowState.Minimized;
                break;
            case "play":
                if (!_busy) _ = RunGameAsync();
                break;
            case "folder":
                OpenGameFolder();
                break;
            case "change":
                PickFolder();
                break;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Enter && !_busy)
        {
            e.Handled = true;
            _ = RunGameAsync();
        }
        else if (e.KeyCode == Keys.Escape && !_busy)
        {
            Close();
        }
    }

    // ---------------- actions ----------------

    private async Task RunGameAsync()
    {
        if (!IsValidGameDir(_gamePath))
        {
            PickFolder();
            if (!IsValidGameDir(_gamePath)) return;
        }

        try
        {
            _busy = true;
            _hover = "";
            Invalidate();

            var psi = new ProcessStartInfo
            {
                FileName = ExePath,
                WorkingDirectory = _gamePath,
                UseShellExecute = false
            };
            var proc = Process.Start(psi);
            if (proc == null) throw new InvalidOperationException("Не удалось запустить gta_sa.exe");

            await Task.Delay(900);
            if (!IsDisposed && WindowState != FormWindowState.Minimized)
                WindowState = FormWindowState.Minimized;

            try { await proc.WaitForExitAsync(); } catch { }

            if (!IsDisposed)
            {
                WindowState = FormWindowState.Normal;
                Activate();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось запустить игру:\n\n" + ex.Message,
                AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) { LoadModInfo(); Invalidate(); }
        }
    }

    private void OpenGameFolder()
    {
        try
        {
            string dir = Directory.Exists(_gamePath) ? _gamePath : Application.StartupPath;
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + dir + "\"", UseShellExecute = true });
        }
        catch { }
    }

    private void PickFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Выбери папку с GTA San Andreas (где лежит gta_sa.exe)",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (Directory.Exists(_gamePath))
            dlg.InitialDirectory = _gamePath;

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        string chosen = dlg.SelectedPath.TrimEnd('\\', '/');

        if (!IsValidGameDir(chosen))
        {
            try
            {
                var sub = Directory.GetDirectories(chosen)
                    .FirstOrDefault(d => File.Exists(Path.Combine(d, "gta_sa.exe")));
                if (sub != null) chosen = sub;
            }
            catch { }
        }

        _gamePath = chosen;
        SaveConfig();
        LoadModInfo();
        Invalidate();

        if (!IsValidGameDir(_gamePath))
        {
            MessageBox.Show(this,
                "В выбранной папке нет gta_sa.exe.\n\nВыбери папку, где лежит сам gta_sa.exe (например, D:\\GTA_SA_CLEAN\\GTA San Andreas).",
                AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ---------------- painting ----------------

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(_s, _s);

        bool found = IsValidGameDir(_gamePath);

        DrawBackground(g);
        DrawHeader(g);
        DrawCard(g, found);
        DrawPlayButton(g, found);
        DrawSecondaryButton(g, RFolder, "Папка игры", "folder", enabled: Directory.Exists(_gamePath));
        DrawSecondaryButton(g, RChange, "Сменить папку", "change", enabled: !_busy);
        DrawSecondaryButton(g, RExit, "Выход", "exit", enabled: true);
        DrawFooter(g);
    }

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.1f) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private void DrawBackground(Graphics g)
    {
        using (var bg = new LinearGradientBrush(new RectangleF(0, 0, W, H), BgTop, BgBottom, 90f))
            g.FillRectangle(bg, 0, 0, W, H);

        // lime ambient glow, top-left
        var glowRect = new RectangleF(-180, -260, 760, 620);
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(glowRect);
            using var pgb = new PathGradientBrush(gp)
            {
                CenterColor = Color.FromArgb(52, 120, 180, 50),
                SurroundColors = new[] { Color.FromArgb(0, 120, 180, 50) },
                CenterPoint = new PointF(glowRect.X + glowRect.Width * 0.45f, glowRect.Y + glowRect.Height * 0.45f)
            };
            g.FillEllipse(pgb, glowRect);
        }

        // subtle dot grid
        using (var dot = new SolidBrush(Color.FromArgb(14, 200, 255, 180)))
        {
            for (float y = 24; y < H; y += 26)
                for (float x = 24; x < W; x += 26)
                    g.FillEllipse(dot, x, y, 1.6f, 1.6f);
        }

        // watermark "SA"
        using (var wf = new Font(_brandFamily, 150f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var wb = new SolidBrush(Color.FromArgb(18, 163, 230, 53)))
        using (var wsf = new StringFormat(StringFormat.GenericTypographic))
            g.DrawString("SA", wf, wb, 616, 26, wsf);

        // thin top accent line
        using var line = new LinearGradientBrush(new RectangleF(0, 0, W, 2),
            Color.FromArgb(0, 163, 230, 53), Color.FromArgb(200, 163, 230, 53), 0f);
        using var linePen = new Pen(line, 2f);
        g.DrawLine(linePen, 22, 1, W - 22, 1);
    }

    private void DrawHeader(Graphics g)
    {
        // "GRAND THEFT AUTO" tracked overline
        using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            DrawTracked(g, "GRAND THEFT AUTO", f, new SolidBrush(Color.FromArgb(150, 190, 205, 160)), 44, 26, 3.2f);

        // logo: shadow + thick outline + gradient fill
        using (var logoFont = new Font(_brandFamily, 68f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var sfmt = new StringFormat(StringFormat.GenericTypographic))
        {
            const string logo = "san andreas";
            var origin = new PointF(40, 42);
            var size = g.MeasureString(logo, logoFont, int.MaxValue, sfmt);

            // drop shadow
            using (var sb = new SolidBrush(Color.FromArgb(160, 0, 0, 0)))
                g.DrawString(logo, logoFont, sb, origin.X + 2, origin.Y + 6, sfmt);

            // outline
            using (var ob = new SolidBrush(Color.FromArgb(6, 12, 8)))
            {
                for (int i = 0; i < 20; i++)
                {
                    double a = i * Math.PI * 2 / 20.0;
                    float ox = (float)(Math.Cos(a) * 3.6);
                    float oy = (float)(Math.Sin(a) * 3.6);
                    g.DrawString(logo, logoFont, ob, origin.X + ox, origin.Y + oy, sfmt);
                }
            }

            // gradient fill
            using (var fill = new LinearGradientBrush(
                       new RectangleF(origin.X, origin.Y - 8, size.Width, size.Height + 16),
                       Color.FromArgb(226, 255, 150), Color.FromArgb(64, 150, 40), 90f))
            {
                fill.InterpolationColors = new ColorBlend(3)
                {
                    Colors = new[] { Color.FromArgb(232, 255, 165), Color.FromArgb(163, 230, 53), Color.FromArgb(58, 142, 36) },
                    Positions = new[] { 0f, 0.45f, 1f }
                };
                g.DrawString(logo, logoFont, fill, origin, sfmt);
            }
        }

        // subtitle with accent bar
        using (var bar = new SolidBrush(Lime))
            g.FillRectangle(bar, 44, 136, 4, 15);
        using (var sf = new Font("Segoe UI", 11f, FontStyle.Regular))
        using (var tb = new SolidBrush(TextDim))
            g.DrawString("Лаунчер сборки GTA San Andreas", sf, tb, 56, 133);

        // version chip
        var chip = new RectangleF(690, 21, 66, 24);
        using (var cp = RoundRect(chip, 12))
        {
            using var cfill = new SolidBrush(Color.FromArgb(18, 28, 22));
            using var cline = new Pen(Color.FromArgb(60, 120, 180, 70), 1f);
            g.FillPath(cfill, cp);
            g.DrawPath(cline, cp);
        }
        using (var cf = new Font("Segoe UI", 8.5f, FontStyle.Bold))
        using (var cb = new SolidBrush(Lime))
            DrawCentered(g, Version, cf, cb, chip, 0, 0);

        // window buttons
        DrawWinButton(g, RMin, "min");
        DrawWinButton(g, RClose, "close");
    }

    private void DrawWinButton(Graphics g, RectangleF r, string id)
    {
        bool hover = _hover == id;
        bool press = _pressed == id && hover;
        if (hover)
        {
            using var p = RoundRect(r, 8);
            using var b = new SolidBrush(id == "close"
                ? (press ? Color.FromArgb(160, 34, 22) : CloseRed)
                : (press ? Color.FromArgb(34, 44, 38) : Color.FromArgb(26, 34, 29)));
            g.FillPath(b, p);
        }
        var col = hover && id == "close" ? Color.White : Color.FromArgb(170, 185, 172);
        using var pen = new Pen(col, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
        if (id == "close")
        {
            g.DrawLine(pen, cx - 5, cy - 5, cx + 5, cy + 5);
            g.DrawLine(pen, cx + 5, cy - 5, cx - 5, cy + 5);
        }
        else
        {
            g.DrawLine(pen, cx - 6, cy, cx + 6, cy);
        }
    }

    private void DrawCard(Graphics g, bool found)
    {
        using (var p = RoundRect(RCard, 16))
        {
            using var fill = new LinearGradientBrush(RCard, Color.FromArgb(19, 27, 22), Color.FromArgb(11, 16, 13), 90f);
            g.FillPath(fill, p);
            using var pen = new Pen(CardLine, 1f);
            g.DrawPath(pen, p);
        }

        // status dot
        Color dotCol = found ? Lime : Danger;
        float dx = 68, dy = 200;
        if (found && _dotOn)
        {
            using var halo = new SolidBrush(Color.FromArgb(46, dotCol));
            g.FillEllipse(halo, dx - 9, dy - 9, 18, 18);
        }
        using (var db = new SolidBrush(found && !_dotOn ? Color.FromArgb(120, dotCol) : dotCol))
            g.FillEllipse(db, dx - 4.5f, dy - 4.5f, 9, 9);

        using var capFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var capBrush = new SolidBrush(found ? Lime : Danger);
        DrawTracked(g, found ? "СБОРКА ГОТОВА К ЗАПУСКУ" : "ИГРА НЕ НАЙДЕНА",
                    capFont, capBrush, 88, 183, 1.6f);

        using var pathFont = new Font("Segoe UI", 13f, FontStyle.Bold);
        using var pathBrush = new SolidBrush(TextMain);
        using var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisPath, LineAlignment = StringAlignment.Center };
        g.DrawString(string.IsNullOrEmpty(_gamePath) ? "папка не выбрана" : _gamePath, pathFont, pathBrush,
            new RectangleF(88, 200, 712, 25), sf);

        // meta line
        string meta;
        if (found)
        {
            var parts = new List<string> { "gta_sa.exe" };
            if (File.Exists(Path.Combine(_gamePath, "modloader.asi")) && Directory.Exists(Path.Combine(_gamePath, "modloader")))
                parts.Add("ModLoader" + (_modCount > 0 ? $" ({_modCount})" : ""));
            if (File.Exists(Path.Combine(_gamePath, "CLEO.asi"))) parts.Add("CLEO");
            if (File.Exists(Path.Combine(_gamePath, "SilentPatchSA.asi"))) parts.Add("SilentPatch");
            if (File.Exists(Path.Combine(_gamePath, "III.VC.SA.LimitAdjuster.asi"))) parts.Add("LimitAdjuster");
            meta = string.Join("  •  ", parts);
        }
        else
        {
            meta = "Нажми «Сменить папку» и укажи папку, где лежит gta_sa.exe";
        }
        using var metaFont = new Font("Segoe UI", 9f);
        using var metaBrush = new SolidBrush(TextDim);
        g.DrawString(meta, metaFont, metaBrush, 88, 229);
    }

    private void DrawPlayButton(Graphics g, bool found)
    {
        bool enabled = found && !_busy;
        bool hover = enabled && _hover == "play";
        bool press = enabled && _pressed == "play";
        string label = _busy ? "ИГРА ЗАПУЩЕНА" : "ИГРАТЬ";

        // glow
        if (enabled)
        {
            var glowRect = RectangleF.Inflate(RPlay, hover ? 6 : 3, hover ? 6 : 3);
            using var gp = RoundRect(glowRect, 22);
            using var glow = new SolidBrush(Color.FromArgb(hover ? 46 : 24, 163, 230, 53));
            g.FillPath(glow, gp);
        }

        using var path = RoundRect(RPlay, 16);
        if (enabled)
        {
            Color c1 = press ? Color.FromArgb(150, 210, 68) : hover ? Color.FromArgb(214, 250, 120) : Color.FromArgb(190, 244, 92);
            Color c2 = press ? Color.FromArgb(56, 128, 30) : hover ? Color.FromArgb(108, 198, 52) : Color.FromArgb(74, 166, 42);
            Color c3 = press ? Color.FromArgb(44, 102, 26) : hover ? Color.FromArgb(82, 168, 42) : Color.FromArgb(52, 130, 34);
            using var fill = new LinearGradientBrush(new RectangleF(RPlay.X, RPlay.Y - 2, RPlay.Width, RPlay.Height + 4), c1, c3, 90f)
            {
                InterpolationColors = new ColorBlend(3) { Colors = new[] { c1, c2, c3 }, Positions = new[] { 0f, 0.5f, 1f } }
            };
            g.FillPath(fill, path);
            // inner top highlight
            using var hl = new Pen(Color.FromArgb(110, 255, 255, 255), 1.2f);
            var hlRect = new RectangleF(RPlay.X + 14, RPlay.Y + 1.2f, RPlay.Width - 28, RPlay.Height - 2.4f);
            using var hlPath = RoundRect(hlRect, 15);
            g.DrawPath(hl, hlPath);
        }
        else
        {
            using var fill = new LinearGradientBrush(RPlay, Color.FromArgb(40, 46, 42), Color.FromArgb(26, 30, 28), 90f);
            g.FillPath(fill, path);
            using var pen = new Pen(Color.FromArgb(48, 58, 51), 1f);
            g.DrawPath(pen, path);
        }

        // label + play triangle centred
        using var f = new Font("Segoe UI", 23f, FontStyle.Bold);
        const float tracking = 5f;
        float tw = TrackedWidth(g, label, f, tracking);
        float totalW = tw + 34;
        float x0 = RPlay.X + (RPlay.Width - totalW) / 2f;
        float cy = RPlay.Y + RPlay.Height / 2f;
        Color txt = enabled ? Color.FromArgb(10, 22, 10) : Color.FromArgb(110, 122, 112);
        if (enabled && !_busy)
        {
            using var tri = new SolidBrush(txt);
            var pts = new[] { new PointF(x0 + 2, cy - 11), new PointF(x0 + 22, cy), new PointF(x0 + 2, cy + 11) };
            g.FillPolygon(tri, pts);
        }
        using var tb = new SolidBrush(txt);
        DrawTracked(g, label, f, tb, x0 + 34, cy - f.GetHeight(g) / 2f - 1, tracking);
    }

    private void DrawSecondaryButton(Graphics g, RectangleF r, string text, string id, bool enabled)
    {
        bool hover = enabled && _hover == id;
        bool press = enabled && _pressed == id && hover;

        using var path = RoundRect(r, 13);
        if (enabled)
        {
            using var fill = new SolidBrush(hover
                ? (press ? Color.FromArgb(22, 34, 26) : Color.FromArgb(21, 32, 24))
                : Color.FromArgb(15, 21, 17));
            g.FillPath(fill, path);
            using var pen = new Pen(hover ? Color.FromArgb(140, 163, 230, 53) : CardLine, hover ? 1.4f : 1f);
            g.DrawPath(pen, path);
        }
        else
        {
            using var fill = new SolidBrush(Color.FromArgb(12, 16, 14));
            g.FillPath(fill, path);
            using var pen = new Pen(Color.FromArgb(26, 34, 29), 1f);
            g.DrawPath(pen, path);
        }

        using var f = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        using var b = new SolidBrush(!enabled ? Color.FromArgb(78, 88, 80) : hover ? Color.FromArgb(217, 249, 157) : TextMain);
        DrawCentered(g, text, f, b, r, 0, -1);
    }

    private void DrawFooter(Graphics g)
    {
        using var f = new Font("Segoe UI", 8.5f);
        using var b = new SolidBrush(TextMute);
        g.DrawString($"{Version}  •  GTA San Andreas Launcher", f, b, 42, 474);

        using var sf = new StringFormat { Alignment = StringAlignment.Far };
        g.DrawString("Enter — запуск  •  Esc — выход", f, b, new RectangleF(500, 474, 320, 18), sf);
    }

    // ---------------- text helpers ----------------

    private static float TrackedWidth(Graphics g, string text, Font f, float tracking)
    {
        float w = 0;
        foreach (char ch in text) w += g.MeasureString(ch.ToString(), f, int.MaxValue, StringFormat.GenericTypographic).Width + tracking;
        return w - tracking;
    }

    private static void DrawTracked(Graphics g, string text, Font f, Brush b, float x, float y, float tracking)
    {
        float cx = x;
        foreach (char ch in text)
        {
            string s = ch.ToString();
            g.DrawString(s, f, b, cx, y, StringFormat.GenericTypographic);
            cx += g.MeasureString(s, f, int.MaxValue, StringFormat.GenericTypographic).Width + tracking;
        }
    }

    private static void DrawCentered(Graphics g, string text, Font f, Brush b, RectangleF r, float dx, float dy)
    {
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, f, b, new RectangleF(r.X + dx, r.Y + dy, r.Width, r.Height), sf);
    }
}
