using System.Windows;
using System.Windows.Controls;
using WpfUserControl = System.Windows.Controls.UserControl;

namespace Dashboard;

public partial class WidgetBase : WpfUserControl, IWidget
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(
            nameof(Title),
            typeof(string),
            typeof(WidgetBase),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty WidgetContentProperty =
        DependencyProperty.Register(
            nameof(WidgetContent),
            typeof(object),
            typeof(WidgetBase),
            new PropertyMetadata(null));

    public WidgetBase()
    {
        InitializeComponent();
        Id = Guid.NewGuid().ToString("N");
        DataContext = this;
    }

    public string Id { get; }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public object? WidgetContent
    {
        get => GetValue(WidgetContentProperty);
        set => SetValue(WidgetContentProperty, value);
    }

    public new bool IsVisible
    {
        get => base.IsVisible;
        set
        {
            if (value)
                Visibility = Visibility.Visible;
            else
                Visibility = Visibility.Collapsed;
        }
    }
}
