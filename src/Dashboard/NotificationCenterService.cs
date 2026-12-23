using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Dashboard;

public sealed record NotificationCenterItem(
    uint Id,
    string AppName,
    string Title,
    string Message,
    DateTimeOffset CreatedAt);

public sealed class NotificationCenterService
{
    public UserNotificationListenerAccessStatus GetAccessStatus() =>
        UserNotificationListener.Current.GetAccessStatus();

    public async Task<UserNotificationListenerAccessStatus> RequestAccessAsync() =>
        await UserNotificationListener.Current.RequestAccessAsync();

    public async Task<(UserNotificationListenerAccessStatus Status, IReadOnlyList<NotificationCenterItem> Items)>
        ReadAsync()
    {
        var listener = UserNotificationListener.Current;
        var status = listener.GetAccessStatus();
        if (status != UserNotificationListenerAccessStatus.Allowed)
            return (status, Array.Empty<NotificationCenterItem>());

        var notifications = await listener.GetNotificationsAsync(
            NotificationKinds.Toast);

        var items = notifications
            .OrderByDescending(notification => notification.CreationTime)
            .Take(25)
            .Select(BuildItem)
            .ToList();

        return (status, items);
    }

    private static NotificationCenterItem BuildItem(UserNotification notification)
    {
        var appName = notification.AppInfo.DisplayInfo.DisplayName;
        var title = string.Empty;
        var message = string.Empty;

        var toast = notification.Notification.Visual?.GetBinding(
            "ToastGeneric");
        if (toast is not null)
        {
            var textElements = toast.GetTextElements();
            if (textElements.Count > 0)
                title = textElements[0].Text;
            if (textElements.Count > 1)
                message = string.Join(
                    "\n",
                    textElements.Skip(1).Select(element => element.Text));
        }

        return new NotificationCenterItem(
            notification.Id,
            appName,
            string.IsNullOrWhiteSpace(title) ? appName : title,
            message,
            notification.CreationTime);
    }
}
