using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using StrEnum.Npgsql.EntityFrameworkCore.Internal;
using Xunit;

namespace StrEnum.Npgsql.EntityFrameworkCore.UnitTests;

/// <summary>
/// Contexts that register different Postgres enums must not share EF Core's internal service provider,
/// or one context's memoised type-mapping miss is served to the other.
/// </summary>
public class StrEnumNpgsqlOptionsExtensionTests
{
    public class Sport : StringEnum<Sport>
    {
        public static readonly Sport TrailRunning = Define("TRAIL_RUNNING");
    }

    public class Discipline : StringEnum<Discipline>
    {
        public static readonly Discipline Sprint = Define("SPRINT");
    }

    private static DbContextOptionsExtensionInfo InfoFor(Action<StringEnumPostgresEnumRegistrar>? configure)
    {
        var builder = new DbContextOptionsBuilder().UseStringEnumsAsPostgresEnums(configure);

        return builder.Options.FindExtension<StrEnumNpgsqlOptionsExtension>()!.Info;
    }

    [Fact]
    public void ShouldUseSameServiceProvider_GivenTheSameRegistrations_ShouldBeTrue()
    {
        var first = InfoFor(r => r.MapStringEnum<Sport>());
        var second = InfoFor(r => r.MapStringEnum<Sport>());

        first.ShouldUseSameServiceProvider(second).Should().BeTrue();
        first.GetServiceProviderHashCode().Should().Be(second.GetServiceProviderHashCode());
    }

    [Fact]
    public void ShouldUseSameServiceProvider_GivenDifferentRegistrations_ShouldBeFalse()
    {
        var registered = InfoFor(r => r.MapStringEnum<Sport>());
        var unregistered = InfoFor(configure: null);

        registered.ShouldUseSameServiceProvider(unregistered).Should().BeFalse();
        registered.GetServiceProviderHashCode().Should().NotBe(unregistered.GetServiceProviderHashCode());
    }

    [Fact]
    public void ShouldUseSameServiceProvider_GivenTheSameEnumUnderDifferentPostgresNames_ShouldBeFalse()
    {
        var plain = InfoFor(r => r.MapStringEnum<Sport>());
        var schemaQualified = InfoFor(r => r.MapStringEnum<Sport>(name: "sport_kind", schema: "races"));

        plain.ShouldUseSameServiceProvider(schemaQualified).Should().BeFalse();
        plain.GetServiceProviderHashCode().Should().NotBe(schemaQualified.GetServiceProviderHashCode());
    }

    [Fact]
    public void ShouldUseSameServiceProvider_GivenDifferentEnums_ShouldBeFalse()
    {
        var sport = InfoFor(r => r.MapStringEnum<Sport>());
        var discipline = InfoFor(r => r.MapStringEnum<Discipline>());

        sport.ShouldUseSameServiceProvider(discipline).Should().BeFalse();
        sport.GetServiceProviderHashCode().Should().NotBe(discipline.GetServiceProviderHashCode());
    }
}
