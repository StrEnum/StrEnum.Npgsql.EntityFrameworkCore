namespace StrEnum.Npgsql.EntityFrameworkCore.Internal;

/// <summary>
/// Keys a <see cref="StringEnum{TEnum}"/> CLR type in the per-service-provider registration map.
/// </summary>
internal static class StringEnumPgTypeKey
{
    public static string For(Type clrType) => clrType.AssemblyQualifiedName ?? clrType.FullName!;
}
