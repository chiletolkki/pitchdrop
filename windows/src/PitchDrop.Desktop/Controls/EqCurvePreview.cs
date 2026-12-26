using System.Windows;
using System.Windows.Media;

namespace PitchDrop.Desktop.Controls;

/// <summary>
/// Control gráfico que dibuja en tiempo real la curva de respuesta del ecualizador de 7 bandas.
/// </summary>
public sealed class EqCurvePreview : FrameworkElement
{
    private static readonly Brush BackgroundBrush = CreateFrozenBrush(0x10, 0x18, 0x2C);
    private static readonly Pen BorderPen = CreateFrozenPen(0x26, 0x35, 0x54, 1.0);
    private static readonly Pen GridPen = CreateFrozenPen(0x22, 0x31, 0x50, 1.0);
    private static readonly Pen ZeroLinePen = CreateFrozenPen(0x3B, 0x4D, 0x70, 1.0);
    private static readonly Brush FillBrush = CreateFrozenBrush(0x2E, 0x22, 0xD3, 0xEE);
    private static readonly Brush CurveBrush = CreateFrozenBrush(0x22, 0xD3, 0xEE);
    private static readonly Pen CurvePen = CreateFrozenPen(0x22, 0xD3, 0xEE, 2.0);
    private static readonly Brush NodeBorderBrush = CreateFrozenBrush(0x0B, 0x10, 0x20);

    public static readonly DependencyProperty BandGainsProperty = DependencyProperty.Register(
        nameof(BandGains),
        typeof(IReadOnlyList<double>),
        typeof(EqCurvePreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? BandGains
    {
        get => (IReadOnlyList<double>?)GetValue(BandGainsProperty);
        set => SetValue(BandGainsProperty, value);
    }

    public EqCurvePreview()
    {
        ClipToBounds = true;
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

        dc.DrawRoundedRectangle(BackgroundBrush, BorderPen, new Rect(0.5, 0.5, Math.Max(0, width - 1), Math.Max(0, height - 1)), 6, 6);

        const double padY = 10.0;
        double innerHeight = Math.Max(1.0, height - (padY * 2));
        double midY = padY + (innerHeight / 2.0);

        dc.DrawLine(GridPen, new Point(6, padY), new Point(width - 6, padY));
        dc.DrawLine(ZeroLinePen, new Point(6, midY), new Point(width - 6, midY));
        dc.DrawLine(GridPen, new Point(6, height - padY), new Point(width - 6, height - padY));

        IReadOnlyList<double>? gains = BandGains;
        int count = gains is { Count: > 0 } ? gains.Count : 7;

        var points = new Point[count];
        for (int i = 0; i < count; i++)
        {
            double x = ((i + 0.5) / count) * width;
            double db = gains is { Count: > 0 } ? Math.Clamp(gains[i], -12.0, 12.0) : 0.0;
            double normalized = (12.0 - db) / 24.0;
            double y = padY + (normalized * innerHeight);
            points[i] = new Point(x, y);
        }

        // Relleno suave entre la curva y la línea de 0 dB
        var fillGeometry = new StreamGeometry();
        using (StreamGeometryContext ctx = fillGeometry.Open())
        {
            ctx.BeginFigure(new Point(points[0].X, midY), isFilled: true, isClosed: true);
            ctx.LineTo(points[0], isStroked: false, isSmoothJoin: true);
            AddSmoothCurveSegments(ctx, points);
            ctx.LineTo(new Point(points[^1].X, midY), isStroked: false, isSmoothJoin: false);
        }
        fillGeometry.Freeze();
        dc.DrawGeometry(FillBrush, null, fillGeometry);

        // Trazo principal de la curva
        var strokeGeometry = new StreamGeometry();
        using (StreamGeometryContext ctx = strokeGeometry.Open())
        {
            ctx.BeginFigure(points[0], isFilled: false, isClosed: false);
            AddSmoothCurveSegments(ctx, points);
        }
        strokeGeometry.Freeze();
        dc.DrawGeometry(null, CurvePen, strokeGeometry);

        // Nodos en cada banda
        foreach (Point pt in points)
        {
            dc.DrawEllipse(NodeBorderBrush, null, pt, 5.0, 5.0);
            dc.DrawEllipse(CurveBrush, null, pt, 3.2, 3.2);
        }
    }

    private static void AddSmoothCurveSegments(StreamGeometryContext ctx, Point[] points)
    {
        for (int i = 0; i < points.Length - 1; i++)
        {
            Point p0 = points[i];
            Point p1 = points[i + 1];
            double midX = (p0.X + p1.X) / 2.0;
            ctx.BezierTo(new Point(midX, p0.Y), new Point(midX, p1.Y), p1, isStroked: true, isSmoothJoin: true);
        }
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
