using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StrEnum.Npgsql;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.IntegrationTests;

/// <summary>
/// End-to-end EF Core round-trip against a native Postgres enum column. Exercises:
/// the data-source-level resolver from StrEnum.Npgsql, the type-mapping plugin from
/// StrEnum.Npgsql.EntityFrameworkCore, and the model-level <c>MapStringEnumAsPostgresEnum</c>
/// configuration.
/// </summary>
public class PostgresEnumRoundTripTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public PostgresEnumRoundTripTests(PostgresFixture postgres) => _postgres = postgres;

    private class RaceContext : DbContext
    {
        private readonly NpgsqlDataSource _dataSource;

        public DbSet<Race> Races => Set<Race>();

        public RaceContext(NpgsqlDataSource dataSource) => _dataSource = dataSource;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder
                .UseNpgsql(_dataSource)
                .UseStringEnums()
                .UseStringEnumsAsPostgresEnums();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Race>();
            modelBuilder.MapStringEnumAsPostgresEnum<Sport>();
        }
    }

    [Fact]
    public async Task Round_trips_a_native_postgres_enum_through_insert_and_query()
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(_postgres.ConnectionString);
        dataSourceBuilder.MapStringEnum<Sport>();

        await using var dataSource = dataSourceBuilder.Build();

        await using (var seedContext = new RaceContext(dataSource))
        {
            await seedContext.Database.EnsureCreatedAsync();

            seedContext.Races.AddRange(
                new Race { Id = Guid.NewGuid(), Name = "Chornohora Sky Marathon", Sport = Sport.TrailRunning },
                new Race { Id = Guid.NewGuid(), Name = "Cape Town Cycle Tour",    Sport = Sport.RoadCycling },
                new Race { Id = Guid.NewGuid(), Name = "Cape Epic",               Sport = Sport.MountainBiking });

            await seedContext.SaveChangesAsync();
        }

        await using var queryContext = new RaceContext(dataSource);

        var trailRuns = await queryContext.Races
            .Where(r => r.Sport == Sport.TrailRunning)
            .ToArrayAsync();

        trailRuns.Should().ContainSingle().Which.Name.Should().Be("Chornohora Sky Marathon");

        var cyclingSports = new[] { Sport.MountainBiking, Sport.RoadCycling };

        var cyclingRaces = await queryContext.Races
            .Where(r => cyclingSports.Contains(r.Sport))
            .ToArrayAsync();

        cyclingRaces.Should().HaveCount(2);
        cyclingRaces.Select(r => r.Name).Should().Contain(new[] { "Cape Town Cycle Tour", "Cape Epic" });
    }
}
