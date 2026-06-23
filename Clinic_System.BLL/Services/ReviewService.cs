
using Microsoft.EntityFrameworkCore;

namespace Clinic_System;

public class ReviewService : IReviewService
{
    private readonly IUnitOfWork _unitOfWork;

    public ReviewService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Response<bool>> AddReviewAsync(CreateReviewDto dto, string userId, CancellationToken cancellationToken)
    {
        var patientRepo = _unitOfWork.Repository<Patient>();
        var reviewRepo = _unitOfWork.Repository<Review>();
        var appointmentRepo = _unitOfWork.Repository<Appointment>();

        var patient = await patientRepo.Query()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        if (patient == null)
            return Response<bool>.FailureResponse("Patient not found");

        var hasAppointment = await appointmentRepo.Query()
            .AnyAsync(a => a.PatientId == patient.Id && a.DoctorId == dto.DoctorId, cancellationToken);

        if (!hasAppointment)
            return Response<bool>.FailureResponse("You can only review doctors you had appointments with");

        var alreadyReviewed = await reviewRepo.Query()
            .AnyAsync(r => r.PatientId == patient.Id && r.DoctorProfileId == dto.DoctorId, cancellationToken);

        //if (alreadyReviewed)
        //    return Response<bool>.FailureResponse("You already reviewed this doctor");

        var review = new Review
        {
            DoctorProfileId = dto.DoctorId,
            PatientId = patient.Id,
            Rating = dto.Rating,
            Comment = dto.Comment
        };

         await reviewRepo.AddAsync(review);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Response<bool>.SuccessResponse(true);
    }
    public async Task<Response<PagedResult<ReviewDto>>> GetDoctorReviewsAsync(int doctorProfileId, PaginationParameters parameters, CancellationToken cancellationToken = default)
    {
        var reviewRepo = _unitOfWork.Repository<Review>();

        var query = reviewRepo.Query()
            .Include(r => r.Patient)
            .ThenInclude(p => p.User)
            .Where(r => r.DoctorProfileId == doctorProfileId)
            .OrderByDescending(r => r.CreatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((parameters.PageNumber - 1) * parameters.PageSize)
                         .Take(parameters.PageSize)
                         .Select(r => new ReviewDto
                         {
                             Id = r.Id,
                             PatientName = r.Patient.User.FullName,
                             Rating = r.Rating,
                             Comment = r.Comment,
                             CreatedAt = r.CreatedAt
                         })
                         .ToListAsync(cancellationToken);

        return Response<PagedResult<ReviewDto>>.SuccessResponse(new PagedResult<ReviewDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = parameters.PageNumber,
            PageSize = parameters.PageSize
        });
    }
}
