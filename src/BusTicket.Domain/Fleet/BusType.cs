using BusTicket.Domain.Common;

namespace BusTicket.Domain.Fleet;

/// <summary>
/// A company's bus model with its seat layout template. Editing the template only affects trips
/// created afterwards: every trip copies the seats when it is created (snapshot, phase 3).
/// </summary>
public sealed class BusType : ICompanyOwned
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 50;

    private readonly List<BusTypeSeat> _seats = [];

    private BusType()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Case-insensitive uniqueness key of <see cref="Name"/> within the company.</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public IReadOnlyList<BusTypeSeat> Seats => _seats;

    public static BusType Create(Guid companyId, string name, IReadOnlyCollection<SeatDefinition> seats)
    {
        if (companyId == Guid.Empty)
        {
            throw new ArgumentException("Company id is required.", nameof(companyId));
        }

        var busType = new BusType { Id = Guid.CreateVersion7(), CompanyId = companyId };
        busType.Update(name, seats);
        return busType;
    }

    /// <summary>Renames the bus type and replaces its whole seat layout after validating it.</summary>
    public void Update(string name, IReadOnlyCollection<SeatDefinition> seats)
    {
        var cleanName = TextNormalizer.RequireName(name, NameMinLength, NameMaxLength, "invalid_bus_type_name");
        SeatLayout.EnsureValid(seats);

        Name = cleanName;
        NormalizedName = TextNormalizer.NormalizeName(cleanName);
        _seats.Clear();
        _seats.AddRange(seats
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Column)
            .Select(s => new BusTypeSeat(Id, s)));
    }
}

/// <summary>One seat of a <see cref="BusType"/> template.</summary>
public sealed class BusTypeSeat
{
    private BusTypeSeat()
    {
        // Used by EF Core.
    }

    internal BusTypeSeat(Guid busTypeId, SeatDefinition definition)
    {
        Id = Guid.CreateVersion7();
        BusTypeId = busTypeId;
        SeatNumber = definition.SeatNumber;
        Row = definition.Row;
        Column = definition.Column;
        AdjacentSeatNumber = definition.AdjacentSeatNumber;
    }

    public Guid Id { get; private set; }

    public Guid BusTypeId { get; private set; }

    public int SeatNumber { get; private set; }

    public int Row { get; private set; }

    public int Column { get; private set; }

    public int? AdjacentSeatNumber { get; private set; }
}
