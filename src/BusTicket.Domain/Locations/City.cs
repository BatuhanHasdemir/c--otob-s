namespace BusTicket.Domain.Locations;

/// <summary>
/// One of Turkey's 81 provinces. Reference data: seeded with the database and never edited
/// through the API. The id is the province's licence plate code (34 = İstanbul).
/// </summary>
public sealed class City
{
    public const int NameMaxLength = 50;

    private City()
    {
        // Used by EF Core.
    }

    public City(int plateCode, string name)
    {
        Id = plateCode;
        PlateCode = plateCode;
        Name = name;
    }

    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int PlateCode { get; private set; }
}
