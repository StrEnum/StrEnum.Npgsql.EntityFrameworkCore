using System.Collections.Concurrent;

namespace StrEnum.Npgsql.EntityFrameworkCore.Internal;

/// <summary>
/// Process-wide registry mapping a <see cref="StringEnum{TEnum}"/> CLR type to the Postgres enum
/// type name that <see cref="ModelBuilderExtensions.MapStringEnumAsPostgresEnum{TEnum}"/> or the
/// model-level <see cref="ModelBuilderExtensions.HasPostgresStringEnum{TEnum}"/> registered for it.
/// Consulted by <see cref="NpgsqlStringEnumTypeMappingSourcePlugin"/> when EF Core asks for a
/// mapping by CLR type alone — i.e. on the raw-SQL parameter path
/// (<c>DatabaseFacade.ExecuteSqlRawAsync(sql, object[])</c>), where there is no property metadata
/// and therefore no <c>storeType</c> to drive the mapping.
/// </summary>
/// <remarks>
/// State is process-wide because EF Core type-mapping plugins are stateless from EF's perspective
/// and have no access to the model. Within a process, a given <see cref="StringEnum{TEnum}"/> type
/// is expected to map to a single Postgres enum — mapping the same CLR type to different enum
/// names across multiple DbContexts in one process is not supported.
/// </remarks>
internal static class StringEnumPgTypeRegistry
{
    private static readonly ConcurrentDictionary<Type, string> _map = new();

    public static void Register(Type clrType, string pgTypeName)
    {
        if (clrType is null) throw new ArgumentNullException(nameof(clrType));
        if (pgTypeName is null) throw new ArgumentNullException(nameof(pgTypeName));

        _map[clrType] = pgTypeName;
    }

    public static bool TryGetPgTypeName(Type clrType, out string? pgTypeName)
    {
        if (_map.TryGetValue(clrType, out var found))
        {
            pgTypeName = found;
            return true;
        }

        pgTypeName = null;
        return false;
    }
}
