
using Microsoft.EntityFrameworkCore;

namespace Clinic_System;

public class PaymentService : IPaymentService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEmailService _emailService;
    private readonly IEmailTemplateService _emailTemplateService;

    public PaymentService(IUnitOfWork unitOfWork, IEmailService emailService, IEmailTemplateService emailTemplateService)
    {
        _emailTemplateService = emailTemplateService;
        _unitOfWork = unitOfWork;
        _emailService = emailService;
    }

    public async Task<Response<bool>> ConfirmPaymentAsync(
    string userId,
    int scheduleId,
    string sessionId,
    string paymentIntentId,
    decimal amount,
    CancellationToken cancellationToken = default)
    {
        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            // 1. Get Schedule
            var schedule = await _unitOfWork.Repository<Schedule>()
                .Query()
                .FirstOrDefaultAsync(s => s.Id == scheduleId, cancellationToken);

            if (schedule == null)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Response<bool>.FailureResponse("Schedule not found.");
            }

            if (schedule.ScheduleStatus == ScheduleStatus.NotAvaliable)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Response<bool>.FailureResponse("Schedule already booked.");
            }

            // 2. Get Patient
            var patientId = await _unitOfWork.Repository<Patient>()
                .Query()
                .Where(p => p.UserId == userId)
                .Select(p => p.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (patientId == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Response<bool>.FailureResponse("Patient not found.");
            }

            // 3. Idempotency check (avoid duplicate payment)
            var existingPayment = await _unitOfWork.Repository<Payment>()
                .Query()
                .FirstOrDefaultAsync(p => p.PaymentIntentId == paymentIntentId, cancellationToken);

            if (existingPayment != null)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Response<bool>.SuccessResponse(true, "Payment already processed.");
            }

            // 4. Create Appointment
            var appointment = new Appointment
            {
                ScheduleId = scheduleId,
                PatientId = patientId,
                DoctorId = schedule.DoctorId,
                Status = AppointmentStatus.Confirmed,
                IsPaid = true
            };

            await _unitOfWork.Repository<Appointment>().AddAsync(appointment, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken); // generate Appointment.Id

            // 5. Update schedule
            schedule.ScheduleStatus = ScheduleStatus.NotAvaliable;

            // 6. Create Payment
            var payment = new Payment
            {
                AppointmentId = appointment.Id,
                CheckoutSessionId = sessionId,
                PaymentIntentId = paymentIntentId,
                Amount = amount,
                Status = PaymentStatus.Completed,
                PaidAt = DateTime.UtcNow
            };

            await _unitOfWork.Repository<Payment>().AddAsync(payment, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            await _unitOfWork.CommitTransactionAsync();

            // 7. Send email (outside transaction safety)
            try
            {
                var template = await _emailTemplateService.GetTemplateAsync("PaymentConfirmation.html");

                template = template
                    .Replace("{{User}}", appointment.Patient?.User?.FullName ?? "")
                    .Replace("{{DoctorName}}", appointment.Doctor?.User?.FullName ?? "")
                    .Replace("{{AppointmentDate}}", DateTime.UtcNow.ToString())
                    .Replace("{{Amount}}", amount.ToString("N2"));

                await _emailService.SendEmailAsync(
                    appointment.Patient?.User?.Email!,
                    "Payment Confirmation",
                    template,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }

            return Response<bool>.SuccessResponse(true, "Payment confirmed successfully.");
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            return Response<bool>.FailureResponse($"Error: {ex.Message}");
        }
    }
}