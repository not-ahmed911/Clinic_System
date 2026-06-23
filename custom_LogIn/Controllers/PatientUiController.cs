using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Clinic_System;

[Authorize(Roles ="Patient")]
public class PatientUiController : Controller
{
    private readonly IAppointmentService _appointmentService;
    private readonly UserManager<User> _userManager;
    private readonly IPatientService _patientService;
    private readonly IEmailService _emailService;
    private readonly IEmailTemplateService _emailTemplateService;

    public PatientUiController(IAppointmentService appointmentService, UserManager<User> userManager , IPatientService patientService, IEmailService emailService ,IEmailTemplateService emailTemplateService   )
    {
        _appointmentService = appointmentService;
        _userManager = userManager;
        _patientService = patientService;
        _emailTemplateService = emailTemplateService;
        _emailService = emailService;
    }
   
public async Task<IActionResult> Dashboard(int pageNumber = 1)
    {

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _appointmentService.GetPatientAppointmensAsync(userId!, new PaginationParameters { PageNumber = pageNumber, PageSize = 10 });
        PagedResult<AppointmentDto> Appointments = result.Data!;
        return View(Appointments);

       
    }
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        var patient = await _patientService.GetPatientByUserId(user!.Id);
        var vm = new UpdateProfileViewModel
        {
            FullName = user!.FullName,
            DateOfBirth = user.DateOfBirth,
            Email = user.Email
            
        };


        return View(vm);


    }
    [HttpPost]
    public async Task<IActionResult> Profile(UpdateProfileViewModel vm)
    {

        if (!ModelState.IsValid)
            return View(vm);

        var user = await _userManager.GetUserAsync(User);
        user!.FullName = vm.FullName;
        user.DateOfBirth = vm.DateOfBirth;

        user.Age = DateTime.Now.Year - vm.DateOfBirth.Year;

        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(vm);
        }
       

        var patientResult = await _patientService.UpdatePatientByUserId(user.Id, vm.MedicalHistory!);
        if(!patientResult.Success)
        {
            ModelState.AddModelError("", patientResult.Message);

            return View(vm);
        }

        return RedirectToAction(nameof(Profile));


    }


    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordVM vm)
    {
        if (!ModelState.IsValid)
            return View(vm);

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            ModelState.AddModelError("","did not change please try again");
            return View(vm);
        }
        var result = await _userManager.ChangePasswordAsync(
            user!,
            vm.CurrentPassword!,
            vm.NewPassword!);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(vm);
        }

        TempData["Success"] = "Password changed successfully";

        return RedirectToAction("Profile");
    }
    [HttpPost]
    public async Task<IActionResult> ChangeEmail(ChangeEmailViewModel vm)
    {
        var user = await _userManager.GetUserAsync(User);

        var token1 = await _userManager.GenerateChangeEmailTokenAsync(
            user!,
            vm.NewEmail);

        var result = await _userManager.ChangeEmailAsync(
            user!,
            vm.NewEmail,
            token1);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(vm);
        }

        user!.UserName = vm.NewEmail;

        await _userManager.UpdateAsync(user);
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = Uri.EscapeDataString(token);

        
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var confirmationLink = $"{baseUrl}/Account/ConfirmEmail?userId={user.Id}&token={encodedToken}";



        var emailBody = await _emailTemplateService.GetTemplateAsync(EmailTemplatesConstants.confirmationEmailTemplete);
        if (emailBody.IsNullOrEmpty())
        {
        }
        else
        {
            emailBody = emailBody.Replace("{{User}}", user.FullName);
            emailBody = emailBody.Replace("{{link}}", confirmationLink);
        }

       


       
            await _emailService.SendEmailAsync(user.Email!, "Email Confirmation", emailBody,CancellationToken.None);
       

        TempData["Success"] = "Email updated successfully please check your email to confirm it";

        return RedirectToAction("Logout","Account");
    }


}
