using System;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Models.Search;

namespace AppCore.Application.Interfaces.Services;

public interface IConsistentSearchService<TDocument> where TDocument : class
{
    Task<TDocument?> GetAsync(
        string indexOrAliasName,
        string documentId,
        string lastModifiedField,
        CancellationToken cancellationToken = default);

    Task<SearchResult<TDocument>> SearchAsync(
        SearchRequest request,
        string lastModifiedField,
        string documentIdField = "Id",
        CancellationToken cancellationToken = default);

    Task CacheLatestAsync(
        string indexOrAliasName,
        string documentId,
        TDocument document,
        string lastModifiedField,
        TimeSpan? absoluteExpiration = null,
        CancellationToken cancellationToken = default);
}
