using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StrEnum.Npgsql.EntityFrameworkCore.Internal;

namespace StrEnum.Npgsql.EntityFrameworkCore;

public static class DbContextOptionsBuilderExtensions
{
    /// <summary>
    /// Allows Entity Framework to handle string enums by storing them as <c>text</c> columns. This
    /// is the default storage mode for Postgres — the column type comes out as <c>text</c> in
    /// migrations, and parameter binding uses the converter selector to flatten <see cref="StringEnum{TEnum}"/>
    /// to its underlying string value.
    /// </summary>
    /// <remarks>
    /// To map string enums to native Postgres enum types instead, configure the property via
    /// <see cref="ModelBuilderExtensions.MapStringEnumAsPostgresEnum{TEnum}(ModelBuilder, string?, string?)"/>
    /// or <see cref="PropertyBuilderExtensions.HasPostgresStringEnum{TEnum}"/>, and pair with
    /// <see cref="UseStringEnumsAsPostgresEnums(DbContextOptionsBuilder)"/> on the options builder.
    /// </remarks>
    public static DbContextOptionsBuilder UseStringEnums(this DbContextOptionsBuilder builder)
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        return builder.ReplaceService<IValueConverterSelector, ChainedValueConverterSelectorDecorator>();
    }

    /// <summary>
    /// Allows Entity Framework to handle string enums by storing them as <c>text</c> columns.
    /// Generic overload for fluent chaining with <see cref="DbContextOptionsBuilder{TContext}"/>.
    /// </summary>
    public static DbContextOptionsBuilder<TContext> UseStringEnums<TContext>(this DbContextOptionsBuilder<TContext> builder)
        where TContext : DbContext
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        UseStringEnums((DbContextOptionsBuilder)builder);

        return builder;
    }

    /// <summary>
    /// Registers a relational type-mapping plugin that lets EF Core bind <see cref="StringEnum{TEnum}"/>
    /// properties to native Postgres enum columns on the wire — closing the gap between
    /// <see cref="ModelBuilderExtensions.HasPostgresStringEnum{TEnum}"/> (which produces the
    /// <c>CREATE TYPE</c> migration) and Npgsql's resolver
    /// (<c>NpgsqlDataSourceBuilder.MapStringEnum&lt;TEnum&gt;</c>, which handles wire encoding).
    /// </summary>
    /// <remarks>
    /// Without this call, EF Core would fall back to <c>NpgsqlStringTypeMapping</c> for properties
    /// of type <see cref="StringEnum{TEnum}"/> with an explicit <c>HasColumnType("my_enum")</c>,
    /// pinning <c>NpgsqlDbType=Text</c> on parameters and producing
    /// <c>42804: column "x" is of type my_enum but expression is of type text</c> at INSERT time.
    /// The plugin returns a <see cref="NpgsqlStringEnumTypeMapping{TEnum}"/> that sets the
    /// parameter's <c>DataTypeName</c> to the enum name, so Npgsql's resolver picks it up.
    /// </remarks>
    public static DbContextOptionsBuilder UseStringEnumsAsPostgresEnums(
        this DbContextOptionsBuilder builder,
        Action<StringEnumPostgresEnumRegistrar>? configure = null)
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        // Populate the registry up-front, before EF Core builds the model and starts its
        // type-mapping cache. This is the only opportunity that beats EF's first
        // FindMapping(typeof(TEnum)) call — any registration that happens later (e.g. in
        // OnModelCreating) misses the cache window for the raw-SQL parameter path.
        var registrar = new StringEnumPostgresEnumRegistrar();
        configure?.Invoke(registrar);

        // The registrations also key EF Core's service provider — see StrEnumNpgsqlOptionsExtension.
        var extension = new StrEnumNpgsqlOptionsExtension(registrar.Registrations);

        ((IDbContextOptionsBuilderInfrastructure)builder).AddOrUpdateExtension(extension);

        return builder;
    }

    /// <inheritdoc cref="UseStringEnumsAsPostgresEnums(DbContextOptionsBuilder, Action{StringEnumPostgresEnumRegistrar}?)"/>
    public static DbContextOptionsBuilder<TContext> UseStringEnumsAsPostgresEnums<TContext>(
        this DbContextOptionsBuilder<TContext> builder,
        Action<StringEnumPostgresEnumRegistrar>? configure = null)
        where TContext : DbContext
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        UseStringEnumsAsPostgresEnums((DbContextOptionsBuilder)builder, configure);

        return builder;
    }
}
