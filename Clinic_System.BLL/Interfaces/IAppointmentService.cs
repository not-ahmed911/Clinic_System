

namespace Clinic_System;

public interface IAppointmentService
{
    public Task<Response<PagedResult<AppointmentDto>>> GetPatientAppointmensAsync(string userId, PaginationParameters parameters, CancellationToken cancellationToken = default);
}
