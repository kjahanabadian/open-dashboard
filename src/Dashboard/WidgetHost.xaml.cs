using System.Collections.ObjectModel;
using System.Windows.Controls;
using WpfUserControl = System.Windows.Controls.UserControl;

namespace Dashboard;

public partial class WidgetHost : WpfUserControl
{
    public ObservableCollection<WidgetBase> Widgets { get; } = new();

    public WidgetHost()
    {
        InitializeComponent();
        DataContext = this;
    }

    public void AddWidget(WidgetBase widget)
    {
        ArgumentNullException.ThrowIfNull(widget);
        Widgets.Add(widget);
    }

    public void SetCustomizing(bool isCustomizing)
    {
        foreach (var widget in Widgets)
        {
            widget.EditorVisibility = isCustomizing
                ? System.Windows.Visibility.Visible
                : System.Windows.Visibility.Collapsed;
            widget.TitleVisibility = isCustomizing
                ? System.Windows.Visibility.Collapsed
                : System.Windows.Visibility.Visible;
        }
    }

    public bool RemoveWidget(string widgetId)
    {
        var widget = Widgets.FirstOrDefault(item => item.Id == widgetId);
        return widget is not null && Widgets.Remove(widget);
    }
}
