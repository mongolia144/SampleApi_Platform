using NuGet.SampleSharedModels.Enums.EnumsServiceBus;

namespace NuGet.SampleSharedModels.Interfaces.ServiceBus;
public interface IBusSender
{
    Task SendAsync<T>(Guid messageId, MessageAction action, T? data);
}