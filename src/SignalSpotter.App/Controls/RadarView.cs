using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SignalSpotter.App.ViewModels;
using SignalSpotter.Core.Radar;

namespace SignalSpotter.App.Controls;

/// <summary>
/// Radar scope. Distance from the center = estimated distance (log scale); the angle is a stable
/// pseudo-random value per emitter, because one antenna cannot measure direction.
/// WiFi blips are cyan circles, Bluetooth blips are violet diamonds; the connected AP gets a ring.
/// </summary>
public sealed class RadarView : FrameworkElement
{
    private static readonly TimeSpan SweepPeriod = TimeSpan.FromSeconds(4);
    private const double BlipHitRadius = 14;
    private const int MaxLabels = 8;

    private static readonly Brush ScopeFill = Freeze(new RadialGradientBrush(
        Color.FromRgb(0x0E, 0x2A, 0x2E), Color.FromRgb(0x06, 0x12, 0x16)));
    private static readonly Pen RingPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x55, 0x3D, 0xD9, 0xC1)), 1));
    private static readonly Pen AxisPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x2A, 0x3D, 0xD9, 0xC1)), 1));
    private static readonly Pen OuterPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x99, 0x3D, 0xD9, 0xC1)), 1.5));
    private static readonly Brush RingLabelBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x99, 0x9B, 0xE8, 0xDA)));
    private static readonly Brush LabelBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xF4, 0xF1)));
    private static readonly Brush LabelBackground = Freeze(new SolidColorBrush(Color.FromArgb(0xB0, 0x06, 0x12, 0x16)));
    private static readonly Color WifiColor = Color.FromRgb(0x3D, 0xD9, 0xF5);
    private static readonly Color BleColor = Color.FromRgb(0xB3, 0x8C, 0xFF);
    private static readonly Pen ConnectedPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(0x5C, 0xF2, 0x8A)), 2));
    private static readonly Pen SelectedPen = Freeze(new Pen(Brushes.White, 2));
    private static readonly Typeface Font = new("Segoe UI");

    private readonly DateTime _start = DateTime.UtcNow;
    private DateTime _lastFrame;
    private readonly List<(SignalItemViewModel Item, Point At)> _hitTargets = [];

    /// <summary>Range currently drawn; eases toward <see cref="MaxMeters"/> so zooming is animated.</summary>
    private double _shownMax = RadarMath.DefaultMaxMeters;
    private static readonly Pen BeyondPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x88, 0x9B, 0xE8, 0xDA)), 1));

    public RadarView()
    {
        ClipToBounds = true;
        Focusable = true;
        Loaded += (_, _) => CompositionTarget.Rendering += OnFrame;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(IEnumerable), typeof(RadarView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable? Items
    {
        get => (IEnumerable?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public static readonly DependencyProperty SelectedItemProperty = DependencyProperty.Register(
        nameof(SelectedItem), typeof(SignalItemViewModel), typeof(RadarView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

    public SignalItemViewModel? SelectedItem
    {
        get => (SignalItemViewModel?)GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    /// <summary>Executed with the blip's item when a blip is double-clicked (opens Hunt mode).</summary>
    public static readonly DependencyProperty HuntCommandProperty = DependencyProperty.Register(
        nameof(HuntCommand), typeof(ICommand), typeof(RadarView));

    public ICommand? HuntCommand
    {
        get => (ICommand?)GetValue(HuntCommandProperty);
        set => SetValue(HuntCommandProperty, value);
    }

    public static readonly DependencyProperty MaxMetersProperty = DependencyProperty.Register(
        nameof(MaxMeters), typeof(double), typeof(RadarView), new FrameworkPropertyMetadata(RadarMath.DefaultMaxMeters, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Outer ring range in meters (zoom). Changed by the mouse wheel, +/- keys, 0 resets.</summary>
    public double MaxMeters
    {
        get => (double)GetValue(MaxMetersProperty);
        set => SetValue(MaxMetersProperty, value);
    }

    /// <summary>~30 fps repaint for the sweep, only while visible.</summary>
    private void OnFrame(object? sender, EventArgs e)
    {
        if (!IsVisible) { _shownMax = MaxMeters; return; }
        var now = DateTime.UtcNow;
        if (now - _lastFrame < TimeSpan.FromMilliseconds(33)) return;
        _lastFrame = now;

        // Ease the drawn range toward the target in log space (~200 ms).
        var gap = Math.Log(MaxMeters / _shownMax);
        _shownMax = Math.Abs(gap) < 0.01 ? MaxMeters : _shownMax * Math.Exp(gap * 0.3);
        InvalidateVisual();
    }

    /// <summary>Wheel up zooms in (smaller range), wheel down zooms out.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        MaxMeters = RadarMath.Zoom(MaxMeters, e.Delta > 0 ? -1 : 1);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Add or Key.OemPlus: MaxMeters = RadarMath.Zoom(MaxMeters, -1); e.Handled = true; break;
            case Key.Subtract or Key.OemMinus: MaxMeters = RadarMath.Zoom(MaxMeters, 1); e.Handled = true; break;
            case Key.D0 or Key.NumPad0: MaxMeters = RadarMath.DefaultMaxMeters; e.Handled = true; break;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        _hitTargets.Clear();
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // whole area takes wheel/clicks
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size < 40) return;

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var radius = size / 2 - 18;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var culture = Localization.Loc.Instance.Culture;

        // Scope background, axes and distance rings.
        dc.DrawEllipse(ScopeFill, OuterPen, center, radius, radius);
        dc.DrawLine(AxisPen, new Point(center.X - radius, center.Y), new Point(center.X + radius, center.Y));
        dc.DrawLine(AxisPen, new Point(center.X, center.Y - radius), new Point(center.X, center.Y + radius));
        var max = _shownMax;
        foreach (var d in RadarMath.RingDistances(RadarMath.DefaultMinMeters, max))
        {
            var r = Math.Max(RadarMath.NormalizedRadius(d, RadarMath.DefaultMinMeters, max) * radius, 6);
            dc.DrawEllipse(null, RingPen, center, r, r);
            var label = Text($"{d.ToString(d < 10 ? "0.#" : "0", culture)} m", 10, RingLabelBrush, dpi);
            dc.DrawText(label, new Point(center.X + 3, center.Y - r - label.Height));
        }

        // Sweep: a fading wedge behind a rotating line.
        var sweep = ((DateTime.UtcNow - _start).TotalSeconds % SweepPeriod.TotalSeconds) / SweepPeriod.TotalSeconds * 2 * Math.PI;
        DrawSweep(dc, center, radius, sweep);

        // Blips.
        var items = Items?.OfType<SignalItemViewModel>().ToList() ?? [];
        var labelled = items.Where(i => i.DistanceMeters <= max)
            .OrderByDescending(i => i.SmoothedRssi).Take(MaxLabels).ToHashSet();
        var labels = new List<(SignalItemViewModel Item, Point At)>();
        foreach (var item in items.OrderBy(i => i == SelectedItem)) // selected drawn last (on top)
        {
            var angle = RadarMath.StableAngle(item.Id);
            var r = RadarMath.NormalizedRadius(item.DistanceMeters, RadarMath.DefaultMinMeters, max) * radius;
            var at = new Point(center.X + r * Math.Cos(angle), center.Y + r * Math.Sin(angle));
            _hitTargets.Add((item, at));
            var beyond = item.DistanceMeters > max;

            // Glow right after the sweep passes, then decay to a base brightness.
            var behind = (sweep - angle) % (2 * Math.PI);
            if (behind < 0) behind += 2 * Math.PI;
            var glow = 0.45 + 0.55 * Math.Exp(-behind * 1.4);
            var selected = item == SelectedItem;
            if (beyond && !selected)
            {
                // Outside the zoomed range: a faint marker pinned to the edge, no label.
                DrawBlip(dc, item, at, glow * 0.3, false);
                dc.DrawEllipse(null, BeyondPen, at, 3, 3);
                continue;
            }
            DrawBlip(dc, item, at, glow, selected);

            if (selected || labelled.Contains(item)) labels.Add((item, at));
        }

        // Labels on top of all blips: selected first, then strongest; skip any that would overlap.
        var taken = new List<Rect>();
        foreach (var (item, at) in labels.OrderByDescending(l => l.Item == SelectedItem).ThenByDescending(l => l.Item.SmoothedRssi))
        {
            var selected = item == SelectedItem;
            var text = Text(item.DisplayName, selected ? 12 : 10.5, LabelBrush, dpi, bold: selected);
            var p = new Point(at.X + 9, at.Y - text.Height / 2);
            if (p.X + text.Width > ActualWidth - 4) p.X = at.X - 9 - text.Width;
            var box = new Rect(p.X - 3, p.Y - 1, text.Width + 6, text.Height + 2);
            if (taken.Any(r => r.IntersectsWith(box))) continue;
            taken.Add(box);
            dc.DrawRoundedRectangle(LabelBackground, null, box, 3, 3);
            dc.DrawText(text, p);
        }
    }

    private static void DrawSweep(DrawingContext dc, Point c, double radius, double angle)
    {
        const int steps = 24;
        const double span = Math.PI / 3;
        for (var i = 0; i < steps; i++)
        {
            var a1 = angle - span * i / steps;
            var a0 = angle - span * (i + 1) / steps;
            var alpha = (byte)(70 * (1 - i / (double)steps));
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(c, true, true);
                g.LineTo(new Point(c.X + radius * Math.Cos(a0), c.Y + radius * Math.Sin(a0)), false, false);
                g.ArcTo(new Point(c.X + radius * Math.Cos(a1), c.Y + radius * Math.Sin(a1)), new Size(radius, radius), 0, false, SweepDirection.Clockwise, false, false);
            }
            geo.Freeze();
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(alpha, 0x3D, 0xD9, 0xC1)), null, geo);
        }
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(0xCC, 0x7F, 0xF5, 0xDF)), 1.5),
            c, new Point(c.X + radius * Math.Cos(angle), c.Y + radius * Math.Sin(angle)));
    }

    private static void DrawBlip(DrawingContext dc, SignalItemViewModel item, Point at, double glow, bool selected)
    {
        var baseColor = item.IsWifi ? WifiColor : BleColor;
        var color = Color.FromArgb((byte)(255 * glow), baseColor.R, baseColor.G, baseColor.B);
        var fill = new SolidColorBrush(color);
        var size = selected ? 7.5 : 5;

        // Soft halo.
        var halo = new RadialGradientBrush(Color.FromArgb((byte)(110 * glow), baseColor.R, baseColor.G, baseColor.B), Colors.Transparent);
        dc.DrawEllipse(halo, null, at, size * 2.6, size * 2.6);

        if (item.IsWifi)
        {
            dc.DrawEllipse(fill, selected ? SelectedPen : null, at, size, size);
        }
        else
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(at.X, at.Y - size * 1.25), true, true);
                g.LineTo(new Point(at.X + size * 1.1, at.Y), true, false);
                g.LineTo(new Point(at.X, at.Y + size * 1.25), true, false);
                g.LineTo(new Point(at.X - size * 1.1, at.Y), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(fill, selected ? SelectedPen : null, geo);
        }

        if (item.IsConnected)
            dc.DrawEllipse(null, ConnectedPen, at, size + 4, size + 4);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        var p = e.GetPosition(this);
        var hit = _hitTargets
            .Select(t => (t.Item, Dist: (t.At - p).Length))
            .Where(t => t.Dist <= BlipHitRadius)
            .OrderBy(t => t.Dist)
            .FirstOrDefault();
        SelectedItem = hit.Item; // clicking empty space clears the selection
        if (e.ClickCount == 2 && hit.Item is { } item && HuntCommand?.CanExecute(item) == true)
            HuntCommand.Execute(item);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = e.GetPosition(this);
        Cursor = _hitTargets.Any(t => (t.At - p).Length <= BlipHitRadius) ? Cursors.Hand : null;
    }

    private static FormattedText Text(string s, double size, Brush brush, double dpi, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            bold ? new Typeface(Font.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal) : Font,
            size, brush, dpi);

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
