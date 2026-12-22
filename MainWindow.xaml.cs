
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
    private MacDock? macDock;
    private string selectedEffect = "Snow";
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
    private bool snowTransition;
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
        selectedEffect = settings.ActiveWeather;
        AutoStartCheckBox.IsChecked = IsAutoStartEnabled();
        // Mac Dock временно отключён из интерфейса.
        settings.MacDockEnabled = false;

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
            switch (settings.ActiveWeather)
            {
                case "Rain": StartRain(); break;
                case "Leaves": StartLeaves(); break;
                case "Sakura": StartSakura(); break;
                default: StartSnow(); break;
            }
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
            MainTabs.SelectedIndex = index;
            UpdateNavigationSelection(index);
            AnimateSelectedPage();

            // Убираем фокус с нажатой кнопки, чтобы визуальное состояние
            // не сохранялось после перехода на другую страницу.
            Keyboard.ClearFocus();
        }
    }

    private void UpdateNavigationSelection(int selectedIndex)
    {
        int navigationIndex = selectedIndex switch
        {
            5 => 1,
            6 => 4,
            _ => selectedIndex
        };

        foreach (var button in FindVisualChildren<System.Windows.Controls.Button>(this))
        {
            if (!ReferenceEquals(button.Style, FindResource("NavigationButton")) ||
                !int.TryParse(button.Tag?.ToString(), out int index))
                continue;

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
    private void AnimateSelectedPage()
    {
        if (MainTabs.SelectedContent is not UIElement page)
            return;

        page.BeginAnimation(UIElement.OpacityProperty, null);
        page.Opacity = 0;
        page.RenderTransform = new System.Windows.Media.TranslateTransform(0, 7);

        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var slideIn = new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        page.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        ((System.Windows.Media.TranslateTransform)page.RenderTransform).BeginAnimation(
            System.Windows.Media.TranslateTransform.YProperty, slideIn);
    }
    private static System.Collections.Generic.IEnumerable<T>
        FindVisualChildren<T>(DependencyObject parent)
        where T : DependencyObject
    {
        if (parent == null)
            yield break;

        int count =
            System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);

        for (int i = 0; i < count; i++)
        {
            DependencyObject child =
                System.Windows.Media.VisualTreeHelper.GetChild(parent, i);

            if (child is T result)
                yield return result;

            foreach (T descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }


    // MACOS DOCK
    private void MacDockToggle_Changed(object sender, RoutedEventArgs e)
    {
        // Функция временно отключена. Код Dock сохранён ниже для будущего включения.
        settings.MacDockEnabled = false;
        SaveSettings();
    }

    private void ShowMacDock()
    {
        if (macDock != null)
            return;

        try
        {
            var dock = new MacDock();
            dock.Closed += (_, _) =>
            {
                if (macDock == dock)
                    macDock = null;
            };

            dock.Show();
            macDock = dock;
        }
        catch (Exception ex)
        {
            macDock = null;
            settings.MacDockEnabled = false;

            SaveSettings();

            System.Windows.MessageBox.Show(
                $"Ошибка создания окна Mac Dock:\n\n{ex}",
                "DesktopSeasons",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void HideMacDock()
    {
        macDock?.Close();
        macDock = null;
    }

    // ЭФФЕКТЫ

    private bool IsEffectActive => snowWindow != null || rainWindow != null || leavesWindow != null || sakuraWindow != null || catWindow != null || dogWindow != null || ratWindow != null || pigeonWindow != null;

    private void StartSnow()
    {
        if (snowWindow != null || snowTransition)
            return;

        CloseRainImmediately();
        CloseLeavesImmediately();
        CloseSakuraImmediately();

        snowWindow = new SnowWindow();
        snowWindow.Intensity = (int)IntensitySlider.Value;
        snowWindow.SpeedMultiplier = SpeedSlider.Value;
        snowWindow.SnowStyle = selectedSnowStyle;
        ApplyPerformanceSettings();

        snowWindow.Opacity = 0;
        snowWindow.Show();
        snowTransition = true;

        var fadeIn = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(350),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        fadeIn.Completed += (_, _) => snowTransition = false;
        snowWindow.BeginAnimation(Window.OpacityProperty, fadeIn);

        selectedEffect = "Snow";
        settings.SnowEnabled = true;
        settings.WeatherEnabled = true;
        settings.ActiveWeather = "Snow";
        SaveSettings();
        UpdateInterface();
    }

    private void StartRain()
    {
        if (rainWindow != null || snowTransition)
            return;

        CloseSnowImmediately();
        CloseLeavesImmediately();
        CloseSakuraImmediately();

        rainWindow = new RainWindow();
        rainWindow.Intensity = (int)IntensitySlider.Value;
        rainWindow.SpeedMultiplier = SpeedSlider.Value;
        rainWindow.RainStyle = selectedRainStyle;
        ApplyPerformanceSettings();

        rainWindow.Opacity = 0;
        rainWindow.Show();
        snowTransition = true;

        var fadeIn = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(350),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        fadeIn.Completed += (_, _) => snowTransition = false;
        rainWindow.BeginAnimation(Window.OpacityProperty, fadeIn);

        selectedEffect = "Rain";
        settings.SnowEnabled = true;
        settings.WeatherEnabled = true;
        settings.ActiveWeather = "Rain";
        SaveSettings();
        UpdateInterface();
    }

    private void StartLeaves()
    {
        if (snowTransition) return;
        CloseSnowImmediately(); CloseRainImmediately(); CloseLeavesImmediately(); CloseSakuraImmediately();
        leavesWindow = new LeavesWindow { Intensity = (int)IntensitySlider.Value, SpeedMultiplier = SpeedSlider.Value, LeavesStyle = selectedLeavesStyle };
        ApplyPerformanceSettings();
        leavesWindow.Show();
        selectedEffect = "Leaves";
        settings.SnowEnabled = true;
        settings.WeatherEnabled = true;
        settings.ActiveWeather = "Leaves";
        SaveSettings();
        UpdateInterface();
    }

    private void StartSakura()
    {
        if (snowTransition) return;
        CloseSnowImmediately(); CloseRainImmediately(); CloseLeavesImmediately(); CloseSakuraImmediately();
        sakuraWindow = new SakuraWindow { Intensity = (int)IntensitySlider.Value, SpeedMultiplier = SpeedSlider.Value, SakuraStyle = selectedSakuraStyle };
        ApplyPerformanceSettings();
        sakuraWindow.Show();
        selectedEffect = "Sakura";
        settings.SnowEnabled = true;
        settings.WeatherEnabled = true;
        settings.ActiveWeather = "Sakura";
        SaveSettings();
        UpdateInterface();
    }

    private void CloseLeavesImmediately() { if (leavesWindow == null) return; leavesWindow.Close(); leavesWindow = null; }
    private void CloseSakuraImmediately() { if (sakuraWindow == null) return; sakuraWindow.Close(); sakuraWindow = null; }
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

    private void StopLeaves() { CloseLeavesImmediately(); settings.WeatherEnabled = false; settings.SnowEnabled = false; SaveSettings(); UpdateInterface(); }
    private void StopSakura() { CloseSakuraImmediately(); settings.WeatherEnabled = false; settings.SnowEnabled = false; SaveSettings(); UpdateInterface(); }

    private void LeavesToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition) return;
        if (leavesWindow == null) StartLeaves();
    }
    private void LeavesToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition) return;
        if (leavesWindow != null) StopLeaves();
    }
    private void SakuraToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition) return;
        if (sakuraWindow == null) StartSakura();
    }
    private void SakuraToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition) return;
        if (sakuraWindow != null) StopSakura();
    }

    private void CloseSnowImmediately()
    {
        if (snowWindow == null)
            return;

        snowWindow.Close();
        snowWindow = null;
    }

    private void CloseRainImmediately()
    {
        if (rainWindow == null)
            return;

        rainWindow.Close();
        rainWindow = null;
    }

    private void StopSnow()
    {
        if (snowWindow == null || snowTransition)
            return;

        var windowToClose = snowWindow;
        snowTransition = true;

        if (allowExit)
        {
            windowToClose.Close();
            snowWindow = null;
            snowTransition = false;
        }
        else
        {
            var fadeOut = new DoubleAnimation
            {
                From = windowToClose.Opacity,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };

            fadeOut.Completed += (_, _) =>
            {
                windowToClose.Close();
                if (snowWindow == windowToClose)
                    snowWindow = null;

                snowTransition = false;
                settings.SnowEnabled = false;
                settings.WeatherEnabled = false;
                SaveSettings();
                UpdateInterface();
            };

            windowToClose.BeginAnimation(Window.OpacityProperty, fadeOut);
        }

        if (allowExit)
        {
            settings.SnowEnabled = false;
            settings.WeatherEnabled = false;
            SaveSettings();
            UpdateInterface();
        }
    }

    private void StopRain()
    {
        if (rainWindow == null || snowTransition)
            return;

        var windowToClose = rainWindow;
        snowTransition = true;

        if (allowExit)
        {
            windowToClose.Close();
            rainWindow = null;
            snowTransition = false;
        }
        else
        {
            var fadeOut = new DoubleAnimation
            {
                From = windowToClose.Opacity,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };

            fadeOut.Completed += (_, _) =>
            {
                windowToClose.Close();
                if (rainWindow == windowToClose)
                    rainWindow = null;

                snowTransition = false;
                settings.SnowEnabled = false;
                settings.WeatherEnabled = false;
                SaveSettings();
                UpdateInterface();
            };

            windowToClose.BeginAnimation(Window.OpacityProperty, fadeOut);
        }

        if (allowExit)
        {
            settings.SnowEnabled = false;
            settings.WeatherEnabled = false;
            SaveSettings();
            UpdateInterface();
        }
    }

    private void ToggleSnow()
    {
        if (snowTransition)
            return;

        if (!IsEffectActive)
        {
            StartSelectedEffect();
            return;
        }

        if (snowWindow != null) StopSnow();
        else if (rainWindow != null) StopRain();
        else if (leavesWindow != null) StopLeaves();
        else if (sakuraWindow != null) StopSakura();

        if (catWindow != null) StopCat();
        if (dogWindow != null) StopDog();
        if (ratWindow != null) StopRat();
        if (pigeonWindow != null) StopPigeon();
    }

    private void StartSelectedEffect()
    {
        switch (selectedEffect)
        {
            case "Rain": StartRain(); break;
            case "Leaves": StartLeaves(); break;
            case "Sakura": StartSakura(); break;
            case "Cat": StartCat(); break;
            default: StartSnow(); break;
        }
    }

    private void SelectEffect(string effect)
    {
        if (snowTransition)
            return;

        selectedEffect = effect;
        settings.ActiveWeather = effect;

        if (IsEffectActive)
        {
            // Переключение без перезапуска приложения
            CloseSnowImmediately();
            CloseRainImmediately();
            CloseLeavesImmediately();
            CloseSakuraImmediately();
            settings.SnowEnabled = true;
            SaveSettings();
            StartSelectedEffect();
        }

        SaveSettings();
        UpdateInterface();
    }

    private void EnableSnow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && button.Tag?.ToString() is string tag &&
            (tag == "Snow" || tag == "Rain"))
        {
            SelectEffect(tag);
            return;
        }

        ToggleSnow();
    }

    // Тумблеры отдельных эффектов
    private void SnowToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition)
            return;

        if (snowWindow == null)
            StartSnow();
    }

    private void SnowToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition)
            return;

        if (snowWindow != null)
            StopSnow();
    }

    private void RainToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition)
            return;

        if (rainWindow == null)
            StartRain();
    }

    private void RainToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition)
            return;

        if (rainWindow != null)
            StopRain();
    }

    private void SnowStyle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && int.TryParse(button.Tag?.ToString(), out int style))
        {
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

    private static void SetChoiceButtonVisual(System.Windows.Controls.Button button, bool selected)
    {
        button.Background = new System.Windows.Media.SolidColorBrush(
            selected ? System.Windows.Media.Color.FromRgb(69, 65, 111) : System.Windows.Media.Color.FromRgb(37, 45, 60));
        button.Foreground = selected ? System.Windows.Media.Brushes.White :
            new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(160, 174, 197));
        button.BorderBrush = new System.Windows.Media.SolidColorBrush(
            selected ? System.Windows.Media.Color.FromRgb(121, 112, 190) : System.Windows.Media.Color.FromRgb(70, 83, 106));
    }

    // ИНТЕНСИВНОСТЬ

    private void IntensitySlider_ValueChanged(
        object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        if (IntensityText == null)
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

        settings.LowResourceMode = LowResourceCheckBox.IsChecked == true;
        settings.PauseInFullscreen = PauseInFullscreenCheckBox.IsChecked == true;
        ApplyPerformanceSettings();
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

        snowTransition = false;
        CloseSnowImmediately();
        CloseRainImmediately();
        CloseLeavesImmediately();
        CloseSakuraImmediately();
        CloseCatImmediately();
        dogWindow?.Close(); dogWindow = null;
        ratWindow?.Close(); ratWindow = null;
        pigeonWindow?.Close(); pigeonWindow = null;
        HideMacDock();

        settings = new AppSettings
        {
            SnowEnabled = false,
            WeatherEnabled = false,
            ActiveWeather = "Snow",
            AutoStart = false,
            MacDockEnabled = false
        };
        selectedEffect = settings.ActiveWeather;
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

        trayToggleItem.Click += (_, _) => ToggleSnow();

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
        SettingsManager.Save(settings);
    }

    // ВЫХОД

    private void ExitApplication()
    {
        allowExit = true;
        fullscreenTimer.Stop();
        if (sliderSaveTimer.IsEnabled) SaveSettings();

        StopSnow();
        StopRain();
        CloseSnowImmediately();
        CloseRainImmediately();
        CloseLeavesImmediately();
        CloseSakuraImmediately();
        CloseCatImmediately();
        dogWindow?.Close(); dogWindow = null;
        ratWindow?.Close(); ratWindow = null;
        pigeonWindow?.Close(); pigeonWindow = null;
        HideMacDock();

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
