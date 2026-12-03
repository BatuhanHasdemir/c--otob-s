using System.ComponentModel.DataAnnotations;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Fleet;
using static BusTicket.Contracts.Common.ContractLimits;

namespace BusTicket.Web.Management;

// Form models of the company and platform panels (EditForm + DataAnnotationsValidator, like the sign-in forms).
// The limits mirror the request contracts; the server validates again and owns every business rule.

public sealed class BusTypeNameForm
{
    [Required(ErrorMessage = "Otobüs tipi adı gerekli.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Ad {2}-{1} karakter olmalı.")]
    public string Name { get; set; } = string.Empty;
}

public sealed class BusForm
{
    [Required(ErrorMessage = "Plaka gerekli.")]
    [StringLength(16, MinimumLength = 4, ErrorMessage = "Plaka {2}-{1} karakter olmalı.")]
    public string PlateNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Otobüs tipini seçin.")]
    public Guid? BusTypeId { get; set; }

    public bool IsActive { get; set; } = true;

    public static BusForm FromBus(BusDto bus) => new()
    {
        PlateNumber = bus.PlateNumber,
        BusTypeId = bus.BusTypeId,
        IsActive = bus.IsActive,
    };

    public CreateBusRequest ToCreateRequest() => new(PlateNumber.Trim(), BusTypeId);

    public UpdateBusRequest ToUpdateRequest() => new(PlateNumber.Trim(), BusTypeId, IsActive);
}

public sealed class CompanyForm
{
    [Required(ErrorMessage = "Firma adı gerekli.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Firma adı {2}-{1} karakter olmalı.")]
    public string Name { get; set; } = string.Empty;

    public CreateCompanyRequest ToCreateRequest() => new(Name.Trim());
}

public sealed class CompanyAdminForm
{
    [Required(ErrorMessage = "E-posta gerekli.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(EmailMaxLength, ErrorMessage = "E-posta en fazla {1} karakter olabilir.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ad soyad gerekli.")]
    [StringLength(PersonNameMaxLength, MinimumLength = PersonNameMinLength, ErrorMessage = "Ad soyad {2}-{1} karakter olmalı.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "İlk parola gerekli.")]
    [StringLength(PasswordMaxLength, MinimumLength = PasswordMinLength, ErrorMessage = "Parola {2}-{1} karakter olmalı.")]
    public string Password { get; set; } = string.Empty;

    public CreateCompanyAdminRequest ToRequest() => new(Email.Trim(), FullName.Trim(), Password);
}
