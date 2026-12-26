using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PitchDrop.Desktop.Controls;

/// <summary>
/// Control interactivo de barra de progreso con forma de onda (waveform),
/// sombreado del rango Loop A-B y soporte de clic/arrastre para seek.
/// </summary>
public sealed class WaveformSeekBar : FrameworkElement
{
    private const double HorizontalPadding = 8.0;
    private const double VerticalPadding = 8.0;

    private static readonly Brush DefaultBackgroundBrush = CreateFrozenBrush(0x10, 0x18, 0x2C);
    private static readonly Pen DefaultBorderPen = CreateFrozenPen(0x26, 0x35, 0x54, 1.0);
    private static readonly Brush DefaultPlayedBrush = CreateFrozenBrush(0x22, 0xD3, 0xEE);
    private static readonly Brush DefaultUnplayedBrush = CreateFrozenBrush(0x3B, 0x4D, 0x70);
    private static readonly Brush DefaultLoopBrush = CreateFrozenBrush(0x33, 0xFB, 0xBF, 0x24);
    private static readonly Brush DefaultLoopEdgeBrush = CreateFrozenBrush(0xFB, 0xBF, 0x24);
    private static readonly Brush DefaultPlayheadBrush = CreateFrozenBrush(0xF1, 0xF5, 0xF9);

    private bool _isDragging;

    public static readonly DependencyProperty PeaksProperty = DependencyProperty.Register(
        nameof(Peaks),
        typeof(IReadOnlyList<float>),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DurationProperty = DependencyProperty.Register(
        nameof(Duration),
        typeof(double),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position),
        typeof(double),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(
            0.0,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty LoopStartSecondsProperty = DependencyProperty.Register(
        nameof(LoopStartSeconds),
        typeof(double?),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LoopEndSecondsProperty = DependencyProperty.Register(
        nameof(LoopEndSeconds),
        typeof(double?),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsLoopEnabledProperty = DependencyProperty.Register(
        nameof(IsLoopEnabled),
        typeof(bool),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PlayedBrushProperty = DependencyProperty.Register(
        nameof(PlayedBrush),
        typeof(Brush),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(DefaultPlayedBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UnplayedBrushProperty = DependencyProperty.Register(
        nameof(UnplayedBrush),
        typeof(Brush),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(DefaultUnplayedBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LoopBrushProperty = DependencyProperty.Register(
        nameof(LoopBrush),
        typeof(Brush),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(DefaultLoopBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LoopEdgeBrushProperty = DependencyProperty.Register(
        nameof(LoopEdgeBrush),
        typeof(Brush),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(DefaultLoopEdgeBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PlayheadBrushProperty = DependencyProperty.Register(
        nameof(PlayheadBrush),
        typeof(Brush),
        typeof(WaveformSeekBar),
        new FrameworkPropertyMetadata(DefaultPlayheadBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<float>? Peaks
    {
        get => (IReadOnlyList<float>?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    public double Duration
    {
        get => (double)GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    public double? LoopStartSeconds
    {
        get => (double?)GetValue(LoopStartSecondsProperty);
        set => SetValue(LoopStartSecondsProperty, value);
    }

    public double? LoopEndSeconds
    {
        get => (double?)GetValue(LoopEndSecondsProperty);
        set => SetValue(LoopEndSecondsProperty, value);
    }

    public bool IsLoopEnabled
    {
        get => (bool)GetValue(IsLoopEnabledProperty);
        set => SetValue(IsLoopEnabledProperty, value);
    }

    public Brush PlayedBrush
    {
        get => (Brush)GetValue(PlayedBrushProperty);
        set => SetValue(PlayedBrushProperty, value);
    }

    public Brush UnplayedBrush
    {
        get => (Brush)GetValue(UnplayedBrushProperty);
        set => SetValue(UnplayedBrushProperty, value);
    }

    public Brush LoopBrush
    {
        get => (Brush)GetValue(LoopBrushProperty);
        set => SetValue(LoopBrushProperty, value);
    }

    public Brush LoopEdgeBrush
    {
        get => (Brush)GetValue(LoopEdgeBrushProperty);
        set => SetValue(LoopEdgeBrushProperty, value);
    }

    public Brush PlayheadBrush
    {
        get => (Brush)GetValue(PlayheadBrushProperty);
        set => SetValue(PlayheadBrushProperty, value);
    }

    /// <summary>
    /// Se produce cuando el usuario comienza a hacer clic o arrastrar en la barra.
    /// </summary>
    public event EventHandler? SeekStarted;

    /// <summary>
    /// Se produce cuando el usuario suelta el puntero con la posición destino en segundos.
    /// </summary>
    public event EventHandler<double>? SeekCompleted;

    public WaveformSeekBar()
    {
        Cursor = Cursors.Hand;
        ClipToBounds = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!IsEnabled || Duration <= 0)
        {
            return;
        }

        _isDragging = true;
        CaptureMouse();
        SeekStarted?.Invoke(this, EventArgs.Empty);
        UpdatePositionFromPoint(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_isDragging || !IsEnabled || Duration <= 0)
        {
            return;
        }

        UpdatePositionFromPoint(e.GetPosition(this).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_isDragging)
        {
            return;
        }

        double targetSeconds = MapXToSeconds(e.GetPosition(this).X);
        Position = targetSeconds;
        _isDragging = false;
        ReleaseMouseCapture();
        SeekCompleted?.Invoke(this, targetSeconds);
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_isDragging)
        {
            _isDragging = false;
            SeekCompleted?.Invoke(this, Position);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        // Fondo y borde redondeados
        dc.DrawRoundedRectangle(DefaultBackgroundBrush, DefaultBorderPen, new Rect(0.5, 0.5, Math.Max(0, width - 1), Math.Max(0, height - 1)), 8, 8);

        double innerWidth = Math.Max(0, width - (HorizontalPadding * 2));
        double innerHeight = Math.Max(0, height - (VerticalPadding * 2));
        if (innerWidth <= 0 || innerHeight <= 0)
        {
            return;
        }

        double centerY = height / 2.0;
        double progressRatio = Duration > 0 ? Math.Clamp(Position / Duration, 0.0, 1.0) : 0.0;
        double progressX = HorizontalPadding + (innerWidth * progressRatio);

        // Sombreado de región Loop A-B (visible solo si está activo o mientras se marca el punto A)
        if (Duration > 0 && LoopStartSeconds.HasValue && (IsLoopEnabled || !LoopEndSeconds.HasValue))
        {
            double startRatio = Math.Clamp(LoopStartSeconds.Value / Duration, 0.0, 1.0);
            double startX = HorizontalPadding + (innerWidth * startRatio);

            if (LoopEndSeconds.HasValue && LoopEndSeconds.Value > LoopStartSeconds.Value)
            {
                double endRatio = Math.Clamp(LoopEndSeconds.Value / Duration, 0.0, 1.0);
                double endX = HorizontalPadding + (innerWidth * endRatio);
                dc.DrawRectangle(LoopBrush, null, new Rect(startX, 1, Math.Max(1, endX - startX), Math.Max(0, height - 2)));
                dc.DrawRectangle(LoopEdgeBrush, null, new Rect(endX - 1, 1, 2, Math.Max(0, height - 2)));
            }

            dc.DrawRectangle(LoopEdgeBrush, null, new Rect(startX - 1, 1, 2, Math.Max(0, height - 2)));
        }

        // Forma de onda o línea base
        IReadOnlyList<float>? peaks = Peaks;
        if (peaks is { Count: > 0 })
        {
            int count = peaks.Count;
            double step = innerWidth / count;
            double barWidth = Math.Max(1.0, step * 0.62);

            for (int i = 0; i < count; i++)
            {
                double x = HorizontalPadding + (i * step);
                double barCenterX = x + (barWidth / 2.0);
                double barHeight = Math.Max(3.0, Math.Clamp(peaks[i], 0.0f, 1.0f) * innerHeight);
                double y = centerY - (barHeight / 2.0);

                Brush brush = barCenterX <= progressX ? PlayedBrush : UnplayedBrush;
                dc.DrawRoundedRectangle(brush, null, new Rect(x, y, barWidth, barHeight), 1, 1);
            }
        }
        else
        {
            dc.DrawRectangle(UnplayedBrush, null, new Rect(HorizontalPadding, centerY - 1, innerWidth, 2));
            if (progressX > HorizontalPadding)
            {
                dc.DrawRectangle(PlayedBrush, null, new Rect(HorizontalPadding, centerY - 1, progressX - HorizontalPadding, 2));
            }
        }

        // Cabezal de reproducción (Playhead)
        if (Duration > 0)
        {
            dc.DrawRoundedRectangle(PlayheadBrush, null, new Rect(progressX - 1, 4, 2, Math.Max(0, height - 8)), 1, 1);
        }
    }

    private void UpdatePositionFromPoint(double x)
    {
        Position = MapXToSeconds(x);
    }

    private double MapXToSeconds(double x)
    {
        if (Duration <= 0)
        {
            return 0.0;
        }

        double innerWidth = Math.Max(1.0, ActualWidth - (HorizontalPadding * 2));
        double ratio = Math.Clamp((x - HorizontalPadding) / innerWidth, 0.0, 1.0);
        return ratio * Duration;
    }

    private static Brush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Brush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen CreateFrozenPen(byte r, byte g, byte b, double thickness)
    {
        var pen = new Pen(CreateFrozenBrush(r, g, b), thickness);
        pen.Freeze();
        return pen;
    }
}
