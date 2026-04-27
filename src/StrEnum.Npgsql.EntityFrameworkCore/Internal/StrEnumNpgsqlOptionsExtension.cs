using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace StrEnum.Npgsql.EntityFrameworkCore.Internal;

/// <summary>
/// Adds <see cref="NpgsqlStringEnumTypeMappingSourcePlugin"/> to EF Core's service collection so
/// the type-mapping source consults it during property mapping resolution. Wired up via
/// <see cref="DbContextOptionsBuilderExtensions.UseStringEnumsAsPostgresEnums"/>.
/// </summary>
internal sealed class StrEnumNpgsqlOptionsExtension : IDbContextOptionsExtension
{
    private DbContextOptionsExtensionInfo? _info;

    public DbContextOptionsExtensionInfo Info => _info ??= new ExtensionInfo(this);

    public void ApplyServices(IServiceCollection services)
    {
        services.AddSingleton<IRelationalTypeMappingSourcePlugin, NpgsqlStringEnumTypeMappingSourcePlugin>();
    }

    public void Validate(IDbContextOptions options) { }

    private sealed class ExtensionInfo : DbContextOptionsExtensionInfo
    {
        public ExtensionInfo(IDbContextOptionsExtension extension) : base(extension) { }

        public override bool IsDatabaseProvider => false;

        public override string LogFragment => "using StrEnum.Npgsql ";

        public override int GetServiceProviderHashCode() => 0;

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) => other is ExtensionInfo;

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
        {
            debugInfo["StrEnum.Npgsql:UseStringEnumsAsPostgresEnums"] = "1";
        }
    }
}
