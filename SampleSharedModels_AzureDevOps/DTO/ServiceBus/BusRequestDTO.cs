using NuGet.SampleSharedModels.DTO.ServiceBus;
using NuGet.SampleSharedModels.Enums.EnumsServiceBus;

namespace NuGet.SampleSharedModels.DTO.ServiceBus;
public class BusRequestDTO<T>
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MessageId { get; set; }
    public MessageAction MessageAction { get; set; }
    public MessageStatus MessageStatus { get; set; }
    public T? MessageData{ get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedOn { get; set; }
    public DateTime UpdatedOn { get; set; }
}