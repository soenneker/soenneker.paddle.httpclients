using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.Paddle.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.Paddle.HttpClients;

/// <inheritdoc cref="IPaddleOpenApiHttpClient" />
public sealed class PaddleOpenApiHttpClient : IPaddleOpenApiHttpClient
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;
    private string? _clientId;

    private static readonly Uri _prodBaseAddress = new("https://api.paddle.com");

    public PaddleOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(Volatile.Read(ref _clientId) ?? InitializeCacheKey(), _config, static config =>
        {
            string? baseUrl = config["Paddle:ClientBaseUrl"];
            var apiKey = config.GetStringStrict("Paddle:ApiKey");
            string authHeaderName = config["Paddle:AuthHeaderName"] ?? "Authorization";
            string? template = config["Paddle:AuthHeaderValueTemplate"];
            string authHeaderValue = template is null ? "Bearer " + apiKey : template.Replace("{token}", apiKey, StringComparison.Ordinal);
            string apiVersion = config["Paddle:ApiVersion"] ?? "1";

            return new HttpClientOptions
            {
                BaseAddress = baseUrl is null ? _prodBaseAddress : new Uri(baseUrl),
                DefaultRequestHeaders = new Dictionary<string, string>
                {
                    {authHeaderName, authHeaderValue},
                    {"Paddle-Version", apiVersion},
                }
            };
        }, cancellationToken);
    }

    private string InitializeCacheKey()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(bytes);
        string key = System.Buffers.Text.Base64Url.EncodeToString(bytes);
        return Interlocked.CompareExchange(ref _clientId, key, null) ?? key;
    }

    public void Dispose()
    {
        if (Volatile.Read(ref _clientId) is { } key)
            _httpClientCache.RemoveSync(key);
    }

    public ValueTask DisposeAsync()
    {
        return Volatile.Read(ref _clientId) is { } key ? _httpClientCache.Remove(key) : default;
    }
}
