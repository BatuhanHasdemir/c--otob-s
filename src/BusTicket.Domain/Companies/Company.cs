using BusTicket.Domain.Common;

namespace BusTicket.Domain.Companies;

/// <summary>
/// A bus company. An inactive company is closed: its admins cannot sign in and (from phase 3) its
/// trips are neither listed nor sold. Companies are never deleted.
/// </summary>
public sealed class Company
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 100;

    private Company()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Case-insensitive uniqueness key of <see cref="Name"/> (Turkish casing).</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public static Company Create(string name)
    {
        var company = new Company { Id = Guid.CreateVersion7(), IsActive = true };
        company.Rename(name);
        return company;
    }

    public void Rename(string name)
    {
        Name = TextNormalizer.RequireName(name, NameMinLength, NameMaxLength, "invalid_company_name");
        NormalizedName = TextNormalizer.NormalizeName(Name);
    }

    /// <summary>Returns true when the company was active and is now closed.</summary>
    public bool Deactivate()
    {
        var wasActive = IsActive;
        IsActive = false;
        return wasActive;
    }

    public void Activate() => IsActive = true;
}
