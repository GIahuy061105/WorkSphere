# WorkSphere — Enterprise Workforce & Task Management System

**WorkSphere** is a RESTful enterprise backend and modern React + TypeScript frontend built with **C# / .NET 10**, **ASP.NET Core Web API**, **Entity Framework Core**, **PostgreSQL**, **Redis**, **Hangfire**, and **Clean Architecture**.

---

## Architecture

WorkSphere follows **Clean Architecture** with strict dependency rules (`API -> Application -> Domain`, `Infrastructure -> Application -> Domain`):

```
WorkSphere.slnx
├── src/
│   ├── WorkSphere.Domain/          # Pure POCO Entities (25 tables), Enums, Constants, Repository Interfaces
│   ├── WorkSphere.Application/     # Business Services, DTOs, FluentValidation Validators, AppExceptions
│   ├── WorkSphere.Infrastructure/  # EF Core DbContext, Fluent API Configs, Migrations, Seed, JWT, RBAC, Redis, Hangfire
│   └── WorkSphere.API/             # REST v1 Controllers, GlobalExceptionHandler (RFC 9457), Rate Limiting, Swagger
└── tests/
    ├── WorkSphere.UnitTests/       # xUnit + Moq service & validator tests
    └── WorkSphere.IntegrationTests/# WebApplicationFactory + SQLite in-memory end-to-end tests
```

---

## Entity Relationship Diagram (ERD)

```mermaid
erDiagram
    Users ||--o{ RefreshTokens : has
    Users ||--o{ LoginHistories : logs
    Users ||--o{ UserRoles : has
    Roles ||--o{ UserRoles : assigned_to
    Roles ||--o{ RolePermissions : grants
    Permissions ||--o{ RolePermissions : belongs_to
    Users ||--o| Employees : extends
    Departments ||--o{ Employees : employs
    Departments ||--o{ Teams : contains
    Teams ||--o{ TeamMembers : includes
    Employees ||--o{ TeamMembers : joins
    Projects ||--o{ ProjectMembers : has
    Users ||--o{ ProjectMembers : participates
    Projects ||--o{ Tasks : contains
    Tasks ||--o{ TaskAssignees : assigned_to
    Users ||--o{ TaskAssignees : works_on
    Tasks ||--o{ Subtasks : breaks_into
    Tasks ||--o{ TaskDependencies : depends_on
    Tasks ||--o{ TaskComments : has
    Tasks ||--o{ TaskAttachments : has
    Tasks ||--o{ TaskHistories : tracks
    Tasks ||--o{ TimeEntries : logs
    Users ||--o{ Notifications : receives
    Users ||--o| NotificationPreferences : configures
    Users ||--o{ AuditLogs : triggers
```

---

## Key Features & Engineering Highlights

1. **Authentication & Security**
   - ASP.NET Core Identity `PasswordHasher<User>` (PBKDF2)
   - JWT Access Token + **Refresh Token Rotation** with reuse detection (revokes all active tokens on token reuse)
   - Multi-device logout, account lockout after 5 failed attempts, login history tracking
   - Fixed-window Rate Limiting on sensitive `/api/v1/auth/*` endpoints

2. **Fine-Grained RBAC (Role & Permission-Based Authorization)**
   - Custom `IAuthorizationPolicyProvider` & `AuthorizationHandler` (`[HasPermission("projects.create")]`)
   - 5 seeded system roles (`Super Admin`, `Admin`, `Project Manager`, `Team Leader`, `Employee`) and 23 granular permissions

3. **Transactional Workflows & Optimistic Concurrency**
   - **Project Creation Transaction**: Atomically creates Project + Project Manager + Members + Default Kickoff Task
   - **Optimistic Concurrency (`RowVersion`)**: Concurrent task updates with stale `RowVersion` return **HTTP 409 Conflict**
   - **Workflow Rules**: Prevents marking a Task as `Done` while Subtasks are incomplete; BFS cycle detection on `TaskDependencies`

4. **Observability, Caching & Background Jobs**
   - Global exception handling returning **RFC 9457 ProblemDetails** with `traceId`
   - Structured logging with **Serilog**
   - **Redis** caching for dashboard analytics (with graceful fallback to distributed memory cache)
   - **Hangfire** recurring job (`OverdueTaskNotificationJob`) with idempotency keys to prevent duplicate alerts

---

## Getting Started

### Option 1: Docker Compose (Recommended)

```bash
cp .env.example .env
docker compose up --build -d
```

- **Web UI (React)**: `http://localhost:3000`
- **Swagger UI**: `http://localhost:8080/swagger`
- **Health Check**: `http://localhost:8080/health`
- **Hangfire Dashboard**: `http://localhost:8080/hangfire`

### Option 2: Local .NET CLI

```bash
dotnet restore WorkSphere.slnx
dotnet build WorkSphere.slnx
dotnet test WorkSphere.slnx
dotnet run --project src/WorkSphere.API/WorkSphere.API.csproj
```

### Default Seeded Accounts (Development)

| Role | Email | Password |
| :--- | :--- | :--- |
| Super Admin | `admin@worksphere.local` | `Admin@123` |
| Project Manager | `pm@worksphere.local` | `Pm@12345` |
| Employee | `employee@worksphere.local` | `Emp@1234` |

---

## Main API Endpoints (`/api/v1`)

- **Auth**: `POST /auth/login`, `/auth/refresh`, `/auth/logout`, `/auth/change-password`, `/auth/forgot-password`, `/auth/reset-password`, `/auth/register`, `GET /auth/me`
- **Roles & Permissions**: `GET/POST/PUT/DELETE /roles`, `GET /permissions`, `POST /roles/{id}/permissions`, `POST /users/{userId}/roles`
- **Employees & Org**: `GET/POST/PUT/DELETE /employees`, `/departments`, `/teams`
- **Projects**: `GET/POST/PUT /projects`, `GET /projects/{id}/overview`, `POST /projects/{id}/members`
- **Tasks**: `GET/POST/PUT /tasks`, `PATCH /tasks/{id}/status`, `POST /tasks/{id}/assign`, `POST /tasks/{id}/comments`, `GET /tasks/{id}/history`, `POST /tasks/{id}/subtasks`, `POST /tasks/{id}/dependencies`, `POST /tasks/{id}/time-entries`
- **Reports & Admin**: `GET /reports/dashboard`, `/reports/projects`, `/reports/employees`, `/reports/overdue-tasks`, `GET /audit-logs`, `GET /notifications`, `PATCH /notifications/{id}/read`, `GET/PUT /system-settings`
