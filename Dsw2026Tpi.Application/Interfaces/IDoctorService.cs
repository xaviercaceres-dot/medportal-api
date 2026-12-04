using Dsw2026Tpi.Application.Dtos;
using Dsw2026Tpi.Domain.Entities;

namespace Dsw2026Tpi.Application.Interfaces;

public interface IDoctorService
{
    Task<Pagination<DoctorModel.Response>> GetAll(int pageSize, int pageIndex, string? name = null);
    Task<DoctorModel.Response> CreateAsync(DoctorModel.CreateRequest request);
    Task<DoctorModel.Response> UpdateAsync(Guid id, DoctorModel.UpdateRequest request);
    Task<IEnumerable<DoctorModel.AvailabilityDto>> GetAvailabilitiesAsync(Guid doctorId);
    Task DeleteAsync(Guid id);
}
