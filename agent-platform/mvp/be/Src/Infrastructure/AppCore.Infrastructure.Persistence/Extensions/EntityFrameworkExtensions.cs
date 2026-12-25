using AppCore.Application.Interfaces;
using AppCore.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Linq;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AppCore.Infrastructure.Persistence.Extensions;

public static class EntityFrameworkExtensions
{
    public static void ApplyTenantId(this ChangeTracker changeTracker, ITenantContext tenantContext, IAuthenticatedUserService authenticatedUser)
    {
        var tenantId = tenantContext?.TenantId;

        var userId = string.IsNullOrEmpty(authenticatedUser.UserId)
            ? Guid.Empty
            : Guid.Parse(authenticatedUser.UserId);

        var currentTime = DateTimeOffset.UtcNow;

        if (string.IsNullOrEmpty(tenantId))
        {
            return;
        }

        foreach (var entry in changeTracker.Entries())
        {
            if (entry.State == EntityState.Added || entry.State == EntityState.Modified)
            {
                var entityType = entry.Entity.GetType();

                if (typeof(TenantBaseEntity).IsAssignableFrom(entityType) ||
                    (entityType.BaseType?.IsGenericType ?? false) &&
                    entityType.BaseType.GetGenericTypeDefinition() == typeof(TenantBaseEntity<>))
                {
                    dynamic tenantEntity = entry.Entity;
                    
                     if (entry.State == EntityState.Added || string.IsNullOrEmpty(tenantEntity.TenantId))
                     {
                         tenantEntity.TenantId = tenantId;
                    }

                    if (entry.State == EntityState.Added)
                    {
                        tenantEntity.Created = currentTime;
                        tenantEntity.CreatedBy = userId;
                        tenantEntity.LastModified = currentTime;
                        tenantEntity.LastModifiedBy = userId;
                    }
                    else if (entry.State == EntityState.Modified)
                    {
                        tenantEntity.LastModified = currentTime;
                        tenantEntity.LastModifiedBy = userId;
                    }
                }
            }
        }
    }

    public static void ApplyAuditing(this ChangeTracker changeTracker, IAuthenticatedUserService authenticatedUser)
    {
        var userId = string.IsNullOrEmpty(authenticatedUser.UserId)
            ? Guid.Empty
            : Guid.Parse(authenticatedUser.UserId);

        var currentTime = DateTimeOffset.UtcNow;

        foreach (var entry in changeTracker.Entries())
        {
            var entityType = entry.Entity.GetType();

            if (typeof(AuditableBaseEntity).IsAssignableFrom(entityType) ||
                (entityType.BaseType?.IsGenericType ?? false) &&
                entityType.BaseType.GetGenericTypeDefinition() == typeof(AuditableBaseEntity<>))
            {
                dynamic auditableEntity = entry.Entity;

                if (entry.State == EntityState.Added)
                {
                    auditableEntity.Created = currentTime;
                    auditableEntity.CreatedBy = userId;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditableEntity.LastModified = currentTime;
                    auditableEntity.LastModifiedBy = userId;
                }
            }
        }
    }

    public static void ConfigureDecimalProperties(this DbContext context, ModelBuilder builder)
    {
        foreach (var property in builder.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            property.SetColumnType("decimal(18,6)");
        }

        builder.ApplyConfigurationsFromAssembly(context.GetType().Assembly);
    }

    public static ValueConverter<Guid, string> GuidToStringConverter()
        => new ValueConverter<Guid, string>(
            v => v.ToString("N"),
            v => Guid.Parse(v)
        );

    public static ValueConverter<Guid?, string> NullableGuidToStringConverter()
        => new ValueConverter<Guid?, string>(
            v => v.HasValue ? v.Value.ToString("N") : string.Empty,
            v => string.IsNullOrEmpty(v) ? (Guid?)null : Guid.Parse(v)
        );

    public static ValueConverter<bool?, short?> NullableBoolToNumberConverter()
        => new ValueConverter<bool?, short?>(
            v => v.HasValue ? (short?)(v.Value ? (short)1 : (short)0) : null,
            v => v.HasValue ? (bool?)(v.Value == 1) : null
        );

    public static ValueConverter<bool, short> BoolToNumberConverter()
        => new ValueConverter<bool, short>(
            v => (short)(v ? (short)1 : (short)0),
            v => (bool)(v == 1)
        );

}
