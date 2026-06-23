using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace Clinic_System;

public class PatientService : IPatientService
{
    private readonly IUnitOfWork _unitOfWork;
   
    public PatientService(IUnitOfWork unitOfWork )
    {
       
        _unitOfWork = unitOfWork;
    }
    public async Task<Response<Patient>> GetPatientByUserId(string userId)
    {
      var result = await _unitOfWork.Repository<Patient>().Query().Where(p => p.UserId == userId).FirstOrDefaultAsync();
        if (result is null)
            return Response<Patient>.FailureResponse("No patient with this userID");

        return Response<Patient>.SuccessResponse(result);
    }

    public async Task<Response<bool>> UpdatePatientByUserId(string userId, string NewMedicalHistory )
    {
       var patient  = await  _unitOfWork.Repository<Patient>().Query().Where(p => p.UserId == userId).FirstOrDefaultAsync();
        if (patient is null)
            return Response<bool>.FailureResponse("Patient Not Found");
        patient!.MedicalHistory = NewMedicalHistory;
        _unitOfWork.Repository<Patient>().Update(patient);
        await _unitOfWork.SaveChangesAsync();

        return Response<bool>.SuccessResponse(true);

        
    }
}
