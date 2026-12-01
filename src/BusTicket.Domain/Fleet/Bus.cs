using BusTicket.Domain.Common;

namespace BusTicket.Domain.Fleet;

/// <summary>A physical bus of a company. Inactive buses cannot be assigned to new trips (phase 3).</summary>
public sealed class Bus : ICompanyOwned
{
    private Bus()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>Normalized compact plate, unique across the whole system (see <see cref="PlateNumbers"/>).</summary>
    public string PlateNumber { get; private set; } = string.Empty;

    public Guid BusTypeId { get; private set; }

    public bool IsActive { get; private set; }

    public static Bus Create(Guid companyId, string plateNumber, BusType busType)
    {
        if (companyId == Guid.Empty)
        {
            throw new ArgumentException("Company id is required.", nameof(companyId));
        }

        var bus = new Bus { Id = Guid.CreateVersion7(), CompanyId = companyId, IsActive = true };
        bus.Update(plateNumber, busType, isActive: true);
        return bus;
    }

    public void Update(string plateNumber, BusType busType, bool isActive)
    {
        ArgumentNullException.ThrowIfNull(busType);
        if (busType.CompanyId != CompanyId)
        {
            // A company can only use its own bus types; services report this as "not found".
            throw new DomainException("bus_type_of_another_company", "The bus type belongs to another company.");
        }

        PlateNumber = PlateNumbers.Normalize(plateNumber);
        BusTypeId = busType.Id;
        IsActive = isActive;
    }
}
