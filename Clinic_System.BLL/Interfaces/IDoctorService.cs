

namespace Clinic_System;

public interface IDoctorService
{
    Task<Response<DoctorDetailsDto>> GetDoctorByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Response<PagedResult<DoctorDto>>> SearchDoctorsAsync(int? specialtyId, string? name, decimal? maxPrice, PaginationParameters parameters, CancellationToken cancellationToken = default);
}
