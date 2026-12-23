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

    public static readonly DependencyProperty EditorVisibilityProperty =
        DependencyProperty.Register(
            nameof(EditorVisibility),
            typeof(Visibility),
            typeof(WidgetBase),
            new PropertyMetadata(Visibility.Collapsed));

    public static readonly DependencyProperty TitleVisibilityProperty =
        DependencyProperty.Register(
            nameof(TitleVisibility),
            typeof(Visibility),
            typeof(WidgetBase),
            new PropertyMetadata(Visibility.Visible));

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

    public string WidgetTypeId { get; set; } = "custom";

    public Visibility EditorVisibility
    {
        get => (Visibility)GetValue(EditorVisibilityProperty);
        set => SetValue(EditorVisibilityProperty, value);
    }

    public Visibility TitleVisibility
    {
        get => (Visibility)GetValue(TitleVisibilityProperty);
        set => SetValue(TitleVisibilityProperty, value);
    }

    public event EventHandler? RemoveRequested;

    private void RemoveWidget_Click(object sender, RoutedEventArgs e) =>
        RemoveRequested?.Invoke(this, EventArgs.Empty);

    public new bool IsVisible
    {
        get => Visibility == Visibility.Visible;
        set
        {
            if (value)
                Visibility = Visibility.Visible;
            else
                Visibility = Visibility.Collapsed;
        }
    }
}
