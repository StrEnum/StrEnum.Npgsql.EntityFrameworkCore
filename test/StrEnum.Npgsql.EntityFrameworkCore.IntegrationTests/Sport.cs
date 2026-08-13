namespace StrEnum.Npgsql.EntityFrameworkCore.IntegrationTests;

public class Sport : StringEnum<Sport>
{
    public static readonly Sport RoadCycling = Define("ROAD_CYCLING");
    public static readonly Sport MountainBiking = Define("MTB");
    public static readonly Sport TrailRunning = Define("TRAIL_RUNNING");
}

public class Race
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public Sport Sport { get; set; } = null!;
}

/// <summary>
/// A national record, keyed on the composite of the sport and the year it was set.
/// </summary>
public class NationalRecord
{
    public Sport Sport { get; set; } = null!;
    public int Year { get; set; }
    public string Athlete { get; set; } = "";
}
