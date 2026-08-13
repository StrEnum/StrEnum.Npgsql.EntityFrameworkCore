using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StrEnum.Npgsql;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.IntegrationTests;

/// <summary>
/// Verifies that a string enum mapped to a native Postgres enum can take part in a composite primary
/// key. EF Core orders key values internally, so it rejects key types that aren't comparable:
/// <c>Property 'NationalRecord.Sport' cannot be used as a key because it has type 'Sport' which does
/// not implement 'IComparable&lt;T&gt;', 'IComparable' or 'IStructuralComparable'</c>. StrEnum 2.1.0
/// added those interfaces to <see cref="StringEnum{TEnum}"/>, which is what lets the model below
/// validate. A value converter would sidestep the check by comparing the provider type instead, so a
/// native enum column is the only way to exercise it.
/// </summary>
public class CompositePrimaryKeyTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public CompositePrimaryKeyTests(PostgresFixture postgres) => _postgres = postgres;

    private class RecordsContext : DbContext
    {
        private readonly NpgsqlDataSource _dataSource;

        public DbSet<NationalRecord> NationalRecords => Set<NationalRecord>();

        public RecordsContext(NpgsqlDataSource dataSource) => _dataSource = dataSource;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder
                .UseNpgsql(_dataSource)
                .UseStringEnums()
                .UseStringEnumsAsPostgresEnums();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<NationalRecord>()
                .HasKey(r => new { r.Sport, r.Year });

            modelBuilder.MapStringEnumAsPostgresEnum<Sport>();
        }
    }

    private RecordsContext CreateContext(NpgsqlDataSource dataSource) => new(dataSource);

    private NpgsqlDataSource CreateDataSource()
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(_postgres.ConnectionString);
        dataSourceBuilder.MapStringEnum<Sport>();

        return dataSourceBuilder.Build();
    }

    [Fact]
    public async Task Builds_a_composite_primary_key_that_includes_a_string_enum()
    {
        await using var dataSource = CreateDataSource();
        await using var context = CreateContext(dataSource);

        var primaryKey = context.Model.FindEntityType(typeof(NationalRecord))!.FindPrimaryKey()!;

        primaryKey.Properties.Select(p => p.Name).Should().Equal(nameof(NationalRecord.Sport), nameof(NationalRecord.Year));

        var sportProperty = primaryKey.Properties.First();

        // The property is mapped straight onto the Postgres enum, with no value converter in play.
        sportProperty.ClrType.Should().Be<Sport>();
        sportProperty.GetValueConverter().Should().BeNull();
        sportProperty.GetColumnType().Should().Be("sport");
    }

    [Fact]
    public async Task Round_trips_a_row_keyed_on_a_native_postgres_enum()
    {
        await using var dataSource = CreateDataSource();

        await using (var seedContext = CreateContext(dataSource))
        {
            await seedContext.Database.EnsureCreatedAsync();

            seedContext.NationalRecords.AddRange(
                new NationalRecord { Sport = Sport.TrailRunning,   Year = 2024, Athlete = "Olha Bilyk" },
                new NationalRecord { Sport = Sport.RoadCycling,    Year = 2024, Athlete = "Andrii Kovalenko" },
                new NationalRecord { Sport = Sport.MountainBiking, Year = 2025, Athlete = "Yana Melnyk" });

            await seedContext.SaveChangesAsync();
        }

        // Look the row up by the composite key, which is the path that orders key values internally.
        await using (var updateContext = CreateContext(dataSource))
        {
            var record = await updateContext.NationalRecords.FindAsync(Sport.RoadCycling, 2024);

            record!.Athlete.Should().Be("Andrii Kovalenko");

            record.Athlete = "Andrii Kovalenko-Shevchenko";

            await updateContext.SaveChangesAsync();
        }

        await using var queryContext = CreateContext(dataSource);

        var records = await queryContext.NationalRecords
            .Where(r => r.Year == 2024)
            .ToArrayAsync();

        records.Should().HaveCount(2);
        records.Single(r => r.Sport == Sport.RoadCycling).Athlete.Should().Be("Andrii Kovalenko-Shevchenko");
        records.Single(r => r.Sport == Sport.TrailRunning).Athlete.Should().Be("Olha Bilyk");
    }

    [Fact]
    public async Task Distinguishes_rows_that_share_a_year_but_differ_by_string_enum()
    {
        await using var dataSource = CreateDataSource();
        await using var context = CreateContext(dataSource);

        await context.Database.EnsureCreatedAsync();

        context.NationalRecords.AddRange(
            new NationalRecord { Sport = Sport.TrailRunning,   Year = 2026, Athlete = "Olha Bilyk" },
            new NationalRecord { Sport = Sport.MountainBiking, Year = 2026, Athlete = "Yana Melnyk" });

        await context.SaveChangesAsync();

        context.ChangeTracker.Clear();

        var trailRunningRecord = await context.NationalRecords.FindAsync(Sport.TrailRunning, 2026);
        var mountainBikingRecord = await context.NationalRecords.FindAsync(Sport.MountainBiking, 2026);

        trailRunningRecord!.Athlete.Should().Be("Olha Bilyk");
        mountainBikingRecord!.Athlete.Should().Be("Yana Melnyk");
    }
}
