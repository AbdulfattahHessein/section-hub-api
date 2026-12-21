# SectionHub API

ASP.NET Core (net10.0) backend for SectionHub/SALMS — managing university sections and labs:
academic years and terms, course offerings, sections and sessions, attendance, grading with
bonus clamping, curriculum content, notifications and student profiles.

## Solution layout

| Project | Role |
|---|---|
| `Api` | Entry point, controllers, OpenAPI, rate limiting, background workers |
| `Application` | Use cases as vertical slices (MediatR), validators, ports |
| `Domain` | Entities, enums, domain errors — depends on nothing |
| `Database` | EF Core (SQL Server), configurations, migrations, seeders, interceptors |
| `Infrastructure` | JWT cookie auth, permissions, outbox pump, SignalR, email, Excel/PDF, storage |
| `Tests/*` | Unit tests, architecture tests (Mono.Cecil), integration tests (real SQL Server) |

Dependencies point inward only (`Api → Infrastructure → Database → Application → Domain`), and
the architecture tests enforce it by reading the compiled IL.

## Architecture at a glance

- **CQRS vertical slices**: one file per use case (`Create.cs`, `GetAll.cs`, …) with command,
  validator, handler and response together.
- **Result pattern** instead of exceptions for business errors; the API maps them to a unified
  `{ message }` envelope.
- **Permission-based authorization** (`resource:action`) plus row-level scoping by relationship
  (staff of a section, enrolled student, offering lead) — never by role name.
- **Transactional outbox** for notifications: intent is committed with the business change and a
  background pump delivers it (retry, dead-letter, cleanup).
- **Audit trail** through EF interceptors, with a daily cleanup worker.

## Running locally

Prerequisites: .NET 10 SDK, SQL Server.

```powershell
# Optional local overrides (never committed): JwtSettings:Secret, EmailSettings:SmtpPass
# See appsettings.Local.json.

dotnet run --project Api
```

- `appsettings.Development.json` points at `Server=.;Database=SectionHub`.
- Migrations run only when `Settings:AutoMigration` is true; seed data only when
  `Settings:SeedData` is true (both true by default in Development, false in Production).
- API docs (Scalar) are served when `Settings:ApiDocs` is true.

Seeded demo accounts (Development only): `admin@sectionhub.local` / `Admin@123456`, and
`ta@sectionhub.local`, `lead@sectionhub.local`, `student@sectionhub.local` / `Test@123456`.

## Configuration

| Key | Meaning |
|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server connection string (env var in deployment) |
| `JwtSettings:Secret` | Signing key, at least 32 chars (env var / user-secrets) |
| `JwtSettings:ExpiryMinutes` | Token lifetime |
| `EmailSettings:*` | SMTP settings for the (not yet delivered) email channel |
| `Settings:AutoMigration` / `SeedData` / `ApiDocs` | Startup switches |
| `AdminSeed:Email` / `AdminSeed:Password` | First admin, when seeding |

Credentials are never committed: `appsettings.Local.json` is untracked and production values
come from environment variables or a secret manager.

## Testing

```powershell
dotnet test SectionHub.slnx
```

- `SectionHub.ApplicationTests` — validators, policies, pure rules.
- `SectionHub.ArchitectureTests` — layer direction, module graphs, table read/write matrix,
  outbox handler coverage, read by IL analysis.
- `SectionHub.IntegrationTests` — boots the real API in-process against a throwaway SQL Server
  database (unique name per run, migrated, seeded, dropped afterwards). Requires a local
  SQL Server instance reachable as `Server=.`.

## Migrations

```powershell
dotnet ef migrations add <Name> --project Database --startup-project Api
dotnet ef database update --project Database --startup-project Api
```

Formatting is CSharpier (`dotnet tool restore`, then `dotnet csharpier .`).
