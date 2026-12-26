using NuGet.SampleSharedModels.Enums.EnumsServiceBus;

namespace NuGet.SampleSharedModels.DTO.ServiceBus;
public record BusPayloadDTO<T>
{
    public MessageAction Action { get; init; } = MessageAction.None;
    public T? Data { get; init; } // Data is always required. Always will be there
}