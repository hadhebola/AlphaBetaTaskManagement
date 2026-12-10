# Employee Task Management API

ASP.NET Core 8 Web API · EF Core 8 (Code First) · SQL Server · JWT access + rotating refresh tokens · xUnit tests.

## Run it

```bash
# 1. Generate the initial migration once (commit the result)
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate -p src/TaskManagement.Api -o Data/Migrations

# 2. Point the connection string at your SQL Server
#    src/TaskManagement.Api/appsettings.json -> ConnectionStrings:DefaultConnection
#    (defaults to LocalDB: (localdb)\mssqllocaldb)

# 3. Set a real signing key outside development (min 32 bytes)
dotnet user-secrets init -p src/TaskManagement.Api
dotnet user-secrets set "Jwt:Key" "<long random secret>" -p src/TaskManagement.Api

# 4. Run (Development: applies migrations + seeds a demo user, Swagger at /swagger)
dotnet run --project src/TaskManagement.Api
```

Demo login (Development seed, idempotent): `demo@taskmanagement.local` / `Demo#12345`

```bash
dotnet test
```

Tests use in-memory SQLite (no SQL Server needed). `TestAppDbContext` emulates `rowversion` and `DateTimeOffset`
ordering so optimistic concurrency and sorting are exercised for real.

## Endpoints

| Method | Route | Notes |
|---|---|---|
| POST | `/api/auth/register` | 201, 400, 409 |
| POST | `/api/auth/login` | returns access + refresh token |
| POST | `/api/auth/refresh` | rotates the refresh token |
| POST | `/api/auth/logout` | auth required; revokes the refresh-token family |
| GET | `/api/tasks?search=&status=&priority=&sortBy=&sortOrder=&page=&pageSize=` | paged, user-scoped |
| GET | `/api/tasks/{id}` | 404 if missing **or not yours** |
| POST | `/api/tasks` | due date must not be in the past |
| PUT | `/api/tasks/{id}` | requires `rowVersion`; 409 on conflict |
| DELETE | `/api/tasks/{id}` | 204 |
| GET | `/api/tasks/summary` | total / pending / in-progress / completed / overdue |

`sortBy`: `dueDate` (default) · `priority` · `createdAt`. `sortOrder`: `asc` (default) · `desc`. `pageSize` max 100.

## Design decisions (good talking points)

- **Identity from the token only.** `ICurrentUser` reads the verified `sub` claim; no endpoint accepts a user id.
- **Ownership = part of the query.** Every task lookup filters `Id && UserId`, so another user's task is a plain **404**
  and existence never leaks (chosen over 403).
- **Token lifecycle.** 15-min JWT; refresh tokens are 64 random bytes, stored only as SHA-256 hashes, rotated on every
  use, grouped in a *family*. Replaying an already-rotated token revokes the whole family (theft detection). Logout revokes the family.
- **Optimistic concurrency.** `RowVersion` (`[Timestamp]`/`IsRowVersion`) is returned in every task DTO (base64 in JSON).
  `PUT` sets it as the EF *original value*; a stale version -> `DbUpdateConcurrencyException` -> **409 ProblemDetails**.
- **Domain rules live in `TaskItem`.** Field limits, "due date not in the past on creation", and status transitions
  (`Pending→InProgress|Completed`, `InProgress→Pending|Completed`, `Completed→InProgress`; `Completed→Pending` rejected).
- **Time zones.** Clients may send any offset; everything is normalised to UTC and stored as `DateTimeOffset`.
  `TimeProvider` is injected so "now" is testable.
- **Everything happens in SQL.** Search/filter/sort/paging run server-side with `AsNoTracking()` and direct DTO projection;
  the summary uses `GROUP BY` plus a `COUNT`. Sorting has an `Id` tie-breaker so pages are stable.
- **Indexes.** Unique `Users.Email`; composite `(UserId, Status, DueDateUtc)` and `(UserId, DueDateUtc)` on Tasks.
- **Errors.** `IExceptionHandler` + `AddProblemDetails` + `UseStatusCodePages` -> every 400/401/403/404/409/500 is
  `application/problem+json` with a `traceId`; 500s never expose internals.

## Known trade-offs / what I'd do next

- No rate limiting or account lockout on login.
- Concurrent refresh requests with the *same* token can race; a DB-level guard (rowversion on `RefreshTokens`) would close it.
- Search uses `LOWER(Title) LIKE '%term%'` (can't use an index); full-text search would scale better.
- Status-transition rules are my interpretation of the brief; they are one switch expression in `TaskItem.CanTransition`.
