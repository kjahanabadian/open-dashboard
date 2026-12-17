namespace Dashboard;

public interface IWidget
{
    string Id { get; }
    string Title { get; set; }
    bool IsVisible { get; set; }
}
