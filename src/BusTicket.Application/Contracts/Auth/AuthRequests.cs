using System.ComponentModel.DataAnnotations;

namespace BusTicket.Application.Contracts.Auth;

// Validation attributes sit on the positional parameters: ASP.NET Core rejects
// "property:"-targeted validation metadata on records.

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 10)] string Password,
    [Required, StringLength(100, MinimumLength = 2)] string FullName);

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128)] string Password);

public sealed record RefreshRequest(
    [Required, StringLength(128)] string RefreshToken);

public sealed record LogoutRequest(
    [Required, StringLength(128)] string RefreshToken);

public sealed record ChangePasswordRequest(
    [Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 10)] string NewPassword);
