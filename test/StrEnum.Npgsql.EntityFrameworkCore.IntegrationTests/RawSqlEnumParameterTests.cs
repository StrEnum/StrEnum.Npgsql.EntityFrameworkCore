using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StrEnum.Npgsql;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.IntegrationTests;

/// <summary>
/// Verifies that <see cref="StringEnum{TEnum}"/> parameters bind to native Postgres enum columns on
/// the raw-SQL path — <c>DatabaseFacade.ExecuteSqlRawAsync(sql, object[])</c> — where EF Core has
/// no property metadata to carry the column type. Without the
/// <see cref="Internal.StringEnumPgTypeRegistry"/> fallback, EF would fall through to
/// <c>NpgsqlStringTypeMapping</c>, pin the parameter to <c>NpgsqlDbType.Text</c>, and the server
/// would reject the UPDATE with <c>42804: column "x" is of type sport but expression is of type
/// text</c>.
/// </summary>
public class RawSqlEnumParameterTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public RawSqlEnumParameterTests(PostgresFixture postgres) => _postgres = postgres;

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
                // Pre-register the enum so the type-mapping cache resolves it on the
                // raw-SQL parameter path, where EF has no property metadata to drive the lookup.
                .UseStringEnumsAsPostgresEnums(r => r.MapStringEnum<Sport>());
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Race>();
            modelBuilder.MapStringEnumAsPostgresEnum<Sport>();
        }
    }

    [Fact]
    public async Task Binds_a_string_enum_parameter_in_ExecuteSqlRawAsync()
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(_postgres.ConnectionString);
        dataSourceBuilder.MapStringEnum<Sport>();

        await using var dataSource = dataSourceBuilder.Build();
        await using var context = new RaceContext(dataSource);

        await context.Database.EnsureCreatedAsync();

        var raceId = Guid.NewGuid();
        context.Races.Add(new Race { Id = raceId, Name = "Cape Epic", Sport = Sport.RoadCycling });
        await context.SaveChangesAsync();

        // Raw SQL update — passes the Sport value as a plain object parameter. EF's raw-SQL pipeline
        // looks up a type mapping by CLR type alone; the registry fallback supplies the store type
        // ("sport"), letting Npgsql bind by OID instead of falling through to text.
        var rowsAffected = await context.Database.ExecuteSqlRawAsync(
            "UPDATE \"Races\" SET \"Sport\" = {0} WHERE \"Id\" = {1}",
            Sport.MountainBiking, raceId);

        rowsAffected.Should().Be(1);

        // Re-read with a fresh context so the change tracker doesn't mask a stale read.
        await using var verifyContext = new RaceContext(dataSource);
        var race = await verifyContext.Races.SingleAsync(r => r.Id == raceId);
        race.Sport.Should().Be(Sport.MountainBiking);
    }
}
