using System.Collections.Generic;

namespace AppCore.Application.DTOs
{
    public class PaginationResponseDto<T>
    {
        public PaginationResponseDto() { }

        public PaginationResponseDto(List<T> data, int count, int pageNumber, int pageSize)
        {
            Data = data;
            Count = count;
            PageNumber = pageNumber;
            PageSize = pageSize;
        }

        public List<T> Data { get; set; } = new();
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int Count { get; set; }
    }
}
