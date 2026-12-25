using Mapster;
using AppCore.Application.DTOs;
using AppCore.Application.Interfaces.Repositories;
using AppCore.Application.Wrappers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using AppCore.Application.Helpers;
using AppCore.Domain.Enums;
using AppCore.Application.Extensions;
using System.Threading;
using AppCore.Application.Interfaces;
using AppCore.Domain.Common;

namespace AppCore.Infrastructure.Persistence.Repositories;

public class GenericRepository<T>(DbContext dbContext, ITenantContext tenantContext) : IGenericRepository<T> where T : class
{
    private readonly string? _tenantIdentify = tenantContext?.TenantId;

    private Expression<Func<T, bool>>? GetTenantFilter()
    {
        if (string.IsNullOrEmpty(_tenantIdentify))
            return null;

        var entityType = typeof(T);
        
        if (typeof(TenantBaseEntity).IsAssignableFrom(entityType) ||
            (entityType.BaseType?.IsGenericType ?? false) &&
            entityType.BaseType.GetGenericTypeDefinition() == typeof(TenantBaseEntity<>))
        {
            var parameter = Expression.Parameter(typeof(T), "x");
            var property = Expression.Property(parameter, nameof(TenantBaseEntity.TenantId));
            var constant = Expression.Constant(_tenantIdentify);
            var equals = Expression.Equal(property, constant);
            return Expression.Lambda<Func<T, bool>>(equals, parameter);
        }

        return null;
    }

    private Expression<Func<T, bool>>? CombineFilters(Expression<Func<T, bool>>? userFilter)
    {
        var tenantFilter = GetTenantFilter();
        
        if (tenantFilter == null)
            return userFilter;
        
        if (userFilter == null)
            return tenantFilter;

        var parameter = Expression.Parameter(typeof(T), "x");
        var left = Expression.Invoke(tenantFilter, parameter);
        var right = Expression.Invoke(userFilter, parameter);
        var andAlso = Expression.AndAlso(left, right);
        return Expression.Lambda<Func<T, bool>>(andAlso, parameter);
    }

    public virtual async Task<T> GetByIdAsync(object id, CancellationToken cancellationToken = default)
    {
        var tenantFilter = GetTenantFilter();
        
        if (tenantFilter == null)
        {
            return await dbContext.Set<T>().FindAsync(new object[] { id }, cancellationToken);
        }
        
        var keyProperty = dbContext.Model.FindEntityType(typeof(T))?.FindPrimaryKey()?.Properties.FirstOrDefault();
        if (keyProperty == null)
        {
            throw new InvalidOperationException($"Cannot find primary key for entity type {typeof(T).Name}");
        }
        
        var parameter = Expression.Parameter(typeof(T), "x");
        var property = Expression.Property(parameter, keyProperty.Name);
        var idConstant = Expression.Constant(Convert.ChangeType(id, keyProperty.ClrType));
        var idEquals = Expression.Equal(property, idConstant);
        var idFilter = Expression.Lambda<Func<T, bool>>(idEquals, parameter);
        
        var combinedFilter = CombineFilters(idFilter);
        
        return await dbContext.Set<T>()
            .Where(combinedFilter!)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify) && entity is TenantBaseEntity tenantEntity)
        {
            tenantEntity.TenantId = _tenantIdentify;
        }
        
        await dbContext.Set<T>().AddAsync(entity, cancellationToken);
        return entity;
    }

    public async Task AddRangeAsync(List<T> entities, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify))
        {
            foreach (var entity in entities)
            {
                if (entity is TenantBaseEntity tenantEntity)
                {
                    tenantEntity.TenantId = _tenantIdentify;
                }
            }
        }
        
        await dbContext.Set<T>().AddRangeAsync(entities, cancellationToken);
    }

    public void Update(T entity)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify) && entity is TenantBaseEntity tenantEntity)
        {
            if (tenantEntity.TenantId != _tenantIdentify)
            {
                throw new UnauthorizedAccessException($"Cannot update entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
            }
        }
        
        dbContext.Entry(entity).State = EntityState.Modified;
    }

    public void UpdateRange(List<T> entities)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify))
        {
            foreach (var entity in entities)
            {
                if (entity is TenantBaseEntity tenantEntity && tenantEntity.TenantId != _tenantIdentify)
                {
                    throw new UnauthorizedAccessException($"Cannot update entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
                }
            }
        }
        
        foreach (var entity in entities)
        {
            dbContext.Entry(entity).State = EntityState.Modified;
        }
    }

    public void Delete(T entity)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify) && entity is TenantBaseEntity tenantEntity)
        {
            if (tenantEntity.TenantId != _tenantIdentify)
            {
                throw new UnauthorizedAccessException($"Cannot delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
            }
        }
        
        dbContext.Set<T>().Remove(entity);
    }

    public void DeleteRange(List<T> entities)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify))
        {
            foreach (var entity in entities)
            {
                if (entity is TenantBaseEntity tenantEntity && tenantEntity.TenantId != _tenantIdentify)
                {
                    throw new UnauthorizedAccessException($"Cannot delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
                }
            }
        }
        
        foreach (var entity in entities)
        {
            dbContext.Entry(entity).State = EntityState.Deleted;
            dbContext.Set<T>().Remove(entity);
        }
    }

    public async Task<IReadOnlyList<T>> GetAllAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
    {
        IQueryable<T> query = dbContext.Set<T>().AsNoTracking();
        
        var combinedFilter = CombineFilters(predicate);
        if (combinedFilter != null)
            query = query.Where(combinedFilter);

        return await query.ToListAsync(cancellationToken);
    }

    protected async Task<PaginationResponseDto<TEntity>> Paged<TEntity>(IQueryable<TEntity> query, int pageNumber,
        int pageSize) where TEntity : class
    {
        var count = await query.CountAsync();

        var pagedResult = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync();

        return new(pagedResult, count, pageNumber, pageSize);
    }

    public void SoftDelete(T entity, string username)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify) && entity is TenantBaseEntity tenantEntity)
        {
            if (tenantEntity.TenantId != _tenantIdentify)
            {
                throw new UnauthorizedAccessException($"Cannot soft delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
            }
        }
        
        dbContext.Entry(entity).Property(EntityPropertyNames.IsDel).CurrentValue = Convert.ToBoolean(IsDeletedEnum.Deleted);
        dbContext.Entry(entity).Property(EntityPropertyNames.Deleted).CurrentValue = DateTimeOffset.UtcNow;
        dbContext.Entry(entity).Property(EntityPropertyNames.DeletedBy).CurrentValue = username;
        dbContext.Entry(entity).State = EntityState.Modified;
    }

    public void SoftDeleteRange(IEnumerable<T> entities, string username)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify))
        {
            foreach (var entity in entities)
            {
                if (entity is TenantBaseEntity tenantEntity && tenantEntity.TenantId != _tenantIdentify)
                {
                    throw new UnauthorizedAccessException($"Cannot soft delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
                }
            }
        }
        
        foreach (var entity in entities)
        {
            dbContext.Entry(entity).Property(EntityPropertyNames.IsDel).CurrentValue = Convert.ToBoolean(IsDeletedEnum.Deleted);
            dbContext.Entry(entity).Property(EntityPropertyNames.Deleted).CurrentValue = DateTimeOffset.UtcNow;
            dbContext.Entry(entity).Property(EntityPropertyNames.DeletedBy).CurrentValue = username;
            dbContext.Entry(entity).State = EntityState.Modified;
        }
    }

    public virtual T? GetFirstOrDefault(Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        Func<IQueryable<T>, IIncludableQueryable<T, object>>? include = null,
        bool disableTracking = true)
    {
        IQueryable<T> query = dbContext.Set<T>();
        if (disableTracking)
        {
            query = query.AsNoTracking();
        }

        if (include != null)
        {
            query = include(query);
        }

        var combinedFilter = CombineFilters(predicate);
        if (combinedFilter != null)
        {
            query = query.Where(combinedFilter);
        }

        if (orderBy != null)
        {
            query = orderBy(query);
        }

        return query.FirstOrDefault();
    }

    public TResult? GetFirstOrDefault<TResult>(Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        Func<IQueryable<T>, IIncludableQueryable<T, object>>? include = null, bool disableTracking = true)
    {
        IQueryable<T> query = dbContext.Set<T>();

        if (disableTracking)
        {
            query = query.AsNoTracking();
        }

        if (include != null)
        {
            query = include(query);
        }

        var combinedFilter = CombineFilters(predicate);
        if (combinedFilter != null)
        {
            query = query.Where(combinedFilter);
        }

        if (orderBy != null)
        {
            query = orderBy(query);
        }

        var entity = query.FirstOrDefault();

        if (entity != null)
        {
            return entity.Adapt<TResult>();
        }

        return default;
    }

    public IQueryable<T> GetQueryable(Expression<Func<T, bool>>? filter = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        Func<IQueryable<T>, IIncludableQueryable<T, object>>? include = null,
        bool disableTracking = true)
    {
        IQueryable<T> query = dbContext.Set<T>();
        if (disableTracking)
        {
            query = query.AsNoTracking();
        }

        if (include != null)
        {
            query = include(query);
        }

        var combinedFilter = CombineFilters(filter);
        if (combinedFilter != null)
        {
            query = query.Where(combinedFilter);
        }

        if (orderBy != null)
        {
            query = orderBy(query);
        }

        return query;
    }

    public async Task<PagedResponse<TResult>> GetPagedListAsync<TResult>(Expression<Func<T, bool>>? filter = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        Func<IQueryable<T>, IIncludableQueryable<T, object>>? include = null,
        int pageIndex = 1,
        int pageSize = 20,
        int rowModify = 0,
        bool disableTracking = true,
        CancellationToken cancellationToken = default)
    {
        var query = GetQueryable(filter, orderBy, include, disableTracking);

        return await query.ProjectToType<TResult>()
            .ToPagedListAsync(pageIndex, pageSize, rowModify);
    }

    public IQueryable<TEntity> ApplyOrdering<TEntity>(IQueryable<TEntity> query, string? sortBy, bool? isDesc)
        where TEntity : class
    {
        if (string.IsNullOrEmpty(sortBy)) return query;

        var orderParams = sortBy.Split(',', StringSplitOptions.RemoveEmptyEntries);

        IOrderedQueryable<TEntity>? orderedQuery = null;

        foreach (var param in orderParams)
        {
            var words = param.Split('_', ' ');
            var propertyName = string.Join("", words.Select(w => char.ToUpper(w[0]) + w.Substring(1)));

            if (orderedQuery == null)
            {
                orderedQuery = isDesc == true
                    ? query.OrderByDescending(e => EF.Property<object>(e, propertyName))
                    : query.OrderBy(e => EF.Property<object>(e, propertyName));
            }
            else
            {
                orderedQuery = isDesc == true
                    ? orderedQuery.ThenByDescending(e => EF.Property<object>(e, propertyName))
                    : orderedQuery.ThenBy(e => EF.Property<object>(e, propertyName));
            }
        }

        return orderedQuery ?? query;
    }

    public async Task UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify) && entity is TenantBaseEntity tenantEntity)
        {
            if (tenantEntity.TenantId != _tenantIdentify)
            {
                throw new UnauthorizedAccessException($"Cannot update entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
            }
        }
        
        dbContext.Entry(entity).State = EntityState.Modified;
        await Task.CompletedTask;
    }

    public async Task UpdateRangeAsync(List<T> entities, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify))
        {
            foreach (var entity in entities)
            {
                if (entity is TenantBaseEntity tenantEntity && tenantEntity.TenantId != _tenantIdentify)
                {
                    throw new UnauthorizedAccessException($"Cannot update entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
                }
            }
        }
        
        foreach (var entity in entities)
        {
            dbContext.Entry(entity).State = EntityState.Modified;
        }
        await Task.CompletedTask;
    }

    public async Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify) && entity is TenantBaseEntity tenantEntity)
        {
            if (tenantEntity.TenantId != _tenantIdentify)
            {
                throw new UnauthorizedAccessException($"Cannot delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
            }
        }
        
        dbContext.Set<T>().Remove(entity);
        await Task.CompletedTask;
    }

    public async Task DeleteRangeAsync(List<T> entities, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify))
        {
            foreach (var entity in entities)
            {
                if (entity is TenantBaseEntity tenantEntity && tenantEntity.TenantId != _tenantIdentify)
                {
                    throw new UnauthorizedAccessException($"Cannot delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
                }
            }
        }
        
        foreach (var entity in entities)
        {
            dbContext.Entry(entity).State = EntityState.Deleted;
            dbContext.Set<T>().Remove(entity);
        }
        await Task.CompletedTask;
    }

    public async Task SoftDeleteAsync(T entity, string username, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify) && entity is TenantBaseEntity tenantEntity)
        {
            if (tenantEntity.TenantId != _tenantIdentify)
            {
                throw new UnauthorizedAccessException($"Cannot soft delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
            }
        }
        
        dbContext.Entry(entity).Property(EntityPropertyNames.IsDel).CurrentValue = Convert.ToBoolean(IsDeletedEnum.Deleted);
        dbContext.Entry(entity).Property(EntityPropertyNames.Deleted).CurrentValue = DateTimeOffset.UtcNow;
        dbContext.Entry(entity).Property(EntityPropertyNames.DeletedBy).CurrentValue = username;
        dbContext.Entry(entity).State = EntityState.Modified;
        await Task.CompletedTask;
    }

    public async Task SoftDeleteRangeAsync(IEnumerable<T> entities, string username, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_tenantIdentify))
        {
            foreach (var entity in entities)
            {
                if (entity is TenantBaseEntity tenantEntity && tenantEntity.TenantId != _tenantIdentify)
                {
                    throw new UnauthorizedAccessException($"Cannot soft delete entity belonging to different tenant. Entity tenant: {tenantEntity.TenantId}, Current tenant: {_tenantIdentify}");
                }
            }
        }
        
        foreach (var entity in entities)
        {
            dbContext.Entry(entity).Property(EntityPropertyNames.IsDel).CurrentValue = Convert.ToBoolean(IsDeletedEnum.Deleted);
            dbContext.Entry(entity).Property(EntityPropertyNames.Deleted).CurrentValue = DateTimeOffset.UtcNow;
            dbContext.Entry(entity).Property(EntityPropertyNames.DeletedBy).CurrentValue = username;
            dbContext.Entry(entity).State = EntityState.Modified;
        }
        await Task.CompletedTask;
    }
}
