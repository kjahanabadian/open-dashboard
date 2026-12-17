using System.Configuration;
using System.Data;
using System.Windows;

namespace Dashboard;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private System.Windows.Forms.NotifyIcon? trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var window = new MainWindow();
        MainWindow = window;

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("نمایش داشبورد", null, (_, _) => ShowDashboard());
        menu.Items.Add("خروج", null, (_, _) => Shutdown());

        trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "داشبورد شخصی",
            ContextMenuStrip = menu,
            Visible = true
        };
        trayIcon.MouseClick += (_, args) =>
        {
            if (args.Button == System.Windows.Forms.MouseButtons.Left)
                ToggleDashboard();
        };

        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (trayIcon is not null)
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
        }
        base.OnExit(e);
    }

    private void ToggleDashboard()
    {
        if (MainWindow?.IsVisible == true) MainWindow.Hide();
        else ShowDashboard();
    }

    private void ShowDashboard()
    {
        if (MainWindow is null) return;
        MainWindow.Show();
        MainWindow.Activate();
    }
}


