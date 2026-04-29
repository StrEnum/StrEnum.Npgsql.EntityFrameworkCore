using FluentAssertions;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using StrEnum.Npgsql.EntityFrameworkCore.Internal;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.UnitTests;

public class NpgsqlStringEnumTypeMappingSourcePluginTests
{
    public class Sport : StringEnum<Sport>
    {
        public static readonly Sport TrailRunning = Define("TRAIL_RUNNING");
    }

    public class UnregisteredEnum : StringEnum<UnregisteredEnum>
    {
        public static readonly UnregisteredEnum One = Define("ONE");
    }

    [Fact]
    public void FindMapping_ReturnsNpgsqlStringEnumTypeMapping_ForStringEnumWithStoreType()
    {
        var plugin = new NpgsqlStringEnumTypeMappingSourcePlugin();
        var info = new RelationalTypeMappingInfo(typeof(Sport), storeTypeName: "sport", unicode: null, size: null, precision: null, scale: null);

        var mapping = plugin.FindMapping(info);

        mapping.Should().NotBeNull();
        mapping!.ClrType.Should().Be<Sport>();
        mapping.StoreType.Should().Be("sport");
    }

    [Fact]
    public void FindMapping_FallsBackToRegistry_WhenStoreTypeIsMissing()
    {
        StringEnumPgTypeRegistry.Register(typeof(Sport), "races.sport_kind");

        var plugin = new NpgsqlStringEnumTypeMappingSourcePlugin();
        var info = new RelationalTypeMappingInfo(typeof(Sport));

        var mapping = plugin.FindMapping(info);

        mapping.Should().NotBeNull();
        mapping!.ClrType.Should().Be<Sport>();
        mapping.StoreType.Should().Be("races.sport_kind");
    }

    [Fact]
    public void FindMapping_ReturnsNull_WhenStoreTypeIsMissingAndNoRegistration()
    {
        var plugin = new NpgsqlStringEnumTypeMappingSourcePlugin();
        var info = new RelationalTypeMappingInfo(typeof(UnregisteredEnum));

        plugin.FindMapping(info).Should().BeNull();
    }

    [Fact]
    public void FindMapping_ReturnsNull_ForNonStringEnumClrType()
    {
        var plugin = new NpgsqlStringEnumTypeMappingSourcePlugin();
        var info = new RelationalTypeMappingInfo(typeof(string), storeTypeName: "sport", unicode: null, size: null, precision: null, scale: null);

        plugin.FindMapping(info).Should().BeNull();
    }

    [Fact]
    public void TypeMapping_HasExpectedClrTypeAndStoreType()
    {
        var mapping = new NpgsqlStringEnumTypeMapping<Sport>("sport");

        mapping.ClrType.Should().Be<Sport>();
        mapping.StoreType.Should().Be("sport");
    }

    [Fact]
    public void TypeMapping_GeneratesSqlLiteralWithExplicitCastToEnum()
    {
        var mapping = new NpgsqlStringEnumTypeMapping<Sport>("sport");

        var literal = mapping.GenerateSqlLiteral(Sport.TrailRunning);

        literal.Should().Be("'TRAIL_RUNNING'::sport");
    }
}
