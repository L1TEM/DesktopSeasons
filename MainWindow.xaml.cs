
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
    private string selectedEffect = "Snow";
    private int selectedSnowStyle = 0;
    private int selectedRainStyle = 0;
    private int selectedLeavesStyle = 0;
    private int selectedSakuraStyle = 0;
    private Forms.NotifyIcon? trayIcon;
    private Forms.ToolStripMenuItem? trayToggleItem;

    private AppSettings settings = new();

    private bool loadingSettings;
    private bool allowExit;
    private bool snowTransition;
    private bool updatingToggleStates;

    private const string RunRegistryPath =
        @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const string AppRegistryName = "DesktopSeasons";

    public MainWindow()
    {
        InitializeComponent();

        loadingSettings = true;

        settings = SettingsManager.Load();

        IntensitySlider.Value = settings.Intensity;
        SpeedSlider.Value = settings.Speed;

        LowResourceCheckBox.IsChecked = settings.LowResourceMode;
        PauseSnowCheckBox.IsChecked = settings.SnowPaused;

        selectedSnowStyle = settings.SnowStyle;
        selectedRainStyle = settings.RainStyle;
        selectedLeavesStyle = settings.LeavesStyle;
        selectedSakuraStyle = settings.SakuraStyle;
        selectedEffect = settings.ActiveWeather;
        AutoStartCheckBox.IsChecked = IsAutoStartEnabled();

        loadingSettings = false;

        LowResourceCheckBox.Checked += PerformanceSetting_Changed;
        LowResourceCheckBox.Unchecked += PerformanceSetting_Changed;
        PauseSnowCheckBox.Checked += PerformanceSetting_Changed;
        PauseSnowCheckBox.Unchecked += PerformanceSetting_Changed;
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
        }
        if (settings.CatEnabled)
        {
            StartCat();
            catWindow?.SetPaused(settings.SnowPaused);
        }
    }

    private void ProjectLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            System.Windows.MessageBox.Show("Не удалось открыть ссылку.", "Desktop Seasons", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        e.Handled = true;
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

            foreach (var child in FindVisualChildren<System.Windows.Controls.Button>(this))
            {
                if (child.Tag != null && child.Tag.ToString() != "")
                {
                    child.Background =
                        System.Windows.Media.Brushes.Transparent;

                    child.Foreground =
                        new System.Windows.Media.SolidColorBrush(
                            System.Windows.Media.Color.FromRgb(155, 170, 197));
                }
            }

            button.Background =
                new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromArgb(
                        40, 121, 101, 245));

            button.Foreground =
                System.Windows.Media.Brushes.White;
        }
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

    // ЭФФЕКТЫ

    private bool IsEffectActive => snowWindow != null || rainWindow != null || leavesWindow != null || sakuraWindow != null || catWindow != null;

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
        if (catWindow != null || snowTransition) return;
        catWindow = new PixelCatWindow();
        catWindow.LowResourceMode = settings.LowResourceMode;
        catWindow.SetPaused(settings.SnowPaused);
        catWindow.Show();
        settings.CatEnabled = true;
        SaveSettings();
        UpdateInterface();
    }
    private void CatToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition) return;
        if (catWindow == null) StartCat();
    }
    private void CatToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (updatingToggleStates || snowTransition) return;
        if (catWindow != null) StopCat();
    }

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

        if (IsEffectActive)
        {
            if (snowWindow != null) StopSnow();
            else if (rainWindow != null) StopRain();
            else if (leavesWindow != null) StopLeaves();
            else if (sakuraWindow != null) StopSakura();
            else if (catWindow != null) StopCat();
        }
        else
        {
            StartSelectedEffect();
        }
    }

    private void StartSelectedEffect()
    {
        if (selectedEffect == "Rain") StartRain();
        else if (selectedEffect == "Cat") StartCat();
        else StartSnow();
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
            SaveSettings();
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
            SaveSettings();
        }
    }

    // ПРОИЗВОДИТЕЛЬНОСТЬ

    private void ApplyPerformanceSettings()
    {
        if (snowWindow != null)
        {
            snowWindow.TargetFps = settings.TargetFps;
            snowWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
            snowWindow.SetPaused(PauseSnowCheckBox.IsChecked == true);
        }

        if (rainWindow != null)
        {
            rainWindow.TargetFps = settings.TargetFps;
            rainWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
            rainWindow.SetPaused(PauseSnowCheckBox.IsChecked == true);
        }
        if (leavesWindow != null)
        {
            leavesWindow.TargetFps = settings.TargetFps;
            leavesWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
            leavesWindow.SetPaused(PauseSnowCheckBox.IsChecked == true);
        }
        if (sakuraWindow != null)
        {
            sakuraWindow.TargetFps = settings.TargetFps;
            sakuraWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
            sakuraWindow.SetPaused(PauseSnowCheckBox.IsChecked == true);
        }
        if (catWindow != null)
        {
            catWindow.LowResourceMode = LowResourceCheckBox.IsChecked == true;
            catWindow.SetPaused(PauseSnowCheckBox.IsChecked == true);
        }
    }

    private void PerformanceSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (loadingSettings)
            return;

        ApplyPerformanceSettings();

        settings.LowResourceMode = LowResourceCheckBox.IsChecked == true;
        settings.SnowPaused = PauseSnowCheckBox.IsChecked == true;
        SaveSettings();
    }

    // ИНТЕРФЕЙС

    private void UpdateInterface()
    {
        bool enabled = IsEffectActive;
        bool snowEnabled = snowWindow != null;
        bool rainEnabled = rainWindow != null;
        bool leavesEnabled = leavesWindow != null;
        bool sakuraEnabled = sakuraWindow != null;
        bool catEnabled = catWindow != null;
        string effectName = catEnabled && (snowEnabled || rainEnabled || leavesEnabled || sakuraEnabled)
            ? "Кот + погода" : catEnabled ? "Пиксельный кот" : rainEnabled ? "Дождь" : leavesEnabled ? "Осенние листья" : sakuraEnabled ? "Сакура" : "Снег";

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
            if (CatToggleButton != null)
                CatToggleButton.IsChecked = catEnabled;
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
            Text = "Desktop Seasons",
            Visible = true,
            Icon = LoadTrayIcon()
        };

        var menu = new Forms.ContextMenuStrip();

        var openItem = new Forms.ToolStripMenuItem(
            "Открыть Desktop Seasons");

        openItem.Click += (_, _) => ShowMainWindow();

        trayToggleItem = new Forms.ToolStripMenuItem(
            "Выключить эффект");

        trayToggleItem.Click += (_, _) => ToggleSnow();

        var autoStartItem = new Forms.ToolStripMenuItem(
            "Запускать вместе с Windows")
        {
            Checked = IsAutoStartEnabled(),
            CheckOnClick = true
        };

        autoStartItem.CheckedChanged += (_, _) =>
        {
            SetAutoStart(autoStartItem.Checked);
        };

        var exitItem = new Forms.ToolStripMenuItem("Выход");

        exitItem.Click += (_, _) => ExitApplication();

        menu.Items.Add(openItem);
        menu.Items.Add(trayToggleItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(autoStartItem);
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
                "Desktop Seasons",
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
        SettingsManager.Save(settings);
    }

    // ВЫХОД

    private void ExitApplication()
    {
        allowExit = true;

        StopSnow();
        StopRain();
        CloseSnowImmediately();
        CloseRainImmediately();
        CloseLeavesImmediately();
        CloseSakuraImmediately();
        CloseCatImmediately();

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

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        // Minimized window remains in the taskbar; do not hide it to tray.
        if (WindowState == WindowState.Minimized)
            ShowInTaskbar = true;
    }
}
