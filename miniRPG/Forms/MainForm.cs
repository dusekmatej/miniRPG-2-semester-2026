using System.Diagnostics;
using System.Drawing.Drawing2D;
using Application = System.Windows.Forms.Application;
using KeyEventArgs = System.Windows.Forms.KeyEventArgs;

namespace miniRPG.Forms;

// using System.Windows.Forms.Integration;
using Helpers;
using GameEngine.Rendering;
using GameEngine.Diagnostics;

public partial class MainForm : Form
{
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private float _lastTime;
    private Game.Game _game = new();
    private readonly PerformanceTracker _performanceTracker;
    private bool _trackingPaint = false;
    private double _lastRenderTimeMs = 0d;

    private const float TargetFps = 600f;
    private readonly float _targetFrameTime = 1f / TargetFps;

    public MainForm() : this(15f)
    {
    }
    
    public MainForm(float performanceSeconds)
    {
        InitializeComponent();
        _game.Initialize(ClientSize.Width, ClientSize.Height);
        MouseHelper.SetWindow(Location.X, Location.Y, ClientSize.Width, ClientSize.Height);
        LocationChanged += MainForm_LocationChanged;
        _performanceTracker = new PerformanceTracker(performanceSeconds);
        
        Application.Idle += OnIdle;
    }

    private void OnIdle(object? sender, EventArgs e)
    {
        if (!IsIdle()) return;

        float now = (float)_stopwatch.Elapsed.TotalSeconds;
        float rawDelta = now - _lastTime;
        _lastTime = now;

        float deltaTime = rawDelta;
        if (deltaTime < 0f) deltaTime = 0f;
        if (deltaTime > 0.1f) deltaTime = 0.1f;

        if (rawDelta < _targetFrameTime) return;

        var updateStart = Stopwatch.GetTimestamp();
        _game.Update(deltaTime);

        var updateTimeMs = Stopwatch.GetElapsedTime(updateStart).TotalMilliseconds;
        _trackingPaint = true;
        _lastRenderTimeMs = 0d;
        Invalidate();
        Update();
        _trackingPaint = false;

        _performanceTracker.RecordFrame(rawDelta * 1000.0, updateTimeMs, _lastRenderTimeMs);
        _performanceTracker.TrySave();
    }

    private bool IsIdle()
    {
        return !NativeMethods.PeekMessage(out _, IntPtr.Zero, 0, 0, 0);
    }

    private void MainForm_Paint(object sender, PaintEventArgs e)
    {
        var renderStart = Stopwatch.GetTimestamp();

        e.Graphics.SmoothingMode = SmoothingMode.None;
        e.Graphics.CompositingQuality = CompositingQuality.HighSpeed;
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;

        var context = new RenderContext
        {
            Graphics = e.Graphics,
            ScreenWidth = ClientSize.Width,
            ScreenHeight = ClientSize.Height,
            DeltaTime = (float)_stopwatch.Elapsed.TotalSeconds - _lastTime
        };

        _game.Render(context);

        if (_trackingPaint)
            _lastRenderTimeMs = Stopwatch.GetElapsedTime(renderStart).TotalMilliseconds;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Application.Idle -= OnIdle;
        _performanceTracker.TrySave(force: true);
        base.OnFormClosed(e);
    }

    #region Input
    private void MainForm_KeyDown(object sender, KeyEventArgs e) => Keyboard.KeyDown(e.KeyCode);
    private void MainForm_KeyUp(object sender, KeyEventArgs e) => Keyboard.KeyUp(e.KeyCode);
    private void MainForm_Resize(object sender, EventArgs e) => MouseHelper.SetWindow(Location.X, Location.Y, ClientSize.Width, ClientSize.Height);
    private void MainForm_LocationChanged(object? sender, EventArgs e) => MouseHelper.SetWindow(Location.X, Location.Y, ClientSize.Width, ClientSize.Height);
    #endregion
}