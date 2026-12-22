using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.Vercel.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.Vercel.HttpClients;

/// <inheritdoc cref="IVercelOpenApiHttpClient" />
public sealed class VercelOpenApiHttpClient : IVercelOpenApiHttpClient
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;
    private string? _cacheKey;

    private static readonly Uri _prodBaseAddress = new("https://api.vercel.com/");

    public VercelOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(Volatile.Read(ref _cacheKey) ?? InitializeCacheKey(), _config, static config =>
        {
            string? baseUrl = config["Vercel:ClientBaseUrl"];
            string accessToken = config["Vercel:AccessToken"] ?? config.GetStringStrict("Vercel:ApiKey");
            string authHeaderName = config["Vercel:AuthHeaderName"] ?? "Authorization";
            string? template = config["Vercel:AuthHeaderValueTemplate"];
            string authHeaderValue = template is null ? "Bearer " + accessToken : template.Replace("{token}", accessToken, StringComparison.Ordinal);

            return new HttpClientOptions
            {
                BaseAddress = baseUrl is null ? _prodBaseAddress : new Uri(baseUrl),
                DefaultRequestHeaders = new Dictionary<string, string>
                {
                    {authHeaderName, authHeaderValue},
                }
            };
        }, cancellationToken);
    }

    private string InitializeCacheKey()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(bytes);
        string key = System.Buffers.Text.Base64Url.EncodeToString(bytes);
        return Interlocked.CompareExchange(ref _cacheKey, key, null) ?? key;
    }

    public void Dispose()
    {
        if (Volatile.Read(ref _cacheKey) is { } key)
            _httpClientCache.RemoveSync(key);
    }

    public ValueTask DisposeAsync()
    {
        return Volatile.Read(ref _cacheKey) is { } key ? _httpClientCache.Remove(key) : default;
    }
}
