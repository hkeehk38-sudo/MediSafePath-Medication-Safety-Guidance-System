using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace MediCare.Services.AdminAccounts;

public sealed record AdminAccountDto(
    Guid UserId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime CreatedAtUtc,
    bool IsCurrentUser);

public sealed record CreateAdminResultDto(
    AdminAccountDto Admin,
    bool InvitationEmailSent);

public sealed class CreateAdminRequest
{
    [Required]
    [StringLength(160, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;
}

public interface IAdminAccountService
{
    Task<ServiceResult<IReadOnlyList<AdminAccountDto>>> GetAdminsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CreateAdminResultDto>> CreateAdminAsync(
        Guid creatorUserId,
        CreateAdminRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminAccountDto>> SetActiveAsync(
        Guid actorUserId,
        Guid targetUserId,
        bool isActive,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}

public sealed class AdminAccountService : IAdminAccountService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuthEmailSender _emailSender;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<AdminAccountService> _logger;

    public AdminAccountService(
        UserManager<ApplicationUser> userManager,
        IAuthEmailSender emailSender,
        IAuditLogService auditLogService,
        ILogger<AdminAccountService> logger)
    {
        _userManager = userManager;
        _emailSender = emailSender;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<ServiceResult<IReadOnlyList<AdminAccountDto>>> GetAdminsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var admins = await _userManager.GetUsersInRoleAsync(MediCareRoles.Admin);

        IReadOnlyList<AdminAccountDto> list = admins
            .OrderBy(a => a.FullName)
            .Select(a => Map(a, currentUserId))
            .ToList();

        return ServiceResult<IReadOnlyList<AdminAccountDto>>.Success(list);
    }

    public async Task<ServiceResult<CreateAdminResultDto>> CreateAdminAsync(
        Guid creatorUserId,
        CreateAdminRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var email = (request.Email ?? string.Empty).Trim();
        var fullName = (request.FullName ?? string.Empty).Trim();

        if (email.Length == 0 || fullName.Length < 2)
        {
            return ServiceResult<CreateAdminResultDto>.Failure(
                ServiceError.ValidationFailed,
                "Full name and email are required.");
        }

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            return ServiceResult<CreateAdminResultDto>.Failure(
                ServiceError.Conflict,
                "An account with this email already exists.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = fullName,
            IsActive = true,
            EmailConfirmed = true,   
            LockoutEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(
            user,
            GenerateTemporaryPassword());

        if (!createResult.Succeeded)
        {
            return ServiceResult<CreateAdminResultDto>.Failure(
                ServiceError.ValidationFailed,
                FormatErrors(createResult));
        }

        var roleResult = await _userManager.AddToRoleAsync(user, MediCareRoles.Admin);

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user); 

            return ServiceResult<CreateAdminResultDto>.Failure(
                ServiceError.ValidationFailed,
                FormatErrors(roleResult));
        }

        await _auditLogService.LogAsync(
            creatorUserId,
            "Admin.Created",
            nameof(ApplicationUser),
            user.Id.ToString(),
            null,
            ipAddress,
            null,
            cancellationToken);

        var invitationSent = false;

        try
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);

            await _emailSender.SendPasswordResetAsync(
                user.Email!,
                user.FullName,
                token,
                cancellationToken);

            invitationSent = true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Failed to send the admin invitation email to user {UserId}",
                user.Id);
        }

        return ServiceResult<CreateAdminResultDto>.Success(
            new CreateAdminResultDto(Map(user, creatorUserId), invitationSent));
    }

    public async Task<ServiceResult<AdminAccountDto>> SetActiveAsync(
        Guid actorUserId,
        Guid targetUserId,
        bool isActive,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (!isActive && targetUserId == actorUserId)
        {
            return ServiceResult<AdminAccountDto>.Failure(
                ServiceError.Conflict,
                "You cannot deactivate your own account.");
        }

        var user = await _userManager.FindByIdAsync(targetUserId.ToString());

        if (user is null ||
            !await _userManager.IsInRoleAsync(user, MediCareRoles.Admin))
        {
            return ServiceResult<AdminAccountDto>.Failure(
                ServiceError.NotFound,
                "Administrator was not found.");
        }

        if (user.IsActive == isActive)
        {
            return ServiceResult<AdminAccountDto>.Failure(
                ServiceError.Conflict,
                isActive
                    ? "The account is already active."
                    : "The account is already inactive.");
        }

        if (!isActive)
        {
            var admins = await _userManager.GetUsersInRoleAsync(MediCareRoles.Admin);

            if (!admins.Any(a => a.IsActive && a.Id != user.Id))
            {
                return ServiceResult<AdminAccountDto>.Failure(
                    ServiceError.Conflict,
                    "At least one active administrator must remain.");
            }
        }

        user.IsActive = isActive;

        var updateResult = await _userManager.UpdateAsync(user);

        if (!updateResult.Succeeded)
        {
            return ServiceResult<AdminAccountDto>.Failure(
                ServiceError.Conflict,
                FormatErrors(updateResult));
        }

        await _auditLogService.LogAsync(
            actorUserId,
            isActive ? "Admin.Activated" : "Admin.Deactivated",
            nameof(ApplicationUser),
            user.Id.ToString(),
            null,
            ipAddress,
            null,
            cancellationToken);

        return ServiceResult<AdminAccountDto>.Success(Map(user, actorUserId));
    }

    private static AdminAccountDto Map(ApplicationUser user, Guid currentUserId)
    {
        return new AdminAccountDto(
            user.Id,
            user.FullName,
            user.Email ?? string.Empty,
            user.IsActive,
            user.CreatedAtUtc,
            user.Id == currentUserId);
    }

    private static string FormatErrors(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(e => e.Description));

    private static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%^&*";
        const string all = upper + lower + digits + symbols;

        var chars = new List<char>
        {
            Pick(upper), Pick(lower), Pick(digits), Pick(symbols)
        };

        for (var i = 0; i < 20; i++)
        {
            chars.Add(Pick(all));
        }

        return new string(
            chars.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray());
    }

    private static char Pick(string set) =>
        set[RandomNumberGenerator.GetInt32(set.Length)];
}