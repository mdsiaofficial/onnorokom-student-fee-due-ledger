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
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(60);

    private static readonly DistributedCacheEntryOptions EntryOptions = new()
    {
        AbsoluteExpirationRelativeToNow = Ttl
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

    private void Suspend(Exception ex, string operation, TimeSpan? duration = null)
    {
        var pause = duration ?? BackoffAfterFailure;
        ExtendSuspension(pause);
        _logger.LogWarning(ex, "Redis cache {Operation} failed; serving from the database (cache paused for {Seconds}s).",
            operation, pause.TotalSeconds);
    }

    private void ExtendSuspension(TimeSpan pause)
    {
        var until = Environment.TickCount64 + (long)pause.TotalMilliseconds;
        long current;
        while ((current = Interlocked.Read(ref _skipUntilTick)) < until
            && Interlocked.CompareExchange(ref _skipUntilTick, until, current) != current)
        {
        }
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
        if (Suspended)
        {
            // Redis is down or unreachable: don't wait on a timeout. The entry may survive, so keep bypassing
            // the cache for a full TTL; by then any entry written before this change has expired.
            ExtendSuspension(Ttl);
            return;
        }

        try
        {
            // Not tied to the request's cancellation token: a half-finished invalidation would leave stale data.
            await _cache.RemoveAsync(key);
        }
        catch (Exception ex)
        {
            // Entries written before now expire within one TTL, so bypassing the cache that long makes the lost invalidation safe.
            Suspend(ex, "invalidate", Ttl);
        }
    }
}
