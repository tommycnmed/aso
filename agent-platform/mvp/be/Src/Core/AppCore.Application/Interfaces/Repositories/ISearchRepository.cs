using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Models.Search;

namespace AppCore.Application.Interfaces.Repositories;

public interface ISearchRepository<TDocument> where TDocument : class
{
    Task IndexAsync(string indexName, string documentId, TDocument document, CancellationToken cancellationToken = default);

    Task<TDocument?> GetAsync(string indexName, string documentId, CancellationToken cancellationToken = default);

    Task<SearchResult<TDocument>> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(string indexName, string documentId, CancellationToken cancellationToken = default);

    Task<BulkIndexResult> BulkIndexAsync(string indexName, IReadOnlyCollection<SearchDocument<TDocument>> documents, CancellationToken cancellationToken = default);

    Task IndexToWriteAliasAsync(string writeAliasName, string documentId, TDocument document, CancellationToken cancellationToken = default);

    Task<TDocument?> GetFromReadAliasAsync(string readAliasName, string documentId, CancellationToken cancellationToken = default);

    Task DeleteFromWriteAliasAsync(string writeAliasName, string documentId, CancellationToken cancellationToken = default);

    Task<BulkIndexResult> BulkIndexToWriteAliasAsync(string writeAliasName, IReadOnlyCollection<SearchDocument<TDocument>> documents, CancellationToken cancellationToken = default);

    Task SwitchAliasAsync(string aliasName, string newIndexName, string? currentIndexName = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<string>> GetAliasIndexesAsync(string aliasName, CancellationToken cancellationToken = default);

    Task AddIndexesToAliasAsync(string aliasName, IReadOnlyCollection<string> indexNames, string? writeIndexName = null, CancellationToken cancellationToken = default);

    Task RemoveIndexesFromAliasAsync(string aliasName, IReadOnlyCollection<string> indexNames, CancellationToken cancellationToken = default);

    Task ReplaceAliasIndexesAsync(string aliasName, IReadOnlyCollection<string> indexNames, string? writeIndexName = null, CancellationToken cancellationToken = default);

    Task ClearSingleIndexAliasAsync(string aliasName, CancellationToken cancellationToken = default);

    Task ClearMergedAliasAsync(string aliasName, CancellationToken cancellationToken = default);
}
