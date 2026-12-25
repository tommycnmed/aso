using AppCore.Application.DTOs;
using AppCore.Application.Wrappers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AppCore.Application.Extensions
{
    public static class IQueryablePageListExtensions
    {
        public static async Task<PagedResponse<T>> ToPagedListAsync<T>(this IQueryable<T> source,
            int pageIndex,
            int pageSize,
            int rowModify)
        {
            var count = source.Count();
            if (pageSize == -1)
            {
                var pagedList = PagedResponse<T>.Ok(new PaginationResponseDto<T>(source.ToList(), count, pageIndex, pageSize));

                return pagedList;
            }
            else
            {
                if (pageSize == 0)
                    pageSize = 10;
                var items = source.Skip(((pageIndex - 1) * pageSize) + rowModify)
                    .Take(pageSize).ToList();

                var pagedList = PagedResponse<T>.Ok(new PaginationResponseDto<T>(items, count, pageIndex, pageSize));

                return await Task.FromResult(pagedList);
            }
        }

        public static async Task<PagedResponse<T>> ToPagedListAsync<T>(this IEnumerable<T> source,
            int pageIndex,
            int pageSize,
            int rowModify)
        {
            var count = source.Count();
            if (pageSize == -1)
            {
                var pagedList = PagedResponse<T>.Ok(new PaginationResponseDto<T>(source.ToList(), count, pageIndex, pageSize));

                return pagedList;
            }
            else
            {
                if (pageSize == 0)
                    pageSize = 10;
                var items = source.Skip(((pageIndex - 1) * pageSize) + rowModify)
                    .Take(pageSize).ToList();

                var pagedList = PagedResponse<T>.Ok(new PaginationResponseDto<T>(items, count, pageIndex, pageSize));

                return await Task.FromResult(pagedList);
            }
        }
    }
}