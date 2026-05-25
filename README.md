# Pulse

A distributed URL shortener with real-time click analytics, built as a .NET 10 microservices system.

---

## Overview

Paste a long URL, get a short code. Share the short link — every click is captured asynchronously, aggregated in a dedicated analytics service, and pushed live to a React dashboard via WebSockets. No page refresh needed.

---

## Architecture

```
Browser
  │
  │  HTTP / WebSocket
  ▼
┌─────────────────────────────────────────────────────────────────┐
│  nginx (frontend container, port 3000)                          │
│  • Serves the React SPA for all non-matched paths               │
│  • Regex proxy  /[a-zA-Z0-9_-]+  →  Gateway (short-code hits)  │
│  • Prefix proxy /api/            →  Gateway (API calls)         │
│  • Prefix proxy /hubs/           →  Gateway (WebSocket upgrade) │
└──────────────────────────┬──────────────────────────────────────┘
                           │ HTTP / WS
                           ▼
┌─────────────────────────────────────────────────────────────────┐
│  YARP Gateway  (port 8080)                                      │
│  Routes:                                                        │
│    /api/links/**      →  ShortenerApi   :5000                   │
│    /{code}            →  ShortenerApi   :5000  (redirect)       │
│    /api/analytics/**  →  AnalyticsService :5001                 │
│    /hubs/**           →  AnalyticsService :5001  (WS)           │
└────────────┬─────────────────────────────┬──────────────────────┘
             │                             │
             ▼                             ▼
┌────────────────────────┐   ┌─────────────────────────────────┐
│  ShortenerApi          │   │  AnalyticsService               │
│  (.NET 10 Minimal API) │   │  (.NET 10 Web + SignalR)        │
│                        │   │                                 │
│  POST /api/links       │   │  GET /api/analytics/stats       │
│  GET  /api/links       │   │  GET /api/analytics/stats/{code}│
│  GET  /{code} → 302    │   │  GET /api/analytics/clicks/{code│
│                        │   │  WS  /hubs/analytics            │
│  PostgreSQL            │   │                                 │
│  (pulse_shortener DB)  │   │  PostgreSQL                     │
└──────────┬─────────────┘   │  (pulse_analytics DB)           │
           │ publishes       └────────────┬────────────────────┘
           │ LinkClickedEvent             │ consumes
           │                             │
           └──────────────┬──────────────┘
                          ▼
                   ┌─────────────┐
                   │  RabbitMQ   │
                   └─────────────┘
```

### Services at a glance

| Service | Tech | Responsibility |
|---|---|---|
| **ShortenerApi** | .NET 10, EF Core, MassTransit | Create links, serve redirects, publish click events |
| **AnalyticsService** | .NET 10, EF Core, MassTransit, SignalR | Consume click events, aggregate stats, push live updates |
| **Gateway** | YARP 2.3 | Single ingress — route, WebSocket upgrade, no auth/transform logic |
| **Frontend** | React 19, Vite, Recharts, SignalR JS | Dashboard: shorten URLs, view links, live top-10 chart |
| **PostgreSQL 16** | — | Two isolated databases, one per service |
| **RabbitMQ 3.13** | — | Async message bus decoupling the two backend services |

---

## How It Works

### Shortening a URL

1. The React form POSTs `{ originalUrl, customCode? }` to `/api/links`.
2. nginx proxies the request to the Gateway, which routes it to **ShortenerApi**.
3. ShortenerApi generates an 8-character random code (or validates the custom one), persists the `ShortLink` record in **pulse_shortener**, and returns `{ shortCode, shortUrl, originalUrl, createdAt }`.
4. `shortUrl` is built from the forwarded `Host` header (via `X-Forwarded-Host` preserved by YARP and consumed by ASP.NET Core's `ForwardedHeaders` middleware), so it reflects `localhost:3000/abc12345` rather than the internal Docker hostname.

### Clicking a Short Link

```
Browser  →  nginx (regex match /{code})
         →  Gateway /{code}
         →  ShortenerApi GET /{code}
                │
                ├─ 1. Looks up ShortLink in DB
                ├─ 2. Publishes LinkClickedEvent to RabbitMQ
                │       { Id, ShortCode, OriginalUrl, ClickedAt,
                │         UserAgent, IpAddress, Referer }
                └─ 3. Returns HTTP 302 → OriginalUrl
```

The browser follows the redirect immediately. The click event travels asynchronously.

### Processing a Click (Analytics Pipeline)

```
RabbitMQ
  └─ LinkClickedConsumer (AnalyticsService)
        │
        ├─ 1. Persists ClickEvent row  (pulse_analytics.ClickEvents)
        ├─ 2. Upserts LinkStats row    (pulse_analytics.LinkStats)
        │       TotalClicks++, LastClickedAt = now
        │
        ├─ 3. SignalR broadcast → group "link:{shortCode}"
        │       ClickReceived { shortCode, totalClicks, clickedAt, ... }
        │
        └─ 4. SignalR broadcast → all clients
                StatsUpdated { shortCode, originalUrl,
                               totalClicks, lastClickedAt }
```

### Real-Time Dashboard

- On load the frontend fetches `/api/analytics/stats` (top-100 snapshot) and `/api/links` (link list).
- The `useAnalyticsHub` hook opens a SignalR WebSocket to `/hubs/analytics`.
- Every `StatsUpdated` message merges into a `liveStats` map (keyed by `shortCode`).
- `mergedStats` is recomputed via `useMemo`: it unions the API snapshot with every live entry, then sorts descending by `totalClicks`. New links that receive their first click while the page is open appear automatically — no poll, no refresh.
- The bar chart renders the top 10 entries from `mergedStats` and re-renders on every WebSocket push.

---

## Project Structure

```
Pulse/
├── src/
│   ├── ShortenerApi/           # Link creation & redirect service
│   │   ├── Data/               # EF Core DbContext + ShortLink model
│   │   ├── Features/Links/     # Minimal API endpoints
│   │   ├── Migrations/         # EF Core migration history
│   │   └── Dockerfile
│   │
│   ├── AnalyticsService/       # Click analytics & real-time service
│   │   ├── Consumers/          # MassTransit: LinkClickedConsumer
│   │   ├── Data/               # EF Core DbContext + models
│   │   ├── Features/           # Minimal API analytics endpoints
│   │   ├── Hubs/               # SignalR AnalyticsHub
│   │   ├── Migrations/         # EF Core migration history
│   │   └── Dockerfile
│   │
│   ├── Gateway/                # YARP reverse proxy
│   │   ├── appsettings.json    # Route & cluster definitions
│   │   └── Dockerfile
│   │
│   └── Shared/Contracts/       # Shared event contracts (NuGet-free)
│       └── Events/LinkClickedEvent.cs
│
├── frontend/                   # React + TypeScript SPA
│   ├── src/
│   │   ├── App.tsx             # Main dashboard component
│   │   ├── api.ts              # Typed REST client
│   │   └── useAnalyticsHub.ts  # SignalR hook
│   ├── nginx.conf              # Production nginx config
│   └── Dockerfile              # Multi-stage: Vite build → nginx
│
├── tests/
│   └── IntegrationTests/       # xUnit + Testcontainers tests
│
├── docker/
│   └── init-db.sql             # Creates pulse_shortener & pulse_analytics DBs
│
├── docker-compose.yml
└── Pulse.slnx
```

---

## Tech Stack

| Layer | Technology |
|---|---|
| Backend runtime | .NET 10, ASP.NET Core Minimal APIs |
| ORM | Entity Framework Core 10 + Npgsql |
| Messaging | MassTransit 8.3.6 over RabbitMQ 3.13 |
| Real-time | ASP.NET Core SignalR |
| API Gateway | YARP 2.3 |
| Database | PostgreSQL 16 |
| Frontend framework | React 19 + TypeScript 5.7 |
| Build tool | Vite 6 |
| Charts | Recharts 2 |
| Containerisation | Docker + Docker Compose |
| Tests | xUnit + Testcontainers |

---

## Running Locally

**Prerequisites:** Docker Desktop

```bash
docker-compose up --build
```

| URL | What |
|---|---|
| http://localhost:3000 | React dashboard |
| http://localhost:8080 | Gateway (direct API access) |
| http://localhost:15672 | RabbitMQ management UI (guest / guest) |
| http://localhost:5432 | PostgreSQL |

To shorten a link, use the dashboard or call the API directly:

```bash
curl -X POST http://localhost:8080/api/links \
     -H "Content-Type: application/json" \
     -d '{"originalUrl": "https://example.com/some/long/path"}'
```

Response:
```json
{
  "shortCode": "aB3xY9qZ",
  "shortUrl": "http://localhost:3000/aB3xY9qZ",
  "originalUrl": "https://example.com/some/long/path",
  "createdAt": "2026-05-25T12:00:00Z"
}
```

Visiting `http://localhost:3000/aB3xY9qZ` in a browser redirects immediately and increments the click counter live on the dashboard.

---

## API Reference

### ShortenerApi

| Method | Path | Description |
|---|---|---|
| `POST` | `/api/links` | Create a short link |
| `GET` | `/api/links` | List 100 most recent links |
| `GET` | `/{code}` | Redirect to original URL (302) |

### AnalyticsService

| Method | Path | Description |
|---|---|---|
| `GET` | `/api/analytics/stats` | Top 100 links by click count |
| `GET` | `/api/analytics/stats/{code}` | Stats for a specific short code |
| `GET` | `/api/analytics/clicks/{code}` | Paginated click history for a link |
| `WS` | `/hubs/analytics` | SignalR hub for live updates |

### SignalR Events (server → client)

| Event | Payload | When |
|---|---|---|
| `StatsUpdated` | `{ shortCode, originalUrl, totalClicks, lastClickedAt }` | After every click, broadcast to all clients |
| `ClickReceived` | `{ shortCode, totalClicks, clickedAt, userAgent, referer }` | After every click, sent only to subscribers of that link's group |

### SignalR Methods (client → server)

| Method | Arg | Effect |
|---|---|---|
| `SubscribeToLink` | `shortCode` | Join group `link:{shortCode}` to receive `ClickReceived` events |
| `UnsubscribeFromLink` | `shortCode` | Leave the group |

---

## Design Decisions

**Why two databases?**
Each service owns its schema. ShortenerApi never queries analytics tables and vice versa. If either service is redeployed or its schema changes, the other is unaffected.

**Why MassTransit over raw RabbitMQ?**
MassTransit handles queue naming, consumer registration, retry policies, and serialization. The services declare intent (producer/consumer of a contract type) and the plumbing is automatic.

**Why YARP instead of direct service URLs in the frontend?**
A single origin avoids CORS in production. The frontend always talks to the same host; routing decisions live in Gateway config, not scattered across client code.

**Why ForwardedHeaders middleware in ShortenerApi?**
YARP rewrites the `Host` header to the upstream address (`shortener-api:5000`). Without forwarded-headers processing the generated `shortUrl` would contain the internal Docker hostname. `X-Forwarded-Host` carries the original public host, which `ForwardedHeaders` middleware promotes back to `HttpContext.Request.Host`.

**Why nginx regex location for short codes?**
The React SPA is a catch-all on `/`. Without a higher-priority rule, short-code paths like `/aB3x` would be served as the SPA and the redirect would never happen. The regex location matches any path that looks like a short code and proxies it upstream before the SPA catch-all fires.
