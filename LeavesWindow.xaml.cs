using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DesktopSeasons;

public partial class LeavesWindow : Window
{
    private const int MaxParticles = 260;
    private readonly Random random = new();
    private readonly List<LeafParticle> particles = new();
    private readonly DispatcherTimer timer = new();
    private int intensity = 80, targetFps = 30, leavesStyle;
    private double speedMultiplier = 1;
    private bool initialized, paused, lowResourceMode;
    private static readonly Color[] LeafColors = { Color.FromRgb(218,150,48), Color.FromRgb(238,100,43), Color.FromRgb(177,70,42), Color.FromRgb(202,177,62), Color.FromRgb(139,91,47) };

    public int Intensity { get => intensity; set { intensity = Math.Clamp(value, 0, MaxParticles); UpdateVisibility(); } }
    public double SpeedMultiplier { get => speedMultiplier; set => speedMultiplier = Math.Clamp(value, .3, 3.0); }
    public int TargetFps { get => targetFps; set { targetFps = value is 30 or 60 or 120 ? value : 30; UpdateTimer(); } }
    public bool LowResourceMode { get => lowResourceMode; set { lowResourceMode = value; UpdateVisibility(); UpdateTimer(); } }
    /// <summary>0: snow-like light dots, 1: normal leaves, 2: larger detailed leaves.</summary>
    public int LeavesStyle { get => leavesStyle; set { leavesStyle = Math.Clamp(value, 0, 2); RebuildVisuals(); } }
    public bool IsPaused => paused;

    public LeavesWindow()
    {
        InitializeComponent(); Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop; Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;
        Loaded += LoadedHandler; Closed += (_, _) => timer.Stop();
    }

    public void SetPaused(bool value) { paused = value; if (paused || ActiveCount == 0) timer.Stop(); else if (initialized) timer.Start(); }
    private int ActiveCount => lowResourceMode ? Math.Min(intensity, 90) : intensity;
    private int ActiveFps => lowResourceMode ? Math.Min(targetFps, 30) : targetFps;
    private void LoadedHandler(object sender, RoutedEventArgs e) { MakeClickThrough(); timer.Tick += Tick; UpdateTimer(); CreateParticles(); initialized = true; UpdateVisibility(); if (!paused && ActiveCount > 0) timer.Start(); }
    private void UpdateTimer() { timer.Interval = TimeSpan.FromMilliseconds(1000.0 / ActiveFps); if (initialized && !paused && ActiveCount > 0 && !timer.IsEnabled) timer.Start(); }

    private void CreateParticles()
    {
        for (int i = 0; i < MaxParticles; i++)
        {
            var p = new LeafParticle { Color = LeafColors[random.Next(LeafColors.Length)], X = random.NextDouble() * Math.Max(1, Width), Y = random.NextDouble() * Math.Max(1, Height), Fall = random.NextDouble() * 1.4 + .7, Drift = random.NextDouble() * 1.1 + .3, Phase = random.NextDouble() * Math.PI * 2, RotationSpeed = random.NextDouble() * 5 - 2.5, Size = random.NextDouble() * .8 + .65 };
            particles.Add(p);
        }
        RebuildVisuals();
    }

    private FrameworkElement CreateVisual(LeafParticle p)
    {
        FrameworkElement element;
        if (leavesStyle == 0)
        {
            double size = random.NextDouble() * 3.0 + 1.0;
            element = new Ellipse { Width = size, Height = size, Fill = new SolidColorBrush(p.Color), Opacity = random.NextDouble() * .55 + .25 };
            p.Size = 1;
        }
        else
        {
            double scale = leavesStyle == 1 ? p.Size : p.Size * 1.45;
            var leaf = new Polygon { Points = new PointCollection { new System.Windows.Point(0,0), new System.Windows.Point(9,4), new System.Windows.Point(18,0), new System.Windows.Point(14,11), new System.Windows.Point(9,16), new System.Windows.Point(4,11) }, Fill = new SolidColorBrush(p.Color), Stroke = new SolidColorBrush(Color.FromArgb(70,80,40,10)), StrokeThickness = .5, Opacity = leavesStyle == 1 ? random.NextDouble() * .35 + .6 : random.NextDouble() * .25 + .72 };
            leaf.RenderTransformOrigin = new System.Windows.Point(.5,.5);
            leaf.RenderTransform = new TransformGroup { Children = new TransformCollection { new ScaleTransform(scale, scale), p.Rotation } };
            element = leaf;
        }
        element.Visibility = Visibility.Collapsed;
        return element;
    }

    private void RebuildVisuals()
    {
        if (LeavesCanvas == null || particles.Count == 0) return;
        LeavesCanvas.Children.Clear();
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            p.Rotation = new RotateTransform();
            p.Shape = CreateVisual(p);
            p.Shape.Visibility = i < ActiveCount ? Visibility.Visible : Visibility.Collapsed;
            var transforms = new TransformGroup();
            transforms.Children.Add(p.Shape.RenderTransform);
            p.Position.X = p.X;
            p.Position.Y = p.Y;
            transforms.Children.Add(p.Position);
            p.Shape.RenderTransform = transforms;
            LeavesCanvas.Children.Add(p.Shape);
        }
    }

    private void UpdateVisibility() { if (particles.Count == 0) return; for (int i = 0; i < particles.Count; i++) particles[i].Shape.Visibility = i < ActiveCount ? Visibility.Visible : Visibility.Collapsed; if (ActiveCount == 0 || paused) timer.Stop(); else if (initialized && !timer.IsEnabled) timer.Start(); }

    private void Tick(object? sender, EventArgs e)
    {
        double w = Math.Max(1, ActualWidth), h = Math.Max(1, ActualHeight);
        double frameScale = 30.0 / ActiveFps;
        for (int i = 0; i < ActiveCount; i++)
        {
            var p = particles[i]; p.Phase += .025 * speedMultiplier * frameScale;
            double sway = leavesStyle == 0 ? 0 : Math.Sin(p.Phase) * (leavesStyle == 2 ? .65 : .35);
            p.Y += p.Fall * speedMultiplier * frameScale; p.X += (p.Drift + sway) * speedMultiplier * frameScale;
            if (leavesStyle != 0) p.Rotation.Angle += p.RotationSpeed * speedMultiplier * frameScale;
            if (p.Y > h + 30) { p.Y = -30; p.X = random.NextDouble() * w; }
            if (p.X < -30) p.X = w + 20; if (p.X > w + 30) p.X = -20;
            p.Position.X = p.X;
            p.Position.Y = p.Y;
        }
    }

    private void MakeClickThrough() { var hwnd = new WindowInteropHelper(this).Handle; SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW); }
    private const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80;
    [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)] private static extern int GetWindowLong(IntPtr h, int n);
    [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)] private static extern int SetWindowLong(IntPtr h, int n, int v);
    private sealed class LeafParticle { public FrameworkElement Shape = null!; public RotateTransform Rotation = new(); public readonly TranslateTransform Position = new(); public Color Color; public double X,Y,Fall,Drift,Phase,RotationSpeed,Size; }
}
