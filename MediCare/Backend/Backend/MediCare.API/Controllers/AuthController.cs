using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Auth;
using MediCare.Services.DTOs.Doctors;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;
    private readonly IDoctorCertificateService _certificateService;

    public AuthController(
        IAuthService authService,
        IDoctorCertificateService certificateService)
    {
        _authService = authService;
        _certificateService = certificateService;
    }

    [HttpPost("register/patient")]
    [AllowAnonymous]
    [ProducesResponseType(
        typeof(RegistrationResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterPatient(
        RegisterPatientRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.RegisterPatientAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return StatusCode(
            StatusCodes.Status201Created,
            result.Data);
    }

    [HttpPost("register/doctor")]
    [AllowAnonymous]
    [ProducesResponseType(
        typeof(RegistrationResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterDoctor(
        RegisterDoctorRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.RegisterDoctorAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return StatusCode(
            StatusCodes.Status201Created,
            result.Data);
    }

    [HttpPost("register/doctor-with-certificates")]
    [AllowAnonymous]
    [RequestSizeLimit(25 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(RegistrationResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterDoctorWithCertificates(
        [FromForm] RegisterDoctorWithCertificatesForm form,
        CancellationToken cancellationToken)
    {
        if (form.GraduationCertificate is null || form.GraduationCertificate.Length == 0)
        {
            return BadRequest(new { message = "Graduation certificate file is required." });
        }

        if (form.ProfessionalCertificate is null || form.ProfessionalCertificate.Length == 0)
        {
            return BadRequest(new { message = "Professional & board certificate file is required." });
        }

        var registrationRequest = new RegisterDoctorRequest
        {
            FullName = form.FullName,
            Email = form.Email,
            PhoneNumber = form.PhoneNumber,
            Password = form.Password,
            ConfirmPassword = form.ConfirmPassword,
            LicenseNumber = form.LicenseNumber,
            Bio = form.Bio,
            City = form.City,
            ConsultationFee = form.ConsultationFee,
            SlotMinutes = form.SlotMinutes,
            SpecializationIds = form.SpecializationIds
        };

        await using var gradStream = form.GraduationCertificate.OpenReadStream();
        await using var profStream = form.ProfessionalCertificate.OpenReadStream();

        var result = await _certificateService.RegisterDoctorWithCertificatesAsync(
            registrationRequest,
            new CertificateFileInput(
                DoctorCertificateType.GraduationCertificate,
                gradStream,
                form.GraduationCertificate.FileName,
                form.GraduationCertificate.ContentType,
                form.GraduationCertificate.Length),
            new CertificateFileInput(
                DoctorCertificateType.ProfessionalBoardCertificate,
                profStream,
                form.ProfessionalCertificate.FileName,
                form.ProfessionalCertificate.ContentType,
                form.ProfessionalCertificate.Length),
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(
        typeof(LoginResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.LoginAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        var result = await _authService.ChangePasswordAsync(
            userId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return NoContent();
    }

    [HttpPost("confirm-email")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.ConfirmEmailAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return NoContent();
    }

    [HttpPost("resend-confirmation")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResendConfirmationEmail(
         ResendConfirmationRequest request,
         CancellationToken cancellationToken)
    {
        var result = await _authService.ResendConfirmationEmailAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(new
        {
            message = "If the account exists and is not confirmed, a confirmation email has been sent."
        });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.ForgotPasswordAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return NoContent();
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.ResetPasswordAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return NoContent();
    }

    public sealed class RegisterDoctorWithCertificatesForm
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
        public string LicenseNumber { get; set; } = string.Empty;
        public string? Bio { get; set; }
        public string City { get; set; } = string.Empty;
        public decimal ConsultationFee { get; set; }
        public short SlotMinutes { get; set; } = 30;
        public List<Guid> SpecializationIds { get; set; } = new();
        public IFormFile GraduationCertificate { get; set; } = null!;
        public IFormFile ProfessionalCertificate { get; set; } = null!;
    }
}