using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Linq.Expressions;

namespace LS.Persistence.Common;

internal static class DBContextHelper
{
    public static void ApplyStandardModelConventions<TContext>(ModelBuilder modelBuilder, TContext context)
        where TContext : DbContext, ITenantFilteredDBContext
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        ArgumentNullException.ThrowIfNull(context);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (entityType.ClrType is null || entityType.IsOwned())
            {
                continue;
            }

            if (((DbContext)context).Database.IsNpgsql())
            {
                var rowVersionProp = entityType.FindProperty(nameof(BaseEntity.RowVersion));

                if (rowVersionProp != null)
                {
                    rowVersionProp.SetDefaultValue(Array.Empty<byte>());
                    rowVersionProp.ValueGenerated = ValueGenerated.Never;
                }

                foreach (var index in entityType.GetIndexes())
                {
                    var filter = index.GetFilter();

                    if (!string.IsNullOrEmpty(filter))
                    {
                        var newFilter = filter.Replace("[", "\"").Replace("]", "\"")
                            .Replace(" = 0", " = false")
                            .Replace(" = 1", " = true");

                        index.SetFilter(newFilter);
                    }
                }
            }

            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType.IsEnum)
                {
                    property.SetProviderClrType(typeof(string));

                    if (property.GetMaxLength() == null)
                    {
                        property.SetMaxLength(100);
                    }
                }
            }

            ApplyQueryFilters(modelBuilder, entityType, context);
            ApplyCursorPagination(modelBuilder, entityType);
        }
    }

    /// <summary>
    /// PostgreSQL does not fill a <c>bytea</c> row version, so the application writes it. <see cref="ValueGenerated.Never"/>
    /// is what makes EF send the value <see cref="StampPostgreSqlConcurrency"/> sets; the empty default only covers rows
    /// written without EF.
    /// </summary>
    public static void ConfigurePostgreSqlConcurrency(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var property = entityType.FindProperty(nameof(BaseEntity.RowVersion));

            if (property is null)
            {
                continue;
            }

            property.SetDefaultValue(Array.Empty<byte>());
            property.ValueGenerated = ValueGenerated.Never;
        }
    }

    /// <summary>
    /// Gives every added or changed row a new row version, so a save based on an older copy is refused. Call it after
    /// <see cref="UpdateAuditAndSoftDelete"/>, which turns deletes into updates.
    /// </summary>
    public static void StampPostgreSqlConcurrency(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.Database.IsNpgsql())
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries()
            .Where(static entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.Metadata.FindProperty(nameof(BaseEntity.RowVersion)) is { } property)
            {
                entry.Property(property.Name).CurrentValue = Guid.CreateVersion7().ToByteArray();
            }
        }
    }

    public static void UpdateAuditAndSoftDelete(ChangeTracker changeTracker, string userId, Guid tenantId)
    {
        if (changeTracker.Entries<IRetainedFinancialRecord>().Any(entry => entry.State == EntityState.Deleted))
        {
            throw new InvalidOperationException("Financial history cannot be deleted through a feature unit of work.");
        }

        StampTenantIds(changeTracker, tenantId);

        var now = DateTimeOffset.UtcNow;

        foreach (var entry in changeTracker.Entries<IAuditable>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = userId;
                    entry.Entity.UpdatedAt = null;
                    entry.Entity.UpdatedBy = null;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = userId;

                    if (entry.Entity is ISoftDeletable { IsDeleted: true, DeletedAt: null } softDeleted)
                    {
                        softDeleted.DeletedAt = now;
                        softDeleted.DeletedBy = userId;
                    }

                    break;
                case EntityState.Deleted:
                    if (entry.Entity is ISoftDeletable sd)
                    {
                        entry.State = EntityState.Modified;
                        sd.IsDeleted = true;
                        sd.DeletedAt = now;
                        sd.DeletedBy = userId;
                    }
                    break;
            }
        }
    }

    public static List<IDomainEvent> CollectDomainEvents(ChangeTracker changeTracker)
    {
        var events = new List<IDomainEvent>();

        foreach (var entry in changeTracker.Entries<IHasDomainEvents>())
        {
            if (entry.Entity.DomainEvents.Any())
            {
                events.AddRange(entry.Entity.DomainEvents);
            }
        }

        return events;
    }

    public static void ClearDomainEventsFromAggregates(ChangeTracker changeTracker)
    {
        foreach (var entry in changeTracker.Entries<IHasDomainEvents>())
        {
            entry.Entity.ClearDomainEvents();
        }
    }

    public static LambdaExpression CreateSoftDeleteFilter(Type type)
    {
        var parameter = Expression.Parameter(type, "e");
        var property = Expression.Call(
            typeof(EF),
            nameof(EF.Property),
            [typeof(bool)],
            parameter,
            Expression.Constant(nameof(ISoftDeletable.IsDeleted)));

        var comparison = Expression.Equal(property, Expression.Constant(false));
        return Expression.Lambda(comparison, parameter);
    }

    internal static void ApplyQueryFilters<TContext>(ModelBuilder modelBuilder, IMutableEntityType entityType, TContext context)
        where TContext : DbContext, ITenantFilteredDBContext
    {
        var entityClrType = entityType.ClrType;
#pragma warning disable CS0618 // ToDo: EF Core 10 obsoletes unnamed filters; keep composing existing filters until we migrate to named filters solution-wide.
        var queryFilter = entityType.GetQueryFilter();
#pragma warning restore CS0618

        if (typeof(ISoftDeletable).IsAssignableFrom(entityClrType))
        {
            queryFilter = CombineFilters(entityClrType, queryFilter, CreateSoftDeleteFilter(entityClrType));
        }

        if (HasTenantId(entityType))
        {
            var tenantFilter = (LambdaExpression)typeof(DBContextHelper)
                .GetMethod(nameof(CreateTenantFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(entityClrType, typeof(TContext))
                .Invoke(null, [context])!;

            queryFilter = CombineFilters(entityClrType, queryFilter, tenantFilter);
        }

        if (queryFilter is not null)
        {
            modelBuilder.Entity(entityClrType).HasQueryFilter(queryFilter);
        }
    }

    private static void ApplyCursorPagination(ModelBuilder modelBuilder, IMutableEntityType entityType)
    {
        if (!typeof(ICursorPaginable).IsAssignableFrom(entityType.ClrType))
        {
            return;
        }

        modelBuilder.Entity(entityType.ClrType).HasKey(nameof(ICursorPaginable.Id));
        modelBuilder.Entity(entityType.ClrType)
            .HasIndex(nameof(ICursorPaginable.CreatedAt), nameof(ICursorPaginable.Id))
            .HasDatabaseName($"IX_{entityType.GetTableName()}_CreatedAt_Id");
    }

    private static Expression<Func<TEntity, bool>> CreateTenantFilter<TEntity, TContext>(TContext context)
        where TEntity : class
        where TContext : DbContext, ITenantFilteredDBContext => e => EF.Property<Guid>(e, nameof(BaseEntity.TenantId)) == context.CurrentTenantId;

    private static LambdaExpression CombineFilters(Type type, LambdaExpression? left, LambdaExpression right)
    {
        if (left is null)
        {
            return right;
        }

        var parameter = Expression.Parameter(type, "e");
        var leftBody = new ReplaceExpressionVisitor(left.Parameters[0], parameter).Visit(left.Body)!;
        var rightBody = new ReplaceExpressionVisitor(right.Parameters[0], parameter).Visit(right.Body)!;
        return Expression.Lambda(Expression.AndAlso(leftBody, rightBody), parameter);
    }

    private static bool HasTenantId(IMutableEntityType entityType) => entityType.FindProperty(nameof(BaseEntity.TenantId))?.ClrType == typeof(Guid);

    /// <summary>
    /// Every added, modified or deleted tenant-scoped row must belong to the current tenant, before and after the
    /// change. Query filters stop cross-tenant reads; this stops a cross-tenant write (for example an entity
    /// attached by id) from reaching the database. Ported from StarterTemplate.
    /// </summary>
    public static void EnforceTenantOwnership(ChangeTracker changeTracker, Guid tenantId)
    {
        ArgumentNullException.ThrowIfNull(changeTracker);

        foreach (var entry in changeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                || entry.Metadata.FindProperty(nameof(BaseEntity.TenantId))?.ClrType != typeof(Guid))
            {
                continue;
            }

            var property = entry.Property(nameof(BaseEntity.TenantId));
            if (entry.State == EntityState.Added && Equals(property.CurrentValue, Guid.Empty))
            {
                property.CurrentValue = tenantId;
            }

            if (tenantId == Guid.Empty || !Equals(property.CurrentValue, tenantId)
                || (entry.State != EntityState.Added && !Equals(property.OriginalValue, tenantId)))
            {
                throw new InvalidOperationException("A tenant-scoped write must target the current workspace.");
            }
        }
    }

    private static void StampTenantIds(ChangeTracker changeTracker, Guid tenantId)
    {
        foreach (var entry in changeTracker.Entries().Where(static entry => entry.State == EntityState.Added))
        {
            var tenantProperty = entry.Properties.FirstOrDefault(static property =>
                property.Metadata.Name == nameof(BaseEntity.TenantId) &&
                property.Metadata.ClrType == typeof(Guid));

            if (tenantProperty?.CurrentValue is not Guid currentTenantId || currentTenantId != Guid.Empty)
            {
                continue;
            }

            if (tenantId == Guid.Empty)
            {
                throw new InvalidOperationException($"Cannot save tenant-scoped entity '{entry.Metadata.Name}' because no current tenant was resolved.");
            }

            tenantProperty.CurrentValue = tenantId;
        }
    }
}
