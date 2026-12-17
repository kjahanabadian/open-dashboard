using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Text.Json;

namespace Dashboard;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly PerformanceCounter _cpuCounter =
        new("Processor", "% Processor Time", "_Total");
    private readonly DispatcherTimer _performanceTimer =
        new() { Interval = TimeSpan.FromSeconds(2) };
    private TextBlock? _cpuValue;
    private TextBlock? _ramValue;
    private TextBlock? _diskValue;
    private TextBlock? _clockValue;
    private readonly NotificationCenterService _notificationService = new();
    private readonly DispatcherTimer _notificationTimer =
        new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly string _widgetConfigPath =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PersonalDashboard",
            "widgets.json");
    private string? _widgetConfigLoadError;

    public MainWindow()
    {
        InitializeComponent();
        LoadWidgetConfig();
        _performanceTimer.Tick += (_, _) => UpdatePerformance();
        _notificationTimer.Tick += async (_, _) =>
            await RefreshNotificationsAsync();
        NotificationCenter.IsVisibleChanged += (_, _) =>
        {
            if (NotificationCenter.Visibility == Visibility.Visible)
            {
                _notificationTimer.Start();
                _ = RefreshNotificationsAsync();
            }
            else
            {
                _notificationTimer.Stop();
            }
        };
        IsVisibleChanged += (_, _) => UpdateBackgroundTimers();
        StateChanged += (_, _) => UpdateBackgroundTimers();
        Loaded += (_, _) => EnterFullscreen();
        Activated += (_, _) => EnterFullscreen();
        Closed += (_, _) =>
        {
            _performanceTimer.Stop();
            _notificationTimer.Stop();
            _cpuCounter.Dispose();
        };
    }

    private void AddPerformanceWidget()
    {
        _cpuValue = PerformanceValue("--");
        _ramValue = PerformanceValue("--");
        _diskValue = PerformanceValue("--");

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition());

        content.Children.Add(PerformanceMetric("CPU", _cpuValue, 0));
        content.Children.Add(PerformanceMetric("RAM", _ramValue, 1));
        content.Children.Add(PerformanceMetric("دیسک", _diskValue, 2));

        DashboardWidgetHost.AddWidget(new WidgetBase
        {
            Title = "عملکرد سیستم",
            WidgetContent = content,
            WidgetTypeId = "performance"
        });
    }

    private static TextBlock PerformanceValue(string value) =>
        new()
        {
            Text = value,
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            Foreground = System.Windows.Media.Brushes.White
        };

    private static StackPanel PerformanceMetric(string title, TextBlock value, int column)
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(8),
            VerticalAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192)),
            Margin = new Thickness(0, 0, 0, 8)
        });
        panel.Children.Add(value);

        Grid.SetColumn(panel, column);
        return panel;
    }

    private void UpdatePerformance()
    {
        if (_clockValue is not null)
            _clockValue.Text = DateTime.Now.ToString("HH:mm:ss");

        try
        {
            var cpu = _cpuCounter.NextValue();
            if (_cpuValue is not null)
                _cpuValue.Text = $"{cpu:0.0}%";
        }
        catch
        {
            if (_cpuValue is not null)
                _cpuValue.Text = "نامشخص";
        }

        if (GetMemoryStatus(out var memory) && memory.TotalBytes > 0)
        {
            var usedPercent = 100.0 - (memory.AvailableBytes * 100.0 / memory.TotalBytes);
            var usedGb = (memory.TotalBytes - memory.AvailableBytes) / 1024d / 1024d / 1024d;
            var totalGb = memory.TotalBytes / 1024d / 1024d / 1024d;
            if (_ramValue is not null)
                _ramValue.Text = $"{usedGb:0.0}/{totalGb:0.0} GB";
            _ramValue?.SetValue(ToolTipProperty, $"{usedPercent:0.0}% در حال استفاده");
        }
        else if (_ramValue is not null)
        {
            _ramValue.Text = "نامشخص";
        }

        try
        {
            var drive = DriveInfo.GetDrives()
                .FirstOrDefault(item => item.IsReady && item.Name == Path.GetPathRoot(Environment.SystemDirectory));
            if (drive is null)
                drive = DriveInfo.GetDrives().FirstOrDefault(item => item.IsReady);

            if (drive is not null)
            {
                var usedPercent = 100.0 -
                    (drive.AvailableFreeSpace * 100.0 / drive.TotalSize);
                var usedGb = (drive.TotalSize - drive.AvailableFreeSpace) / 1024d / 1024d / 1024d;
                var totalGb = drive.TotalSize / 1024d / 1024d / 1024d;
                if (_diskValue is not null)
                    _diskValue.Text = $"{usedGb:0.0}/{totalGb:0.0} GB";
                _diskValue?.SetValue(ToolTipProperty, $"{usedPercent:0.0}% در حال استفاده");
            }
        }
        catch
        {
            if (_diskValue is not null)
                _diskValue.Text = "نامشخص";
        }
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => Hide();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void UpdateBackgroundTimers()
    {
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            if (!_performanceTimer.IsEnabled)
            {
                UpdatePerformance();
                _performanceTimer.Start();
            }
        }
        else
        {
            _performanceTimer.Stop();
        }
    }

    public void EnterFullscreen()
    {
        var bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds
            ?? new System.Drawing.Rectangle(0, 0, 1366, 768);

        WindowState = WindowState.Normal;
        Left = bounds.Left;
        Top = bounds.Top;
        Width = bounds.Width;
        Height = bounds.Height;

        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            ShowWindow(handle, ShowNormal);
            SetWindowPos(
                handle,
                HwndTopMost,
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                SwpNoActivate);
            SetForegroundWindow(handle);
        }
    }

    private const int ShowNormal = 1;
    private const uint SwpNoActivate = 0x0010;
    private static readonly IntPtr HwndTopMost = new(-1);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr window,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;

        public ulong TotalBytes => TotalPhysical;
        public ulong AvailableBytes => AvailablePhysical;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    private static bool GetMemoryStatus(out MemoryStatus status)
    {
        status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status);
    }

    private void OpenWidgetDesigner_Click(object sender, RoutedEventArgs e)
    {
        NotificationCenter.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Collapsed;
        WidgetDesigner.Visibility = Visibility.Visible;
        DashboardWidgetHost.SetCustomizing(true);
    }

    private void CloseWidgetDesigner_Click(object sender, RoutedEventArgs e)
    {
        WidgetDesigner.Visibility = Visibility.Collapsed;
        DashboardWidgetHost.SetCustomizing(false);
    }

    private void OpenNotificationCenter_Click(object sender, RoutedEventArgs e)
    {
        WidgetDesigner.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Collapsed;
        DashboardWidgetHost.SetCustomizing(false);
        NotificationCenter.Visibility = Visibility.Visible;
    }

    private void CloseNotificationCenter_Click(object sender, RoutedEventArgs e)
    {
        NotificationCenter.Visibility = Visibility.Collapsed;
    }

    private async Task RefreshNotificationsAsync()
    {
        if (NotificationCenter.Visibility != Visibility.Visible)
            return;

        try
        {
            var (status, items) = await _notificationService.ReadAsync();
            if (NotificationCenter.Visibility != Visibility.Visible)
                return;

            NotificationList.Children.Clear();

            if (status == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed)
            {
                NotificationStatus.Text = items.Count == 0
                    ? "اعلان تازه‌ای موجود نیست."
                    : $"{items.Count} اعلان";

                foreach (var item in items)
                {
                    var card = new Border
                    {
                        Margin = new Thickness(0, 0, 0, 10),
                        Padding = new Thickness(16),
                        CornerRadius = new CornerRadius(14),
                        Background = (System.Windows.Media.Brush)FindResource("DashboardSurfaceBrush"),
                        BorderBrush = (System.Windows.Media.Brush)FindResource("DashboardBorderBrush"),
                        BorderThickness = new Thickness(1)
                    };
                    var content = new StackPanel();
                    content.Children.Add(new TextBlock
                    {
                        Text = item.AppName,
                        FontSize = 12,
                        Foreground = (System.Windows.Media.Brush)FindResource("DashboardMutedTextBrush")
                    });
                    content.Children.Add(new TextBlock
                    {
                        Text = item.Title,
                        FontSize = 16,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = (System.Windows.Media.Brush)FindResource("DashboardTextBrush"),
                        Margin = new Thickness(0, 4, 0, 0),
                        TextWrapping = TextWrapping.Wrap
                    });
                    if (!string.IsNullOrWhiteSpace(item.Message))
                    {
                        content.Children.Add(new TextBlock
                        {
                            Text = item.Message,
                            FontSize = 13,
                            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(210, 215, 225)),
                            Margin = new Thickness(0, 6, 0, 0),
                            TextWrapping = TextWrapping.Wrap
                        });
                    }
                    content.Children.Add(new TextBlock
                    {
                        Text = item.CreatedAt.LocalDateTime.ToString("yyyy/MM/dd HH:mm"),
                        FontSize = 11,
                        Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(140, 148, 160)),
                        Margin = new Thickness(0, 8, 0, 0)
                    });
                    card.Child = content;
                    NotificationList.Children.Add(card);
                }
            }
            else
            {
                NotificationStatus.Text =
                    "دسترسی اعلان‌ها مجاز نیست. دسترسی Notification Listener را از تنظیمات ویندوز فعال کنید.";
            }
        }
        catch (Exception exception)
        {
            NotificationStatus.Text = $"خواندن اعلان‌ها ناموفق بود: {exception.Message}";
        }
    }

    private void SaveAndCloseWidgetDesigner_Click(object sender, RoutedEventArgs e)
    {
        if (SaveWidgetConfig())
        {
            WidgetDesignerStatus.Text = "تنظیمات ویجت‌ها ذخیره شد.";
            CloseWidgetDesigner_Click(sender, e);
        }
    }

    private void CreateWidget_Click(object sender, RoutedEventArgs e)
    {
        var title = string.IsNullOrWhiteSpace(WidgetTitleInput.Text)
            ? "ویجت جدید"
            : WidgetTitleInput.Text.Trim();
        var selected = WidgetTypeSelector.SelectedIndex;

        WidgetBase widget = selected switch
        {
            1 => CreateClockWidget(title),
            2 => CreateNoteWidget(title),
            _ => CreatePerformanceWidget(title)
        };

        DashboardWidgetHost.AddWidget(widget);
        WireWidgetRemoval(widget);
        DashboardWidgetHost.SetCustomizing(true);
    }

    private void LoadWidgetConfig()
    {
        if (File.Exists(_widgetConfigPath))
        {
            try
            {
                var items = JsonSerializer.Deserialize<List<WidgetConfig>>(
                    File.ReadAllText(_widgetConfigPath));
                if (items is { Count: > 0 })
                {
                    foreach (var item in items)
                    {
                        WidgetBase widget = item.Type switch
                        {
                            "clock" => CreateClockWidget(item.Title),
                            "note" => CreateNoteWidget(item.Title),
                            "performance" => CreatePerformanceWidget(item.Title),
                            _ => CreateNoteWidget(item.Title)
                        };
                        widget.IsVisible = item.IsEnabled;
                        DashboardWidgetHost.AddWidget(widget);
                        WireWidgetRemoval(widget);
                    }
                    return;
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or JsonException)
            {
                _widgetConfigLoadError = $"تنظیمات ویجت‌ها بارگذاری نشد: {exception.Message}";
            }
        }

        var performance = CreatePerformanceWidget("عملکرد سیستم");
        DashboardWidgetHost.AddWidget(performance);
        WireWidgetRemoval(performance);
    }

    private WidgetBase CreatePerformanceWidget(string title)
    {
        _cpuValue = PerformanceValue("--");
        _ramValue = PerformanceValue("--");
        _diskValue = PerformanceValue("--");

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.Children.Add(PerformanceMetric("CPU", _cpuValue, 0));
        content.Children.Add(PerformanceMetric("RAM", _ramValue, 1));
        content.Children.Add(PerformanceMetric("دیسک", _diskValue, 2));

        return new WidgetBase
        {
            Title = title,
            WidgetContent = content,
            WidgetTypeId = "performance"
        };
    }

    private WidgetBase CreateClockWidget(string title)
    {
        _clockValue = new TextBlock
        {
            Text = DateTime.Now.ToString("HH:mm:ss"),
            FontSize = 32,
            FontWeight = FontWeights.SemiBold,
            Foreground = System.Windows.Media.Brushes.White
        };

        var content = new StackPanel();
        content.Children.Add(_clockValue);
        content.Children.Add(new TextBlock
        {
            Text = DateTime.Now.ToString("dddd، d MMMM yyyy"),
            Margin = new Thickness(0, 8, 0, 0),
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192))
        });

        return new WidgetBase
        {
            Title = title,
            WidgetContent = content,
            WidgetTypeId = "clock"
        };
    }

    private static WidgetBase CreateNoteWidget(string title) =>
        new()
        {
            Title = title,
            WidgetContent = new System.Windows.Controls.TextBox
            {
                Text = "",
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 90,
                Padding = new Thickness(10),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(37, 43, 54)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0)
            },
            WidgetTypeId = "note"
        };

    private void WireWidgetRemoval(WidgetBase widget)
    {
        widget.RemoveRequested += (_, _) =>
        {
            DashboardWidgetHost.RemoveWidget(widget.Id);
            UpdatePerformance();
        };
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        WidgetDesigner.Visibility = Visibility.Collapsed;
        NotificationCenter.Visibility = Visibility.Collapsed;
        DashboardWidgetHost.SetCustomizing(false);
        RefreshWidgetSettings();
        SettingsPanel.Visibility = Visibility.Visible;
        SettingsStatus.Text = _widgetConfigLoadError ?? "تغییرات را ذخیره کن تا دفعهٔ بعد هم باقی بمانند.";
    }

    private void CloseSettings_Click(object sender, RoutedEventArgs e) =>
        SettingsPanel.Visibility = Visibility.Collapsed;

    private void RefreshWidgetSettings()
    {
        WidgetSettingsList.Children.Clear();
        foreach (var widget in DashboardWidgetHost.Widgets)
        {
            var toggle = new System.Windows.Controls.CheckBox
            {
                Content = widget.Title,
                IsChecked = widget.IsVisible,
                Tag = widget,
                Style = (Style)FindResource("DashboardCheckBoxStyle"),
                FontSize = 15,
                Foreground = System.Windows.Media.Brushes.White,
                Margin = new Thickness(0, 0, 0, 14)
            };
            toggle.Checked += WidgetVisibility_Changed;
            toggle.Unchecked += WidgetVisibility_Changed;
            WidgetSettingsList.Children.Add(toggle);
        }

        if (WidgetSettingsList.Children.Count == 0)
        {
            WidgetSettingsList.Children.Add(new TextBlock
            {
                Text = "ویجتی برای تنظیم وجود ندارد. از بخش «ویجت‌ها» یکی بساز.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192))
            });
        }
    }

    private void WidgetVisibility_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox { Tag: WidgetBase widget } toggle)
            widget.IsVisible = toggle.IsChecked == true;
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        if (SaveWidgetConfig())
        {
            SettingsStatus.Text = "تنظیمات ذخیره شد.";
            _widgetConfigLoadError = null;
        }
    }

    private bool SaveWidgetConfig()
    {
        try
        {
            var items = DashboardWidgetHost.Widgets
                .Select(widget => new WidgetConfig
                {
                    Type = widget.WidgetTypeId,
                    Title = widget.Title,
                    IsEnabled = widget.IsVisible
                })
                .ToList();

            Directory.CreateDirectory(Path.GetDirectoryName(_widgetConfigPath)!);
            File.WriteAllText(_widgetConfigPath, JsonSerializer.Serialize(items));
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            var message = $"ذخیرهٔ تنظیمات ناموفق بود: {exception.Message}";
            SettingsStatus.Text = message;
            WidgetDesignerStatus.Text = message;
            return false;
        }
    }

    private sealed class WidgetConfig
    {
        public string Type { get; init; } = "note";
        public string Title { get; init; } = "ویجت";
        public bool IsEnabled { get; init; } = true;
    }
}
