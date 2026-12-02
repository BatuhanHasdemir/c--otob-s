using System.ComponentModel.DataAnnotations;
using static BusTicket.Contracts.Common.ContractLimits;

namespace BusTicket.Contracts.Auth;

// Validation attributes sit on the positional parameters: ASP.NET Core rejects
// "property:"-targeted validation metadata on records.

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(EmailMaxLength)] string Email,
    [Required, StringLength(PasswordMaxLength, MinimumLength = PasswordMinLength)] string Password,
    [Required, StringLength(PersonNameMaxLength, MinimumLength = PersonNameMinLength)] string FullName);

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(EmailMaxLength)] string Email,
    [Required, StringLength(PasswordMaxLength)] string Password);

public sealed record RefreshRequest(
    [Required, StringLength(RefreshTokenMaxLength)] string RefreshToken);

public sealed record LogoutRequest(
    [Required, StringLength(RefreshTokenMaxLength)] string RefreshToken);

public sealed record ChangePasswordRequest(
    [Required, StringLength(PasswordMaxLength)] string CurrentPassword,
    [Required, StringLength(PasswordMaxLength, MinimumLength = PasswordMinLength)] string NewPassword);
