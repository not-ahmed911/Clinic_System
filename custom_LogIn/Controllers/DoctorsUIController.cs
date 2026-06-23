using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Clinic_System;

public class DoctorsUIController : Controller
{
    private readonly IDoctorService _doctorService;
    private readonly IReviewService _reviewService;
    private readonly IDepartmentService _departmentService;

    public DoctorsUIController(IDoctorService doctorService, IReviewService reviewService, IDepartmentService departmentService)
    {
        _doctorService = doctorService;
        _reviewService = reviewService;
        _departmentService = departmentService;
    }

    [Route("doctors")]
    public async Task<IActionResult> Index(int? specialtyId, string? name, decimal? maxPrice, int pageNumber = 1, int pageSize = 10)
    {
        var spectialtiesResult = await _departmentService.GetAllSpecialtiesAsync();
     
        var pagination = new PaginationParameters { PageNumber = pageNumber, PageSize = pageSize };
        var result = await _doctorService.SearchDoctorsAsync(specialtyId, name, maxPrice, pagination, HttpContext.RequestAborted);
        ViewData["Specialty"] = specialtyId;
        ViewData["Name"] = name;
        ViewData["MaxPrice"] = maxPrice;
        var model = new DoctorIndexVM
        {
            Specialties = spectialtiesResult.Data!,
            Doctors = result.Data!,
             SelectedSpecialtyId = specialtyId
        };
        return View(model);
    }

    [Route("doctors/{id}")]
    public async Task<IActionResult> Details(int id, int pageNumber = 1, int pageSize = 5)
    {
        var doctorResult = await _doctorService.GetDoctorByIdAsync(id, HttpContext.RequestAborted);
        if (!doctorResult.Success) return NotFound();

        // جلب التعليقات مع الترقيم
        var reviewsPaged = await _reviewService.GetDoctorReviewsAsync(id, new PaginationParameters
        {
            PageNumber = pageNumber,
            PageSize = pageSize
        });

        ViewData["ReviewsPaged"] = reviewsPaged.Data; // من نوع PagedResult<ReviewDto>

        return View(doctorResult.Data);
    }

    [HttpPost]
    [Authorize(Roles = "Patient")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview(CreateReviewDto dto, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var result = await _reviewService.AddReviewAsync(dto, userId!, cancellationToken);

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            return RedirectToAction("Details", "DoctorsUI", new { id = dto.DoctorId });
        }
        
        TempData["Success"] = "Review added successfully";
        return RedirectToAction("Details", "DoctorsUI", new { id = dto.DoctorId });
    }
}
