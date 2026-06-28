# URL Shortener + Analytics

[![CI](https://github.com/ouma1a/url-shortener/actions/workflows/ci.yml/badge.svg)](https://github.com/ouma1a/url-shortener/actions/workflows/ci.yml)

A fast link shortener with click analytics, **Redis** persistence, and built-in **per-IP rate limiting**, built with **ASP.NET Core Minimal APIs (.NET 8)**.

## Features
- **Shorten** any http(s) URL to a random base62 code, or claim a **custom alias**.
- **Redirect** (`302`) from the short code to the original URL, counting each click.
- **Analytics** per link: total clicks, last-accessed time, and a per-day click breakdown.
- **Redis-backed** storage (hashes for links + analytics, a sorted set for listing), behind an
  `ILinkStore` interface — with an in-memory implementation so the app and tests run with **zero
  infrastructure**.
- **Rate limiting** on link creation via .NET 8's built-in rate limiter (fixed window, partitioned
  by client IP).

## Architecture

```
POST /api/links ──▶ ShortCodeGenerator ──▶ ILinkStore.TryCreate ──▶ 201 { code, shortUrl }
                                                   │
GET /{code} ──▶ ILinkStore.Get ──▶ 302 Redirect ──┘
                      │
                      └─▶ RegisterClick (total + per-day counters)

GET /api/links/{code} ──▶ analytics (clicks, lastAccessed, clicksByDay)
```

`ILinkStore` has two implementations: `RedisLinkStore` (production) and `InMemoryLinkStore`
(tests / local). The app picks Redis automatically when `ConnectionStrings:Redis` is set,
otherwise it runs fully in-memory.

## API

| Method | Route                | Description                                             |
|--------|----------------------|---------------------------------------------------------|
| GET    | `/health`            | Liveness check                                          |
| POST   | `/api/links`         | Create a short link (`url`, optional `customAlias`) — rate limited |
| GET    | `/{code}`            | Redirect to the original URL (counts a click)           |
| GET    | `/api/links/{code}`  | Analytics for a link                                    |
| GET    | `/api/links`         | List links (newest first, `?limit=`)                    |
| DELETE | `/api/links/{code}`  | Delete a link and its analytics                         |

## Running it

**In-memory (no setup):**
```bash
dotnet run --project src/UrlShortener.Api
# API on http://localhost:5080
```

**With Redis (durable):**
```bash
docker compose up -d                 # starts Redis on :6379
ConnectionStrings__Redis=localhost:6379 dotnet run --project src/UrlShortener.Api
```

Then use [`requests.http`](requests.http) (VS Code REST Client / Rider) to try it.

## Tests

```bash
dotnet test
```

Covers the short-code generator (length, charset, uniqueness), the in-memory store
(create/duplicate/click counting/thread-safety/delete/list), and the HTTP endpoints end-to-end
via `WebApplicationFactory` — including the redirect→click flow, validation, alias conflicts,
and the rate limiter returning `429`.

## Configuration (`appsettings.json`)

| Setting                       | Default | Meaning                                       |
|-------------------------------|---------|-----------------------------------------------|
| `ConnectionStrings:Redis`     | `""`    | Redis endpoint; empty → in-memory store        |
| `Shortener:CodeLength`        | `7`     | Length of generated base62 codes               |
| `Shortener:BaseUrl`           | `""`    | Base for returned short URLs; empty → request host |
| `Shortener:RatePermitPerMinute` | `20`  | Allowed `POST /api/links` per minute, per IP   |

## Tech
.NET 8 · ASP.NET Core Minimal APIs · StackExchange.Redis · `System.Threading.RateLimiting` · xUnit · `WebApplicationFactory`
