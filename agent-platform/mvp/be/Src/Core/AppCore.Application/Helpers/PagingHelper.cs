using AppCore.Application.Wrappers;
using Mapster;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Helpers;

public static class PagingHelper
{
    public static async Task<PagedResponse<TDto>> ToPagedResponseAsync<TEntity, TDto>(
        IQueryable<TEntity> query,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy,
        int pageIndex,
        int pageSize,
        CancellationToken ct = default)
    {
        if (orderBy != null)
            query = orderBy(query);

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResponse<TDto>
        {
            Success = true,
            Data = items.Adapt<List<TDto>>(),
            PageNumber = pageIndex,
            PageSize = pageSize,
            TotalItems = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize)
        };
    }
}
