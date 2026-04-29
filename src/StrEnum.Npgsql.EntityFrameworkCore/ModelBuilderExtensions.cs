using Microsoft.EntityFrameworkCore;
using StrEnum.Npgsql;
using StrEnum.Npgsql.EntityFrameworkCore.Internal;

namespace StrEnum.Npgsql.EntityFrameworkCore;

public static class ModelBuilderExtensions
{
    /// <summary>
    /// Registers a Postgres enum type in the EF Core model based on a <see cref="StringEnum{TEnum}"/>.
    /// EF Core will produce a <c>CREATE TYPE ... AS ENUM (...)</c> migration with labels taken from the string enum members.
    /// </summary>
    /// <typeparam name="TEnum">The string enum type.</typeparam>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="name">The Postgres enum type name. Defaults to the snake_cased CLR type name.</param>
    /// <param name="schema">The schema in which to create the enum. Defaults to the model's default schema.</param>
    public static ModelBuilder HasPostgresStringEnum<TEnum>(this ModelBuilder modelBuilder, string? name = null, string? schema = null)
        where TEnum : StringEnum<TEnum>, new()
    {
        if (modelBuilder == null)
            throw new ArgumentNullException(nameof(modelBuilder));

        var labels = StringEnumLabels.For<TEnum>();
        var enumName = name ?? PostgresNaming.ToSnakeCase(typeof(TEnum).Name);
        var pgTypeName = schema is null ? enumName : $"{schema}.{enumName}";

        // Register in the process-wide CLR-type → PG-type-name map so the EF Core type-mapping
        // plugin can resolve the store type on the raw-SQL parameter path, where there's no
        // property metadata to carry it.
        StringEnumPgTypeRegistry.Register(typeof(TEnum), pgTypeName);

        return modelBuilder.HasPostgresEnum(schema, enumName, labels);
    }

    /// <summary>
    /// Maps a <see cref="StringEnum{TEnum}"/> to a Postgres enum type across the entire model:
    /// registers the enum (creates a <c>CREATE TYPE</c> migration) and configures every property of
    /// type <typeparamref name="TEnum"/> on every entity to use that Postgres enum as its column type.
    /// </summary>
    /// <typeparam name="TEnum">The string enum type.</typeparam>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="name">The Postgres enum type name. Defaults to the snake_cased CLR type name.</param>
    /// <param name="schema">The schema in which to create the enum. Defaults to the model's default schema.</param>
    public static ModelBuilder MapStringEnumAsPostgresEnum<TEnum>(this ModelBuilder modelBuilder, string? name = null, string? schema = null)
        where TEnum : StringEnum<TEnum>, new()
    {
        if (modelBuilder == null)
            throw new ArgumentNullException(nameof(modelBuilder));

        modelBuilder.HasPostgresStringEnum<TEnum>(name, schema);

        var enumName = name ?? PostgresNaming.ToSnakeCase(typeof(TEnum).Name);
        var columnType = schema is null ? enumName : $"{schema}.{enumName}";

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType != typeof(TEnum))
                    continue;

                // Mutate IMutableProperty directly instead of going through modelBuilder.Entity(...).Property(...).
                // The latter re-enters EF's entity-discovery conventions, which will probe every CLR property
                // on the entity (and on any reference-typed nested types they pull in). For an entity whose
                // complex-collection element exposes e.g. Dictionary<K, V> with a user-supplied HasConversion,
                // that probing fires before the user's fluent config has been applied — and EF then throws
                // "Unable to determine the relationship represented by navigation ...". No HasConversion call
                // here either — see PropertyBuilderExtensions.HasPostgresStringEnum for why.
                property.SetColumnType(columnType);
            }
        }

        return modelBuilder;
    }
}
