# System Architecture — ExamSphere

## 1. High-Level System Overview

ExamSphere uses a **decoupled client-server architecture** where two distinct React portal experiences communicate over REST + JWT with a single authoritative **ASP.NET Core (.NET 10) Web API** backed by **PostgreSQL 18**.

```mermaid
flowchart LR
    subgraph Frontend ["React + Vite Frontend (:5173)"]
        GW["Portal Gateway (/)"]
        SP["Staff Portal (/staff/*)\nAdmin & Examiner"]
        AP["Applicant Portal (/student/*)\nStudent + Exam Runner"]
        GW --> SP
        GW --> AP
    end

    subgraph Backend ["ASP.NET Core Web API (.NET 10 :5000)"]
        MW["ExceptionHandlingMiddleware\n+ CORS + JWT Bearer Auth"]
        CTRL["Controllers (10 API Modules)"]
        SVC["Business Services + DI"]
        BG["AttemptAutoFinalizationBackgroundService\n(Sweeps every 15s)"]
        EF["AppDbContext (EF Core + Npgsql)"]
        MW --> CTRL --> SVC --> EF
        BG --> SVC
    end

    DB[("PostgreSQL 18\nexamsphere DB")]

    SP -- "HTTPS/JSON + JWT" --> MW
    AP -- "HTTPS/JSON + JWT" --> MW
    EF -- "Parameterized SQL" --> DB
```

---

## 2. Backend Design Patterns & Layers

1. **Layered Separation**:
   - **Controllers (`backend/Controllers/`)**: Thin HTTP boundaries handling routing, `[Authorize(Roles = ...)]`, model binding, and HTTP status codes (`200`, `201`, `204`).
   - **Services (`backend/Services/`)**: Interface-backed (`IAuthService`, `IUserService`, `ISubjectService`, `IQuestionService`, `IExaminationService`, `IEvaluationService`, `IAttemptService`, `IResultService`, `IMonitoringService`, `IDashboardService`) containing all domain validation, ownership checks, and transaction boundaries.
   - **Data Access (`backend/Data/`)**: `AppDbContext` configures fluent relationships, unique constraints, delete behaviors, and query indexes; `DbSeeder` populates demo accounts and sample data when empty.
   - **Models (`backend/Models/`)** & **DTOs (`backend/DTOs/`)**: Database entities are never exposed directly over HTTP. DTOs strip sensitive fields (`PasswordHash`, `QuestionOption.IsCorrect` during attempts) and validate incoming payloads.
2. **Dependency Injection**:
   - All services are registered with scoped lifetimes (`AddScoped<...>()`), `JwtSettings` as a singleton, and `AttemptAutoFinalizationBackgroundService` as a hosted background service using `IServiceScopeFactory`.
3. **Centralized Error Handling (`backend/Middleware/`)**:
   - `ExceptionHandlingMiddleware` sits at the top of the request pipeline, converting typed `AppException`s (`BadRequestException`, `UnauthorizedException`, `ForbiddenException`, `NotFoundException`, `ConflictException`) into uniform JSON errors and masking unhandled exceptions with safe `500` responses.

---

## 3. Project Structure

```text
c:\rist\
├── backend/
│   ├── BackgroundServices/   # 15s periodic attempt expiration sweeper
│   ├── Controllers/          # 10 REST API controllers
│   ├── DTOs/                 # Validated request & safe response contracts
│   ├── Data/                 # AppDbContext + DbSeeder
│   ├── Middleware/           # AppExceptions + ExceptionHandlingMiddleware
│   ├── Migrations/           # EF Core PostgreSQL migrations
│   ├── Models/               # 11 domain entities + Enums
│   ├── Services/             # Business logic, JWT, grading, monitoring
│   └── Program.cs            # .env loader, DI, JWT, CORS, Swagger, migration startup
├── frontend/
│   └── src/
│       ├── api/              # Fetch client + JWT header injection
│       ├── components/       # PortalGateway, PortalLogin, PortalRoute, AttemptReviewModal
│       ├── context/          # AuthContext (portal-aware role enforcement)
│       ├── portals/staff/    # Dashboard, Users, Subjects, Questions, Exams, Monitoring
│       ├── portals/student/  # Assigned Exams, Exam Runner, Published Results
│       └── utils/            # UTC-to-local & countdown formatting
├── postman/                  # Postman collection & local environment
└── docs/                     # PRD, Plan, Status Tracker, ER, Architecture, API & Setup docs
```

---

## 4. Key Technical Decisions & Justifications

### 4.1 Authoritative Server-Side Time & Dual Auto-Finalization
- **Decision**: Store all timestamps in UTC (`DateTimeOffset` → PostgreSQL `timestamptz`) and compute `EffectiveEndUtc = Min(StartedAtUtc + DurationMinutes, ScheduledEndUtc)`.
- **Why**: Client clocks can be manipulated or out of sync. On the frontend, `ExamRunnerPage` computes `serverOffsetMs = Date.parse(serverUtcNow) - Date.now()` solely for display. On the backend, expiration is enforced in **two places**:
  1. **Lazily** inside `AttemptService` (`GetAssignedExams`, `StartOrResume`, `GetSession`, `SaveAnswer`, `Submit`) — immediately finalizing and returning `409 Conflict` if `UtcNow >= EffectiveEndUtc`.
  2. **Proactively** via `AttemptAutoFinalizationBackgroundService` every 15 seconds — finalizing and grading abandoned or disconnected sessions even if the student closes their browser.

### 4.2 Answer-Key Isolation & Duplicate Prevention
- **Decision**: Student attempt endpoints serialize `AttemptOptionDto` (`Id`, `OptionText`, `OptionOrder`) without `IsCorrect`. Answer review (`/api/results/attempt/{id}/review`) is blocked until `AttemptStatus != InProgress` AND `Examination.ResultsPublished == true`.
- **Database Guarantees**: Unique indexes on `(ExaminationId, StudentId)` in `ExamAttempts`, `(ExamAttemptId, QuestionId)` in `StudentAnswers`, and `ExamAttemptId` in `ExamResults`, combined with transactional evaluation in `EvaluationService`, prevent duplicate submissions and duplicate results even under concurrent requests (such as React `<StrictMode>` double-mounts).

### 4.3 Best-Effort Browser Monitoring & Anti-Copy Controls
- **Decision**: Monitor `visibilitychange` (`TabSwitch`), `window.blur` (`FocusLoss`), `fullscreenchange` (`FullscreenExit`), `paste` (`PasteAttempt`), `contextmenu` (`ContextMenuAttempt`), `PrintScreen` (`PrintScreenAttempt`), and `copy`/`cut` (clipboard scrambling + immediate alert + DB log), plus `user-select: none`, `@media print` hiding, and a dynamic student watermark.
- **Justification**: Web browsers intentionally sandbox OS actions (`Alt+Tab`, OS screenshot tools). Per competition rules, ExamSphere treats monitoring events strictly as **best-effort review signals** for Examiners and Administrators rather than claiming impossible OS-level cheat prevention.

### 4.4 Inline Question Creation into Question Bank
- **Decision**: `POST /api/examinations` and `PUT /api/examinations/{id}` accept both `questionIds` and inline `newQuestions`.
- **Why**: Examiners can author questions seamlessly while building an exam without switching screens, while `ExaminationService` persists every inline question into `Questions` + `QuestionOptions` inside the same database transaction so it remains reusable in the Question Bank.
