using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FreshYourRAM.Controls;

public sealed class RadialGauge : Control
{
    private const double StartAngleDeg = 135.0;
    private const double TotalSweepDeg = 270.0;

    private static readonly Pen TrackPen = CreateFrozenPen(Color.FromArgb(28, 255, 255, 255), 12.5);
    private static readonly Pen InnerGuidePen = CreateFrozenPen(Color.FromArgb(18, 229, 26, 26), 1.0);
    private static readonly SolidColorBrush TipDotBrush = CreateFrozenBrush(Color.FromArgb(245, 255, 255, 255));

    private bool _hasAnimatedInitial;

    public static readonly DependencyProperty PercentageProperty =
        DependencyProperty.Register(
            nameof(Percentage),
            typeof(double),
            typeof(RadialGauge),
            new PropertyMetadata(0.0, OnPercentageChanged));

    public static readonly DependencyProperty AnimatedPercentageProperty =
        DependencyProperty.Register(
            nameof(AnimatedPercentage),
            typeof(double),
            typeof(RadialGauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsCleaningProperty =
        DependencyProperty.Register(
            nameof(IsCleaning),
            typeof(bool),
            typeof(RadialGauge),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnIsCleaningChanged));

    public static readonly DependencyProperty CleanPulseProperty =
        DependencyProperty.Register(
            nameof(CleanPulse),
            typeof(double),
            typeof(RadialGauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(
            nameof(StrokeThickness),
            typeof(double),
            typeof(RadialGauge),
            new FrameworkPropertyMetadata(12.5, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Percentage
    {
        get => (double)GetValue(PercentageProperty);
        set => SetValue(PercentageProperty, Math.Clamp(value, 0.0, 100.0));
    }

    public double AnimatedPercentage
    {
        get => (double)GetValue(AnimatedPercentageProperty);
        set => SetValue(AnimatedPercentageProperty, value);
    }

    public bool IsCleaning
    {
        get => (bool)GetValue(IsCleaningProperty);
        set => SetValue(IsCleaningProperty, value);
    }

    public double CleanPulse
    {
        get => (double)GetValue(CleanPulseProperty);
        set => SetValue(CleanPulseProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public void ReplayIntroAnimation()
    {
        double target = Percentage;
        if (target <= 0.2)
        {
            return;
        }

        _hasAnimatedInitial = true;
        var anim = new DoubleAnimation
        {
            From = 0.0,
            To = target,
            Duration = TimeSpan.FromMilliseconds(560),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(AnimatedPercentageProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    private static void OnPercentageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RadialGauge gauge)
        {
            return;
        }

        double target = Math.Clamp((double)e.NewValue, 0.0, 100.0);
        double current = gauge.AnimatedPercentage;

        if (!gauge._hasAnimatedInitial && target > 0.2)
        {
            gauge._hasAnimatedInitial = true;
            var introAnim = new DoubleAnimation
            {
                From = 0.0,
                To = target,
                Duration = TimeSpan.FromMilliseconds(620),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            gauge.BeginAnimation(AnimatedPercentageProperty, introAnim, HandoffBehavior.SnapshotAndReplace);
            return;
        }

        // Avoid waking the animation engine for tiny <0.4% idle noise
        if (Math.Abs(target - current) < 0.4)
        {
            gauge.BeginAnimation(AnimatedPercentageProperty, null);
            gauge.AnimatedPercentage = target;
            return;
        }

        var anim = new DoubleAnimation
        {
            To = target,
            Duration = TimeSpan.FromMilliseconds(380),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        gauge.BeginAnimation(AnimatedPercentageProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    private static void OnIsCleaningChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RadialGauge gauge)
        {
            return;
        }

        bool cleaning = (bool)e.NewValue;
        if (cleaning)
        {
            var pulseAnim = new DoubleAnimation
            {
                From = 0.0,
                To = 1.0,
                Duration = TimeSpan.FromMilliseconds(650),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            gauge.BeginAnimation(CleanPulseProperty, pulseAnim, HandoffBehavior.SnapshotAndReplace);
        }
        else
        {
            gauge.BeginAnimation(CleanPulseProperty, null);
            gauge.CleanPulse = 0.0;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 24)
        {
            return;
        }

        double thickness = StrokeThickness;
        double radius = (size - thickness - 14) / 2.0;
        var center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);

        // Background track arc
        var trackGeometry = CreateArcGeometry(center, radius, StartAngleDeg, TotalSweepDeg);
        dc.DrawGeometry(null, TrackPen, trackGeometry);

        // Subtle inner technical ring (pulses during cleanup)
        if (IsCleaning)
        {
            byte pulseAlpha = (byte)(35 + CleanPulse * 95);
            var pulseRingPen = CreateFrozenPen(Color.FromArgb(pulseAlpha, 239, 35, 35), 1.5 + CleanPulse * 1.2);
            dc.DrawEllipse(null, pulseRingPen, center, radius - thickness * 0.95, radius - thickness * 0.95);
        }
        else
        {
            dc.DrawEllipse(null, InnerGuidePen, center, radius - thickness * 0.95, radius - thickness * 0.95);
        }

        double pct = Math.Clamp(AnimatedPercentage, 0.0, 100.0);
        if (pct <= 0.2)
        {
            return;
        }

        double sweep = TotalSweepDeg * (pct / 100.0);
        var activeGeometry = CreateArcGeometry(center, radius, StartAngleDeg, sweep);

        // Dynamic thermal color: smooth Green -> Yellow -> Orange -> Blazing Crimson Red
        Color activeColor = IsCleaning
            ? Color.FromRgb(239, 35, 35)
            : ThermalColorHelper.GetMediaColor(pct);

        // Crisp subtle ambient glow behind the active arc (intensifies smoothly while cleaning)
        byte glowAlpha = IsCleaning ? (byte)(45 + CleanPulse * 55) : (byte)42;
        double glowWidth = IsCleaning ? thickness + 8.0 + CleanPulse * 5.0 : thickness + 8.0;
        var glowPen = CreateFrozenPen(Color.FromArgb(glowAlpha, activeColor.R, activeColor.G, activeColor.B), glowWidth);
        dc.DrawGeometry(null, glowPen, activeGeometry);

        // Smooth directional tonal arc from slightly cooler start to live thermal tip color
        Color startColor = IsCleaning
            ? Color.FromRgb(255, 92, 51)
            : ThermalColorHelper.GetMediaColor(Math.Max(0.0, pct - 22.0));

        var arcBrush = new LinearGradientBrush(startColor, activeColor, new Point(0, 1), new Point(1, 0));
        arcBrush.Freeze();
        var activePen = new Pen(arcBrush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        activePen.Freeze();
        dc.DrawGeometry(null, activePen, activeGeometry);

        // Sharp luminous tip marker
        var tipPoint = PointOnCircle(center, radius, StartAngleDeg + sweep);
        dc.DrawEllipse(TipDotBrush, null, tipPoint, thickness * 0.21, thickness * 0.21);
    }

    private static Pen CreateFrozenPen(Color color, double thickness)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        return pen;
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }

    private static StreamGeometry CreateArcGeometry(Point center, double radius, double startAngleDeg, double sweepAngleDeg)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            var start = PointOnCircle(center, radius, startAngleDeg);
            var end = PointOnCircle(center, radius, startAngleDeg + sweepAngleDeg);
            bool isLargeArc = sweepAngleDeg > 180.0;

            ctx.BeginFigure(start, isFilled: false, isClosed: false);
            ctx.ArcTo(
                end,
                new Size(radius, radius),
                0.0,
                isLargeArc,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: true);
        }

        geometry.Freeze();
        return geometry;
    }

    private static Point PointOnCircle(Point center, double radius, double angleDeg)
    {
        double rad = angleDeg * Math.PI / 180.0;
        return new Point(
            center.X + radius * Math.Cos(rad),
            center.Y + radius * Math.Sin(rad));
    }
}
