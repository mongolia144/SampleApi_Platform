
namespace NuGet.SampleSharedModels.Interfaces.ServiceBus;
public interface IBusReceiver
{
    // Func are delegates, i.e a function passed as a parameter that executes some code
    // The first parameter is an input paramter type that the function expects
    // The last parameter is the return type 
    Task ReceiveAsync<T>(
        Func<T?, Guid, Task> onUpdate,
        Func<T?, Guid, Task> onDelete,          // RecordId wird durchgereicht
        Func<T?, Guid, Task> onAdd,
        TimeSpan? longPollTimeout = null,
        CancellationToken cancellationToken = default);
}