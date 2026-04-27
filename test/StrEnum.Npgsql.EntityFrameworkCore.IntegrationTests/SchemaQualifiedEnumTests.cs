using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StrEnum.Npgsql;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.IntegrationTests;

/// <summary>
/// Mirrors the README's "Customising the Postgres enum name and schema" example: the sport enum
/// lives in the <c>races</c> schema as <c>sport_kind</c>. Verifies that the schema set at the
/// model level propagates to the property-level <c>HasPostgresStringEnum</c> call (no schema arg)
/// and that the round-trip works against a real Postgres.
/// </summary>
public class SchemaQualifiedEnumTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public SchemaQualifiedEnumTests(PostgresFixture postgres) => _postgres = postgres;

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
            modelBuilder.HasDefaultSchema("races");

            modelBuilder.HasPostgresStringEnum<Sport>(name: "sport_kind", schema: "races");

            modelBuilder.Entity<Race>()
                .Property(r => r.Sport)
                .HasPostgresStringEnum<Sport>(name: "sport_kind"); // schema picked up from the model-level call
        }
    }

    [Fact]
    public async Task Round_trips_a_schema_qualified_postgres_enum_with_inherited_property_schema()
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(_postgres.ConnectionString);
        dataSourceBuilder.MapStringEnum<Sport>(name: "sport_kind", schema: "races");

        await using var dataSource = dataSourceBuilder.Build();

        await using (var seedContext = new RaceContext(dataSource))
        {
            await seedContext.Database.EnsureCreatedAsync();

            seedContext.Races.AddRange(
                new Race { Id = Guid.NewGuid(), Name = "Chornohora Sky Marathon", Sport = Sport.TrailRunning },
                new Race { Id = Guid.NewGuid(), Name = "Cape Epic",               Sport = Sport.MountainBiking });

            await seedContext.SaveChangesAsync();
        }

        await using var queryContext = new RaceContext(dataSource);

        var trailRuns = await queryContext.Races
            .Where(r => r.Sport == Sport.TrailRunning)
            .ToArrayAsync();

        trailRuns.Should().ContainSingle().Which.Name.Should().Be("Chornohora Sky Marathon");
    }
}
