using System.ComponentModel.DataAnnotations;
using BusTicket.Contracts.Auth;
using static BusTicket.Contracts.Common.ContractLimits;

namespace BusTicket.Web.Auth;

// Form models for EditForm + DataAnnotationsValidator. Blazor's validator reads attributes from properties,
// not from record constructor parameters, so the forms are classes; the limits come from the shared contract.

public sealed class LoginForm
{
    [Required(ErrorMessage = "E-posta gerekli.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(EmailMaxLength, ErrorMessage = "E-posta en fazla {1} karakter olabilir.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parola gerekli.")]
    [StringLength(PasswordMaxLength, ErrorMessage = "Parola en fazla {1} karakter olabilir.")]
    public string Password { get; set; } = string.Empty;

    public LoginRequest ToRequest() => new(Email.Trim(), Password);
}

public sealed class RegisterForm
{
    [Required(ErrorMessage = "Ad soyad gerekli.")]
    [StringLength(PersonNameMaxLength, MinimumLength = PersonNameMinLength, ErrorMessage = "Ad soyad {2}-{1} karakter olmalı.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta gerekli.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(EmailMaxLength, ErrorMessage = "E-posta en fazla {1} karakter olabilir.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parola gerekli.")]
    [StringLength(PasswordMaxLength, MinimumLength = PasswordMinLength, ErrorMessage = "Parola {2}-{1} karakter olmalı.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parolayı tekrar girin.")]
    [Compare(nameof(Password), ErrorMessage = "Parolalar eşleşmiyor.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public RegisterRequest ToRequest() => new(Email.Trim(), Password, FullName.Trim());
}

public sealed class ChangePasswordForm
{
    [Required(ErrorMessage = "Mevcut parola gerekli.")]
    [StringLength(PasswordMaxLength, ErrorMessage = "Parola en fazla {1} karakter olabilir.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni parola gerekli.")]
    [StringLength(PasswordMaxLength, MinimumLength = PasswordMinLength, ErrorMessage = "Yeni parola {2}-{1} karakter olmalı.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni parolayı tekrar girin.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Parolalar eşleşmiyor.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;

    public ChangePasswordRequest ToRequest() => new(CurrentPassword, NewPassword);
}

/// <summary>Where to go after signing in. Only local paths are honoured (no open redirect).</summary>
public static class ReturnUrl
{
    public static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url)
        && url[0] == '/'
        && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'))
        && !url.Any(char.IsControl);

    public static string Sanitize(string? url) => IsLocal(url) ? url! : "/";
}
