using StrEnum.Npgsql;
using StrEnum.Npgsql.EntityFrameworkCore.Internal;

namespace StrEnum.Npgsql.EntityFrameworkCore;

/// <summary>
/// Surface for declaring <see cref="StringEnum{TEnum}"/> ↔ Postgres-enum mappings up-front, before
/// EF Core's model-building begins. Passed to the configure delegate of
/// <see cref="DbContextOptionsBuilderExtensions.UseStringEnumsAsPostgresEnums(Microsoft.EntityFrameworkCore.DbContextOptionsBuilder, System.Action{StringEnumPostgresEnumRegistrar}?)"/>.
/// </summary>
/// <remarks>
/// Necessary because EF Core's relational type-mapping cache is keyed on
/// <c>RelationalTypeMappingInfo</c> and the very first miss for a CLR type with no store type is
/// memoised — by the time <c>MapStringEnumAsPostgresEnum&lt;TEnum&gt;()</c> runs inside
/// <c>OnModelCreating</c>, EF has already locked in a null mapping for the
/// raw-SQL <c>(typeof(TEnum), null)</c> lookup. Registering here populates the registry before any
/// FindMapping call, so the first lookup succeeds.
/// </remarks>
public sealed class StringEnumPostgresEnumRegistrar
{
    private readonly SortedDictionary<string, string> _registrations = new(StringComparer.Ordinal);

    /// <summary>
    /// The mappings declared here, keyed by assembly-qualified CLR type name. Used to key EF Core's
    /// internal service provider.
    /// </summary>
    internal IReadOnlyDictionary<string, string> Registrations => _registrations;

    /// <summary>
    /// Registers a <see cref="StringEnum{TEnum}"/> CLR type with the Postgres enum type name it
    /// maps to. Defaults match those of the model-level
    /// <see cref="ModelBuilderExtensions.MapStringEnumAsPostgresEnum{TEnum}"/> and the data-source
    /// <c>NpgsqlDataSourceBuilder.MapStringEnum&lt;TEnum&gt;</c> — pass the same <paramref name="name"/>
    /// and <paramref name="schema"/> in all three places.
    /// </summary>
    public StringEnumPostgresEnumRegistrar MapStringEnum<TEnum>(string? name = null, string? schema = null)
        where TEnum : StringEnum<TEnum>, new()
    {
        var enumName = name ?? PostgresNaming.ToSnakeCase(typeof(TEnum).Name);
        var pgTypeName = schema is null ? enumName : $"{schema}.{enumName}";
        StringEnumPgTypeRegistry.Register(typeof(TEnum), pgTypeName);
        _registrations[typeof(TEnum).AssemblyQualifiedName ?? typeof(TEnum).FullName!] = pgTypeName;
        return this;
    }
}
