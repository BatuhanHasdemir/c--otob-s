using System.ComponentModel.DataAnnotations;

namespace BusTicket.Application.Contracts.Companies;

public sealed record CompanyDto(Guid Id, string Name, bool IsActive);

public sealed record CreateCompanyRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name);

/// <summary><c>IsActive</c> is nullable only so that a missing value is a 400 instead of an accidental deactivation.</summary>
public sealed record UpdateCompanyRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Required] bool? IsActive);

public sealed record CompanyAdminDto(Guid Id, string Email, string FullName, bool IsActive, DateTime CreatedAtUtc);

/// <summary>The initial password is chosen by the platform admin; the company admin can change it later.</summary>
public sealed record CreateCompanyAdminRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, StringLength(128, MinimumLength = 10)] string Password);
