using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.UnitTests;

public class PropertyBuilderExtensionsTests
{
    public class OutboundMessageStatus : StringEnum<OutboundMessageStatus>
    {
        public static readonly OutboundMessageStatus Pending = Define("PENDING");
        public static readonly OutboundMessageStatus Sent = Define("SENT");
    }

    public class OutboundMessage
    {
        public Guid Id { get; set; }
        public OutboundMessageStatus Status { get; set; } = null!;
    }

    private class UncachedModelKeyFactory : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => Guid.NewGuid();
    }

    private class SmsContext : DbContext
    {
        private readonly Action<ModelBuilder> _customize;
        public SmsContext(Action<ModelBuilder> customize) => _customize = customize;

        public DbSet<OutboundMessage> Messages => Set<OutboundMessage>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder
                .UseNpgsql("Host=localhost;Database=tests")
                .UseStringEnums()
                .ReplaceService<IModelCacheKeyFactory, UncachedModelKeyFactory>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder) => _customize(modelBuilder);

        public IModel DesignTimeModel => this.GetService<IDesignTimeModel>().Model;
    }

    [Fact]
    public void HasPostgresStringEnum_PicksUpSchemaFromModelLevelRegistration()
    {
        using var context = new SmsContext(b =>
        {
            b.HasPostgresStringEnum<OutboundMessageStatus>(schema: "sms");
            b.Entity<OutboundMessage>()
                .Property(m => m.Status)
                .HasPostgresStringEnum<OutboundMessageStatus>();
        });

        var statusProperty = context.DesignTimeModel
            .FindEntityType(typeof(OutboundMessage))!
            .FindProperty(nameof(OutboundMessage.Status))!;

        statusProperty.GetColumnType().Should().Be("sms.outbound_message_status");
    }

    [Fact]
    public void HasPostgresStringEnum_ExplicitSchemaArgumentWinsOverModelLevelRegistration()
    {
        using var context = new SmsContext(b =>
        {
            b.HasPostgresStringEnum<OutboundMessageStatus>(schema: "sms");
            b.Entity<OutboundMessage>()
                .Property(m => m.Status)
                .HasPostgresStringEnum<OutboundMessageStatus>(schema: "other");
        });

        var statusProperty = context.DesignTimeModel
            .FindEntityType(typeof(OutboundMessage))!
            .FindProperty(nameof(OutboundMessage.Status))!;

        statusProperty.GetColumnType().Should().Be("other.outbound_message_status");
    }

    [Fact]
    public void HasPostgresStringEnum_FallsBackToUnqualifiedNameWhenNoModelLevelRegistration()
    {
        using var context = new SmsContext(b =>
        {
            b.Entity<OutboundMessage>()
                .Property(m => m.Status)
                .HasPostgresStringEnum<OutboundMessageStatus>();
        });

        var statusProperty = context.DesignTimeModel
            .FindEntityType(typeof(OutboundMessage))!
            .FindProperty(nameof(OutboundMessage.Status))!;

        statusProperty.GetColumnType().Should().Be("outbound_message_status");
    }
}
