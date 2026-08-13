using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace StrEnum.Npgsql.EntityFrameworkCore.Internal;

/// <summary>
/// Adds <see cref="NpgsqlStringEnumTypeMappingSourcePlugin"/> to EF Core's service collection so
/// the type-mapping source consults it during property mapping resolution. Wired up via
/// <see cref="DbContextOptionsBuilderExtensions.UseStringEnumsAsPostgresEnums"/>.
/// </summary>
/// <remarks>
/// Keyed on the enums registered through <see cref="StringEnumPostgresEnumRegistrar"/>. EF Core caches
/// one internal service provider — and one type-mapping cache — per service provider key, memoising the
/// first <c>FindMapping(typeof(TEnum), storeType: null)</c> miss. Contexts that registered an enum must
/// not share that cache with contexts that didn't, or the miss is served to both and raw-SQL parameters
/// fall back to <c>text</c>.
/// </remarks>
internal sealed class StrEnumNpgsqlOptionsExtension : IDbContextOptionsExtension
{
    private DbContextOptionsExtensionInfo? _info;

    public StrEnumNpgsqlOptionsExtension() : this(new Dictionary<string, string>())
    {
    }

    public StrEnumNpgsqlOptionsExtension(IReadOnlyDictionary<string, string> registrations)
    {
        Registrations = registrations;
    }

    public IReadOnlyDictionary<string, string> Registrations { get; }

    public DbContextOptionsExtensionInfo Info => _info ??= new ExtensionInfo(this);

    public void ApplyServices(IServiceCollection services)
    {
        services.AddSingleton<IRelationalTypeMappingSourcePlugin>(
            new NpgsqlStringEnumTypeMappingSourcePlugin(Registrations));
    }

    public void Validate(IDbContextOptions options) { }

    private sealed class ExtensionInfo : DbContextOptionsExtensionInfo
    {
        public ExtensionInfo(IDbContextOptionsExtension extension) : base(extension) { }

        private new StrEnumNpgsqlOptionsExtension Extension => (StrEnumNpgsqlOptionsExtension)base.Extension;

        public override bool IsDatabaseProvider => false;

        public override string LogFragment => "using StrEnum.Npgsql ";

        public override int GetServiceProviderHashCode()
        {
            var hashCode = new HashCode();

            foreach (var registration in Extension.Registrations)
            {
                hashCode.Add(registration.Key, StringComparer.Ordinal);
                hashCode.Add(registration.Value, StringComparer.Ordinal);
            }

            return hashCode.ToHashCode();
        }

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other)
        {
            if (other is not ExtensionInfo otherInfo)
                return false;

            var registrations = Extension.Registrations;
            var otherRegistrations = otherInfo.Extension.Registrations;

            if (registrations.Count != otherRegistrations.Count)
                return false;

            foreach (var registration in registrations)
            {
                if (!otherRegistrations.TryGetValue(registration.Key, out var otherPgTypeName)
                    || !string.Equals(registration.Value, otherPgTypeName, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
        {
            debugInfo["StrEnum.Npgsql:UseStringEnumsAsPostgresEnums"] = "1";

            foreach (var registration in Extension.Registrations)
            {
                debugInfo[$"StrEnum.Npgsql:PostgresEnum:{registration.Key}"] = registration.Value;
            }
        }
    }
}
