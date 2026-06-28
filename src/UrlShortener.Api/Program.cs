using System.Threading.RateLimiting;
using StackExchange.Redis;
using UrlShortener.Api.Endpoints;
using UrlShortener.Api.Options;
using UrlShortener.Api.Services;
using UrlShortener.Api.Stores;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ShortenerOptions>(builder.Configuration.GetSection(ShortenerOptions.SectionName));
var options = builder.Configuration.GetSection(ShortenerOptions.SectionName).Get<ShortenerOptions>()
              ?? new ShortenerOptions();

builder.Services.AddSingleton<ShortCodeGenerator>();

// Use Redis when a connection string is configured; otherwise fall back to an in-memory store,
// so the app and its tests run with zero infrastructure. The API depends only on ILinkStore.
var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));
    builder.Services.AddSingleton<ILinkStore, RedisLinkStore>();
}
else
{
    builder.Services.AddSingleton<ILinkStore, InMemoryLinkStore>();
}

// Per-IP fixed-window rate limit on link creation to stop abuse of the write path.
builder.Services.AddRateLimiter(rl =>
{
    rl.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    rl.AddPolicy("create", http =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.RatePermitPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

app.UseRateLimiter();
app.MapUrlEndpoints();

app.Run();

// Exposed so integration tests can spin up the app with WebApplicationFactory.
public partial class Program { }
