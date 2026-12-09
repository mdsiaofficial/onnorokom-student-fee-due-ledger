using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace StudentFeeLedger.Api.Infrastructure.Caching;

/// <summary>
/// Read-through cache for the rarely changing branch/program lists. Redis only ever holds these
/// derived lists (never money, receipts, counters or locks), and every Redis failure falls back to the DB.
/// </summary>
public class CatalogCache
{
    public const string BranchesKey = "catalog:branches:v1";
    public const string ProgramsKey = "catalog:programs:v1";

    // Absolute expiry bounds staleness if an invalidation is lost (Redis outage, or a read racing a write).
    private static readonly DistributedCacheEntryOptions EntryOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60)
    };

    private static readonly TimeSpan BackoffAfterFailure = TimeSpan.FromSeconds(10);

    private readonly IDistributedCache _cache;
    private readonly ILogger<CatalogCache> _logger;
    private long _skipUntilTick;

    public CatalogCache(IDistributedCache cache, ILogger<CatalogCache> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    private bool Suspended => Environment.TickCount64 < Interlocked.Read(ref _skipUntilTick);

    private void Suspend(Exception ex, string operation)
    {
        Interlocked.Exchange(ref _skipUntilTick, Environment.TickCount64 + (long)BackoffAfterFailure.TotalMilliseconds);
        _logger.LogWarning(ex, "Redis cache {Operation} failed; serving from the database (cache paused for {Seconds}s).",
            operation, BackoffAfterFailure.TotalSeconds);
    }

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, CancellationToken cancellationToken)
    {
        if (!Suspended)
        {
            try
            {
                var bytes = await _cache.GetAsync(key, cancellationToken);
                if (bytes is not null)
                {
                    var cached = JsonSerializer.Deserialize<T>(bytes, JsonSerializerOptions.Web);
                    if (cached is not null)
                    {
                        return cached;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Suspend(ex, "read");
            }
        }

        var value = await factory();

        if (!Suspended)
        {
            try
            {
                await _cache.SetAsync(key, JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web), EntryOptions, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Suspend(ex, "write");
            }
        }

        return value;
    }

    public async Task InvalidateAsync(string key)
    {
        try
        {
            // Not tied to the request's cancellation token: a half-finished invalidation would leave stale data.
            await _cache.RemoveAsync(key);
        }
        catch (Exception ex)
        {
            Suspend(ex, "invalidate");
        }
    }
}
