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
///   <item><see cref="StringEnumPgTypeRegistry"/> — on the raw-SQL parameter path
///     (<c>DatabaseFacade.ExecuteSqlRawAsync(sql, object[])</c>), where EF asks for a mapping by
///     CLR type alone and there is no property to carry the store type.</item>
/// </list>
/// Plugins are consulted *before* EFCore.PG's built-in <c>NpgsqlTypeMappingSource</c>, so this is
/// the hook that prevents EF from falling back to <c>NpgsqlStringTypeMapping</c> (which would force
/// <c>NpgsqlDbType.Text</c> on the parameter and break the wire-level enum binding).
/// </summary>
internal sealed class NpgsqlStringEnumTypeMappingSourcePlugin : IRelationalTypeMappingSourcePlugin
{
    public RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
    {
        var clrType = mappingInfo.ClrType;

        if (clrType is null)
            return null;

        if (!clrType.IsStringEnum())
            return null;

        var storeType = mappingInfo.StoreTypeName;
        if (storeType is null && !StringEnumPgTypeRegistry.TryGetPgTypeName(clrType, out storeType))
            return null;

        var mappingType = typeof(NpgsqlStringEnumTypeMapping<>).MakeGenericType(clrType);
        return (RelationalTypeMapping)Activator.CreateInstance(mappingType, storeType)!;
    }
}
