using System.Text.Json;
using Application;
using StackExchange.Redis;

namespace Infrastructure;

public class RedisProgramCache(IConnectionMultiplexer redis) : IProgramCache
{
    // The key includes a version number. A change bumps the version,
    // so a slow reader can never put old data under the new key.
    private const string VersionKey = "programs:version";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<List<ProgramDto>> GetOrLoadAsync(Func<Task<List<ProgramDto>>> load)
    {
        string? key = null;
        try
        {
            var cache = redis.GetDatabase();
            key = $"programs:{(long)await cache.StringGetAsync(VersionKey)}";
            string? hit = await cache.StringGetAsync(key);
            if (hit is not null)
                return JsonSerializer.Deserialize<List<ProgramDto>>(hit, Json) ?? [];
        }
        catch (RedisException) { /* Redis is only a cache: fall back to the database. */ }
        catch (TimeoutException) { }

        var programs = await load();
        try
        {
            if (key is not null)
                await redis.GetDatabase().StringSetAsync(
                    key, JsonSerializer.Serialize(programs, Json), TimeSpan.FromSeconds(60));
        }
        catch (RedisException) { }
        catch (TimeoutException) { }
        return programs;
    }

    public async Task InvalidateAsync()
    {
        // The database change is already saved. If Redis is down, the 60 second expiry covers it.
        try { await redis.GetDatabase().StringIncrementAsync(VersionKey); }
        catch (RedisException) { }
        catch (TimeoutException) { }
    }
}