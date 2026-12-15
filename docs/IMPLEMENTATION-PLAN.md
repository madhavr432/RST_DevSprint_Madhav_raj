# Full Implementation Plan — ExamSphere

This document defines the exact step-by-step execution plan to build **ExamSphere** cleanly, verify every feature, maintain a meaningful Git commit history, and ensure every line of code is easy to explain during evaluation.

**Working Rule:** Before executing each phase, we review **what** we are building, **why** it is designed that way, and **how** it works.

---

## Repository & Folder Layout (Aligned with PDF Specification)

```text
c:\rist\
├── backend/
│   ├── Controllers/
│   ├── Services/
│   ├── Repositories/          # Or Data Access layer cleanly separated from Services
│   ├── Models/                # EF Core Entities & Enums
│   ├── DTOs/                  # Request/Response models (never expose PasswordHash or IsCorrect)
│   ├── Data/                  # AppDbContext & DbSeeder
│   ├── Middleware/            # Centralized Exception Handling
│   ├── BackgroundServices/    # Auto-finalization timer service
│   ├── Migrations/            # EF Core PostgreSQL migrations
│   ├── appsettings.json
│   ├── appsettings.Development.json (gitignored)
│   ├── .env.example
│   └── Program.cs
├── frontend/
│   ├── public/
│   ├── src/
│   │   ├── api/               # HTTP client + JWT interceptor + UTC/local date helpers
│   │   ├── context/           # AuthContext (JWT, user role, login/logout)
│   │   ├── portals/
│   │   │   ├── staff/         # Portal 1: Admin & Examiner Layout, Dashboard, Banks, Exams, Logs
│   │   │   └── student/       # Portal 2: Applicant Layout, Assigned Exams, Exam Runner, Results
│   │   ├── components/        # Shared UI components (ProtectedRoute, Timer, Modals, Alerts)
│   │   └── App.jsx
│   ├── package.json
│   └── .env.example
├── postman/                   # Exported Postman Collection + Environment JSONs (tracked in Git)
├── docs/
│   ├── RST_DevSprint_Problem_Statement.pdf
│   ├── PRD.md
│   ├── IMPLEMENTATION-PLAN.md
│   ├── API-DOCUMENTATION.md
│   ├── ER-DIAGRAM.md
│   ├── ARCHITECTURE.md
│   ├── HOW-TO-RUN.md
│   ├── backend-env-example.env
│   └── frontend-env-example.env
├── README.md
└── .gitignore
```

---

## Phase-by-Phase Execution Plan

### Phase 0: Git Verification, `.gitignore`, PostgreSQL DB & Env Templates
- **Goals:**
  1. Ensure `c:\rist` is connected to the proper Git repository (`RST_DevSprint_<YourName>`, branch `main`, collaborator `ricrbhopal` added on GitHub).
  2. Update `.gitignore` so `.NET` (`bin/`, `obj/`), `Node` (`node_modules/`, `dist/`), local `.env` / `appsettings.Development.json`, and `.postman/` are ignored, while `postman/` (exported collection) **is tracked**.
  3. Create `backend/.env.example`, `frontend/.env.example`, `docs/backend-env-example.env`, and `docs/frontend-env-example.env` (using placeholder credentials only).
  4. Verify PostgreSQL 18 connection locally and create the `examsphere` database.
- **Git Commit 1:** `Initialize project docs, environment templates, and gitignore configuration`

---

### Phase 1: Backend Project Setup, Architecture & Database Schema (EF Core + PostgreSQL)
- **Goals:**
  1. Create ASP.NET Core Web API project (`ExamSphere.Api`) in `backend/` targeting **.NET 10**.
  2. Install NuGet packages:
     - `Npgsql.EntityFrameworkCore.PostgreSQL`
     - `Microsoft.EntityFrameworkCore.Design`
     - `Microsoft.AspNetCore.Authentication.JwtBearer`
     - `Swashbuckle.AspNetCore`
  3. Implement centralized exception-handling middleware (`ExceptionHandlingMiddleware`) for consistent `400`, `401`, `403`, `404`, `409`, `500` JSON responses.
  4. Create EF Core Entities (`Users`, `Subjects`, `Questions`, `QuestionOptions`, `Examinations`, `ExamQuestions`, `ExamAssignments`, `ExamAttempts`, `StudentAnswers`, `ExamResults`, `ExamActivityLogs`) and `AppDbContext` with unique indexes and foreign key behaviors.
  5. Configure PostgreSQL connection via environment variables / local `appsettings.Development.json` (never committed).
  6. Generate initial EF Core migration and apply `dotnet ef database update`.
  7. Create `DbSeeder` with 3 demo accounts (1 Administrator, 1 Examiner, 2 Students), sample subjects, sample MCQs, and a sample exam for easy testing.
- **Git Commit 2:** `Add ASP.NET Core backend skeleton, EF Core PostgreSQL schema, and initial migration`

---

### Phase 2: Authentication (JWT) & Admin User Management
- **Goals:**
  1. Implement `PasswordHasher<User>` for salted password hashing.
  2. Implement `JwtTokenService` generating tokens with `NameIdentifier`, `Email`, `Name`, and `Role` claims.
  3. Configure Swagger/OpenAPI with `Bearer` security scheme so endpoints can be tested directly in Swagger UI.
  4. Build `AuthController` (`POST /api/auth/login`, `GET /api/auth/me`).
  5. Build `UsersController` (`[Authorize(Roles = "Administrator")]`): list users, create user, update user, toggle active/inactive status.
- **Verification:** Test login with seeded Admin/Examiner/Student accounts and verify `401`/`403` enforcement via Swagger/API calls.
- **Git Commit 3:** `Implement JWT authentication, password hashing, and admin user management APIs`

---

### Phase 3: Subjects & Question Bank Management APIs
- **Goals:**
  1. Build `SubjectsService` & `SubjectsController` (GET for authenticated staff; POST/PUT/DELETE for Admin/Examiner).
  2. Build `QuestionsService` & `QuestionsController` (Admin & Examiner):
     - Full CRUD for questions and their 4 options.
     - Server-side validation: exactly 4 options, exactly 1 `IsCorrect == true`, positive marks, valid difficulty (`Easy`, `Medium`, `Hard`).
     - Filter by `subjectId` and `difficulty`.
     - Examiners manage/edit their own questions (Admin can manage all).
- **Verification:** Create/update/delete subjects & questions; verify invalid option counts (e.g., 3 options or 2 correct answers) return `400 Bad Request`.
- **Git Commit 4:** `Implement subject and MCQ question bank CRUD APIs with validation`

---

### Phase 4: Examination Creation, Scheduling & Server-Side Auto-Finalization
- **Goals:**
  1. Build `ExaminationsService` & `ExaminationsController`:
     - Create/update/delete exam, attach questions from Question Bank (`ExamQuestions`), compute/validate `TotalMarks` and `PassingMarks`.
     - Store `ScheduledStartUtc` and `ScheduledEndUtc` in UTC.
     - Assign/unassign students (`ExamAssignments`).
     - Publish/unpublish exam and toggle `ResultsPublished`.
  2. Build **Authoritative Time & Finalization Engine**:
     - `EffectiveEndUtc = Min(AttemptStartedAtUtc + DurationMinutes, ScheduledEndUtc)` (or `ScheduledEndUtc` when duration is null).
     - Lazy finalization helper called on attempt/answer/submit/status/result access if `UtcNow >= EffectiveEndUtc`.
     - `AttemptAutoFinalizationBackgroundService` (`BackgroundService`) running every ~15 seconds to find any `InProgress` attempts past `EffectiveEndUtc`, mark `AutoFinalized`, and run automatic evaluation so disconnected users are always finalized.
- **Git Commit 5:** `Implement examination scheduling, student assignment, and server-side auto-finalization`

---

### Phase 5: Student Attempt Flow, Answer Saving, Evaluation, Results & Monitoring APIs
- **Goals:**
  1. **Student Attempt & Answer APIs** (`AttemptsController`):
     - `GET /api/attempts/assigned` — lists published exams assigned to current student with status (`Upcoming`, `Available`, `InProgress`, `Submitted`, `AutoFinalized`, `Missed`).
     - `POST /api/attempts/start/{examinationId}` — enforces `IsPublished`, student assignment, `ScheduledStartUtc <= UtcNow < ScheduledEndUtc`, and prevents duplicate attempts; returns questions **without `IsCorrect`**, saved answers (if resuming), and `RemainingSeconds` from server UTC clock.
     - `GET /api/attempts/{attemptId}` — resumes active attempt after refresh/disconnect (auto-finalizes if expired).
     - `PUT /api/attempts/{attemptId}/answers` — saves/updates selected option only if attempt is `InProgress` and `UtcNow < EffectiveEndUtc`.
     - `POST /api/attempts/{attemptId}/submit` — manually finalizes attempt (`Submitted`), triggers grading, prevents duplicate submission (`409 Conflict` if already finalized).
  2. **Automatic Evaluation Service** (`EvaluationService`):
     - Grades all exam questions server-side inside a transaction/idempotent check.
     - Unanswered = 0 marks; calculates `ObtainedMarks`, `Percentage`, `IsPassed`.
  3. **Results APIs** (`ResultsController`):
     - Student: own results where `ResultsPublished == true`.
     - Examiner: results for examinations they created.
     - Admin: all results.
  4. **Monitoring & Dashboard APIs** (`MonitoringController`, `DashboardController`):
     - `POST /api/attempts/{attemptId}/activity` — logs browser monitoring events (`TabSwitch`, `FocusLoss`, `FullscreenExit`, `CopyAttempt`, `PasteAttempt`, `ContextMenuAttempt`, `PrintScreenAttempt`) with server UTC timestamp.
     - `GET /api/monitoring/exam/{examinationId}` & `GET /api/monitoring/attempt/{attemptId}` — scoped to Examiner's exams or Admin all.
     - `GET /api/dashboard` — summary counts (students, examiners, upcoming/active/completed exams, participation, pass/fail summary, activity event breakdown).
- **Git Commit 6:** `Implement student exam attempt flow, auto-evaluation, results, monitoring, and dashboard APIs`

---

### Phase 6: React Frontend — Two Distinct Portals
- **Goals:**
  1. Initialize Vite + React app inside `frontend/`.
  2. Configure API client with JWT token attachment, global `401` handling, and UTC-to-local date formatting utilities.
  3. Build Portal Router & Landing Selection (`/`, `/staff/login`, `/student/login`):
     - **Portal 1 — Staff / Management Portal (`/staff/*`)**:
       - Role-guarded for `Administrator` & `Examiner`.
       - Dashboard (counts, upcoming/active/completed exams, participation, pass/fail stats, violation summary).
       - User Management page (Admin only: create, edit, activate/deactivate).
       - Subjects & Question Bank Management (CRUD, 4-option MCQ builder, difficulty badges).
       - Examinations Management (create, attach questions, schedule in local time converted to UTC, assign students, publish/unpublish, publish results).
       - Results & Browser Activity Log Inspector (filter by exam/student, see exact timestamps & violation counts).
     - **Portal 2 — Applicant / Student Portal (`/student/*`)**:
       - Role-guarded for `Student`.
       - Assigned Examinations Dashboard (status badges, countdown to start, instructions modal).
       - **Exam Runner**:
         - Requests Fullscreen on start.
         - Server-synced countdown timer (`EffectiveEndUtc` vs server offset).
         - Question palette (`Answered`, `Unanswered`, `Current`) + instant save feedback.
         - Refresh/reconnect recovery (reloads saved answers & remaining time seamlessly).
         - Manual Submit with confirmation dialog + auto-redirect on server auto-finalization.
         - **Anti-Copy & Browser Activity Monitoring**:
           - `user-select: none` + disabled right-click (`contextmenu`).
           - `copy` / `cut` interceptor that writes **random gibberish characters** to clipboard, displays a **visible warning alert** to the applicant, and persists `CopyAttempt` to PostgreSQL.
           - Listeners for `visibilitychange` (`TabSwitch`), `window.blur` (`FocusLoss`), `fullscreenchange` (`FullscreenExit`), `paste` (`PasteAttempt`), and `PrintScreen` (`PrintScreenAttempt`).
           - Subtle dynamic watermark (`Student Email • Attempt ID • Time`).
       - Published Results page (marks, percentage, pass/fail breakdown).
- **Git Commit 7:** `Build React Staff and Applicant portals with exam runner and browser activity monitoring`

---

### Phase 7: Postman Collection & Full End-to-End Verification
- **Goals:**
  1. Create a complete Postman Collection + Environment inside `postman/` covering all 9 endpoint groups:
     - Auth, Users, Subjects, Questions, Examinations, Attempts, Answers, Results, Monitoring/Dashboard.
  2. Include and execute automated/demonstrable test cases for all 5 required scenarios:
     - Successful requests across full workflow
     - Unauthorized access (`401` no token, `403` student calling admin/examiner APIs)
     - Invalid input (`400` e.g., MCQ with 3 options or 0/2 correct answers, `PassingMarks > TotalMarks`)
     - Starting an exam outside its scheduled window (`400`/`403`)
     - Submitting or editing an already-finalized attempt (`409`)
  3. Verify full UI flow end-to-end in a live browser (Admin → Examiner → Student → Auto-end/Submit → Results & Activity Logs).
- **Git Commit 8:** `Add Postman collection with positive and negative test scenarios`

---

### Phase 8: Documentation, Screenshots & Final Review
- **Goals:**
  1. Write complete documentation files required by the PDF:
     - `README.md` (with demo credentials, setup steps, endpoint summary, ER summary, UI screenshots, future improvements)
     - `docs/API-DOCUMENTATION.md`
     - `docs/ER-DIAGRAM.md` (with Mermaid ER diagram + table details)
     - `docs/ARCHITECTURE.md` (layers, design patterns, server-side time enforcement justification)
     - `docs/HOW-TO-RUN.md` (step-by-step setup & troubleshooting)
  2. Audit Git history, `.gitignore`, secrets check (zero real passwords committed), and clean build (`dotnet build`, `npm run build`).
- **Git Commit 9:** `Complete README and technical documentation in docs`

---

### Phase 9 (Optional Post-Core Bonus): Webcam AI Proctoring
- *Started ONLY after Phases 0–8 are 100% tested and committed.*
- Add optional client-side camera feed in Exam Runner using MediaPipe Face Landmarker & TensorFlow.js (`coco-ssd`) to log `NoFaceDetected`, `MultipleFaces`, `LookingAway`, and `PhoneDetected` into `ExamActivityLogs`.
- **Git Commit 10 (Bonus):** `Add optional client-side webcam proctoring signals`
