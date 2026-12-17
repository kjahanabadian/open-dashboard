using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dashboard;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddInitialWidget();
        Loaded += (_, _) => EnterFullscreen();
        Activated += (_, _) => EnterFullscreen();
    }

    private void AddInitialWidget()
    {
        DashboardWidgetHost.AddWidget(new WidgetBase
        {
            Title = "پایهٔ ویجت‌ها",
            WidgetContent = new TextBlock
            {
                Text = "این اولین ویجت روی میزبان هوم‌اسکرین است.",
                FontSize = 15,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192)),
                TextWrapping = TextWrapping.Wrap
            }
        });
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => Hide();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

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
}
