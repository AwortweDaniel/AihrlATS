# Aihrly ATS — Junior Backend Developer Assessment

A team-side recruitment pipeline API built with **ASP.NET Core 8**, **PostgreSQL**, and **EF Core**.

---

<!-- ## How to Run Locally -->

<!-- Prerequisites -->
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- PostgreSQL running locally (or Docker — see below)
- Visual Studio 2022+ or VS Code with C# Dev Kit

 <!-- 1. Set up PostgreSQL -->

<!-- **Option A - Docker (easiest):** -->
```bash
docker run --name aihrly-pg -e POSTGRES_PASSWORD=postgres -p 5432:5432 -d postgres:16
```

<!-- **Option B- Local PostgreSQL:**   -->
Make sure PostgreSQL is running and a user `postgres` with password `postgres` exists.

 <!-- 2. Configure the connection string -->

Edit `src/AihrlATS.Api/appsettings.json` if your Postgres credentials differ:

```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=aihrly_ats;Username=postgres;Password=postgres"
}
```

<!--3. Run the API -->

```bash
cd src/AihrlATS.Api
dotnet restore
dotnet run
```

The API starts on `https://localhost:5001`. Migrations run automatically on startup - the `aihrly_ats` database and all tables are created for you.

Swagger UI: `https://localhost:5001/swagger`

---

<!-- How to Run the Tests -->

```bash
cd tests/AihrlATS.Tests
dotnet test
```

Tests use an **in-memory database** - no Postgres needed to run them.

---

<!-- Seeded Team Members -->

Three team members are seeded at startup:

| ID | Name | Email | Role |
|----|------|-------|------|
| `11111111-1111-1111-1111-111111111111` | Alice Recruiter | alice@aihrly.com | recruiter |
| `22222222-2222-2222-2222-222222222222` | Bob Manager | bob@aihrly.com | hiring_manager |
| `33333333-3333-3333-3333-333333333333` | Carol Recruiter | carol@aihrly.com | recruiter |

Use any of these IDs in the `X-Team-Member-Id` header when hitting mutating endpoints.

---

## Quick API Reference

| Method | Endpoint | Auth Required |
|--------|----------|---------------|
| POST | `/api/jobs` | -|
| GET | `/api/jobs?status=open&page=1&pageSize=20` | - |
| GET | `/api/jobs/{id}` | - |
| POST | `/api/jobs/{jobId}/applications` | No |
| GET | `/api/jobs/{jobId}/applications?stage=screening` | - |
| GET | `/api/applications/{id}` |- |
| PATCH | `/api/applications/{id}/stage` |  X-Team-Member-Id |
| POST | `/api/applications/{id}/notes` |  X-Team-Member-Id |
| GET | `/api/applications/{id}/notes` | -|
| PUT | `/api/applications/{id}/scores/culture-fit` | X-Team-Member-Id |
| PUT | `/api/applications/{id}/scores/interview` | X-Team-Member-Id |
| PUT | `/api/applications/{id}/scores/assessment` | X-Team-Member-Id |

---

<!-- Pipeline Stages -->

```
applied -> screening -> interview -> offer ->hired
   |          |          |         |
rejected   rejected    rejected  rejected
```

Invalid transitions (e.g. `applied -> hired`) return `400` with a problem+json body.

---

<!-- Part 2 - Deep Dive: Option A (Background Job) -->

When an application moves to `hired` or `rejected`, the `PATCH /stage` endpoint immediately returns `200`, then asynchronously:

1. Logs a line: `[NOTIFICATION] Application {id} moved to '{stage}' - email sent.`
2. Inserts a row into the `Notifications` table with `type = "hired_notification"` or `"rejected_notification"`.

This is implemented using a **`Channel<T>` queue** + **`BackgroundService`** - no Hangfire, no external broker, just .NET built-ins. The worker runs in the same process, so no additional services need to be started.

**Design decisions and trade-offs:**
- `Channel.CreateUnbounded` is used for simplicity. For production you'd want a bounded channel or an external queue (e.g. RabbitMQ, Azure Service Bus) so in-process crashes don't lose messages.
- The worker uses `IServiceScopeFactory` to create a fresh DI scope per message, which is the correct pattern for using scoped services (like DbContext) inside a singleton-lifetime `BackgroundService`.
- The `PATCH /stage` endpoint returns immediately — the notification is never in the request path.

---

 <!-- Assumptions Made -->

1. `X-Team-Member-Id` resolves to a seeded team member. No JWT/OAuth was implemented as specified.
2. Scores are stored one-per-dimension-per-application (upsert semantics, PUT overwrites).
3. `GET /api/jobs/{jobId}/applications` does not require auth — useful for pipeline dashboard viewing.
4. The `aihrly_ats` database is created automatically; no manual SQL setup needed.

<!-- What I'd Improve With More Time -->

- Add `GET /api/team-members` so consumers can discover valid IDs without hardcoding.
- Add Dockerfile + docker-compose.yml for a one-command startup.
- Add GitHub Actions CI to run tests on push.
- Replace in-process notification queue with a durable broker for production reliability.
- Add OpenAPI operation summaries and example payloads to all endpoints.
