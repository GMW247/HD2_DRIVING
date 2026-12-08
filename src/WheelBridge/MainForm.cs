using Vortice.DirectInput;

namespace WheelBridge;

/// <summary>
/// Window for running the bridge and tuning steering/paddle settings live.
/// Every slider change applies immediately to the running bridge and is saved to profile.json.
/// </summary>
public sealed class MainForm : Form
{
    private readonly string _profilePath;
    private readonly Profile _profile;
    private readonly LiveState _live = new();
    private readonly IDirectInput8 _di = DInput.DirectInput8Create();
    private CancellationTokenSource? _cts;
    private Thread? _worker;

    private readonly Button _startStop = new() { Text = "Start" };
    private readonly Label _status = new() { AutoSize = true, Text = "Stopped" };
    private readonly SteerBar _steerBar = new();
    private readonly ProgressBar _throttleBar = new() { Maximum = 1000 };
    private readonly ProgressBar _brakeBar = new() { Maximum = 1000 };
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 33 };

    public MainForm(string profilePath, Profile profile)
    {
        _profilePath = profilePath;
        _profile = profile;

        Text = "WheelBridge - Helldivers 2 wheel to controller";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        // Sizes below are written for 96 DPI and scaled to the actual display.
        float s = DeviceDpi / 96f;
        int Px(int v) => (int)Math.Round(v * s);
        _startStop.Size = new Size(Px(100), Px(30));
        _steerBar.Size = new Size(Px(300), Px(20));
        _throttleBar.Size = new Size(Px(300), Px(16));
        _brakeBar.Size = new Size(Px(300), Px(16));
        _sliderWidth = Px(300);

        _grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        for (int i = 0; i < 3; i++) _grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Controls.Add(_grid);

        _status.Anchor = AnchorStyles.Left;
        _startStop.Anchor = AnchorStyles.Left;
        AddRow(_startStop, _status, null, spanLast: true);

        AddHeader("Live output");
        AddRow(RowLabel("Steering"), _steerBar, null);
        AddRow(RowLabel("Throttle (RT)"), _throttleBar, null);
        AddRow(RowLabel("Brake (LT)"), _brakeBar, null);

        AddHeader("Steering");
        AddSlider("Wheel turn for full lock", "Lower = less wheel turning needed (% of center-to-full-lock travel).",
            5, 100, (int)Math.Round(_profile.SteeringRange * 100), v => $"{v}%",
            v => _profile.SteeringRange = v / 100.0);
        AddSlider("Center deadzone", "Wheel movement near center that is ignored.",
            0, 20, (int)Math.Round(_profile.SteeringDeadzone * 100), v => $"{v}%",
            v => _profile.SteeringDeadzone = v / 100.0);
        AddSlider("Response curve", "1.00 = linear. Higher = gentler near center, same full lock.",
            50, 300, (int)Math.Round(_profile.SteeringCurve * 100), v => $"{v / 100.0:F2}",
            v => _profile.SteeringCurve = v / 100.0);

        AddHeader("Paddles");
        AddSlider("Press time (0 to full)", "Hold a paddle this long to reach full throttle/brake. Tap for a little.",
            0, 300, (int)Math.Round(_profile.ButtonPedalRampSeconds * 100), v => $"{v / 100.0:F2} s",
            v => _profile.ButtonPedalRampSeconds = v / 100.0);
        AddSlider("Release time (full to 0)", "How long it takes to ease off after you let go.",
            0, 300, (int)Math.Round(_profile.ButtonPedalReleaseSeconds * 100), v => $"{v / 100.0:F2} s",
            v => _profile.ButtonPedalReleaseSeconds = v / 100.0);

        var footer = new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Text = $"Changes apply instantly and are saved to {Path.GetFullPath(_profilePath)}",
            Margin = new Padding(3, Px(12), 3, 0),
        };
        _grid.Controls.Add(footer, 0, _grid.RowCount++);
        _grid.SetColumnSpan(footer, 3);

        _startStop.Click += (_, _) => { if (_live.Running || _worker is not null) Stop(); else Start(); };
        _uiTimer.Tick += (_, _) => RefreshLive();
        Shown += (_, _) => { Start(); _uiTimer.Start(); };
        FormClosing += (_, _) => { Stop(); Save(); };
    }

    private readonly TableLayoutPanel _grid;
    private readonly int _sliderWidth;

    private static Label RowLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 3, 12, 3),
    };

    private void AddRow(Control a, Control b, Control? c, bool spanLast = false)
    {
        int row = _grid.RowCount++;
        _grid.Controls.Add(a, 0, row);
        _grid.Controls.Add(b, 1, row);
        if (spanLast) _grid.SetColumnSpan(b, 2);
        if (c is not null) _grid.Controls.Add(c, 2, row);
    }

    private void AddHeader(string text)
    {
        var h = new Label
        {
            Text = text,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(3, (int)(12 * DeviceDpi / 96f), 3, 2),
        };
        _grid.Controls.Add(h, 0, _grid.RowCount++);
        _grid.SetColumnSpan(h, 3);
    }

    private void AddSlider(string label, string help, int min, int max, int value,
        Func<int, string> format, Action<int> apply)
    {
        value = Math.Clamp(value, min, max);
        var track = new TrackBar
        {
            Minimum = min, Maximum = max, Value = value, Width = _sliderWidth,
            TickStyle = TickStyle.None, SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10),
            Anchor = AnchorStyles.Left,
        };
        var valueLabel = new Label { Text = format(value), AutoSize = true, Anchor = AnchorStyles.Left, MinimumSize = new Size(_sliderWidth / 5, 0) };
        track.ValueChanged += (_, _) =>
        {
            valueLabel.Text = format(track.Value);
            apply(track.Value);
            Save();
        };
        AddRow(RowLabel(label), track, valueLabel);

        var helpLabel = new Label { Text = help, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) };
        int row = _grid.RowCount++;
        _grid.Controls.Add(helpLabel, 1, row);
        _grid.SetColumnSpan(helpLabel, 2);
    }
    private void Save()
    {
        try { _profile.Save(_profilePath); }
        catch (Exception ex) { _status.Text = "Save failed: " + ex.Message; }
    }

    private void Start()
    {
        if (_worker is not null) return;
        List<Pad> pads;
        try { pads = Pad.OpenAll(_di, Handle); }
        catch (Exception ex) { _status.Text = "Could not open wheel: " + ex.Message; return; }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _worker = new Thread(() =>
        {
            try
            {
                int rc = Runner.Run(pads, _profile, _profilePath, token, _live, SetStatus, useConsole: false);
                if (rc != 0) SetStatus("Bridge stopped with an error (see message above).");
            }
            catch (Exception ex) { SetStatus("Error: " + ex.Message); }
            finally
            {
                foreach (var p in pads) p.Dispose();
                BeginInvokeSafe(() => { _worker = null; _startStop.Text = "Start"; });
            }
        }) { IsBackground = true, Name = "Bridge" };
        _worker.Start();
        _startStop.Text = "Stop";
        _status.Text = "Starting...";
    }

    private void Stop()
    {
        _cts?.Cancel();
        _worker?.Join(1000);
        _worker = null;
        _startStop.Text = "Start";
        _status.Text = "Stopped";
    }

    private void SetStatus(string text) => BeginInvokeSafe(() => _status.Text = text);

    private void BeginInvokeSafe(Action a)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(a); } catch (InvalidOperationException) { }
    }

    private void RefreshLive()
    {
        _steerBar.Value = _live.Steer;
        _throttleBar.Value = (int)Math.Round(Math.Clamp(_live.Throttle, 0, 1) * 1000);
        _brakeBar.Value = (int)Math.Round(Math.Clamp(_live.Brake, 0, 1) * 1000);
        if (_live.Running && _status.Text.StartsWith("Starting")) _status.Text = "Running";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _uiTimer.Dispose(); _cts?.Dispose(); _di.Dispose(); }
        base.Dispose(disposing);
    }

    /// <summary>Centered bar showing steering from -1 (left) to 1 (right).</summary>
    private sealed class SteerBar : Control
    {
        private double _value;
        public double Value
        {
            get => _value;
            set { if (Math.Abs(value - _value) > 0.001) { _value = value; Invalidate(); } }
        }

        public SteerBar() { DoubleBuffered = true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(SystemColors.ControlLight);
            int mid = Width / 2;
            int len = (int)Math.Round(Math.Clamp(_value, -1, 1) * mid);
            var rect = len >= 0 ? new Rectangle(mid, 2, len, Height - 4) : new Rectangle(mid + len, 2, -len, Height - 4);
            using var brush = new SolidBrush(Color.FromArgb(0, 120, 215));
            g.FillRectangle(brush, rect);
            g.DrawLine(Pens.Black, mid, 0, mid, Height);
            g.DrawRectangle(SystemPens.ControlDark, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(g, $"{_value:+0.00;-0.00;0.00}", Font, new Point(4, 3), SystemColors.ControlText);
        }
    }
}
