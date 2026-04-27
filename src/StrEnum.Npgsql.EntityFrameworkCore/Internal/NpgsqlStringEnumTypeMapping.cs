using System.Data.Common;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql;

namespace StrEnum.Npgsql.EntityFrameworkCore.Internal;

/// <summary>
/// A relational type mapping for a <see cref="StringEnum{TEnum}"/> property whose column is a
/// native Postgres enum type. The CLR type is <typeparamref name="TEnum"/>, the store type is the
/// enum's PG name (e.g. <c>"sport"</c> or <c>"sms.outbound_message_status"</c>), and there is
/// deliberately no value converter — the <typeparamref name="TEnum"/> instance flows through to
/// Npgsql's <c>StringEnumTypeInfoResolverFactory</c> (registered via
/// <c>NpgsqlDataSourceBuilder.MapStringEnum&lt;TEnum&gt;</c> in <c>StrEnum.Npgsql</c>), which
/// encodes it as the enum's wire format. The crucial bit is <see cref="ConfigureParameter"/>: it
/// sets <see cref="NpgsqlParameter.DataTypeName"/> to the store type so Npgsql resolves the
/// parameter against the enum's OID rather than the default text mapping, which would produce
/// <c>42804: column is of type my_enum but expression is of type text</c>.
/// </summary>
internal sealed class NpgsqlStringEnumTypeMapping<TEnum> : RelationalTypeMapping
    where TEnum : StringEnum<TEnum>, new()
{
    public NpgsqlStringEnumTypeMapping(string storeType)
        : base(BuildParameters(storeType))
    {
    }

    private NpgsqlStringEnumTypeMapping(RelationalTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    private static RelationalTypeMappingParameters BuildParameters(string storeType)
        => new(
            // No value converter — we want EF to hand the TEnum instance to the parameter as-is
            // so Npgsql's StringEnumTypeInfoResolverFactory (registered via
            // NpgsqlDataSourceBuilder.MapStringEnum) sees the CLR type it expects and can encode
            // the value to the enum's OID. A converter here would collapse to string and force
            // Npgsql back into NpgsqlStringTypeMapping territory.
            new CoreTypeMappingParameters(typeof(TEnum)),
            storeType: storeType);

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new NpgsqlStringEnumTypeMapping<TEnum>(parameters);

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);

        if (parameter is NpgsqlParameter npgsqlParameter)
        {
            // Pin the parameter to the enum's PG type name. Npgsql's resolver chain (the
            // StringEnumTypeInfoResolverFactory registered by NpgsqlDataSourceBuilder.MapStringEnum)
            // looks up the converter by (CLR type, DataTypeName) and binds the parameter to the OID.
            npgsqlParameter.DataTypeName = StoreType;
        }
    }

    protected override string GenerateNonNullSqlLiteral(object value)
    {
        var label = value is TEnum tenum
            ? (string)tenum
            : value is string s
                ? s
                : value.ToString()!;

        var escaped = label.Replace("'", "''");
        return $"'{escaped}'::{StoreType}";
    }
}
