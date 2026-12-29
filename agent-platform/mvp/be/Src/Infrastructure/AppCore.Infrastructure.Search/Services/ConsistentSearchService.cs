using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.Repositories;
using AppCore.Application.Interfaces.Services;
using AppCore.Application.Models.Search;

namespace AppCore.Infrastructure.Search.Services;

public sealed class ConsistentSearchService<TDocument> : IConsistentSearchService<TDocument>
    where TDocument : class
{
    private readonly ISearchRepository<TDocument> _searchRepository;
    private readonly ICacheService _cacheService;

    public ConsistentSearchService(
        ISearchRepository<TDocument> searchRepository,
        ICacheService cacheService)
    {
        _searchRepository = searchRepository;
        _cacheService = cacheService;
    }

    public async Task CacheLatestAsync(
        string indexOrAliasName,
        string documentId,
        TDocument document,
        string lastModifiedField,
        TimeSpan? absoluteExpiration = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var lastModified = GetFieldValue(document, lastModifiedField);
        if (lastModified is null)
            throw new ArgumentException($"Field '{lastModifiedField}' was not found or is null.", nameof(lastModifiedField));

        await _cacheService.SetAsync(
            BuildCacheKey(indexOrAliasName, documentId),
            new SearchConsistencyCacheEntry<TDocument>(document, lastModified),
            absoluteExpiration);
    }

    public async Task<TDocument?> GetAsync(
        string indexOrAliasName,
        string documentId,
        string lastModifiedField,
        CancellationToken cancellationToken = default)
    {
        var searchDocument = await _searchRepository.GetAsync(indexOrAliasName, documentId, cancellationToken);
        var cached = await GetCachedAsync(indexOrAliasName, documentId);
        return PickNewest(searchDocument, cached, lastModifiedField);
    }

    public async Task<SearchResult<TDocument>> SearchAsync(
        SearchRequest request,
        string lastModifiedField,
        string documentIdField = "Id",
        CancellationToken cancellationToken = default)
    {
        var result = await _searchRepository.SearchAsync(request, cancellationToken);
        var items = new List<TDocument>(result.Items.Count);

        foreach (var item in result.Items)
        {
            var documentId = GetFieldValue(item, documentIdField)?.ToString();
            if (string.IsNullOrWhiteSpace(documentId))
            {
                items.Add(item);
                continue;
            }

            var cached = await GetCachedAsync(request.IndexName, documentId);
            items.Add(PickNewest(item, cached, lastModifiedField)!);
        }

        return result with { Items = items };
    }

    private async Task<SearchConsistencyCacheEntry<TDocument>?> GetCachedAsync(string indexOrAliasName, string documentId)
        => await _cacheService.GetAsync<SearchConsistencyCacheEntry<TDocument>>(
            BuildCacheKey(indexOrAliasName, documentId));

    private static TDocument? PickNewest(
        TDocument? searchDocument,
        SearchConsistencyCacheEntry<TDocument>? cached,
        string lastModifiedField)
    {
        if (cached is null)
            return searchDocument;
        if (searchDocument is null)
            return cached.Document;

        var searchTimestamp = GetFieldValue(searchDocument, lastModifiedField);
        if (searchTimestamp is null)
            return cached.Document;

        return CompareLastModified(cached.LastModified, searchTimestamp) > 0
            ? cached.Document
            : searchDocument;
    }

    private static int CompareLastModified(object left, object right)
    {
        if (left is DateTime leftDateTime && right is DateTime rightDateTime)
            return leftDateTime.CompareTo(rightDateTime);
        if (left is DateTimeOffset leftOffset && right is DateTimeOffset rightOffset)
            return leftOffset.CompareTo(rightOffset);
        if (left is IComparable comparable && left.GetType() == right.GetType())
            return comparable.CompareTo(right);
        if (DateTimeOffset.TryParse(left.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var leftParsed)
            && DateTimeOffset.TryParse(right.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var rightParsed))
            return leftParsed.CompareTo(rightParsed);

        throw new InvalidOperationException($"Field values '{left}' and '{right}' are not comparable timestamps.");
    }

    private static object? GetFieldValue(TDocument document, string fieldName)
    {
        var property = typeof(TDocument).GetProperty(
            fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
        return property?.GetValue(document);
    }

    private static string BuildCacheKey(string indexOrAliasName, string documentId)
    {
        if (string.IsNullOrWhiteSpace(indexOrAliasName))
            throw new ArgumentException("Index or alias name is required.", nameof(indexOrAliasName));
        if (string.IsNullOrWhiteSpace(documentId))
            throw new ArgumentException("Document id is required.", nameof(documentId));

        return $"{indexOrAliasName}:{documentId}";
    }
}
