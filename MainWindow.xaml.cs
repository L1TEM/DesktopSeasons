
using System;
using System.IO;
using System.ComponentModel;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Navigation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DesktopSeasons;

public partial class MainWindow : Window
{
    private SnowWindow? snowWindow;
    private RainWindow? rainWindow;
    private LeavesWindow? leavesWindow;
    private SakuraWindow? sakuraWindow;
    private PixelCatWindow? catWindow;
    private PetWindow? dogWindow;
    private PetWindow? ratWindow;
    private PetWindow? pigeonWindow;
    private int selectedSnowStyle = 0;
    private int selectedRainStyle = 0;
    private int selectedLeavesStyle = 0;
    private int selectedSakuraStyle = 0;
    private Forms.NotifyIcon? trayIcon;
    private Forms.ToolStripMenuItem? trayToggleItem;
    private Forms.ToolStripMenuItem? trayAutoStartItem;

    private AppSettings settings = new();
    private readonly System.Windows.Threading.DispatcherTimer sliderSaveTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(350)
    };

    private readonly System.Windows.Threading.DispatcherTimer fullscreenTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(400)
    };
    private readonly SystemPawCursor systemCursor = new();
    private bool fullscreenPaused;

    private bool loadingSettings;
    private bool allowExit;
    private bool updatingToggleStates;

    private const string RunRegistryPath =
        @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const string AppRegistryName = "DesktopSeasons";

    public MainWindow()
    {
        loadingSettings = true;
        InitializeComponent();
        sliderSaveTimer.Tick += (_, _) => SaveSettings();
        fullscreenTimer.Tick += (_, _) => RefreshFullscreenPause();

        settings = SettingsManager.Load();

        IntensitySlider.Value = settings.Intensity;
        SpeedSlider.Value = settings.Speed;

        LowResourceCheckBox.IsChecked = settings.LowResourceMode;
        PauseInFullscreenCheckBox.IsChecked = settings.PauseInFullscreen;
        CursorChoice.SelectedIndex = settings.PawCursor ? 1 : 0;
        ApplyCursorPreference();

        selectedSnowStyle = settings.SnowStyle;
        selectedRainStyle = settings.RainStyle;
        selectedLeavesStyle = settings.LeavesStyle;
        selectedSakuraStyle = settings.SakuraStyle;
        AutoStartCheckBox.IsChecked = IsAutoStartEnabled();

        loadingSettings = false;

        LowResourceCheckBox.Checked += PerformanceSetting_Changed;
        LowResourceCheckBox.Unchecked += PerformanceSetting_Changed;
        PauseInFullscreenCheckBox.Checked += PerformanceSetting_Changed;
        PauseInFullscreenCheckBox.Unchecked += PerformanceSetting_Changed;
        UpdateStyleChoiceVisuals();

        InitializeTray();

        Loaded += RestoreEffectsOnStartup;
        UpdateInterface();
    }

    private async void RestoreEffectsOnStartup(object sender, RoutedEventArgs e)
    {
        Loaded -= RestoreEffectsOnStartup;
        if (settings.WeatherEnabled || settings.SnowEnabled)
        {
            StartWeather(settings.ActiveWeather);
            await Task.Delay(400);
            if (allowExit) return;
        }
        if (settings.CatEnabled) StartCat();
        if (settings.DogEnabled) StartDog();
        if (settings.RatEnabled) StartRat();
        if (settings.PigeonEnabled) StartPigeon();
    }

    private void ProjectLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            System.Windows.MessageBox.Show("Не удалось открыть ссылку.", "Wseasons", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        e.Handled = true;
    }

    private void GarlandCanvas_Loaded(object sender, RoutedEventArgs e)
    {
        if (GarlandCanvas.Children.Count == 0)
        {
            var wire = new System.Windows.Shapes.Path
            {
                Stroke = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(181, 151, 99)),
                StrokeThickness = 1.25,
                Opacity = 0.68
            };
            GarlandCanvas.Children.Add(wire);

            System.Windows.Media.Color[] colors =
            {
                System.Windows.Media.Color.FromRgb(255, 91, 104),
                System.Windows.Media.Color.FromRgb(255, 174, 66),
                System.Windows.Media.Color.FromRgb(255, 226, 92),
                System.Windows.Media.Color.FromRgb(99, 224, 142),
                System.Windows.Media.Color.FromRgb(71, 205, 231),
                System.Windows.Media.Color.FromRgb(99, 147, 255),
                System.Windows.Media.Color.FromRgb(180, 122, 255)
            };

            var halos = Array.ConvertAll(colors, color =>
            {
                var brush = new System.Windows.Media.RadialGradientBrush();
                brush.GradientStops.Add(new System.Windows.Media.GradientStop(
                    System.Windows.Media.Color.FromArgb(110, color.R, color.G, color.B), 0));
                brush.GradientStops.Add(new System.Windows.Media.GradientStop(
                    System.Windows.Media.Color.FromArgb(0, color.R, color.G, color.B), 1));
                brush.Freeze();
                return brush;
            });

            for (int i = 0; i < 35; i++)
            {
                var color = colors[i % colors.Length];
                var bulb = new System.Windows.Controls.Canvas
                {
                    Width = 7,
                    Height = 9,
                    RenderTransform = new System.Windows.Media.RotateTransform(180, 3.5, 4.5),
                    IsHitTestVisible = false
                };
                var glass = new System.Windows.Shapes.Path
                {
                    Width = 7,
                    Height = 7.5,
                    Data = System.Windows.Media.Geometry.Parse(
                        "M3.5,0 C1.55,0 0,1.45 0,3.35 C0,4.9 1.15,5.75 2.15,6.55 L2.4,7.35 L4.6,7.35 L4.85,6.55 C5.85,5.75 7,4.9 7,3.35 C7,1.45 5.45,0 3.5,0 Z"),
                    Fill = new System.Windows.Media.SolidColorBrush(color),
                    Stroke = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromArgb(190, 255, 255, 255)),
                    StrokeThickness = 0.45
                };
                var socket = new System.Windows.Shapes.Rectangle
                {
                    Width = 3.2,
                    Height = 1.35,
                    RadiusX = 0.35,
                    RadiusY = 0.35,
                    Fill = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(190, 201, 218)),
                    Stroke = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(92, 105, 127)),
                    StrokeThickness = 0.35
                };
                System.Windows.Controls.Canvas.SetLeft(socket, 1.9);
                System.Windows.Controls.Canvas.SetTop(socket, 7.15);
                var halo = new System.Windows.Shapes.Ellipse
                {
                    Width = 19,
                    Height = 19,
                    Fill = halos[i % halos.Length]
                };
                System.Windows.Controls.Canvas.SetLeft(halo, -6);
                System.Windows.Controls.Canvas.SetTop(halo, -6);
                bulb.Children.Add(halo);
                bulb.Children.Add(glass);
                bulb.Children.Add(socket);
                GarlandCanvas.Children.Add(bulb);
            }
        }
        PositionGarland();
    }

    private void GarlandCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => PositionGarland();

    private void PositionGarland()
    {
        if (GarlandCanvas is null || GarlandCanvas.Children.Count < 36 || GarlandCanvas.ActualWidth <= 0)
            return;

        double width = GarlandCanvas.ActualWidth;
        var geometry = new System.Windows.Media.StreamGeometry();
        using (var context = geometry.Open())
        {
            static double WaveY(double t) => 2 + 14 * (1 - Math.Cos(2 * Math.PI * 5 * t)) / 2;
            context.BeginFigure(new System.Windows.Point(0, WaveY(0)), false, false);
            for (int sample = 1; sample <= 200; sample++)
            {
                double t = sample / 200.0;
                context.LineTo(new System.Windows.Point(width * t, WaveY(t)), true, false);
            }
        }
        geometry.Freeze();
        ((System.Windows.Shapes.Path)GarlandCanvas.Children[0]).Data = geometry;

        for (int i = 0; i < 35; i++)
        {
            int wave = i / 7;
            int bulbInWave = i % 7;
            double t = (wave + (bulbInWave + 1) / 8.0) / 5.0;
            double x = width * t;
            double y = 2 + 14 * (1 - Math.Cos(2 * Math.PI * 5 * t)) / 2;
            System.Windows.Controls.Canvas.SetLeft(GarlandCanvas.Children[i + 1], x - 3.5);
            System.Windows.Controls.Canvas.SetTop(GarlandCanvas.Children[i + 1], y);
        }
    }

    // ПЕРЕТАСКИВАНИЕ ОКНА

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch
            {
            }
        }
    }

    // КНОПКИ ОКНА

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        ShowInTaskbar = true;
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        ShowInTaskbar = false;
    }

    // НАВИГАЦИЯ

    private void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button &&
            button.Tag != null &&
            int.TryParse(button.Tag.ToString(), out int index))
        {
            if (index == MainTabs.SelectedIndex) return;
            UpdateNavigationSelection(index);
            MainTabs.SelectedIndex = index;
            AnimateSelectedPage();
        }
    }

    private void UpdateNavigationSelection(int selectedIndex)
    {
        int navigationIndex = selectedIndex switch
        {
            5 or 6 => MainTabs.SelectedIndex == 4 ? 4 : 1,
            _ => selectedIndex
        };

        foreach (System.Windows.Controls.Button button in NavigationItems.Children)
        {
            if (!int.TryParse(button.Tag?.ToString(), out int index)) continue;
            bool selected = index == navigationIndex;
            button.Background = selected
                ? (System.Windows.Media.Brush)FindResource("NavSelectedBrush")
                : System.Windows.Media.Brushes.Transparent;
            button.BorderBrush = selected
                ? (System.Windows.Media.Brush)FindResource("NavSelectedOutline")
                : System.Windows.Media.Brushes.Transparent;
            button.Foreground = selected
                ? System.Windows.Media.Brushes.White
                : (System.Windows.Media.Brush)FindResource("SecondaryBrush");
        }
    }
    private static readonly DoubleAnimation PageFade = CreateTransition(.54, 1, 150);
    private static readonly DoubleAnimation PageSlide = CreateTransition(5, 0, 190);

    private static DoubleAnimation CreateTransition(double from, double to, int milliseconds)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        animation.Freeze();
        return animation;
    }

    private void AnimateSelectedPage()
    {
        if (MainTabs.SelectedContent is not UIElement page)
            return;

        page.BeginAnimation(UIElement.OpacityProperty, PageFade);
        if (settings.LowResourceMode) return;

        if (page.RenderTransform is not System.Windows.Media.TranslateTransform slide || slide.IsFrozen)
        {
            slide = new System.Windows.Media.TranslateTransform();
            page.RenderTransform = slide;
        }
        slide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, PageSlide);
    }

    // ЭФФЕКТЫ

    private bool IsEffectActive => snowWindow != null || rainWindow != null || leavesWindow != null || sakuraWindow != null || catWindow != null || dogWindow != null || ratWindow != null || pigeonWindow != null;

    private Window? fadingWeather;
    private Window? CurrentWeather => (Window?)snowWindow ?? (Window?)rainWindow ?? (Window?)leavesWindow ?? sakuraWindow;

    private void StartWeather(string kind)
    {
        if (CurrentWeather != null && settings.ActiveWeather == kind) return;
        CloseWeather();
        int intensity = (int)IntensitySlider.Value;
        double speed = SpeedSlider.Value;
        Window window = kind switch
        {
            "Rain" => rainWindow = new RainWindow { Intensity = intensity, SpeedMultiplier = speed, RainStyle = selectedRainStyle },
            "Leaves" => leavesWindow = new LeavesWindow { Intensity = intensity, SpeedMultiplier = speed, LeavesStyle = selectedLeavesStyle },
            "Sakura" => sakuraWindow = new SakuraWindow { Intensity = intensity, SpeedMultiplier = speed, SakuraStyle = selectedSakuraStyle },
            _ => snowWindow = new SnowWindow { Intensity = intensity, SpeedMultiplier = speed, SnowStyle = selectedSnowStyle }
        };
        ApplyPerformanceSettings();
        window.Show();
        if (!settings.LowResourceMode)
            window.BeginAnimation(OpacityProperty, CreateTransition(0, 1, 260));

        settings.ActiveWeather = kind;
        settings.SnowEnabled = kind == "Snow";
        settings.WeatherEnabled = true;
        SaveSettings();
        UpdateInterface();
    }

    private Window? DetachWeather()
    {
        var window = CurrentWeather;
        snowWindow = null;
        rainWindow = null;
        leavesWindow = null;
        sakuraWindow = null;
        return window;
    }

    private void CloseWeather()
    {
        DetachWeather()?.Close();
        var outgoing = fadingWeather;
        fadingWeather = null;
        outgoing?.Close();
    }

    private void StopWeather()
    {
        var window = DetachWeather();
        if (window == null) return;
        settings.SnowEnabled = false;
        settings.WeatherEnabled = false;
        if (settings.LowResourceMode || fullscreenPaused)
            window.Close();
        else
        {
            fadingWeather = window;
            var fade = new DoubleAnimation(window.Opacity, 0, TimeSpan.FromMilliseconds(200));
            fade.Completed += (_, _) =>
            {
                if (fadingWeather != window) return;
                fadingWeather = null;
                window.Close();
            };
            window.BeginAnimation(OpacityProperty, fade);
        }
        SaveSettings();
        UpdateInterface();
    }

    private void WeatherToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || sender is not System.Windows.Controls.Primitives.ToggleButton button ||
            button.Tag is not string kind) return;
        if (button.IsChecked == true) StartWeather(kind);
        else if (settings.ActiveWeather == kind) StopWeather();
    }

    private void CloseCatImmediately() { if (catWindow == null) return; catWindow.Close(); catWindow = null; }
    private void StopCat() { CloseCatImmediately(); settings.CatEnabled = false; SaveSettings(); UpdateInterface(); }
    private void StartCat()
    {
        if (catWindow != null) return;
        catWindow = new PixelCatWindow();
        catWindow.LowResourceMode = settings.LowResourceMode;
        catWindow.Show();
        settings.CatEnabled = true;
        SaveSettings();
        UpdateInterface();
    }
    private void CatToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates) return;
        if (catWindow == null) StartCat();
    }
    private void CatToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates) return;
        if (catWindow != null) StopCat();
    }

    private void StartDog() { if (dogWindow != null) return; dogWindow = new PetWindow(PetKind.Dog) { LowResourceMode = settings.LowResourceMode }; dogWindow.Show(); settings.DogEnabled = true; SaveSettings(); UpdateInterface(); }
    private void StopDog() { dogWindow?.Close(); dogWindow = null; settings.DogEnabled = false; SaveSettings(); UpdateInterface(); }
    private void StartRat() { if (ratWindow != null) return; ratWindow = new PetWindow(PetKind.Rat) { LowResourceMode = settings.LowResourceMode }; ratWindow.Show(); settings.RatEnabled = true; SaveSettings(); UpdateInterface(); }
    private void StopRat() { ratWindow?.Close(); ratWindow = null; settings.RatEnabled = false; SaveSettings(); UpdateInterface(); }
    private void StartPigeon() { if (pigeonWindow != null) return; pigeonWindow = new PetWindow(PetKind.Pigeon); pigeonWindow.Show(); settings.PigeonEnabled = true; SaveSettings(); UpdateInterface(); }
    private void StopPigeon() { pigeonWindow?.Close(); pigeonWindow = null; settings.PigeonEnabled = false; SaveSettings(); UpdateInterface(); }
    private void DogToggle_Checked(object sender, RoutedEventArgs e) { if (!updatingToggleStates && dogWindow == null) StartDog(); }
    private void DogToggle_Unchecked(object sender, RoutedEventArgs e) { if (!updatingToggleStates && dogWindow != null) StopDog(); }
    private void RatToggle_Checked(object sender, RoutedEventArgs e) { if (!updatingToggleStates && ratWindow == null) StartRat(); }
    private void RatToggle_Unchecked(object sender, RoutedEventArgs e) { if (!updatingToggleStates && ratWindow != null) StopRat(); }
    private void PigeonToggle_Checked(object sender, RoutedEventArgs e) { if (!updatingToggleStates && pigeonWindow == null) StartPigeon(); }
    private void PigeonToggle_Unchecked(object sender, RoutedEventArgs e) { if (!updatingToggleStates && pigeonWindow != null) StopPigeon(); }

    private void ToggleEffects()
    {
        if (!IsEffectActive)
        {
            StartWeather(settings.ActiveWeather);
            return;
        }

        StopWeather();
        if (catWindow != null) StopCat();
        if (dogWindow != null) StopDog();
        if (ratWindow != null) StopRat();
        if (pigeonWindow != null) StopPigeon();
    }

    private void EnableSnow_Click(object sender, RoutedEventArgs e) => ToggleEffects();
    private void SnowStyle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && int.TryParse(button.Tag?.ToString(), out int style))
        {
            if (style == selectedSnowStyle) return;
            selectedSnowStyle = Math.Clamp(style, 0, 2);
            settings.SnowStyle = selectedSnowStyle;
            SaveSettings();
            if (snowWindow != null)
                snowWindow.SnowStyle = selectedSnowStyle;
            UpdateStyleChoiceVisuals();
        }
    }

    private void RainStyle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && int.TryParse(button.Tag?.ToString(), out int style))
        {
            if (style == selectedRainStyle) return;
            selectedRainStyle = Math.Clamp(style, 0, 2);
            settings.RainStyle = selectedRainStyle;
            SaveSettings();
            if (rainWindow != null)
                rainWindow.RainStyle = selectedRainStyle;
            UpdateStyleChoiceVisuals();
        }
    }

    private void LeavesStyle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && int.TryParse(button.Tag?.ToString(), out int style))
        {
            if (style == selectedLeavesStyle) return;
            selectedLeavesStyle = Math.Clamp(style, 0, 2);
            settings.LeavesStyle = selectedLeavesStyle;
            SaveSettings();
            if (leavesWindow != null) leavesWindow.LeavesStyle = selectedLeavesStyle;
            UpdateStyleChoiceVisuals();
        }
    }

    private void SakuraStyle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && int.TryParse(button.Tag?.ToString(), out int style))
        {
            if (style == selectedSakuraStyle) return;
            selectedSakuraStyle = Math.Clamp(style, 0, 2);
            settings.SakuraStyle = selectedSakuraStyle;
            SaveSettings();
            if (sakuraWindow != null) sakuraWindow.SakuraStyle = selectedSakuraStyle;
            UpdateStyleChoiceVisuals();
        }
    }

    private void UpdateStyleChoiceVisuals()
    {
        SetChoiceButtonVisual(SnowStyle0Button, selectedSnowStyle == 0);
        SetChoiceButtonVisual(SnowStyle1Button, selectedSnowStyle == 1);
        SetChoiceButtonVisual(SnowStyle2Button, selectedSnowStyle == 2);
        SetChoiceButtonVisual(RainStyle0Button, selectedRainStyle == 0);
        SetChoiceButtonVisual(RainStyle1Button, selectedRainStyle == 1);
        SetChoiceButtonVisual(RainStyle2Button, selectedRainStyle == 2);
        SetChoiceButtonVisual(LeavesStyle0Button, selectedLeavesStyle == 0);
        SetChoiceButtonVisual(LeavesStyle1Button, selectedLeavesStyle == 1);
        SetChoiceButtonVisual(LeavesStyle2Button, selectedLeavesStyle == 2);
        SetChoiceButtonVisual(SakuraStyle0Button, selectedSakuraStyle == 0);
        SetChoiceButtonVisual(SakuraStyle1Button, selectedSakuraStyle == 1);
        SetChoiceButtonVisual(SakuraStyle2Button, selectedSakuraStyle == 2);
    }

    private void SetChoiceButtonVisual(System.Windows.Controls.Button button, bool selected)
    {
        button.Background = (System.Windows.Media.Brush)FindResource(selected ? "NavSelectedBrush" : "CardBrush");
        button.Foreground = (System.Windows.Media.Brush)FindResource(selected ? "TextBrush" : "SecondaryBrush");
        button.BorderBrush = (System.Windows.Media.Brush)FindResource(selected ? "NavSelectedOutline" : "BorderBrush");
    }

    // ИНТЕНСИВНОСТЬ

    private void IntensitySlider_ValueChanged(
        object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        if (IntensityText == null || (!loadingSettings && settings.Intensity == (int)e.NewValue))
            return;

        IntensityText.Text =
            ((int)IntensitySlider.Value).ToString();

        if (snowWindow != null)
            snowWindow.Intensity = (int)IntensitySlider.Value;
        if (rainWindow != null)
            rainWindow.Intensity = (int)IntensitySlider.Value;
        if (leavesWindow != null)
            leavesWindow.Intensity = (int)IntensitySlider.Value;
        if (sakuraWindow != null)
            sakuraWindow.Intensity = (int)IntensitySlider.Value;

        if (!loadingSettings)
        {
            settings.Intensity = (int)IntensitySlider.Value;
            sliderSaveTimer.Stop();
            sliderSaveTimer.Start();
        }
    }

    // СКОРОСТЬ

    private void SpeedSlider_ValueChanged(
        object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        if (snowWindow != null)
            snowWindow.SpeedMultiplier = SpeedSlider.Value;
        if (rainWindow != null)
            rainWindow.SpeedMultiplier = SpeedSlider.Value;
        if (leavesWindow != null)
            leavesWindow.SpeedMultiplier = SpeedSlider.Value;
        if (sakuraWindow != null)
            sakuraWindow.SpeedMultiplier = SpeedSlider.Value;

        if (!loadingSettings)
        {
            settings.Speed = SpeedSlider.Value;
            sliderSaveTimer.Stop();
            sliderSaveTimer.Start();
        }
    }

    // ПРОИЗВОДИТЕЛЬНОСТЬ

    private void ApplyPerformanceSettings()
    {
        if (snowWindow != null)
        {
            snowWindow.TargetFps = settings.TargetFps;
            snowWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
        }

        if (rainWindow != null)
        {
            rainWindow.TargetFps = settings.TargetFps;
            rainWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
        }
        if (leavesWindow != null)
        {
            leavesWindow.TargetFps = settings.TargetFps;
            leavesWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
        }
        if (sakuraWindow != null)
        {
            sakuraWindow.TargetFps = settings.TargetFps;
            sakuraWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
        }
        if (catWindow != null)
        {
            catWindow.LowResourceMode = settings.LowResourceMode;
        }
        if (dogWindow != null) dogWindow.LowResourceMode = settings.LowResourceMode;
        if (ratWindow != null) ratWindow.LowResourceMode = settings.LowResourceMode;

    }

    private void PerformanceSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (loadingSettings)
            return;

        bool modeChanged = settings.LowResourceMode != (LowResourceCheckBox.IsChecked == true);
        settings.LowResourceMode = LowResourceCheckBox.IsChecked == true;
        settings.PauseInFullscreen = PauseInFullscreenCheckBox.IsChecked == true;
        if (modeChanged) ApplyPerformanceSettings();
        RefreshFullscreenPause();
        SaveSettings();
    }

    private void RefreshFullscreenPause(bool force = false)
    {
        bool enabled = !allowExit && settings.PauseInFullscreen && IsEffectActive;
        if (enabled && !fullscreenTimer.IsEnabled)
            fullscreenTimer.Start();
        else if (!enabled)
            fullscreenTimer.Stop();

        bool paused = enabled && FullscreenWindow.IsForegroundFullscreen();
        if (!force && fullscreenPaused == paused)
            return;

        fullscreenPaused = paused;
        if (snowWindow != null) SetOverlayPaused(snowWindow, snowWindow.SetPaused);
        if (rainWindow != null) SetOverlayPaused(rainWindow, rainWindow.SetPaused);
        if (leavesWindow != null) SetOverlayPaused(leavesWindow, leavesWindow.SetPaused);
        if (sakuraWindow != null) SetOverlayPaused(sakuraWindow, sakuraWindow.SetPaused);
        if (catWindow != null) SetOverlayPaused(catWindow, catWindow.SetPaused);
        if (dogWindow != null) SetOverlayPaused(dogWindow, dogWindow.SetPaused);
        if (ratWindow != null) SetOverlayPaused(ratWindow, ratWindow.SetPaused);
        if (pigeonWindow != null) SetOverlayPaused(pigeonWindow, pigeonWindow.SetPaused);
    }

    private void SetOverlayPaused(Window window, Action<bool> pause)
    {
        pause(fullscreenPaused);
        if (window.Content is UIElement content)
            content.Visibility = fullscreenPaused ? Visibility.Hidden : Visibility.Visible;
    }

    private void CursorChoice_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (loadingSettings)
            return;

        bool previous = settings.PawCursor;
        settings.PawCursor = CursorChoice.SelectedIndex == 1;
        if (!ApplyCursorPreference())
        {
            settings.PawCursor = previous;
            loadingSettings = true;
            CursorChoice.SelectedIndex = previous ? 1 : 0;
            loadingSettings = false;
            System.Windows.MessageBox.Show(this, "Не удалось изменить системный указатель.",
                "Wseasons", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SaveSettings();
    }

    private bool ApplyCursorPreference()
    {
        try
        {
            return settings.PawCursor ? systemCursor.TryEnable() : systemCursor.TryRestore();
        }
        catch (IOException ex)
        {
            Debug.WriteLine(ex);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            Debug.WriteLine(ex);
            return false;
        }
    }

    private void ResetAllSettings_Click(object sender, RoutedEventArgs e)
    {
        var result = System.Windows.MessageBox.Show(
            "Все параметры будут возвращены к значениям по умолчанию. Активные эффекты и автозапуск будут выключены. Продолжить?",
            "Сброс настроек",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (result != MessageBoxResult.Yes)
            return;

        CloseWeather();
        CloseCatImmediately();
        dogWindow?.Close(); dogWindow = null;
        ratWindow?.Close(); ratWindow = null;
        pigeonWindow?.Close(); pigeonWindow = null;

        settings = new AppSettings
        {
            SnowEnabled = false,
            WeatherEnabled = false,
            ActiveWeather = "Snow",
            AutoStart = false,
        };
        selectedSnowStyle = settings.SnowStyle;
        selectedRainStyle = settings.RainStyle;
        selectedLeavesStyle = settings.LeavesStyle;
        selectedSakuraStyle = settings.SakuraStyle;

        loadingSettings = true;
        IntensitySlider.Value = settings.Intensity;
        SpeedSlider.Value = settings.Speed;
        LowResourceCheckBox.IsChecked = settings.LowResourceMode;
        PauseInFullscreenCheckBox.IsChecked = settings.PauseInFullscreen;
        CursorChoice.SelectedIndex = settings.PawCursor ? 1 : 0;
        ApplyCursorPreference();
        AutoStartCheckBox.IsChecked = false;
        if (trayAutoStartItem != null)
            trayAutoStartItem.Checked = false;
        loadingSettings = false;

        SetAutoStart(false);
        UpdateStyleChoiceVisuals();
        UpdateInterface();
        SaveSettings();
    }

    // ИНТЕРФЕЙС

    private void UpdateInterface()
    {
        RefreshFullscreenPause(force: true);
        bool enabled = IsEffectActive;
        bool snowEnabled = snowWindow != null;
        bool rainEnabled = rainWindow != null;
        bool leavesEnabled = leavesWindow != null;
        bool sakuraEnabled = sakuraWindow != null;
        bool catEnabled = catWindow != null;
        bool petsEnabled = catEnabled || dogWindow != null || ratWindow != null || pigeonWindow != null;
        string effectName = petsEnabled ? "Питомцы" : rainEnabled ? "Дождь" : leavesEnabled ? "Осенние листья" : sakuraEnabled ? "Сакура" : snowEnabled ? "Снег" : "Эффект";

        updatingToggleStates = true;
        try
        {
            if (SnowToggleButton != null)
                SnowToggleButton.IsChecked = snowEnabled;
            if (RainToggleButton != null)
                RainToggleButton.IsChecked = rainEnabled;
            if (LeavesToggleButton != null)
                LeavesToggleButton.IsChecked = leavesEnabled;
            if (SakuraToggleButton != null)
                SakuraToggleButton.IsChecked = sakuraEnabled;
            if (CatToggleButton != null) CatToggleButton.IsChecked = catEnabled;
            if (DogToggleButton != null) DogToggleButton.IsChecked = dogWindow != null;
            if (RatToggleButton != null) RatToggleButton.IsChecked = ratWindow != null;
            if (PigeonToggleButton != null) PigeonToggleButton.IsChecked = pigeonWindow != null;
        }
        finally
        {
            updatingToggleStates = false;
        }

        if (StatusText != null)
            StatusText.Text = enabled ? $"{effectName} активен" : "Эффект выключен";

        if (StatusDot != null)
            StatusDot.Fill = enabled
                ? System.Windows.Media.Brushes.LimeGreen
                : System.Windows.Media.Brushes.Gray;

        if (SnowButton != null)
            SnowButton.Content = enabled ? "Выключить эффект" : "Включить эффект";

        if (trayToggleItem != null)
            trayToggleItem.Text = enabled ? "Выключить эффект" : "Включить эффект";
    }

    // СИСТЕМНЫЙ ТРЕЙ

    private void InitializeTray()
    {
        trayIcon = new Forms.NotifyIcon
        {
            Text = "Wseasons",
            Visible = true,
            Icon = LoadTrayIcon()
        };

        var menu = new Forms.ContextMenuStrip();

        var openItem = new Forms.ToolStripMenuItem(
            "Открыть Wseasons");

        openItem.Click += (_, _) => ShowMainWindow();

        trayToggleItem = new Forms.ToolStripMenuItem(
            "Выключить эффект");

        trayToggleItem.Click += (_, _) => ToggleEffects();

        trayAutoStartItem = new Forms.ToolStripMenuItem(
            "Запускать вместе с Windows")
        {
            Checked = IsAutoStartEnabled(),
            CheckOnClick = true
        };

        trayAutoStartItem.CheckedChanged += (_, _) =>
        {
            SetAutoStart(trayAutoStartItem.Checked);
        };

        var exitItem = new Forms.ToolStripMenuItem("Выход");

        exitItem.Click += (_, _) => ExitApplication();

        menu.Items.Add(openItem);
        menu.Items.Add(trayToggleItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(trayAutoStartItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        trayIcon.ContextMenuStrip = menu;

        trayIcon.DoubleClick += (_, _) => ShowMainWindow();

        UpdateInterface();
    }

    private Icon LoadTrayIcon()
    {
        try
        {
            var resource =
                System.Windows.Application.GetResourceStream(
                    new Uri(
                        "pack://application:,,,/Assets/DesktopSeasons.ico"));

            if (resource == null)
                return System.Drawing.SystemIcons.Application;

            using var stream = resource.Stream;
            using var memory = new MemoryStream();

            stream.CopyTo(memory);
            memory.Position = 0;

            return new Icon(memory);
        }
        catch
        {
            return System.Drawing.SystemIcons.Application;
        }
    }

    private void ShowMainWindow()
    {
        Show();

        ShowInTaskbar = true;
        WindowState = WindowState.Normal;

        Activate();
    }

    // АВТОЗАПУСК

    private bool IsAutoStartEnabled()
    {
        try
        {
            using RegistryKey? key =
                Registry.CurrentUser.OpenSubKey(RunRegistryPath);

            return key?.GetValue(AppRegistryName) != null;
        }
        catch
        {
            return false;
        }
    }

    private void SetAutoStart(bool enabled)
    {
        try
        {
            using RegistryKey key =
                Registry.CurrentUser.CreateSubKey(RunRegistryPath);

            if (enabled)
            {
                string? executable = Environment.ProcessPath;

                if (!string.IsNullOrEmpty(executable))
                {
                    key.SetValue(
                        AppRegistryName,
                        $"\"{executable}\"");
                }
            }
            else
            {
                key.DeleteValue(AppRegistryName, false);
            }

            settings.AutoStart = enabled;

            SaveSettings();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Не удалось изменить автозапуск:\n{ex.Message}",
                "Wseasons",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void AutoStartCheckBox_Checked(
        object sender,
        RoutedEventArgs e)
    {
        if (!loadingSettings)
            SetAutoStart(true);
    }

    private void AutoStartCheckBox_Unchecked(
        object sender,
        RoutedEventArgs e)
    {
        if (!loadingSettings)
            SetAutoStart(false);
    }

    // СОХРАНЕНИЕ

    private void SaveSettings()
    {
        sliderSaveTimer.Stop();
        if (!loadingSettings) SettingsManager.Save(settings);
    }

    // ВЫХОД

    private void ExitApplication()
    {
        allowExit = true;
        fullscreenTimer.Stop();
        if (sliderSaveTimer.IsEnabled) SaveSettings();

        CloseWeather();
        CloseCatImmediately();
        dogWindow?.Close(); dogWindow = null;
        ratWindow?.Close(); ratWindow = null;
        pigeonWindow?.Close(); pigeonWindow = null;

        if (trayIcon != null)
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayIcon = null;
        }

        System.Windows.Application.Current.Shutdown();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!allowExit)
        {
            e.Cancel = true;

            Hide();
            ShowInTaskbar = false;

            return;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        fullscreenTimer.Stop();
        systemCursor.Dispose();
        base.OnClosed(e);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        // Minimized window remains in the taskbar; do not hide it to tray.
        if (WindowState == WindowState.Minimized)
            ShowInTaskbar = true;
    }
}
