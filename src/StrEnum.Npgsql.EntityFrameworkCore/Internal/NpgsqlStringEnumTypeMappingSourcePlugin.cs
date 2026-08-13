using Microsoft.EntityFrameworkCore.Storage;

namespace StrEnum.Npgsql.EntityFrameworkCore.Internal;

/// <summary>
/// EF Core plugin that supplies a <see cref="NpgsqlStringEnumTypeMapping{TEnum}"/> for any property
/// whose CLR type derives from <see cref="StringEnum{TEnum}"/>. Resolves the store type from one of
/// two places:
/// <list type="bullet">
///   <item>property metadata — when EF passes a <c>storeType</c> (set by
///     <c>HasPostgresStringEnum&lt;TEnum&gt;()</c> on the property or
///     <c>MapStringEnumAsPostgresEnum&lt;TEnum&gt;()</c> on the model);</item>
///   <item>the enums registered up-front through <see cref="StringEnumPostgresEnumRegistrar"/> — on
///     the raw-SQL parameter path (<c>DatabaseFacade.ExecuteSqlRawAsync(sql, object[])</c>), where EF
///     asks for a mapping by CLR type alone and there is no property to carry the store type.</item>
/// </list>
/// Plugins are consulted *before* EFCore.PG's built-in <c>NpgsqlTypeMappingSource</c>, so this is
/// the hook that prevents EF from falling back to <c>NpgsqlStringTypeMapping</c> (which would force
/// <c>NpgsqlDbType.Text</c> on the parameter and break the wire-level enum binding).
/// </summary>
/// <remarks>
/// Registrations are held per service provider, not process-wide. EF Core memoises the first
/// <c>FindMapping(typeof(TEnum), storeType: null)</c> result in a cache owned by the service provider,
/// so shared state lets one context's miss — or another context's differently named enum — be served
/// to a context that registered its own.
/// </remarks>
internal sealed class NpgsqlStringEnumTypeMappingSourcePlugin : IRelationalTypeMappingSourcePlugin
{
    private readonly IReadOnlyDictionary<string, string> _registrations;

    public NpgsqlStringEnumTypeMappingSourcePlugin(IReadOnlyDictionary<string, string> registrations)
    {
        _registrations = registrations;
    }

    public RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
    {
        var clrType = mappingInfo.ClrType;

        if (clrType is null)
            return null;

        if (!clrType.IsStringEnum())
            return null;

        var storeType = mappingInfo.StoreTypeName;
        if (storeType is null && !_registrations.TryGetValue(StringEnumPgTypeKey.For(clrType), out storeType))
            return null;

        var mappingType = typeof(NpgsqlStringEnumTypeMapping<>).MakeGenericType(clrType);
        return (RelationalTypeMapping)Activator.CreateInstance(mappingType, storeType)!;
    }
}
