using System.Runtime.InteropServices;
using AntdUI;

namespace AutoOcrClick;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

public class MainForm : Form
{
    private Rectangle _regionA, _regionB;
    private Point _clickA = new(1352, 514), _clickB = new(1959, 382);
    private Bitmap? _refA, _refB;
    private int _counter;
    private CancellationTokenSource? _cts;
    private bool _running;

    private readonly AntdUI.Input _txtRegionA, _txtRegionB;
    private readonly AntdUI.Button _btnRefA, _btnRefB, _btnTestA, _btnTestB;
    private readonly AntdUI.Button _btnStart, _btnRun;
    private readonly AntdUI.InputNumber _numInterval, _numThreshold;
    private readonly RichTextBox _log;
    private readonly AntdUI.Switch _swTopMost, _swGray;
    private readonly PictureBox _picRef, _picCur;
    private readonly AntdUI.Label _lblSimA, _lblSimB, _lblTitle, _lblCounter;
    private readonly AntdUI.Progress _progA, _progB;

    private const int MOD_CONTROL = 0x0002, MOD_SHIFT = 0x0004, WM_HOTKEY = 0x0312;
    private const int HK_RUN = 1, HK_TOGGLE = 2;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr h, int id, int mod, int vk);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    public MainForm()
    {
        SetProcessDPIAware();
        Text = "自动老登V2";
        Size = new Size(900, 700);
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 9);
        Padding = new Padding(16);

        // ── Header ──
        _lblTitle = new AntdUI.Label
        {
            Text = "自动老登V2", Location = new Point(16, 14), AutoSize = true,
            Font = new Font("Microsoft YaHei UI", 13, FontStyle.Bold)
        };
        _lblCounter = new AntdUI.Label
        {
            Text = "0", Location = new Point(180, 16), Size = new Size(32, 22),
            TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(250, 173, 20),
            ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 9, FontStyle.Bold)
        };

        _swTopMost = new AntdUI.Switch { Location = new Point(240, 12), Checked = true, Text = "置顶" };
        _swTopMost.CheckedChanged += (_, _) => TopMost = _swTopMost.Checked;
        _swGray = new AntdUI.Switch { Location = new Point(310, 12), Checked = true, Text = "灰度" };
        var lblTh = new AntdUI.Label { Text = "阈值", Location = new Point(385, 18), AutoSize = true, ForeColor = Color.Gray };
        _numThreshold = new AntdUI.InputNumber { Location = new Point(420, 10), Size = new Size(55, 28), Value = 95 };
        var lblPct = new AntdUI.Label { Text = "%", Location = new Point(480, 18), AutoSize = true, ForeColor = Color.Gray };

        var btnClearLog = new AntdUI.Button { Text = "清空日志", Location = new Point(515, 10), Size = new Size(70, 28), Type = TTypeMini.Default };
        btnClearLog.Click += (_, _) => _log!.Clear();

        var sep1 = new AntdUI.Divider { Location = new Point(0, 48), Size = new Size(884, 1) };

        // ── Left Panel ──
        var yL = 56;

        // Region A
        var cardA = new AntdUI.Panel { Location = new Point(16, yL), Size = new Size(300, 168), Radius = 8, BackColor = Color.FromArgb(245, 248, 255) };
        var lblA = new AntdUI.Label { Text = "●  步骤 1 · 区域 A", Location = new Point(16, 10), AutoSize = true, Font = new Font("Microsoft YaHei UI", 10, FontStyle.Bold) };
        _txtRegionA = new AntdUI.Input { Text = "3239,8  88×37", Location = new Point(16, 38), Size = new Size(268, 32), ReadOnly = true, Font = new Font("Consolas", 10) };
        var btnSelA = new AntdUI.Button { Text = "框选区", Location = new Point(16, 76), Size = new Size(86, 30), Type = TTypeMini.Primary };
        btnSelA.Click += (_, _) => SelectRegion("A", r => { _regionA = r; _txtRegionA.Text = $"{r.X},{r.Y}  {r.Width}×{r.Height}"; });
        _btnRefA = new AntdUI.Button { Text = "设参考", Location = new Point(106, 76), Size = new Size(86, 30), Type = TTypeMini.Primary };
        _btnRefA.Click += (_, _) => CaptureRef("A");
        var lblTargetA = new AntdUI.Label { Location = new Point(16, 110), AutoSize = true, ForeColor = Color.Gray, Text = "点击目标: (1352, 514)", Font = new Font("Microsoft YaHei UI", 8) };
        var btnClickA = new AntdUI.Button { Text = "选点", Location = new Point(196, 76), Size = new Size(86, 30), Type = TTypeMini.Primary };
        btnClickA.Click += (_, _) => { _clickA = SelectPoint(); lblTargetA.Text = $"点击目标: ({_clickA.X}, {_clickA.Y})"; Log($"✓ 区域A 点击目标: {_clickA.X},{_clickA.Y}"); };

        _btnTestA = new AntdUI.Button { Text = "测试比对", Location = new Point(16, 134), Size = new Size(86, 28), Type = TTypeMini.Default };
        _btnTestA.Click += async (_, _) => await TestRegion("A", _regionA, _refA, _lblSimA!, _progA!);
        _progA = new AntdUI.Progress { Location = new Point(108, 138), Size = new Size(188, 22), Value = 0, Radius = 2 };
        cardA.Controls.AddRange([lblA, _txtRegionA, btnSelA, _btnRefA, btnClickA, lblTargetA, _btnTestA, _progA]);

        // Region B
        var cardB = new AntdUI.Panel { Location = new Point(16, yL + 180), Size = new Size(300, 168), Radius = 8, BackColor = Color.FromArgb(245, 255, 248) };
        var lblB = new AntdUI.Label { Text = "●  步骤 2 · 区域 B", Location = new Point(16, 10), AutoSize = true, Font = new Font("Microsoft YaHei UI", 10, FontStyle.Bold) };
        _txtRegionB = new AntdUI.Input { Text = "3241,7  84×41", Location = new Point(16, 38), Size = new Size(268, 32), ReadOnly = true, Font = new Font("Consolas", 10) };
        var btnSelB = new AntdUI.Button { Text = "框选区", Location = new Point(16, 76), Size = new Size(86, 30), Type = TTypeMini.Primary };
        btnSelB.Click += (_, _) => SelectRegion("B", r => { _regionB = r; _txtRegionB.Text = $"{r.X},{r.Y}  {r.Width}×{r.Height}"; });
        _btnRefB = new AntdUI.Button { Text = "设参考", Location = new Point(106, 76), Size = new Size(86, 30), Type = TTypeMini.Primary };
        _btnRefB.Click += (_, _) => CaptureRef("B");
        var lblTargetB = new AntdUI.Label { Location = new Point(16, 110), AutoSize = true, ForeColor = Color.Gray, Text = "点击目标: (1959, 382)", Font = new Font("Microsoft YaHei UI", 8) };
        var btnClickB = new AntdUI.Button { Text = "选点", Location = new Point(196, 76), Size = new Size(86, 30), Type = TTypeMini.Primary };
        btnClickB.Click += (_, _) => { _clickB = SelectPoint(); lblTargetB.Text = $"点击目标: ({_clickB.X}, {_clickB.Y})"; Log($"✓ 区域B 点击目标: {_clickB.X},{_clickB.Y}"); };

        _btnTestB = new AntdUI.Button { Text = "测试比对", Location = new Point(16, 134), Size = new Size(86, 28), Type = TTypeMini.Default };
        _btnTestB.Click += async (_, _) => await TestRegion("B", _regionB, _refB, _lblSimB!, _progB!);
        _progB = new AntdUI.Progress { Location = new Point(108, 138), Size = new Size(188, 22), Value = 0, Radius = 2 };
        cardB.Controls.AddRange([lblB, _txtRegionB, btnSelB, _btnRefB, btnClickB, lblTargetB, _btnTestB, _progB]);

        // Controls
        var cardCtrl = new AntdUI.Panel { Location = new Point(16, yL + 360), Size = new Size(300, 118), Radius = 8, BackColor = Color.White };
        _btnRun = new AntdUI.Button { Text = "执行一次  (Ctrl+Shift+F)", Location = new Point(12, 8), Size = new Size(276, 36), Type = TTypeMini.Default, BackColor = Color.FromArgb(240, 245, 255), BorderWidth = 1F };
        _btnRun.Click += async (_, _) => await RunOnce();
        _btnStart = new AntdUI.Button { Text = "▶  开始  (Ctrl+Shift+S)", Location = new Point(12, 50), Size = new Size(276, 36), Type = TTypeMini.Primary };
        _btnStart.Click += (_, _) => { if (_running) StopLoop(); else StartLoop(); };
        var lblInt = new AntdUI.Label { Text = "循环间隔", Location = new Point(12, 92), Size = new Size(60, 22), ForeColor = Color.Gray };
        _numInterval = new AntdUI.InputNumber { Location = new Point(75, 88), Size = new Size(65, 26), Value = 2000 };
        var lblMs = new AntdUI.Label { Text = "ms", Location = new Point(144, 92), AutoSize = true, ForeColor = Color.Gray };
        cardCtrl.Controls.AddRange([_btnRun, _btnStart, lblInt, _numInterval, lblMs]);

        // ── Right Panel ──
        var xR = 332;

        // Preview
        var cardPrev = new AntdUI.Panel { Location = new Point(xR, yL), Size = new Size(536, 182), Radius = 8, BackColor = Color.FromArgb(250, 250, 250) };
        _picRef = new PictureBox { Location = new Point(16, 14), Size = new Size(140, 120), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(235, 235, 235) };
        _picCur = new PictureBox { Location = new Point(168, 14), Size = new Size(140, 120), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(235, 235, 235) };
        var lblR = new AntdUI.Label { Text = "参考图", Location = new Point(60, 138), AutoSize = true, Font = new Font("Microsoft YaHei UI", 8), ForeColor = Color.Gray };
        var lblC = new AntdUI.Label { Text = "截图", Location = new Point(222, 138), AutoSize = true, Font = new Font("Microsoft YaHei UI", 8), ForeColor = Color.Gray };

        _lblSimA = new AntdUI.Label { Location = new Point(324, 18), AutoSize = true, Font = new Font("Microsoft YaHei UI", 11, FontStyle.Bold), Text = "A: --" };
        _lblSimB = new AntdUI.Label { Location = new Point(324, 56), AutoSize = true, Font = new Font("Microsoft YaHei UI", 11, FontStyle.Bold), Text = "B: --" };

        var lblInfo = new AntdUI.Label { Location = new Point(324, 100), Size = new Size(200, 60), Text = "1. 框选区域 → 设参考图\n2. 点击\"测试比对\"验证\n3. 开始循环自动执行", ForeColor = Color.Gray, Font = new Font("Microsoft YaHei UI", 8) };
        cardPrev.Controls.AddRange([_picRef, _picCur, lblR, lblC, _lblSimA, _lblSimB, lblInfo]);

        // Log
        _log = new RichTextBox
        {
            Location = new Point(xR, yL + 190), Size = new Size(536, 268),
            ReadOnly = true, BackColor = Color.FromArgb(248, 248, 248), ForeColor = Color.FromArgb(60, 60, 60),
            Font = new Font("Consolas", 9), BorderStyle = BorderStyle.None,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        var lblBy = new AntdUI.Label { Text = "By: Anderssons", Location = new Point(759, 640), AutoSize = true, ForeColor = Color.FromArgb(160, 160, 160), Font = new Font("Microsoft YaHei UI", 8) };

        Controls.AddRange([
            _lblTitle, _lblCounter, _swTopMost, _swGray, lblTh, _numThreshold, lblPct, btnClearLog, sep1,
            cardA, cardB, cardCtrl, cardPrev, _log, lblBy
        ]);
        lblBy.BringToFront();

        _regionA = new Rectangle(3239, 8, 88, 37);
        _regionB = new Rectangle(3241, 7, 84, 41);

        Load += (_, _) =>
        {
            RegisterHotKey(Handle, HK_RUN, MOD_CONTROL | MOD_SHIFT, (int)Keys.F);
            RegisterHotKey(Handle, HK_TOGGLE, MOD_CONTROL | MOD_SHIFT, (int)Keys.S);
        };
        FormClosing += (_, _) =>
        {
            UnregisterHotKey(Handle, HK_RUN); UnregisterHotKey(Handle, HK_TOGGLE);
            StopLoop();
        };
    }

    protected override void WndProc(ref System.Windows.Forms.Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            var id = m.WParam.ToInt32();
            if (id == HK_RUN) _ = RunOnce();
            else if (id == HK_TOGGLE) { if (_running) StopLoop(); else StartLoop(); }
        }
        base.WndProc(ref m);
    }

    private Point SelectPoint()
    {
        using var ps = new PointSelector();
        return ps.SelectPoint();
    }

    private void SelectRegion(string name, Action<Rectangle> set)
    {
        using var s = new RegionSelector();
        var r = s.SelectRegion();
        if (r != Rectangle.Empty) { set(r); Log($"✓ 区域{name}: {r.X},{r.Y} {r.Width}×{r.Height}"); }
    }

    private void CaptureRef(string label)
    {
        var rect = label == "A" ? _regionA : _regionB;
        if (rect == Rectangle.Empty) { Log("⚠ 请先框选区域"); return; }
        var bmp = CaptureRegion(rect);
        if (label == "A") { _refA?.Dispose(); _refA = bmp; }
        else { _refB?.Dispose(); _refB = bmp; }
        ShowRef(bmp, label);
        Log($"✓ 区域{label} 参考图已捕获");
    }

    private async Task TestRegion(string label, Rectangle region, Bitmap? refImg, AntdUI.Label lbl, AntdUI.Progress prog)
    {
        if (region == Rectangle.Empty) { Log($"⚠ 未选区域{label}"); return; }
        if (refImg == null) { Log($"⚠ 未设参考图"); return; }
        ShowRef(refImg, label);
        var (bmp, sim) = await Task.Run(() =>
        {
            var cap = CaptureRegion(region);
            if (_swGray.Checked) cap = ToGray(cap);
            return (cap, CompareImages(cap, refImg));
        });
        ShowCur(bmp, label, sim);
        var pct = (float)(sim * 100);
        UpdateProgAndLabel(lbl, prog, label, pct);
        Log($"  区域{label}: {pct:F1}%");
    }

    private void StartLoop()
    {
        if (_running) return;
        _running = true;
        _btnStart.Text = "■  停止  (Ctrl+Shift+S)";
        _btnStart.Type = TTypeMini.Error;
        _cts = new CancellationTokenSource();
        LogCol("═══ 开始循环 ═══", Color.FromArgb(22, 119, 255));
        _ = LoopAsync(_cts.Token);
    }

    private void StopLoop()
    {
        _running = false;
        _btnStart.Text = "▶  开始  (Ctrl+Shift+S)";
        _btnStart.Type = TTypeMini.Primary;
        _cts?.Cancel();
        LogCol("═══ 停止循环 ═══", Color.FromArgb(255, 77, 79));
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await RunOnceInternal(ct);
            try { await Task.Delay((int)_numInterval.Value, ct); } catch (TaskCanceledException) { break; }
        }
        Invoke(StopLoopUi);
    }

    private void StopLoopUi()
    {
        _running = false;
        _btnStart.Text = "▶  开始  (Ctrl+Shift+S)";
        _btnStart.Type = TTypeMini.Primary;
    }

    private async Task RunOnce()
    {
        if (_running) return;
        _btnRun.Enabled = false;
        try { await RunOnceInternal(CancellationToken.None); } finally { _btnRun.Enabled = true; }
    }

    private async Task RunOnceInternal(CancellationToken ct)
    {
        double threshold = (double)_numThreshold.Value / 100.0;

        if (_refA != null && _regionA != Rectangle.Empty)
        {
            ShowRef(_refA, "A");
            Log("── 等待区域A ──");
            int fail = 0;
            while (!ct.IsCancellationRequested)
            {
                var (bmp, sim) = await Task.Run(() =>
                {
                    var cap = CaptureRegion(_regionA);
                    if (_swGray.Checked) cap = ToGray(cap);
                    return (cap, CompareImages(cap, _refA));
                });
                ShowCur(bmp, "A", sim);
                var pct = (float)(sim * 100);
                UpdateProgAndLabel(_lblSimA, _progA, "A", pct);

                if (sim >= threshold)
                {
                    LogCol($"✓ 区域A 匹配 ({pct:F1}%) → 点击 ({_clickA.X},{_clickA.Y})", Color.FromArgb(82, 196, 26));
                    MouseClicker.Click(_clickA.X, _clickA.Y);
                    await Task.Delay(3000, ct);
                    break;
                }
                fail++;
                Log($"· 第{fail}次 ({pct:F1}%)");
                if (fail % 10 == 0)
                {
                    LogCol($"· 已失败{fail}次，补充点击", Color.FromArgb(250, 173, 20));
                    MouseClicker.Click(_clickA.X, _clickA.Y);
                    await Task.Delay(200, ct);
                }
                try { await Task.Delay(1000, ct); } catch (TaskCanceledException) { return; }
            }
        }

        if (_refB != null && _regionB != Rectangle.Empty)
        {
            Log("── 等待区域B ──");
            int fail = 0;
            while (!ct.IsCancellationRequested)
            {
                var (bmp, sim) = await Task.Run(() =>
                {
                    var cap = CaptureRegion(_regionB);
                    if (_swGray.Checked) cap = ToGray(cap);
                    return (cap, CompareImages(cap, _refB));
                });
                ShowCur(bmp, "B", sim);
                var pct = (float)(sim * 100);
                UpdateProgAndLabel(_lblSimB, _progB, "B", pct);

                if (sim >= threshold)
                {
                    _counter++;
                    UpdateBadge();
                    LogCol($"✓ 区域B 匹配 ({pct:F1}%) → 按键3 (第{_counter}次) → 点击 ({_clickB.X},{_clickB.Y})", Color.FromArgb(82, 196, 26));
                    SendKeys.SendWait("3");
                    await Task.Delay(1000, ct);
                    MouseClicker.Click(_clickB.X, _clickB.Y);
                    await Task.Delay(300, ct);
                    break;
                }
                fail++;
                Log($"· 第{fail}次 ({pct:F1}%)");
                if (fail % 10 == 0)
                {
                    LogCol($"· 已失败{fail}次，补充点击", Color.FromArgb(250, 173, 20));
                    MouseClicker.Click(_clickB.X, _clickB.Y);
                    await Task.Delay(200, ct);
                }
                try { await Task.Delay(1000, ct); } catch (TaskCanceledException) { return; }
            }
        }
    }

    private static Bitmap CaptureRegion(Rectangle r)
    {
        var b = new Bitmap(r.Width, r.Height);
        using var g = Graphics.FromImage(b);
        g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size);
        return b;
    }

    private static Bitmap ToGray(Bitmap src)
    {
        var g = new Bitmap(src.Width, src.Height);
        using var gg = Graphics.FromImage(g);
        var cm = new System.Drawing.Imaging.ColorMatrix([
            [0.3f, 0.3f, 0.3f, 0, 0], [0.59f, 0.59f, 0.59f, 0, 0], [0.11f, 0.11f, 0.11f, 0, 0],
            [0, 0, 0, 1, 0], [0, 0, 0, 0, 1]
        ]);
        using var ia = new System.Drawing.Imaging.ImageAttributes();
        ia.SetColorMatrix(cm);
        gg.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
        return g;
    }

    private static double CompareImages(Bitmap a, Bitmap b)
    {
        int w = Math.Min(a.Width, b.Width), h = Math.Min(a.Height, b.Height);
        if (w * h == 0) return 0;
        int same = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var pa = a.GetPixel(x, y); var pb = b.GetPixel(x, y);
                if (Math.Abs(pa.R - pb.R) < 16 && Math.Abs(pa.G - pb.G) < 16 && Math.Abs(pa.B - pb.B) < 16) same++;
            }
        return (double)same / (w * h);
    }

    private void ShowRef(Bitmap bmp, string label)
    {
        if (InvokeRequired) { Invoke(() => ShowRef(bmp, label)); return; }
        _picRef.Image?.Dispose();
        _picRef.Image = new Bitmap(bmp);
    }

    private void ShowCur(Bitmap bmp, string label, double sim)
    {
        if (InvokeRequired) { Invoke(() => ShowCur(bmp, label, sim)); return; }
        _picCur.Image?.Dispose();
        _picCur.Image = new Bitmap(bmp);
    }

    private void UpdateProgAndLabel(AntdUI.Label lbl, AntdUI.Progress prog, string label, float pct)
    {
        if (InvokeRequired) { Invoke(() => UpdateProgAndLabel(lbl, prog, label, pct)); return; }
        lbl.Text = $"{label}: {pct:F1}%";
        var ok = pct >= (float)_numThreshold.Value;
        var c = ok ? Color.FromArgb(82, 196, 26) : Color.FromArgb(255, 77, 79);
        lbl.ForeColor = c;
        prog.Value = pct / 100f;
    }

    private void UpdateBadge()
    {
        if (InvokeRequired) { Invoke(UpdateBadge); return; }
        _lblCounter.Text = _counter.ToString();
    }

    private void Log(string msg)
    {
        if (InvokeRequired) { Invoke(() => Log(msg)); return; }
        _log.AppendText($"{DateTime.Now:HH:mm:ss}  {msg}\n");
        _log.ScrollToCaret();
    }

    private void LogCol(string msg, Color c)
    {
        if (InvokeRequired) { Invoke(() => LogCol(msg, c)); return; }
        _log.Select(_log.TextLength, 0);
        _log.SelectionColor = c;
        _log.AppendText($"{DateTime.Now:HH:mm:ss}  {msg}\n");
        _log.SelectionColor = _log.ForeColor;
        _log.ScrollToCaret();
    }
}

public class RegionSelector : Form
{
    private Point _s, _e;
    private bool _d;
    private Rectangle _r;

    public RegionSelector()
    {
        FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized;
        TopMost = true; ShowInTaskbar = false;
        Cursor = Cursors.Cross; BackColor = Color.Black; Opacity = 0.3;
        DoubleBuffered = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { _r = Rectangle.Empty; Close(); } };
        MouseDown += (_, e) => { _s = e.Location; _d = true; };
        MouseMove += (_, e) => { if (!_d) return; _e = e.Location; Invalidate(); };
        MouseUp += (_, e) =>
        {
            if (!_d) return; _d = false;
            var x = Math.Min(_s.X, _e.X); var y = Math.Min(_s.Y, _e.Y);
            var w = Math.Abs(_e.X - _s.X); var h = Math.Abs(_e.Y - _s.Y);
            if (w > 5 && h > 5)
            {
                var sc = Screen.FromPoint(new Point(x, y));
                _r = new Rectangle(
                    (int)(sc.Bounds.X + x / (float)Bounds.Width * sc.Bounds.Width),
                    (int)(sc.Bounds.Y + y / (float)Bounds.Height * sc.Bounds.Height),
                    (int)(w / (float)Bounds.Width * sc.Bounds.Width),
                    (int)(h / (float)Bounds.Height * sc.Bounds.Height));
            }
            Close();
        };
        Paint += (_, e) =>
        {
            if (!_d) return;
            var x = Math.Min(_s.X, _e.X); var y = Math.Min(_s.Y, _e.Y);
            using var p = new Pen(Color.FromArgb(22, 119, 255), 2);
            e.Graphics.DrawRectangle(p, x, y, Math.Abs(_e.X - _s.X), Math.Abs(_e.Y - _s.Y));
            using var b = new SolidBrush(Color.FromArgb(30, 22, 119, 255));
            e.Graphics.FillRectangle(b, x, y, Math.Abs(_e.X - _s.X), Math.Abs(_e.Y - _s.Y));
        };
    }

    public Rectangle SelectRegion() { _r = Rectangle.Empty; ShowDialog(); return _r; }
}

public class PointSelector : Form
{
    private Point _point;

    public PointSelector()
    {
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        TopMost = true; ShowInTaskbar = false;
        Cursor = Cursors.Cross;
        BackColor = Color.Black; Opacity = 0.2;
        DoubleBuffered = true;

        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        MouseDown += (_, e) => { _point = e.Location; Close(); };
        Paint += (_, e) =>
        {
            var g = e.Graphics;
            using var pen = new Pen(Color.FromArgb(22, 119, 255), 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            g.DrawLine(pen, Cursor.Position.X, 0, Cursor.Position.X, Bounds.Height);
            g.DrawLine(pen, 0, Cursor.Position.Y, Bounds.Width, Cursor.Position.Y);
        };
    }

    public Point SelectPoint() { ShowDialog(); return _point; }
}

public static class MouseClicker
{
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")]
    private static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    private const uint D = 0x0002, U = 0x0004;

    public static void Click(int x, int y)
    {
        SetCursorPos(x, y); Thread.Sleep(10);
        mouse_event(D, (uint)x, (uint)y, 0, UIntPtr.Zero);
        Thread.Sleep(30);
        mouse_event(U, (uint)x, (uint)y, 0, UIntPtr.Zero);
    }
}
