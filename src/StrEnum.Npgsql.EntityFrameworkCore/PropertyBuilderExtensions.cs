using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrEnum.Npgsql;

namespace StrEnum.Npgsql.EntityFrameworkCore;

public static class PropertyBuilderExtensions
{
    /// <summary>
    /// Configures a <see cref="StringEnum{TEnum}"/> property to be stored as a Postgres enum column.
    /// Sets the column type to the Postgres enum name and applies a value converter that maps the
    /// string enum to its underlying string value.
    /// </summary>
    /// <typeparam name="TEnum">The string enum type.</typeparam>
    /// <param name="propertyBuilder">The property builder.</param>
    /// <param name="name">The Postgres enum type name. Defaults to the snake_cased CLR type name,
    /// or to the name registered by a previous <c>HasPostgresStringEnum&lt;TEnum&gt;</c> call on the model.</param>
    /// <param name="schema">The schema in which the enum lives. Defaults to the schema registered by
    /// a previous <c>HasPostgresStringEnum&lt;TEnum&gt;</c> call on the model, or to the database's
    /// default schema if no model-level registration exists.</param>
    public static PropertyBuilder<TEnum> HasPostgresStringEnum<TEnum>(this PropertyBuilder<TEnum> propertyBuilder, string? name = null, string? schema = null)
        where TEnum : StringEnum<TEnum>, new()
    {
        if (propertyBuilder == null)
            throw new ArgumentNullException(nameof(propertyBuilder));

        var defaultName = PostgresNaming.ToSnakeCase(typeof(TEnum).Name);
        var enumName = name ?? defaultName;

        if (schema is null)
            schema = LookUpRegisteredSchema(propertyBuilder, enumName);

        var columnType = schema is null ? enumName : $"{schema}.{enumName}";

        // No HasConversion call here — UseStringEnumsAsPostgresEnums installs
        // NpgsqlStringEnumTypeMappingSourcePlugin, which provides a RelationalTypeMapping that lets
        // the TEnum instance flow through to Npgsql's wire-level resolver intact. Adding a value
        // converter would collapse to string and break the Sport → "sport" OID binding.
        propertyBuilder.HasColumnType(columnType);

        return propertyBuilder;
    }

    /// <summary>
    /// Looks up a Postgres enum registered on the model that matches the given name, returning its
    /// schema if any. Lets <see cref="HasPostgresStringEnum{TEnum}"/> on a property pick up the
    /// schema established by a prior <c>modelBuilder.HasPostgresStringEnum&lt;TEnum&gt;(schema: ...)</c> call,
    /// so consumers don't have to repeat the schema on every property.
    /// </summary>
    private static string? LookUpRegisteredSchema<TEnum>(PropertyBuilder<TEnum> propertyBuilder, string enumName)
    {
        var declaringType = propertyBuilder.Metadata.DeclaringType;
        var model = declaringType.Model;

        return model.GetPostgresEnums()
            .FirstOrDefault(e => string.Equals(e.Name, enumName, StringComparison.Ordinal))
            ?.Schema;
    }
}
