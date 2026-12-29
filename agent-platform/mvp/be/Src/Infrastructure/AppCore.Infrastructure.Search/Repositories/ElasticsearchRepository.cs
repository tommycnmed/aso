using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Interfaces.Repositories;
using AppCore.Application.Models.Search;
using Nest;
using ApplicationSearchRequest = AppCore.Application.Models.Search.SearchRequest;

namespace AppCore.Infrastructure.Search.Repositories;

public sealed class ElasticsearchRepository<TDocument> : ISearchRepository<TDocument>
    where TDocument : class
{
    private readonly IElasticClient _client;

    public ElasticsearchRepository(IElasticClient client)
    {
        _client = client;
    }

    #region Index Operations

    public async Task IndexAsync(string indexName, string documentId, TDocument document, CancellationToken cancellationToken = default)
    {
        var response = await _client.IndexAsync(document, request => request.Index(indexName).Id(documentId), cancellationToken);
        EnsureSuccess(response, $"index document '{documentId}'");
    }

    public async Task<BulkIndexResult> BulkIndexAsync(string indexName, IReadOnlyCollection<SearchDocument<TDocument>> documents, CancellationToken cancellationToken = default)
    {
        if (documents.Count == 0)
            return new BulkIndexResult(0, 0, 0, Array.Empty<BulkIndexError>());

        var response = await _client.BulkAsync(descriptor =>
        {
            descriptor.Index(indexName);
            foreach (var document in documents)
                descriptor.Index<TDocument>(operation => operation.Id(document.Id).Document(document.Payload));
            return descriptor;
        }, cancellationToken);

        EnsureSuccess(response, $"bulk index {documents.Count} documents");
        var errors = response.ItemsWithErrors
            .Select(item => new BulkIndexError(item.Id, item.Error?.Reason))
            .ToArray();

        return new BulkIndexResult(documents.Count, documents.Count - errors.Length, errors.Length, errors);
    }

    #endregion

    #region Document Operations

    public async Task<TDocument?> GetAsync(string indexName, string documentId, CancellationToken cancellationToken = default)
    {
        var response = await _client.GetAsync<TDocument>(documentId, request => request.Index(indexName), cancellationToken);
        if (!response.IsValid && response.ApiCall.HttpStatusCode != 404)
            EnsureSuccess(response, $"get document '{documentId}'");

        return response.Found ? response.Source : null;
    }

    public async Task DeleteAsync(string indexName, string documentId, CancellationToken cancellationToken = default)
    {
        var response = await _client.DeleteAsync<TDocument>(documentId, request => request.Index(indexName), cancellationToken);
        if (!response.IsValid && response.ApiCall.HttpStatusCode != 404)
            EnsureSuccess(response, $"delete document '{documentId}'");
    }

    #endregion

    #region Search Operations

    public async Task<SearchResult<TDocument>> SearchAsync(ApplicationSearchRequest request, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var response = await _client.SearchAsync<TDocument>(descriptor =>
        {
            descriptor.Index(request.IndexName)
                .From((page - 1) * pageSize)
                .Size(pageSize)
                .Query(query => query.Bool(boolean => boolean
                    .Must(BuildTextQuery(query, request.Query))
                    .Filter(BuildFilters(query, request.Filters).ToArray())));
            return descriptor;
        }, cancellationToken);

        EnsureSuccess(response, $"search index '{request.IndexName}'");
        return new SearchResult<TDocument>(response.Documents.ToList(), response.Total, page, pageSize);
    }

    #endregion

    #region Alias Operations

    public Task<TDocument?> GetFromReadAliasAsync(string readAliasName, string documentId, CancellationToken cancellationToken = default)
        => GetAsync(readAliasName, documentId, cancellationToken);

    public Task DeleteFromWriteAliasAsync(string writeAliasName, string documentId, CancellationToken cancellationToken = default)
        => DeleteAsync(ValidateWriteAliasName(writeAliasName), documentId, cancellationToken);

    public Task IndexToWriteAliasAsync(string writeAliasName, string documentId, TDocument document, CancellationToken cancellationToken = default)
        => IndexAsync(ValidateWriteAliasName(writeAliasName), documentId, document, cancellationToken);

    public Task<BulkIndexResult> BulkIndexToWriteAliasAsync(string writeAliasName, IReadOnlyCollection<SearchDocument<TDocument>> documents, CancellationToken cancellationToken = default)
        => BulkIndexAsync(ValidateWriteAliasName(writeAliasName), documents, cancellationToken);

    public async Task SwitchAliasAsync(string aliasName, string newIndexName, string? currentIndexName = null, CancellationToken cancellationToken = default)
    {
        var response = await _client.Indices.BulkAliasAsync(descriptor =>
        {
            if (!string.IsNullOrWhiteSpace(currentIndexName))
                descriptor.Remove(remove => remove.Index(currentIndexName).Alias(aliasName));

            descriptor.Add(add => add.Index(newIndexName).Alias(aliasName).IsWriteIndex(true));
            return descriptor;
        }, cancellationToken);

        EnsureSuccess(response, $"switch alias '{aliasName}' to index '{newIndexName}'");
    }

    public async Task<IReadOnlyCollection<string>> GetAliasIndexesAsync(string aliasName, CancellationToken cancellationToken = default)
    {
        var response = await _client.Indices.GetAliasAsync(aliasName);
        EnsureSuccess(response, $"get indexes from alias '{aliasName}'");
        return response.Indices.Keys.Select(index => index.Name).ToArray();
    }

    public async Task AddIndexesToAliasAsync(string aliasName, IReadOnlyCollection<string> indexNames, string? writeIndexName = null, CancellationToken cancellationToken = default)
    {
        if (indexNames.Count == 0) return;

        var response = await _client.Indices.BulkAliasAsync(descriptor =>
        {
            foreach (var indexName in indexNames)
            {
                var isWriteIndex = string.Equals(indexName, writeIndexName, StringComparison.Ordinal);
                descriptor.Add(add => add.Index(indexName).Alias(aliasName).IsWriteIndex(isWriteIndex));
            }

            return descriptor;
        }, cancellationToken);

        EnsureSuccess(response, $"add indexes to alias '{aliasName}'");
    }

    public async Task RemoveIndexesFromAliasAsync(string aliasName, IReadOnlyCollection<string> indexNames, CancellationToken cancellationToken = default)
    {
        if (indexNames.Count == 0) return;

        var response = await _client.Indices.BulkAliasAsync(descriptor =>
        {
            foreach (var indexName in indexNames)
                descriptor.Remove(remove => remove.Index(indexName).Alias(aliasName));

            return descriptor;
        }, cancellationToken);

        EnsureSuccess(response, $"remove indexes from alias '{aliasName}'");
    }

    public async Task ReplaceAliasIndexesAsync(string aliasName, IReadOnlyCollection<string> indexNames, string? writeIndexName = null, CancellationToken cancellationToken = default)
    {
        var response = await _client.Indices.BulkAliasAsync(descriptor =>
        {
            descriptor.Remove(remove => remove.Index("*").Alias(aliasName));

            foreach (var indexName in indexNames)
            {
                var isWriteIndex = string.Equals(indexName, writeIndexName, StringComparison.Ordinal);
                descriptor.Add(add => add.Index(indexName).Alias(aliasName).IsWriteIndex(isWriteIndex));
            }

            return descriptor;
        }, cancellationToken);

        EnsureSuccess(response, $"replace indexes of alias '{aliasName}'");
    }

    public async Task ClearSingleIndexAliasAsync(string aliasName, CancellationToken cancellationToken = default)
    {
        var indexNames = await GetAliasIndexesAsync(aliasName, cancellationToken);
        if (indexNames.Count != 1)
            throw new InvalidOperationException($"Alias '{aliasName}' must point to exactly one index, but points to {indexNames.Count} indexes.");

        await RemoveAliasLinksAsync(aliasName, indexNames, cancellationToken);
    }

    public async Task ClearMergedAliasAsync(string aliasName, CancellationToken cancellationToken = default)
    {
        var indexNames = await GetAliasIndexesAsync(aliasName, cancellationToken);
        if (indexNames.Count == 0)
            return;

        await RemoveAliasLinksAsync(aliasName, indexNames, cancellationToken);
    }

    #endregion

    #region Alias Helpers

    private async Task RemoveAliasLinksAsync(string aliasName, IReadOnlyCollection<string> indexNames, CancellationToken cancellationToken)
    {
        var response = await _client.Indices.BulkAliasAsync(descriptor =>
        {
            foreach (var indexName in indexNames)
                descriptor.Remove(remove => remove.Index(indexName).Alias(aliasName));

            return descriptor;
        }, cancellationToken);

        EnsureSuccess(response, $"clear alias '{aliasName}'");
    }

    #endregion

    #region Query Helpers

    private static QueryContainer BuildTextQuery(QueryContainerDescriptor<TDocument> query, string? text)
        => string.IsNullOrWhiteSpace(text) ? query.MatchAll() : query.QueryString(queryString => queryString.Query(text));

    private static IEnumerable<QueryContainer> BuildFilters(QueryContainerDescriptor<TDocument> query, IReadOnlyDictionary<string, string>? filters)
        => filters?.Select(filter => query.Term(term => term.Field(filter.Key).Value(filter.Value))) ?? Enumerable.Empty<QueryContainer>();

    private static string ValidateWriteAliasName(string aliasName)
    {
        if (string.IsNullOrWhiteSpace(aliasName))
            throw new ArgumentException("Write alias name is required.", nameof(aliasName));

        return aliasName;
    }

    private static void EnsureSuccess(IResponse response, string operation)
    {
        if (!response.IsValid)
            throw new InvalidOperationException($"Failed to {operation}: {response.ServerError?.Error?.Reason ?? response.OriginalException?.Message ?? "unknown Elasticsearch error"}");
    }

    #endregion
}
