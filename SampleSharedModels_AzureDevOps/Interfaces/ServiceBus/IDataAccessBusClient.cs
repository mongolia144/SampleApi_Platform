


using NuGet.SampleSharedModels.DTO;
using NuGet.SampleSharedModels.DTO.ServiceBus;
using NuGet.SampleSharedModels.Results;

namespace NuGet.SampleSharedModels.Interfaces.ServiceBus
{
    public interface IDataAccessBusClient
    {
        Task<ServiceResult<IEnumerable<MovieDTORead>>> GetAll();
        Task<ServiceResult<MovieDTORead>> GetById(string id);
        Task<ServiceResult<BusRequestDTO<MovieDTORead>>> Add(BusRequestDTO<MovieDTORead> busRequestDTO);
        //Task<ServiceResult<BusRequest<MovieDTORead>>> Update(string id, BusRequest<MovieDTORead> busRequest);
        //Task<ServiceResult<bool>> Delete(string id);
    }
}
