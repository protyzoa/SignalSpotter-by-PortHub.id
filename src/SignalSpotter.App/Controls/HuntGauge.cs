using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SignalSpotter.App.Controls;

/// <summary>
/// 270° proximity gauge (cold blue → warm amber → hot red) with a pulse that speeds up as you get
/// closer, and the RSSI / distance read-out in the middle. Ported from Wi-Rad's canvas gauge.
/// </summary>
public sealed class HuntGauge : FrameworkElement
{
    private const double StartDeg = 135;
    private const double SweepDeg = 270;
    private const double Thickness = 18;

    private static readonly Pen TrackPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x90, 0x90)), Thickness)
        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
    private static readonly Brush Muted = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x9C, 0xA0)));
    private static readonly Typeface Regular = new("Segoe UI");
    private static readonly Typeface SemiBold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private readonly DateTime _start = DateTime.UtcNow;
    private DateTime _lastFrame;

    public HuntGauge()
    {
        Loaded += (_, _) => CompositionTarget.Rendering += OnFrame;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    public static readonly DependencyProperty ProximityProperty = Register(nameof(Proximity), 0.0);
    public static readonly DependencyProperty ValueTextProperty = Register(nameof(ValueText), "–");
    public static readonly DependencyProperty DistanceTextProperty = Register(nameof(DistanceText), "");
    public static readonly DependencyProperty FarLabelProperty = Register(nameof(FarLabel), "far");
    public static readonly DependencyProperty NearLabelProperty = Register(nameof(NearLabel), "near");

    /// <summary>0..100.</summary>
    public double Proximity { get => (double)GetValue(ProximityProperty); set => SetValue(ProximityProperty, value); }
    public string ValueText { get => (string)GetValue(ValueTextProperty); set => SetValue(ValueTextProperty, value); }
    public string DistanceText { get => (string)GetValue(DistanceTextProperty); set => SetValue(DistanceTextProperty, value); }
    public string FarLabel { get => (string)GetValue(FarLabelProperty); set => SetValue(FarLabelProperty, value); }
    public string NearLabel { get => (string)GetValue(NearLabelProperty); set => SetValue(NearLabelProperty, value); }

    private static DependencyProperty Register<T>(string name, T fallback) =>
        DependencyProperty.Register(name, typeof(T), typeof(HuntGauge),
            new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    private void OnFrame(object? sender, EventArgs e)
    {
        if (!IsVisible) return;
        var now = DateTime.UtcNow;
        if (now - _lastFrame < TimeSpan.FromMilliseconds(33)) return;
        _lastFrame = now;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size < 80) return;
        var r = size / 2 - Thickness;
        var c = new Point(ActualWidth / 2, ActualHeight / 2 + size * 0.05);
        var p = Math.Clamp(Proximity / 100, 0, 1);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var foreground = TryFindResource("TextFillColorPrimaryBrush") as Brush ?? Brushes.White;

        // Track and value arc.
        dc.DrawGeometry(null, TrackPen, Arc(c, r, StartDeg, SweepDeg));
        var gradient = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.5),
            EndPoint = new Point(1, 0.5),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0x5F, 0xC3, 0xFF), 0),
                new GradientStop(Color.FromRgb(0xFF, 0xB5, 0x47), 0.5),
                new GradientStop(Color.FromRgb(0xFF, 0x5A, 0x4F), 1),
            },
        };
        var valuePen = new Pen(gradient, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, valuePen, Arc(c, r, StartDeg, SweepDeg * Math.Max(0.01, p)));

        // Pulse: faster when closer.
        var t = (DateTime.UtcNow - _start).TotalSeconds;
        var phase = t * (0.6 + p * 2.4) % 1;
        var pulse = new Pen(new SolidColorBrush(Color.FromArgb((byte)(80 * (1 - phase)), 0xFF, 0xFF, 0xFF)), 2);
        dc.DrawEllipse(null, pulse, c, (r - 30) * phase, (r - 30) * phase);

        // Read-out.
        var scale = Math.Clamp(size / 360, 0.6, 1.4);
        var value = Text(ValueText, 54 * scale, Bold, foreground, dpi);
        dc.DrawText(value, new Point(c.X - value.Width / 2, c.Y - value.Height * 0.62));
        var unit = Text("dBm", 13 * scale, Regular, Muted, dpi);
        dc.DrawText(unit, new Point(c.X - unit.Width / 2, c.Y + value.Height * 0.36));
        var dist = Text(DistanceText, 20 * scale, SemiBold, foreground, dpi);
        dc.DrawText(dist, new Point(c.X - dist.Width / 2, c.Y + value.Height * 0.36 + unit.Height + 6 * scale));

        var far = Text(FarLabel, 11 * scale, Regular, Muted, dpi);
        var near = Text(NearLabel, 11 * scale, Regular, Muted, dpi);
        dc.DrawText(far, new Point(c.X - r * 0.72 - far.Width / 2, c.Y + r * 0.80));
        dc.DrawText(near, new Point(c.X + r * 0.72 - near.Width / 2, c.Y + r * 0.80));
    }

    /// <summary>Clockwise arc starting at <paramref name="fromDeg"/> (0° = +x, y down).</summary>
    private static Geometry Arc(Point c, double r, double fromDeg, double sweepDeg)
    {
        var a0 = fromDeg * Math.PI / 180;
        var a1 = (fromDeg + sweepDeg) * Math.PI / 180;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), false, false);
            g.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0,
                sweepDeg > 180, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        return geo;
    }

    private static FormattedText Text(string s, double size, Typeface face, Brush brush, double dpi) =>
        new(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, dpi);

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
