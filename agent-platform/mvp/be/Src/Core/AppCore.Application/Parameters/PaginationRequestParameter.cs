namespace AppCore.Application.Parameters
{
    public class PaginationRequestParameter
    {
        public string? Keyword { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortBy { get; set; }
        public bool? IsDesc { get; set; }
        public PaginationRequestParameter(int pageNumber = 1, int pageSize = 20)
        {
            PageNumber = pageNumber < 1 ? 1 : pageNumber;
            PageSize = pageSize;
        }
    }
}
