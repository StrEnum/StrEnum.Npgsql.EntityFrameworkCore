using Microsoft.EntityFrameworkCore.Storage;

namespace StrEnum.Npgsql.EntityFrameworkCore.Internal;

/// <summary>
/// EF Core plugin that supplies a <see cref="NpgsqlStringEnumTypeMapping{TEnum}"/> for any property
/// whose CLR type derives from <see cref="StringEnum{TEnum}"/> and which has an explicit store type
/// (typically set by <c>HasPostgresStringEnum&lt;TEnum&gt;()</c> on the property or
/// <c>MapStringEnumAsPostgresEnum&lt;TEnum&gt;()</c> on the model). Plugins are consulted *before*
/// EFCore.PG's built-in <c>NpgsqlTypeMappingSource</c>, so this is the hook that prevents EF from
/// falling back to <c>NpgsqlStringTypeMapping</c> (which would force <c>NpgsqlDbType.Text</c> on the
/// parameter and break the wire-level enum binding).
/// </summary>
internal sealed class NpgsqlStringEnumTypeMappingSourcePlugin : IRelationalTypeMappingSourcePlugin
{
    public RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
    {
        var clrType = mappingInfo.ClrType;
        var storeType = mappingInfo.StoreTypeName;

        if (clrType is null || storeType is null)
            return null;

        if (!clrType.IsStringEnum())
            return null;

        var mappingType = typeof(NpgsqlStringEnumTypeMapping<>).MakeGenericType(clrType);
        return (RelationalTypeMapping)Activator.CreateInstance(mappingType, storeType)!;
    }
}
