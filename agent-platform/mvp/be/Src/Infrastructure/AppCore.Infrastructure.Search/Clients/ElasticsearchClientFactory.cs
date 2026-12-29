using System;
using System.Linq;
using AppCore.Infrastructure.Search.Settings;
using Elasticsearch.Net;
using Microsoft.Extensions.Options;
using Nest;

namespace AppCore.Infrastructure.Search.Clients;

public interface IElasticsearchClientFactory
{
    IElasticClient Create();
}

public sealed class ElasticsearchClientFactory : IElasticsearchClientFactory
{
    private readonly ElasticsearchSettings _settings;

    public ElasticsearchClientFactory(IOptions<ElasticsearchSettings> options)
    {
        _settings = options.Value;
    }

    public IElasticClient Create()
    {
        if (_settings.Nodes.Length == 0)
            throw new InvalidOperationException("ElasticsearchSettings:Nodes must contain at least one node.");

        var pool = new StaticConnectionPool(_settings.Nodes.Select(uri => new Uri(uri)));
        var connection = new ConnectionSettings(pool)
            .RequestTimeout(TimeSpan.FromSeconds(_settings.RequestTimeoutSeconds))
            .MaximumRetries(_settings.MaxRetries);

        if (!string.IsNullOrWhiteSpace(_settings.Username))
            connection = connection.BasicAuthentication(_settings.Username, _settings.Password);

        return new ElasticClient(connection);
    }
}
