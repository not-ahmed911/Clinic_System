using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace Clinic_System;

public class AppointmentService : IAppointmentService
{
    private readonly IUnitOfWork _unitOfWork;
    public AppointmentService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Response<PagedResult<AppointmentDto>>> GetPatientAppointmensAsync(string userId, PaginationParameters parameters, CancellationToken cancellationToken = default)
    { 
        var bookingsRepo = _unitOfWork.Repository<Appointment>();
        var patientId = _unitOfWork.Repository<Patient>().Query().Where(p => p.UserId == userId).Select(p => p.Id).FirstOrDefault();
    var query = bookingsRepo.Query()
        .Include(b => b.Schedule)
        .Include(b => b.Doctor).ThenInclude(d => d.User)
        .Include(b => b.Patient).ThenInclude(p =>p.User)
        .Where(b => b.PatientId == patientId)
        .OrderByDescending(b => b.Schedule.StartTime);
        var upcomingAppointments = await _unitOfWork.Repository<Appointment>().Query().Include(a => a.Schedule).Where(a => a.PatientId == patientId && a.Schedule.StartTime > DateTime.UtcNow).CountAsync();
    var totalCount = await query.CountAsync(cancellationToken);
    var items = await query.Skip((parameters.PageNumber - 1) * parameters.PageSize)
                     .Take(parameters.PageSize)
                     .Select( b => new AppointmentDto
                     {
                         Id = b.Id,
                         PatientName = b.Patient.User.FullName,
                         DoctorName = b.Doctor.User.FullName,
                         Date = b.Schedule.Day,
                         StartTime = b.Schedule.StartTime,
                         EndTime = b.Schedule.EndTime,
                         Status = b.Status,
                         ConsultationFee = b.Doctor.ConsultationFee,
                         IsPaid = b.IsPaid,
                         UpComingAppointments = upcomingAppointments,
                         AppointmentsCount = totalCount
                         
                         
                     })
                     .ToListAsync(cancellationToken);

        return Response<PagedResult<AppointmentDto>>.SuccessResponse(new PagedResult<AppointmentDto>
        {
        Items = items,
            TotalCount = totalCount,
            PageNumber = parameters.PageNumber,
            PageSize = parameters.PageSize
    });
    }
}
