using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FreshYourRAM.Controls;

public sealed class SparklineGraph : Control
{
    private readonly List<double> _points = new(64);
    private const int MaxSamples = 60;

    private static readonly Pen MidGuidePen = CreateFrozenPen(Color.FromArgb(14, 255, 255, 255), 1.0, dashed: false);
    private static readonly Pen ThresholdPen = CreateFrozenPen(Color.FromArgb(85, 224, 159, 62), 1.0, dashed: true);

    public static readonly DependencyProperty ThresholdPercentProperty =
        DependencyProperty.Register(
            nameof(ThresholdPercent),
            typeof(double),
            typeof(SparklineGraph),
            new FrameworkPropertyMetadata(80.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowThresholdProperty =
        DependencyProperty.Register(
            nameof(ShowThreshold),
            typeof(bool),
            typeof(SparklineGraph),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public double ThresholdPercent
    {
        get => (double)GetValue(ThresholdPercentProperty);
        set => SetValue(ThresholdPercentProperty, Math.Clamp(value, 0.0, 100.0));
    }

    public bool ShowThreshold
    {
        get => (bool)GetValue(ShowThresholdProperty);
        set => SetValue(ShowThresholdProperty, value);
    }

    public void AddSample(double percent, bool renderNow = true)
    {
        _points.Add(Math.Clamp(percent, 0.0, 100.0));
        if (_points.Count > MaxSamples)
        {
            _points.RemoveAt(0);
        }

        if (renderNow)
        {
            InvalidateVisual();
        }
    }

    public void RefreshVisual() => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 10 || h <= 10)
        {
            return;
        }

        const double padTop = 5.0;
        const double padBottom = 4.0;
        double plotH = Math.Max(1.0, h - padTop - padBottom);

        double midY = padTop + plotH * 0.5;
        dc.DrawLine(MidGuidePen, new Point(0, midY), new Point(w, midY));

        if (ShowThreshold)
        {
            double thY = padTop + plotH * (1.0 - ThresholdPercent / 100.0);
            dc.DrawLine(ThresholdPen, new Point(0, thY), new Point(w, thY));
        }

        if (_points.Count < 2)
        {
            return;
        }

        double latest = _points[^1];
        Color strokeColor = latest switch
        {
            >= 83.0 => Color.FromRgb(220, 86, 103),
            >= 65.0 => Color.FromRgb(224, 159, 62),
            _ => Color.FromRgb(79, 134, 247)
        };

        var coords = new Point[_points.Count];
        double stepX = w / (MaxSamples - 1);
        double offsetX = w - (_points.Count - 1) * stepX;

        for (int i = 0; i < _points.Count; i++)
        {
            double x = offsetX + i * stepX;
            double y = padTop + plotH * (1.0 - _points[i] / 100.0);
            coords[i] = new Point(x, y);
        }

        var areaGeo = new StreamGeometry();
        using (var ctx = areaGeo.Open())
        {
            ctx.BeginFigure(new Point(coords[0].X, h), isFilled: true, isClosed: true);
            ctx.LineTo(coords[0], isStroked: false, isSmoothJoin: false);
            for (int i = 1; i < coords.Length; i++)
            {
                ctx.LineTo(coords[i], isStroked: false, isSmoothJoin: true);
            }
            ctx.LineTo(new Point(coords[^1].X, h), isStroked: false, isSmoothJoin: false);
        }
        areaGeo.Freeze();

        var fillBrush = new LinearGradientBrush(
            Color.FromArgb(44, strokeColor.R, strokeColor.G, strokeColor.B),
            Color.FromArgb(0, strokeColor.R, strokeColor.G, strokeColor.B),
            new Point(0, 0),
            new Point(0, 1));
        fillBrush.Freeze();
        dc.DrawGeometry(fillBrush, null, areaGeo);

        var lineGeo = new StreamGeometry();
        using (var ctx = lineGeo.Open())
        {
            ctx.BeginFigure(coords[0], isFilled: false, isClosed: false);
            for (int i = 1; i < coords.Length; i++)
            {
                ctx.LineTo(coords[i], isStroked: true, isSmoothJoin: true);
            }
        }
        lineGeo.Freeze();

        var lineBrush = new SolidColorBrush(strokeColor);
        lineBrush.Freeze();
        var linePen = new Pen(lineBrush, 1.8)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        linePen.Freeze();
        dc.DrawGeometry(null, linePen, lineGeo);

        var tip = coords[^1];
        dc.DrawEllipse(lineBrush, null, tip, 2.5, 2.5);
    }

    private static Pen CreateFrozenPen(Color color, double thickness, bool dashed)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, thickness);
        if (dashed)
        {
            pen.DashStyle = new DashStyle([3, 3], 0);
        }
        pen.Freeze();
        return pen;
    }
}
