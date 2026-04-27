using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.UnitTests;

public class ModelBuilderExtensionsTests
{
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

    private class UncachedModelKeyFactory : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => Guid.NewGuid();
    }

    private class RaceContext : DbContext
    {
        private readonly Action<ModelBuilder>? _customize;

        public DbSet<Race> Races => Set<Race>();

        public RaceContext(Action<ModelBuilder>? customize = null) => _customize = customize;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder
                .UseNpgsql("Host=localhost;Database=tests")
                .UseStringEnums()
                .ReplaceService<IModelCacheKeyFactory, UncachedModelKeyFactory>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Race>();
            _customize?.Invoke(modelBuilder);
        }

        public IModel DesignTimeModel => this.GetService<IDesignTimeModel>().Model;
    }

    [Fact]
    public void HasPostgresStringEnum_RegistersEnumWithLabelsFromMembers()
    {
        using var context = new RaceContext(b => b.HasPostgresStringEnum<Sport>());

        var pgEnum = context.DesignTimeModel.GetPostgresEnums().Single();

        pgEnum.Name.Should().Be("sport");
        pgEnum.Schema.Should().BeNull();
        pgEnum.Labels.Should().Equal("ROAD_CYCLING", "MTB", "TRAIL_RUNNING");
    }

    [Fact]
    public void HasPostgresStringEnum_UsesProvidedNameAndSchema()
    {
        using var context = new RaceContext(b => b.HasPostgresStringEnum<Sport>("sport_kind", "races"));

        var pgEnum = context.DesignTimeModel.GetPostgresEnums().Single();

        pgEnum.Name.Should().Be("sport_kind");
        pgEnum.Schema.Should().Be("races");
    }

    [Fact]
    public void MapStringEnumAsPostgresEnum_SetsTheColumnTypeOnMatchingProperties()
    {
        using var context = new RaceContext(b => b.MapStringEnumAsPostgresEnum<Sport>());

        var sportProperty = context.DesignTimeModel.FindEntityType(typeof(Race))!.FindProperty(nameof(Race.Sport))!;

        sportProperty.GetColumnType().Should().Be("sport");
    }

    [Fact]
    public void MapStringEnumAsPostgresEnum_QualifiesColumnTypeWithSchema()
    {
        using var context = new RaceContext(b => b.MapStringEnumAsPostgresEnum<Sport>("sport", "races"));

        var sportProperty = context.DesignTimeModel.FindEntityType(typeof(Race))!.FindProperty(nameof(Race.Sport))!;

        sportProperty.GetColumnType().Should().Be("races.sport");
    }

    public class Stage
    {
        public Dictionary<int, long>? Splits { get; set; }
    }

    public class Schedule
    {
        public List<Stage> Stages { get; set; } = new();
    }

    public class Tournament
    {
        public Guid Id { get; set; }
        public Schedule Schedule { get; set; } = new();
        public Sport Sport { get; set; } = null!;
    }

    private sealed class DictionaryToStringConverter : ValueConverter<Dictionary<int, long>?, string>
    {
        public DictionaryToStringConverter()
            : base(d => "", s => new Dictionary<int, long>())
        {
        }
    }

    private sealed class TournamentContext : DbContext
    {
        public DbSet<Tournament> Tournaments => Set<Tournament>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder
                .UseNpgsql("Host=localhost;Database=tests")
                .UseStringEnums()
                .ReplaceService<IModelCacheKeyFactory, UncachedModelKeyFactory>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Walker call FIRST, before the entity is configured — matches the failing consumer order.
            modelBuilder.MapStringEnumAsPostgresEnum<Sport>();

            modelBuilder.Entity<Tournament>(t =>
            {
                t.ComplexProperty(x => x.Schedule, schedule =>
                {
                    schedule.ToJson("schedule");
                    schedule.ComplexCollection(s => s.Stages, stage =>
                    {
                        stage.Property(s => s.Splits).HasConversion(new DictionaryToStringConverter());
                    });
                });
            });
        }

        public IModel DesignTimeModel => this.GetService<IDesignTimeModel>().Model;
    }

    [Fact]
    public void MapStringEnumAsPostgresEnum_DoesNotProbeCustomConvertedComplexCollectionProperties()
    {
        using var context = new TournamentContext();

        var act = () => context.DesignTimeModel;

        act.Should().NotThrow();
    }
}
