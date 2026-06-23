using Microsoft.EntityFrameworkCore;


namespace Clinic_System;

public class DoctorService : IDoctorService
{
    private readonly IUnitOfWork _unitOfWork;

    public DoctorService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
        
    }

   


    public async Task<Response<PagedResult<DoctorDto>>> SearchDoctorsAsync(int? specialtyId, string? name, decimal? maxPrice, PaginationParameters parameters, CancellationToken cancellationToken = default)
    {
        var profileRepo = _unitOfWork.Repository<Doctor>();

        var query = profileRepo.Query()
            .Include(p => p.User)
            .Include(p => p.Department)
            .ThenInclude(D => D.Specialty)
            .AsQueryable().AsNoTracking();

        if (specialtyId.HasValue)
            query = query.Where(p => p.Department!.Specialty!.Id == specialtyId);

        if (!string.IsNullOrEmpty(name))
            query = query.Where(p => p.User.FullName.Contains(name));

        if (maxPrice.HasValue)
            query = query.Where(p => p.ConsultationFee <= maxPrice.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((parameters.PageNumber - 1) * parameters.PageSize)
                         .Take(parameters.PageSize)
                         .Select( p => new DoctorDto
                         {
                             ProfileId = p.Id,
                             FullName = p.User.FullName,
                             SpecialtyName = p.Department!.Specialty!.Name,
                             ConsultationFee = p.ConsultationFee,
                             AverageRating =_unitOfWork.Repository<Review>().Query().Where(r => r.DoctorProfileId == p.Id).Average(r => r.Rating),
                             Bio = p.Bio
                         })
                         .ToListAsync(cancellationToken);

        return Response<PagedResult<DoctorDto>>.SuccessResponse(new PagedResult<DoctorDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = parameters.PageNumber,
            PageSize = parameters.PageSize
        });
    }

    public async Task<Response<DoctorDetailsDto>> GetDoctorByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var profile = await _unitOfWork.Repository<Doctor>().Query()
            .Include(p => p.User)
            .Include(p => p.Schedules)
                .ThenInclude(s => s.Appointment)  // جلب الحجز المرتبط
            .Include(p => p.Department)
                .ThenInclude(d => d.Specialty)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (profile == null)
            return Response<DoctorDetailsDto>.FailureResponse("Doctor not found.");

        var today = DateTime.Today;

        var availabilities = profile.Schedules
            .Where(s => s.ScheduleStatus == ScheduleStatus.Avaliable && s.Day.Date >= today.Date)
            .Select(s => new AvailabilitySlotDto
            {
                Id = s.Id,
                Date = s.Day,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                // الموعد متاح إذا لم يكن هناك حجز، أو الحجز ملغي/مكتمل
                IsAvailable = s.Appointment == null ||
                               (s.Appointment.Status != AppointmentStatus.Canceled &&
                                s.Appointment.Status != AppointmentStatus.Completed &&
                                s.Appointment.Status != AppointmentStatus.Confirmed) 
                                
            })
            .OrderBy(a => a.Date)
            .ThenBy(a => a.StartTime)
            .ToList();

        var dto = new DoctorDetailsDto
        {
            ProfileId = profile.Id,
            FullName = profile.User?.FullName ?? "Unknown Doctor",
            SpecialtyName = profile.Department.Specialty?.Name ?? "General",
            ConsultationFee = profile.ConsultationFee,
            YearsOfExcperience = profile.ExperienceYears,
            Bio = profile.Bio ?? string.Empty,
            Rating = await _unitOfWork.Repository<Review>().Query()
                        .Where(r => r.DoctorProfileId == id)
                        .AverageAsync(r => r.Rating),
            Availabilities = availabilities
        };

        return Response<DoctorDetailsDto>.SuccessResponse(dto);
    }
}
