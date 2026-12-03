using System.Windows;
using System.Windows.Media;
using CoreOptimizer.Core.Services;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;

namespace CoreOptimizer.App.Controls;

/// <summary>
/// Lightweight Task Manager-style 45-second real-time area/line sparkline graph.
/// </summary>
public sealed class CoreSparklineControl : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values),
        typeof(IReadOnlyList<double>),
        typeof(CoreSparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SecondaryValuesProperty = DependencyProperty.Register(
        nameof(SecondaryValues),
        typeof(IReadOnlyList<double>),
        typeof(CoreSparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeBrushProperty = DependencyProperty.Register(
        nameof(StrokeBrush),
        typeof(MediaBrush),
        typeof(CoreSparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SecondaryStrokeBrushProperty = DependencyProperty.Register(
        nameof(SecondaryStrokeBrush),
        typeof(MediaBrush),
        typeof(CoreSparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BackgroundBrushProperty = DependencyProperty.Register(
        nameof(BackgroundBrush),
        typeof(MediaBrush),
        typeof(CoreSparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridLineBrushProperty = DependencyProperty.Register(
        nameof(GridLineBrush),
        typeof(MediaBrush),
        typeof(CoreSparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CapacityProperty = DependencyProperty.Register(
        nameof(Capacity),
        typeof(int),
        typeof(CoreSparklineControl),
        new FrameworkPropertyMetadata(CpuMonitorService.HistoryCapacity, FrameworkPropertyMetadataOptions.AffectsRender));

    public CoreSparklineControl()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IReadOnlyList<double>? SecondaryValues
    {
        get => (IReadOnlyList<double>?)GetValue(SecondaryValuesProperty);
        set => SetValue(SecondaryValuesProperty, value);
    }

    public MediaBrush? StrokeBrush
    {
        get => (MediaBrush?)GetValue(StrokeBrushProperty);
        set => SetValue(StrokeBrushProperty, value);
    }

    public MediaBrush? SecondaryStrokeBrush
    {
        get => (MediaBrush?)GetValue(SecondaryStrokeBrushProperty);
        set => SetValue(SecondaryStrokeBrushProperty, value);
    }

    public MediaBrush? BackgroundBrush
    {
        get => (MediaBrush?)GetValue(BackgroundBrushProperty);
        set => SetValue(BackgroundBrushProperty, value);
    }

    public MediaBrush? GridLineBrush
    {
        get => (MediaBrush?)GetValue(GridLineBrushProperty);
        set => SetValue(GridLineBrushProperty, value);
    }

    public int Capacity
    {
        get => (int)GetValue(CapacityProperty);
        set => SetValue(CapacityProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 4 || h <= 4)
        {
            return;
        }

        MediaBrush bg = BackgroundBrush ?? (TryFindResource("BrushGraphBg") as MediaBrush) ?? System.Windows.Media.Brushes.Transparent;
        MediaBrush grid = GridLineBrush ?? (TryFindResource("BrushGraphGrid") as MediaBrush) ?? System.Windows.Media.Brushes.Gray;
        MediaBrush primary = StrokeBrush ?? (TryFindResource("BrushAccent") as MediaBrush) ?? System.Windows.Media.Brushes.DodgerBlue;

        var borderPen = new MediaPen(grid, 1.0);
        borderPen.Freeze();
        dc.DrawRoundedRectangle(bg, borderPen, new Rect(0.5, 0.5, w - 1.0, h - 1.0), 4, 4);

        // Subtle 50% horizontal guide line
        var midPen = new MediaPen(grid, 0.75) { DashStyle = new DashStyle(new[] { 3.0, 3.0 }, 0) };
        midPen.Freeze();
        double midY = Math.Round(h * 0.5) + 0.5;
        dc.DrawLine(midPen, new MediaPoint(1, midY), new MediaPoint(w - 1, midY));

        int slots = Math.Max(2, Capacity);

        if (SecondaryValues is { Count: > 0 } secVals && SecondaryStrokeBrush is not null)
        {
            DrawSeries(dc, secVals, slots, w, h, SecondaryStrokeBrush, fillAlpha: 26);
        }

        if (Values is { Count: > 0 } primVals)
        {
            DrawSeries(dc, primVals, slots, w, h, primary, fillAlpha: 44);
        }
    }

    private static void DrawSeries(
        DrawingContext dc,
        IReadOnlyList<double> values,
        int capacity,
        double width,
        double height,
        MediaBrush strokeBrush,
        byte fillAlpha)
    {
        int count = Math.Min(values.Count, capacity);
        if (count == 0) return;

        double padX = 1.5;
        double padY = 2.0;
        double plotW = Math.Max(1.0, width - padX * 2);
        double plotH = Math.Max(1.0, height - padY * 2);
        double bottomY = height - padY;

        int startSlot = capacity - count;
        var points = new MediaPoint[count];
        for (int i = 0; i < count; i++)
        {
            double pct = Math.Clamp(values[values.Count - count + i], 0.0, 100.0);
            double x = padX + ((startSlot + i) / (double)(capacity - 1)) * plotW;
            double y = padY + (1.0 - pct / 100.0) * plotH;
            points[i] = new MediaPoint(x, y);
        }

        if (count == 1)
        {
            var singlePen = new MediaPen(strokeBrush, 1.5);
            singlePen.Freeze();
            dc.DrawLine(singlePen, new MediaPoint(padX, points[0].Y), points[0]);
            return;
        }

        // Translucent area under curve
        MediaColor baseColor = strokeBrush is SolidColorBrush scb
            ? scb.Color
            : MediaColor.FromRgb(59, 130, 246);
        var fillBrush = new SolidColorBrush(MediaColor.FromArgb(fillAlpha, baseColor.R, baseColor.G, baseColor.B));
        fillBrush.Freeze();

        var fillGeo = new StreamGeometry();
        using (StreamGeometryContext ctx = fillGeo.Open())
        {
            ctx.BeginFigure(new MediaPoint(points[0].X, bottomY), isFilled: true, isClosed: true);
            ctx.LineTo(points[0], isStroked: false, isSmoothJoin: false);
            for (int i = 1; i < points.Length; i++)
            {
                ctx.LineTo(points[i], isStroked: false, isSmoothJoin: true);
            }
            ctx.LineTo(new MediaPoint(points[^1].X, bottomY), isStroked: false, isSmoothJoin: false);
        }
        fillGeo.Freeze();
        dc.DrawGeometry(fillBrush, null, fillGeo);

        // Crisp line
        var lineGeo = new StreamGeometry();
        using (StreamGeometryContext ctx = lineGeo.Open())
        {
            ctx.BeginFigure(points[0], isFilled: false, isClosed: false);
            for (int i = 1; i < points.Length; i++)
            {
                ctx.LineTo(points[i], isStroked: true, isSmoothJoin: true);
            }
        }
        lineGeo.Freeze();

        var linePen = new MediaPen(strokeBrush, 1.5)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        linePen.Freeze();
        dc.DrawGeometry(null, linePen, lineGeo);
    }
}
