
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
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DesktopSeasons;

public partial class MainWindow : Window
{
    private WeatherWindow? CurrentWeather { get; set; }
    private PixelCatWindow? catWindow;
    private PetWindow? dogWindow;
    private PetWindow? ratWindow;
    private PetWindow? pigeonWindow;
    public static string ReleaseLabel { get; } = FormatRelease(typeof(MainWindow).Assembly.GetName().Version!);
    private static string FormatRelease(Version version) => version.ToString(version.Build == 0 ? 2 : 3) + " Beta";
    public static string VersionCaption => "Версия " + ReleaseLabel;

    private (bool Weather, bool Cat, bool Dog, bool Rat, bool Pigeon)? previousEffects;

    private Forms.NotifyIcon? trayIcon;
    private Forms.ToolStripMenuItem? trayToggleItem;
    private Forms.ToolStripMenuItem? trayAutoStartItem;

    private AppSettings settings = new();
    private readonly System.Windows.Threading.DispatcherTimer saveTimer = new()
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
        saveTimer.Tick += (_, _) => SaveSettings();
        fullscreenTimer.Tick += (_, _) => RefreshFullscreenPause();

        settings = SettingsManager.Load();
        InitializeMenuFeedback();

        IntensitySlider.Value = settings.Intensity;
        SpeedSlider.Value = settings.Speed;

        InitGameBindings();
        ApplyAltTab(settings.BlockAltTab);
        InteractionToggle.IsChecked = settings.PetInteraction;
        UpdateInteractionHint();
        LowResourceCheckBox.IsChecked = settings.LowResourceMode;
        UpdateStyleChoiceVisuals();
        PauseInFullscreenCheckBox.IsChecked = settings.PauseInFullscreen;
        CursorChoice.SelectedIndex = settings.PawCursor ? 1 : 0;
        if (!ApplyCursorPreference())
        {
            settings.PawCursor = false;
            CursorChoice.SelectedIndex = 0;
        }

        settings.AutoStart = IsAutoStartEnabled();
        AutoStartCheckBox.IsChecked = settings.AutoStart;

        loadingSettings = false;

        LowResourceCheckBox.Checked += PerformanceSetting_Changed;
        LowResourceCheckBox.Unchecked += PerformanceSetting_Changed;
        PauseInFullscreenCheckBox.Checked += PerformanceSetting_Changed;
        PauseInFullscreenCheckBox.Unchecked += PerformanceSetting_Changed;

        InitializeTray();
        Loaded += RestoreEffectsOnStartup;
    }

    private void RestoreEffectsOnStartup(object sender, RoutedEventArgs e)
    {
        Loaded -= RestoreEffectsOnStartup;
        if (settings.WeatherEnabled || settings.SnowEnabled)
            StartWeather(settings.ActiveWeather);
        SyncPets();
        UpdateInterface();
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

    private readonly AltTabBlocker altTabBlocker = new();

    private void ApplyAltTab(bool enabled)
    {
        bool applied = altTabBlocker.SetEnabled(enabled);
        AltTabToggle.IsChecked = settings.BlockAltTab = altTabBlocker.Enabled;
        if (!applied) NotifyMenu("Не удалось заблокировать Alt+Tab");
        else if (!loadingSettings) NotifyMenu(enabled ? "Alt+Tab заблокирован" : "Alt+Tab разблокирован");
    }

    private void AltTabToggle_Click(object sender, RoutedEventArgs e)
    {
        ApplyAltTab(AltTabToggle.IsChecked == true);
        SaveSettings();
    }

    private void WinterScene_Click(object sender, MouseButtonEventArgs e) =>
        MountainStars.Play();

    private void InfoIcon_Click(object sender, MouseButtonEventArgs e) =>
        FestiveLayer.Play(HolidayEffect.Sparkles, InfoIcon);

    private void ReplayGreeting_Click(object sender, MouseButtonEventArgs e) => ShowGreeting();

    internal void ShowGreeting()
    {
        if (GreetingHost.Content != null) return;
        HideThought();
        FestiveLayer.Stop();
        var greeting = new HolidayGreeting();
        MenuPages.IsEnabled = false;
        GreetingHost.Content = greeting;
        GreetingHost.Visibility = Visibility.Visible;
        greeting.ContinueButton.Click += (_, _) => greeting.PlayFarewell(FestiveLayer, Dismiss);
        greeting.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            FestiveLayer.Stop();
            Dismiss();
        };
        greeting.ContinueButton.Focus();

        void Dismiss()
        {
            if (GreetingHost.Content != greeting) return;
            GreetingHost.Visibility = Visibility.Collapsed;
            GreetingHost.Content = null;
            MenuPages.IsEnabled = true;
            ((UIElement)NavigationItems.Children[0]).Focus();
        }
    }

    private void ShowBindingWarning(object sender, RoutedEventArgs e)
    {
        FestiveLayer.Stop();
        HideThought();
        MenuContent.IsEnabled = false;
        BindingWarning.Visibility = Visibility.Visible;
        AcceptBindingWarning.Focus();
    }

    private void DismissBindingWarning()
    {
        BindingWarning.Visibility = Visibility.Collapsed;
        MenuContent.IsEnabled = true;
        OpenBindingProfiles.Focus();
    }

    private void BindingWarning_Click(object sender, RoutedEventArgs e)
    {
        DismissBindingWarning();
        if (sender == AcceptBindingWarning) Navigate_Click(sender, e);
    }

    private void BindingWarning_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        DismissBindingWarning();
    }

    private int detailParent = 1;

    private void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button) return;
        int index;
        if (button.Tag is BindingProfile profile)
        {
            index = 8;
            ProfileTitle.Text = button.Content as string;
            ProfileIcon.Source = button.CommandParameter as System.Windows.Media.ImageSource;
            ShowGameProfile(profile);
        }
        else if (button.Tag is "Back") index = detailParent;
        else if (!int.TryParse(button.Tag?.ToString(), out index)) return;

        if (index == MainTabs.SelectedIndex) return;
        if (index is 5 or 6) detailParent = MainTabs.SelectedIndex == 4 ? 4 : 1;
        UpdateNavigationSelection(index);
        MainTabs.SelectedIndex = index;
        AnimateSelectedPage();
    }

    private void UpdateNavigationSelection(int selectedIndex)
    {
        int navigationIndex = selectedIndex switch
        {
            7 or 8 => 4,
            5 or 6 => detailParent,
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

    private bool IsEffectActive => CurrentWeather != null || catWindow != null || dogWindow != null
        || ratWindow != null || pigeonWindow != null;

    private WeatherWindow? fadingWeather;

    private void StartWeather(string kind)
    {
        if (CurrentWeather != null && settings.ActiveWeather == kind) return;
        CloseWeather();
        int intensity = (int)IntensitySlider.Value;
        double speed = SpeedSlider.Value;
        CurrentWeather = kind switch
        {
            "Comet" => new CometWindow { Intensity = intensity, SpeedMultiplier = speed, CometStyle = settings.CometStyle },
            "Rain" => new RainWindow { Intensity = intensity, SpeedMultiplier = speed, RainStyle = settings.RainStyle },
            "Leaves" => new LeavesWindow { Intensity = intensity, SpeedMultiplier = speed, LeavesStyle = settings.LeavesStyle },
            "Sakura" => new SakuraWindow { Intensity = intensity, SpeedMultiplier = speed, SakuraStyle = settings.SakuraStyle },
            _ => new SnowWindow { Intensity = intensity, SpeedMultiplier = speed, SnowStyle = settings.SnowStyle }
        };
        CurrentWeather.TargetFps = settings.TargetFps;
        CurrentWeather.LowResourceMode = settings.LowResourceMode;
        CurrentWeather.Show();
        if (!settings.LowResourceMode)
            CurrentWeather.BeginAnimation(OpacityProperty, CreateTransition(0, 1, 260));

        settings.ActiveWeather = kind;
        settings.SnowEnabled = kind == "Snow";
        settings.WeatherEnabled = true;
    }

    private WeatherWindow? DetachWeather()
    {
        var window = CurrentWeather;
        CurrentWeather = null;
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
            window.SetPaused(true);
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
    }

    private void WeatherToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || sender is not System.Windows.Controls.Primitives.ToggleButton button ||
            button.Tag is not string kind) return;
        previousEffects = null;
        if (button.IsChecked == true) StartWeather(kind);
        else if (settings.ActiveWeather == kind) StopWeather();
        NotifyMenu(System.Windows.Automation.AutomationProperties.GetName(button) + (button.IsChecked == true ? " · вкл." : " · выкл."));
        ScheduleSave();
        UpdateInterface();
    }

    private static void SetPet<T>(ref T? window, bool enabled, Func<T> create) where T : Window
    {
        if (!enabled)
        {
            window?.Close();
            window = null;
        }
        else if (window == null)
        {
            window = create();
            window.Show();
        }
    }

    private void SyncPets()
    {
        SetPet(ref catWindow, settings.CatEnabled, () => new PixelCatWindow { LowResourceMode = settings.LowResourceMode });
        SetPet(ref dogWindow, settings.DogEnabled, () => new PetWindow(PetKind.Dog) { LowResourceMode = settings.LowResourceMode });
        SetPet(ref ratWindow, settings.RatEnabled, () => new PetWindow(PetKind.Rat) { LowResourceMode = settings.LowResourceMode });
        SetPet(ref pigeonWindow, settings.PigeonEnabled, () => new PetWindow(PetKind.Pigeon) { LowResourceMode = settings.LowResourceMode });
        ApplyInteraction();
    }

    private void ApplyInteraction()
    {
        if (catWindow != null) catWindow.InteractionEnabled = settings.PetInteraction;
        if (dogWindow != null) dogWindow.InteractionEnabled = settings.PetInteraction;
        if (ratWindow != null) ratWindow.InteractionEnabled = settings.PetInteraction;
        if (pigeonWindow != null) pigeonWindow.InteractionEnabled = settings.PetInteraction;
    }
    private void UpdateInteractionHint() =>
        InteractionHint.Text = settings.PetInteraction
            ? "Погладьте или перетащите питомца"
            : "Клики проходят сквозь питомцев";

    private void Interaction_Changed(object sender, RoutedEventArgs e)
    {
        if (loadingSettings) return;
        settings.PetInteraction = InteractionToggle.IsChecked == true;
        UpdateInteractionHint();
        ApplyInteraction();
        ScheduleSave();
        NotifyMenu(settings.PetInteraction ? "Питомцы реагируют на мышь" : "Клики проходят сквозь питомцев");
    }

    private void ClosePets()
    {
        catWindow?.Close();
        dogWindow?.Close();
        ratWindow?.Close();
        pigeonWindow?.Close();
        catWindow = null;
        dogWindow = ratWindow = pigeonWindow = null;
    }

    private void PetToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || sender is not System.Windows.Controls.Primitives.ToggleButton button) return;
        bool enabled = button.IsChecked == true;
        if (button == CatToggleButton) settings.CatEnabled = enabled;
        else if (button == DogToggleButton) settings.DogEnabled = enabled;
        else if (button == RatToggleButton) settings.RatEnabled = enabled;
        else if (button == PigeonToggleButton) settings.PigeonEnabled = enabled;
        else return;

        previousEffects = null;
        SyncPets();
        NotifyMenu(System.Windows.Automation.AutomationProperties.GetName(button) + (enabled ? " · вкл." : " · выкл."));
        ScheduleSave();
        UpdateInterface();
    }

    private void ToggleEffects()
    {
        if (IsEffectActive)
        {
            previousEffects = (CurrentWeather != null, settings.CatEnabled, settings.DogEnabled,
                settings.RatEnabled, settings.PigeonEnabled);
            StopWeather();
            settings.CatEnabled = settings.DogEnabled = settings.RatEnabled = settings.PigeonEnabled = false;
            ClosePets();
        }
        else if (previousEffects is { } saved)
        {
            previousEffects = null;
            if (saved.Weather) StartWeather(settings.ActiveWeather);
            settings.CatEnabled = saved.Cat;
            settings.DogEnabled = saved.Dog;
            settings.RatEnabled = saved.Rat;
            settings.PigeonEnabled = saved.Pigeon;
            SyncPets();
        }
        else
        {
            StartWeather(settings.ActiveWeather);
        }
        ScheduleSave();
        UpdateInterface();
        NotifyMenu(IsEffectActive ? "Эффекты включены" : "Эффекты выключены");
    }

    private void EnableSnow_Click(object sender, RoutedEventArgs e) => ToggleEffects();
    private void WeatherStyle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button ||
            button.Parent is not System.Windows.Controls.Primitives.UniformGrid { Tag: string kind } group ||
            !int.TryParse(button.Tag?.ToString(), out int style) || style is < 0 or > 2) return;

        switch (kind)
        {
            case "Comet" when settings.CometStyle != style: settings.CometStyle = style; break;
            case "Snow" when settings.SnowStyle != style: settings.SnowStyle = style; break;
            case "Rain" when settings.RainStyle != style: settings.RainStyle = style; break;
            case "Leaves" when settings.LeavesStyle != style: settings.LeavesStyle = style; break;
            case "Sakura" when settings.SakuraStyle != style: settings.SakuraStyle = style; break;
            default: return;
        }
        if (CurrentWeather != null && settings.ActiveWeather == kind) CurrentWeather.WeatherStyle = style;
        UpdateStyleButtons(group, style);
        ScheduleSave();
        NotifyMenu("Стиль эффекта изменён");
    }

    private void UpdateStyleChoiceVisuals()
    {
        UpdateStyleButtons(CometStyles, settings.CometStyle);
        UpdateStyleButtons(SnowStyles, settings.SnowStyle);
        UpdateStyleButtons(RainStyles, settings.RainStyle);
        UpdateStyleButtons(LeavesStyles, settings.LeavesStyle);
        UpdateStyleButtons(SakuraStyles, settings.SakuraStyle);
    }

    private void UpdateStyleButtons(System.Windows.Controls.Primitives.UniformGrid group, int selected)
    {
        for (int i = 0; i < group.Children.Count; i++)
            SetChoiceButtonVisual((System.Windows.Controls.Button)group.Children[i], i == selected);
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

        if (CurrentWeather != null) CurrentWeather.Intensity = (int)e.NewValue;

        if (!loadingSettings)
        {
            bool visibilityChanged = (settings.Intensity == 0) != ((int)e.NewValue == 0);
            settings.Intensity = (int)IntensitySlider.Value;
            if (visibilityChanged) RefreshFullscreenPause(force: true);
            ScheduleSave();
        }
    }

    // СКОРОСТЬ

    private void SpeedSlider_ValueChanged(
        object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        if (CurrentWeather != null) CurrentWeather.SpeedMultiplier = e.NewValue;

        if (!loadingSettings)
        {
            settings.Speed = SpeedSlider.Value;
            ScheduleSave();
        }
    }

    // ПРОИЗВОДИТЕЛЬНОСТЬ

    private void ApplyPerformanceSettings()
    {
        if (CurrentWeather != null)
        {
            CurrentWeather.TargetFps = settings.TargetFps;
            CurrentWeather.LowResourceMode = settings.LowResourceMode;
        }
        if (catWindow != null) catWindow.LowResourceMode = settings.LowResourceMode;
        if (dogWindow != null) dogWindow.LowResourceMode = settings.LowResourceMode;
        if (ratWindow != null) ratWindow.LowResourceMode = settings.LowResourceMode;
        if (pigeonWindow != null) pigeonWindow.LowResourceMode = settings.LowResourceMode;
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
        NotifyMenu(modeChanged
            ? (settings.LowResourceMode ? "Экономия ресурсов включена" : "Экономия ресурсов выключена")
            : (settings.PauseInFullscreen ? "Автопауза включена" : "Автопауза выключена"));
        SaveSettings();
    }
    private void RefreshFullscreenPause(bool force = false)
    {
        bool hasVisibleEffect = (CurrentWeather != null && settings.Intensity > 0) ||
            catWindow != null || dogWindow != null || ratWindow != null || pigeonWindow != null;
        bool enabled = !allowExit && settings.PauseInFullscreen && hasVisibleEffect;
        if (enabled && !fullscreenTimer.IsEnabled)
            fullscreenTimer.Start();
        else if (!enabled)
            fullscreenTimer.Stop();

        bool paused = enabled && FullscreenWindow.IsForegroundFullscreen();
        if (!force && fullscreenPaused == paused)
            return;

        fullscreenPaused = paused;
        UpdateStatus();
        if (CurrentWeather != null) SetOverlayPaused(CurrentWeather, CurrentWeather.SetPaused);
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

        NotifyMenu(settings.PawCursor ? "Курсор «Лапка» установлен" : "Стандартный курсор восстановлен");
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
        ClosePets();
        previousEffects = null;

        ReleaseShortcut();
        settings = new AppSettings
        {
            SnowEnabled = false,
            WeatherEnabled = false,
            ActiveWeather = "Snow",
            AutoStart = false,
        };

        loadingSettings = true;
        IntensitySlider.Value = settings.Intensity;
        SpeedSlider.Value = settings.Speed;
        InitGameBindings();
        ApplyAltTab(settings.BlockAltTab);
        InteractionToggle.IsChecked = settings.PetInteraction;
        UpdateInteractionHint();
        LowResourceCheckBox.IsChecked = settings.LowResourceMode;
        UpdateStyleChoiceVisuals();
        PauseInFullscreenCheckBox.IsChecked = settings.PauseInFullscreen;
        CursorChoice.SelectedIndex = settings.PawCursor ? 1 : 0;
        bool cursorRestored = ApplyCursorPreference();
        if (!cursorRestored)
        {
            settings.PawCursor = true;
            CursorChoice.SelectedIndex = 1;
        }
        loadingSettings = false;

        UpdateShortcut();
        SetAutoStart(false);
        UpdateInterface();
        if (!cursorRestored) NotifyMenu("Не удалось восстановить курсор");
        else if (!settings.AutoStart) NotifyMenu("Настройки сброшены");
    }

    // ИНТЕРФЕЙС

    private void UpdateInterface()
    {
        RefreshFullscreenPause(force: true);
        bool enabled = IsEffectActive;
        bool snowEnabled = CurrentWeather is SnowWindow;
        bool rainEnabled = CurrentWeather is RainWindow;
        bool leavesEnabled = CurrentWeather is LeavesWindow;
        bool sakuraEnabled = CurrentWeather is SakuraWindow;
        bool catEnabled = catWindow != null;

        updatingToggleStates = true;
        try
        {
            CometToggleButton.IsChecked = CurrentWeather is CometWindow;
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

        string action = enabled ? "Выключить всё" : previousEffects.HasValue ? "Включить снова" : "Включить эффект";
        SnowButton.Content = action;
        if (trayToggleItem != null) trayToggleItem.Text = action;
    }

    private void UpdateStatus()
    {
        string weather = CurrentWeather switch
        {
            CometWindow => "Падающие звёзды",
            SnowWindow => "Снег",
            RainWindow => "Дождь",
            LeavesWindow => "Осенние листья",
            SakuraWindow => "Сакура",
            _ => ""
        };
        int pets = (catWindow != null ? 1 : 0) + (dogWindow != null ? 1 : 0)
            + (ratWindow != null ? 1 : 0) + (pigeonWindow != null ? 1 : 0);
        string label = pets == 1 ? "1 питомец" : $"{pets} питомца";
        StatusText.Text = !IsEffectActive ? "Эффекты выключены" : pets == 0 ? weather
            : weather.Length == 0 ? label : $"{weather} · {label}";
        bool noParticles = CurrentWeather != null && (int)IntensitySlider.Value == 0;
        StatusDetails.Text = fullscreenPaused ? "Пауза в полноэкранном режиме"
            : noParticles ? "Увеличьте интенсивность, чтобы увидеть эффект"
            : IsEffectActive ? "Сейчас на рабочем столе" : "Система атмосферных эффектов";
        StatusDot.Fill = fullscreenPaused || (noParticles && pets == 0) ? System.Windows.Media.Brushes.PeachPuff
            : IsEffectActive ? System.Windows.Media.Brushes.Aquamarine : (System.Windows.Media.Brush)FindResource("SecondaryBrush");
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
            Checked = AutoStartCheckBox.IsChecked == true,
            CheckOnClick = true
        };

        trayAutoStartItem.Click += (_, _) =>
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
                return (Icon)System.Drawing.SystemIcons.Application.Clone();

            using var stream = resource.Stream;
            using var memory = new MemoryStream();

            stream.CopyTo(memory);
            memory.Position = 0;

            return new Icon(memory);
        }
        catch
        {
            return (Icon)System.Drawing.SystemIcons.Application.Clone();
        }
    }

    internal void ShowMainWindow()
    {
        if (allowExit) return;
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

            // A previous portable copy can still own the startup entry.
            return Environment.ProcessPath is { } path &&
                key?.GetValue(AppRegistryName) is string command &&
                string.Equals(command.Trim().Trim('"'), path, StringComparison.OrdinalIgnoreCase);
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
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Не удалось изменить автозапуск:\n{ex.Message}",
                "Wseasons",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        settings.AutoStart = IsAutoStartEnabled();
        if (settings.AutoStart == enabled) NotifyMenu(enabled ? "Автозапуск включён" : "Автозапуск выключен");
        loadingSettings = true;
        try
        {
            AutoStartCheckBox.IsChecked = settings.AutoStart;
            if (trayAutoStartItem != null) trayAutoStartItem.Checked = settings.AutoStart;
        }
        finally
        {
            loadingSettings = false;
        }
        SaveSettings();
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
        saveTimer.Stop();
        if (!loadingSettings) SettingsManager.Save(settings);
    }

    // ВЫХОД

    private void ExitApplication()
    {
        if (allowExit) return;
        allowExit = true;
        CloseWeather();
        ClosePets();
        previousEffects = null;
        ReleaseMenuResources();
        System.Windows.Application.Current.Shutdown();
    }

    private void ReleaseMenuResources()
    {
        gameRunner.Dispose();
        altTabBlocker.Dispose();
        fullscreenTimer.Stop();
        if (saveTimer.IsEnabled) SaveSettings();
        if (trayIcon == null) return;

        var icon = trayIcon.Icon;
        trayIcon.Visible = false;
        trayIcon.ContextMenuStrip?.Dispose();
        trayIcon.Dispose();
        icon?.Dispose();
        trayIcon = null;
        trayToggleItem = trayAutoStartItem = null;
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
        allowExit = true;
        ReleaseMenuResources();
        ReleaseShortcut();
        if (shortcutSource is { IsDisposed: false }) shortcutSource.RemoveHook(ShortcutMessage);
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
