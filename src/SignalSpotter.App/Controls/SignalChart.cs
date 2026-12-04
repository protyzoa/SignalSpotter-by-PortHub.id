using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SignalSpotter.Core.Signals;

namespace SignalSpotter.App.Controls;

/// <summary>RSSI over the last <see cref="SpanSeconds"/>: raw samples as dots, the smoothed value as a line.</summary>
public sealed class SignalChart : FrameworkElement
{
    private const double Low = -95;
    private const double High = -25;
    private const double LeftPad = 34;
    private const double RightPad = 8;
    private const double TopPad = 8;
    private const double BottomPad = 20;

    private static readonly Pen GridPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x30, 0x80, 0x90, 0x90)), 1));
    private static readonly Brush Muted = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x9C, 0xA0)));
    private static readonly Brush Dot = Freeze(new SolidColorBrush(Color.FromArgb(0x70, 0xC0, 0xD0, 0xD0)));
    private static readonly Typeface Font = new("Segoe UI");

    public static readonly DependencyProperty HistoryProperty = DependencyProperty.Register(
        nameof(History), typeof(IReadOnlyList<RssiSample>), typeof(SignalChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(SignalChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(SignalChart),
        new FrameworkPropertyMetadata(Brushes.MediumSpringGreen, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<RssiSample>? History { get => (IReadOnlyList<RssiSample>?)GetValue(HistoryProperty); set => SetValue(HistoryProperty, value); }
    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
    public Brush LineBrush { get => (Brush)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    public double SpanSeconds { get; set; } = 90;

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 60 || h < 40) return;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var now = DateTimeOffset.Now;

        double X(DateTimeOffset t) => LeftPad + (w - LeftPad - RightPad) * (1 - (now - t).TotalSeconds / SpanSeconds);
        double Y(double v) => TopPad + (h - TopPad - BottomPad) * (1 - (Math.Clamp(v, Low, High) - Low) / (High - Low));

        // Transparent background so the whole area is hit-testable; grid with dBm labels.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        for (var v = -90; v <= -30; v += 20)
        {
            dc.DrawLine(GridPen, new Point(LeftPad, Y(v)), new Point(w - RightPad, Y(v)));
            var label = Text(v.ToString(CultureInfo.InvariantCulture), 10, dpi);
            dc.DrawText(label, new Point(LeftPad - 4 - label.Width, Y(v) - label.Height / 2));
        }
        var caption = Text(Caption, 10, dpi);
        dc.DrawText(caption, new Point(LeftPad + (w - LeftPad - RightPad - caption.Width) / 2, h - caption.Height - 1));

        var points = History?.Where(s => (now - s.Time).TotalSeconds <= SpanSeconds).ToList();
        if (points is not { Count: > 0 }) return;

        foreach (var s in points)
            dc.DrawEllipse(Dot, null, new Point(X(s.Time), Y(s.Rssi)), 2, 2);

        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            var first = true;
            foreach (var s in points.Where(s => !double.IsNaN(s.Smoothed)))
            {
                var pt = new Point(X(s.Time), Y(s.Smoothed));
                if (first) { g.BeginFigure(pt, false, false); first = false; }
                else g.LineTo(pt, true, true);
            }
        }
        line.Freeze();
        dc.DrawGeometry(null, new Pen(LineBrush, 2) { LineJoin = PenLineJoin.Round }, line);
    }

    private static FormattedText Text(string s, double size, double dpi) =>
        new(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Font, size, Muted, dpi);

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
