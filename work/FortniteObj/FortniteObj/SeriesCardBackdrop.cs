using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FortniteObj.Core;

namespace FortniteObj;

/// <summary>Lightweight series decoration. One scheduler serves only realized, visible cards.</summary>
public sealed class SeriesCardBackdrop : FrameworkElement
{
    public static readonly DependencyProperty AssetProperty = DependencyProperty.Register(nameof(Asset), typeof(Cosmetic), typeof(SeriesCardBackdrop), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, AssetChanged));
    public Cosmetic? Asset { get => (Cosmetic?)GetValue(AssetProperty); set => SetValue(AssetProperty, value); }
    private static readonly AssetSeriesConverter Palette = new();
    private static readonly List<WeakReference<SeriesCardBackdrop>> Cards = new();
    private static readonly Dictionary<Window, int> Hosts = new();
    private static readonly Dictionary<ScrollViewer, int> Viewports = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static DispatcherTimer? Timer;
    private static double lastTick;
    private static bool listening;
    private Window? host;
    private ScrollViewer? viewport;
    private static bool viewportRefreshQueued;
    private bool registered;
    private string? key;
    private double phase;
    private Brush glow = Brushes.Transparent, ink = Brushes.Transparent, faint = Brushes.Transparent, sweep = Brushes.Transparent;
    private Pen? line, faintLine;
    private RectangleGeometry? clip;
    private RotateTransform? diagonal;
    private Size geometrySize;
    internal long AnimationFrameCount { get; private set; }
    internal string? SeriesKey => key;
    internal bool IsRegistered => registered;
    internal bool IsAnimating => registered && CanAnimate();
    internal static int RegisteredCount { get { Prune(); return Cards.Count; } }
    internal static int LastAnimatedCount { get; private set; }
    internal static int RegisteredHostCount => Hosts.Count;
    internal static int RegisteredViewportCount => Viewports.Count;
    internal static bool SchedulerRunning => Timer?.IsEnabled == true;

    public SeriesCardBackdrop()
    {
        IsHitTestVisible = false; Focusable = false;
        Loaded += LoadedBackdrop; Unloaded += UnloadedBackdrop;
        IsVisibleChanged += VisibilityChanged; IsEnabledChanged += VisibilityChanged;
    }
    private bool Animated => key is "lava" or "icon" or "legendary" or "frozen" or "slurp" or "marvel" or "dc" or "starwars" or "gaminglegends" or "dark" or "shadow" or "crew" or "golden";
    private static SolidColorBrush Solid(Color colour, byte alpha) { colour.A = alpha; var brush = new SolidColorBrush(colour); brush.Freeze(); return brush; }
    private static void AssetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var card = (SeriesCardBackdrop)d;
        card.key = card.Asset == null ? null : CosmeticClassification.Key(card.Asset);
        var accent = ((SolidColorBrush)Palette.Convert(card.Asset!, typeof(Brush), null!, System.Globalization.CultureInfo.InvariantCulture)).Color;
        card.ink = Solid(accent, 118); card.faint = Solid(accent, 43);
        var radial = new RadialGradientBrush(Solid(accent, 105).Color, Colors.Transparent); radial.Freeze(); card.glow = radial;
        var beam = new LinearGradientBrush(); beam.StartPoint = new Point(0, .5); beam.EndPoint = new Point(1, .5);
        beam.GradientStops.Add(new GradientStop(Colors.Transparent, 0)); beam.GradientStops.Add(new GradientStop(Solid(accent, 110).Color, .5)); beam.GradientStops.Add(new GradientStop(Colors.Transparent, 1)); beam.Freeze(); card.sweep = beam;
        card.line = new Pen(Solid(accent, 118), 1); card.line.Freeze();
        card.faintLine = new Pen(Solid(accent, 35), 1); card.faintLine.Freeze();
        // Stable per-asset phase; no random values or brushes are allocated by the frame scheduler.
        uint hash = 2166136261; foreach (char c in card.Asset?.Id ?? "") hash = unchecked((hash ^ c) * 16777619);
        card.phase = (hash % 1000) / 71d;
        card.UpdateRegistration();
    }
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == UiMotion.ReduceMotionProperty) { InvalidateVisual(); RefreshSchedule(); }
    }
    private void LoadedBackdrop(object sender, RoutedEventArgs e) => UpdateRegistration();
    private void UnloadedBackdrop(object sender, RoutedEventArgs e) => Unregister();
    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => RefreshSchedule();
    private void UpdateRegistration()
    {
        if (!IsLoaded || !Animated) { Unregister(); return; }
        if (!registered)
        {
            registered = true; Cards.Add(new(this)); host = Window.GetWindow(this);
            DependencyObject? ancestor = VisualTreeHelper.GetParent(this);
            while (ancestor != null && ancestor is not ScrollViewer) ancestor = VisualTreeHelper.GetParent(ancestor);
            viewport = ancestor as ScrollViewer;
            if (viewport != null)
            {
                if (!Viewports.TryGetValue(viewport, out int viewportCount)) { viewport.ScrollChanged += ViewportScrolled; viewport.SizeChanged += ViewportResized; }
                Viewports[viewport] = viewportCount + 1;
            }
            if (host != null)
            {
                if (!Hosts.TryGetValue(host, out int count)) { host.StateChanged += HostChanged; host.IsVisibleChanged += HostVisibilityChanged; }
                Hosts[host] = count + 1;
            }
            if (!listening) { SystemParameters.StaticPropertyChanged += SystemMotionChanged; listening = true; }
        }
        RefreshSchedule();
    }
    private void Unregister()
    {
        if (!registered) return;
        registered = false;
        Cards.RemoveAll(w => !w.TryGetTarget(out var card) || ReferenceEquals(card, this));
        if (host != null && Hosts.TryGetValue(host, out int count))
        {
            if (count <= 1) { host.StateChanged -= HostChanged; host.IsVisibleChanged -= HostVisibilityChanged; Hosts.Remove(host); }
            else Hosts[host] = count - 1;
        }
        if (viewport != null && Viewports.TryGetValue(viewport, out int viewportCount))
        {
            if (viewportCount <= 1) { viewport.ScrollChanged -= ViewportScrolled; viewport.SizeChanged -= ViewportResized; Viewports.Remove(viewport); }
            else Viewports[viewport] = viewportCount - 1;
        }
        host = null; viewport = null; RefreshSchedule();
    }
    private static void Prune() => Cards.RemoveAll(w => !w.TryGetTarget(out var card) || !card.registered);
    private static void ViewportScrolled(object sender, ScrollChangedEventArgs e) => QueueViewportRefresh();
    private static void ViewportResized(object sender, SizeChangedEventArgs e) => QueueViewportRefresh();
    private static void QueueViewportRefresh()
    {
        if (viewportRefreshQueued) return;
        viewportRefreshQueued = true;
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { viewportRefreshQueued = false; RefreshSchedule(); }));
    }
    private static void HostChanged(object? sender, EventArgs e) => RefreshSchedule();
    private static void HostVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => RefreshSchedule();
    private static void SystemMotionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SystemParameters.ClientAreaAnimation)) return;
        foreach (var weak in Cards.ToArray()) if (weak.TryGetTarget(out var card)) card.InvalidateVisual();
        RefreshSchedule();
    }
    private static void RefreshSchedule()
    {
        Prune(); bool animate = Cards.Any(w => w.TryGetTarget(out var card) && card.CanAnimate());
        if (animate)
        {
            Timer ??= CreateTimer();
            if (!Timer.IsEnabled) { lastTick = Clock.Elapsed.TotalSeconds; Timer.Start(); }
        }
        else Timer?.Stop();
        if (Cards.Count == 0 && listening) { SystemParameters.StaticPropertyChanged -= SystemMotionChanged; listening = false; }
    }
    private static DispatcherTimer CreateTimer()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1d / 24) };
        timer.Tick += Tick; return timer;
    }
    private static void Tick(object? sender, EventArgs e)
    {
        double now = Clock.Elapsed.TotalSeconds, delta = Math.Clamp(now - lastTick, 0, .12); lastTick = now; LastAnimatedCount = 0;
        foreach (var weak in Cards.ToArray()) if (weak.TryGetTarget(out var card) && card.CanAnimate())
        {
            card.phase += delta; card.AnimationFrameCount++; card.InvalidateVisual(); LastAnimatedCount++;
        }
        if (LastAnimatedCount == 0) RefreshSchedule();
    }
    private bool CanAnimate()
    {
        if (!IsLoaded || !IsVisible || !IsEnabled || !Animated || UiMotion.GetReduceMotion(this) || !SystemParameters.ClientAreaAnimation || ActualWidth <= 0 || ActualHeight <= 0) return false;
        if (host?.WindowState == WindowState.Minimized || host?.IsVisible == false) return false;
        // Virtualization keeps one overscan row alive. Do not animate that clipped row.
        DependencyObject? parent = VisualTreeHelper.GetParent(this);
        while (parent != null)
        {
            if (parent is ListBox list)
            {
                var bounds = TransformToAncestor(list).TransformBounds(new Rect(RenderSize));
                return bounds.IntersectsWith(new Rect(0, 0, list.ActualWidth, list.ActualHeight));
            }
            parent = VisualTreeHelper.GetParent(parent);
        }
        return true;
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (finalSize != geometrySize)
        {
            geometrySize = finalSize; clip = new RectangleGeometry(new Rect(finalSize), 6, 6); clip.Freeze();
            diagonal = new RotateTransform(-24, finalSize.Width * .5, finalSize.Height * .5); diagonal.Freeze();
            QueueViewportRefresh();
        }
        return base.ArrangeOverride(finalSize);
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc); if (!Animated || clip == null || line == null) return;
        double w = ActualWidth, h = ActualHeight, t = phase;
        dc.PushClip(clip);
        switch (key)
        {
            case "lava":
                dc.DrawEllipse(glow, null, new Point(w * (.5 + .18 * Math.Sin(t * .27)), h), w * .85, h * .8);
                Wave(dc, w, h, t, .81, .13, 3.4); Wave(dc, w, h, t + 2, .95, .12, 2.1); Particles(dc, w, h, t, 15, false); break;
            case "icon": case "dc":
                dc.PushTransform(diagonal!);
                for (int i = 0; i < 2; i++) { double x = Wrap(t * .11 + i * .5) * w * 2 - w * .5; dc.DrawRectangle(sweep, null, new Rect(x - w * .18, -h, w * .36, h * 3)); }
                dc.Pop();
                dc.DrawEllipse(null, faintLine, new Point(w * .7, h * .45), w * (.16 + .03 * Math.Sin(t)), w * (.16 + .03 * Math.Sin(t))); break;
            case "legendary": case "golden":
                dc.DrawEllipse(glow, null, new Point(w * .5, h * .88), w * .85, h * .8); Particles(dc, w, h, t * .65, 16, false); break;
            case "frozen":
                dc.DrawEllipse(glow, null, new Point(w * .2, h * .1), w * .8, h * .75); Particles(dc, w, h, -t * .5, 11, true); break;
            case "slurp":
                Wave(dc, w, h, t * .5, .92, .035, 4); Bubbles(dc, w, h, t, 10); break;
            case "gaminglegends":
                for (int i = 0; i < 12; i++) { double y = (1 - Wrap(t * .04 + i * .173)) * h; double x = ((i * 47) % 97) / 97d * w; dc.DrawRectangle(i % 2 == 0 ? ink : faint, null, new Rect(x, y, 3, 3)); } break;
            case "starwars": Particles(dc, w, h, t * .12, 16, true); break;
            case "dark": case "shadow":
                for (int i = 0; i < 3; i++) dc.DrawEllipse(glow, null, new Point(w * (.2 + i * .3 + .1 * Math.Sin(t * .2 + i)), h * (.55 + .2 * Math.Cos(t * .18 + i))), w * .6, h * .7); break;
            case "marvel":
                for (int i = 0; i < 3; i++) { double x = Wrap(t * .04 + i * .33) * w * 1.8 - w * .4; dc.DrawEllipse(glow, null, new Point(x, h * .5), w * .3, h); } break;
            case "crew": Bubbles(dc, w, h, t * .4, 7); break;
        }
        dc.Pop();
    }
    private static double Wrap(double value) => value - Math.Floor(value);
    private void Particles(DrawingContext dc, double w, double h, double t, int count, bool flakes)
    {
        for (int i = 0; i < count; i++)
        {
            double cycle = Wrap(t * (.06 + i % 3 * .013) + i * .137), x = w * Wrap(i * .381 + .035 * Math.Sin(t * .4 + i)), y = (1 - cycle) * h;
            dc.PushOpacity(Math.Sin(cycle * Math.PI) * .75);
            if (flakes) { double r = 1.4 + i % 3; dc.DrawLine(line!, new Point(x-r,y),new Point(x+r,y)); dc.DrawLine(line!,new Point(x,y-r),new Point(x,y+r)); }
            else dc.DrawEllipse(ink, null, new Point(x, y), 1 + i % 2, 1.7 + i % 3);
            dc.Pop();
        }
    }
    private void Bubbles(DrawingContext dc, double w, double h, double t, int count)
    {
        dc.DrawEllipse(glow, null, new Point(w * .5, h), w, h * .75);
        for (int i = 0; i < count; i++)
        {
            double cycle = Wrap(t * (.035 + i % 3 * .009) + i * .173), x = w * Wrap(i * .373 + .035 * Math.Sin(t + i)), y = (1 - cycle) * h, r = 3 + i % 5;
            dc.PushOpacity(Math.Sin(cycle * Math.PI) * .7); dc.DrawEllipse(faint, line, new Point(x, y), r, r); dc.Pop();
        }
    }
    private void Wave(DrawingContext dc, double w, double h, double t, double baseline, double amplitude, double speed)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(new Point(-2, h + 2), true, true); path.LineTo(new Point(-2, h * baseline), true, false);
            for (int i = 0; i <= 32; i++) { double x = w * i / 32; path.LineTo(new Point(x, h * (baseline + amplitude * Math.Sin(i * .175 + t / speed))), true, false); }
            path.LineTo(new Point(w + 2, h + 2), true, false);
        }
        shape.Freeze(); dc.DrawGeometry(faint, null, shape);
    }
}
