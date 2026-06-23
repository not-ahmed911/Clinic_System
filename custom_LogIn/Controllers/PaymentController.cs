using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stripe;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Clinic_System;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : ControllerBase
{
    private readonly IStripePaymentService _stripePaymentService;
    private readonly IPaymentService _paymentService;
    private readonly IConfiguration _configuration;

    public PaymentsController(IStripePaymentService stripePaymentService, IPaymentService paymentService, IConfiguration configuration)
    {
        _stripePaymentService = stripePaymentService;
        _paymentService = paymentService;
        _configuration = configuration;
    }

    [Authorize(Roles = "Patient", AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
    [HttpPost("checkout/{scheduleId}")]
    public async Task<IActionResult> CreateCheckoutSession(int scheduleId)
    {
        try
        {
            string successUrl = $"{Request.Scheme}://{Request.Host}/payment-success?session_id={{CHECKOUT_SESSION_ID}}";
            string cancelUrl = $"{Request.Scheme}://{Request.Host}/payment-cancel";
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            var result = await _stripePaymentService.CreateCheckoutSessionAsync(userId!, scheduleId, successUrl, cancelUrl, HttpContext.RequestAborted);

            if (result.Success)
            {
                // إرجاع JSON يحتوي على رابط الدفع
                return Ok(new { url = result.Data });
            }

            return BadRequest(new { error = result.Message });
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            // سجل الخطأ (يفضل استخدام ILogger)
            return StatusCode(500, new { error = "An unexpected error occurred. Please try again." });
        }
    }





 







    [HttpPost("webhook")]
    public async Task<IActionResult> StripeWebhook()
    {
        var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync(HttpContext.RequestAborted);
        var stripeSignature = Request.Headers["Stripe-Signature"];
        var endpointSecret = _configuration["Stripe:WebhookSecret"];
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        try
        {
            var stripeEvent = EventUtility.ConstructEvent(json, stripeSignature, endpointSecret);

            if (stripeEvent.Type == "checkout.session.completed")
            {
                var session = stripeEvent.Data.Object as Stripe.Checkout.Session;
                if (session != null)
                {
                    // الآن ClientReferenceId هو ScheduleId
                    if (int.TryParse(session.ClientReferenceId, out int scheduleId))
                    {
                        decimal amount = (decimal)(session.AmountTotal ?? 0) / 100;
                        await _paymentService.ConfirmPaymentAsync(userId!, scheduleId, session.Id, session.PaymentIntentId ?? string.Empty, amount, HttpContext.RequestAborted);
                    }
                    else
                    {
                        // لو الـ ClientReferenceId مش رقم، سجل خطأ بس ماترميش Exception
                        // Stripe مش محتاج يعيد الإرسال لأن الداتا نفسها ناقصة
                    }
                }
            }

            return Ok();
        }
        catch (StripeException e)
        {
            // StripeException غالباً بسبب توقيع خاطئ – نرجع 400
            return BadRequest(e.Message);
        }
        catch (Exception ex)
        {
            // أي خطأ غير متوقع – سجله في الـ Logs وارجع 500 عشان Stripe يعيد المحاولة
            // لكن حاول تقلل الأخطاء قدر الإمكان
            return StatusCode(500, ex.Message);
        }
    }
}


