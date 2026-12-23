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
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.Vercel.HttpClients;

/// <inheritdoc cref="IVercelOpenApiHttpClient" />
public sealed class VercelOpenApiHttpClient : IVercelOpenApiHttpClient
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;
    private readonly string _cacheKey = HttpClientCacheKey.Create();

    private static readonly Uri _prodBaseAddress = new("https://api.vercel.com/");

    public VercelOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(_cacheKey, _config, static config =>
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

    public void Dispose()
    {
        _httpClientCache.RemoveSync(_cacheKey);
    }

    public ValueTask DisposeAsync()
    {
        return _httpClientCache.Remove(_cacheKey);
    }
}
