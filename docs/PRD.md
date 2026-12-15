# Product Requirements Document (PRD) — ExamSphere

**Project:** ExamSphere — Online Examination & Monitoring System  
**Competition:** RST DevSprint • .NET Competition  
**Document Purpose:** Complete functional, technical, architectural, and security specification aligned with [RST_DevSprint_Problem_Statement.pdf](./RST_DevSprint_Problem_Statement.pdf).

---

## 1. Executive Summary & Problem Statement

Educational institutions need a secure, reliable, and auditable way to conduct online examinations, manage subjects and MCQ question banks, evaluate student submissions automatically, and monitor examination activity.

**ExamSphere** solves this with:
1. A **single authoritative ASP.NET Core (.NET 10) Web API** backed by **PostgreSQL 18** that enforces all authentication, role permissions, UTC scheduling windows, server-side deadlines, automatic attempt finalization, and grading.
2. **Two distinct web portals** in the React frontend sharing that backend:
   - **Staff / Management Portal** (for **Administrators** and **Examiners**)
   - **Applicant / Student Portal** (for **Students**)
3. **Best-effort browser activity monitoring** (tab switch, window focus loss, fullscreen exit, copy/paste/context-menu interception with clipboard scrambling + immediate applicant warning + persistent database audit logging).

---

## 2. Technology Stack

| Layer | Technology | Purpose / Notes |
|---|---|---|
| **Language (Backend)** | C# | Strongly typed business logic, DTOs, async/await |
| **Backend Framework** | ASP.NET Core Web API (**.NET 10**) | RESTful API controllers, DI, middleware, background services |
| **ORM** | Entity Framework Core (EF Core 10) + `Npgsql.EntityFrameworkCore.PostgreSQL` | Code-first schema, migrations, parameterized SQL queries |
| **Database** | **PostgreSQL 18** | Relational storage with UTC timestamps & constraints |
| **Authentication** | **JWT Bearer Tokens** + ASP.NET Core `PasswordHasher<User>` | Stateless auth, role claims, salted PBKDF2 password hashing |
| **API Documentation** | **Swagger / OpenAPI** (`Swashbuckle.AspNetCore`) | Interactive API explorer with JWT Bearer authorization |
| **Frontend** | **React + Vite** (React Router, Axios/Fetch) | Single `frontend/` project hosting 2 separate portal layouts |
| **API Testing** | **Postman** | Collection covering all 9 endpoint groups + required negative tests |
| **Version Control** | **Git & GitHub** | Feature branches, meaningful incremental commits, public repo + collaborator `ricrbhopal` |

> **Security Rule:** Never store real database passwords, JWT secrets, or private connection strings in Git, `README.md`, or `docs/`. Always use `.env.example` templates and local gitignored configuration.

---

## 3. User Roles & Two-Portal Design

The backend enforces **3 strict roles** via JWT claims and `[Authorize(Roles = "...")]` attributes, while the frontend presents **2 dedicated portal interfaces**:

### Portal 1: Staff / Management Portal (`/staff/*`)
Used by **Administrators** and **Examiners** (UI adapts cleanly by role; backend strictly enforces every permission):

| Role | Capabilities & Permissions |
|---|---|
| **Administrator** | • Create, view, update, and activate/deactivate user accounts (Admin, Examiner, Student)<br>• Create and manage subjects<br>• Full access to questions, examinations, assignments, results, and activity logs across the entire system<br>• View global system dashboard (total students, examiners, exams, active/upcoming/completed counts, participation, pass/fail summary, activity logs) |
| **Examiner** | • Create and manage subjects (authorized access)<br>• Full CRUD on MCQ questions (4 options, 1 correct answer, marks, difficulty)<br>• Create, edit, publish/unpublish, and schedule examinations<br>• Assign students to examinations<br>• View results and browser activity logs **only for examinations they created/manage** |

### Portal 2: Applicant / Student Portal (`/student/*`)
Used exclusively by **Students**:

| Role | Capabilities & Permissions |
|---|---|
| **Student (Applicant)** | • Log in with email & password (blocked if account is deactivated)<br>• View assigned & published examinations with instructions, schedule, duration, and status<br>• Start an attempt **only** inside the server-enforced `[ScheduledStartUtc, ScheduledEndUtc]` window<br>• Answer MCQs, navigate questions, see answered/unanswered status, rely on server-synced countdown<br>• Resume in-progress attempt seamlessly after page refresh or network drop<br>• Manually submit with confirmation (or rely on automatic server-side finalization at deadline)<br>• View own published results (marks, percentage, pass/fail) |

---

## 4. Functional Requirements

### Feature 1: Authentication & User Management
- Login endpoint (`POST /api/auth/login`) accepts email & password, verifies hashed password, checks `IsActive == true`, and returns a signed JWT containing `UserId`, `Email`, `FullName`, and `Role`.
- Protected endpoints require a valid JWT; missing/invalid tokens return `401 Unauthorized`, and insufficient roles return `403 Forbidden`.
- Current user profile endpoint (`GET /api/auth/me`).
- Administrator user management endpoints (`GET/POST/PUT/PATCH /api/users`) to create, update, and activate/deactivate accounts.

### Feature 2: Subject & Question Bank Management
- Subjects CRUD (`Subjects`: `Id`, `Name`, `Code`, `Description`, `CreatedAtUtc`).
- Questions CRUD (`Questions` + `QuestionOptions`):
  - Every MCQ must have **exactly 4 options** and **exactly 1 correct option**.
  - Attributes: `SubjectId`, `QuestionText`, `Difficulty` (`Easy`, `Medium`, `Hard`), `Marks` (> 0), `CreatedByUserId`.
  - Filterable by `SubjectId` and `Difficulty`.
- **Answer Security:** `IsCorrect` must **never** be serialized in any student-facing DTO or endpoint.

### Feature 3: Examination Creation & Scheduling
- Examiners/Admins configure an exam with:
  - `Title`, `Description`, `Instructions`, `SubjectId`
  - Selected questions from the Question Bank (`ExamQuestions` with order & marks)
  - `TotalMarks` (computed/validated from attached questions) and `PassingMarks` (`<= TotalMarks`)
  - `ScheduledStartUtc` and `ScheduledEndUtc` (`ScheduledEndUtc > ScheduledStartUtc`)
  - Optional `DurationMinutes`
  - Assigned students (`ExamAssignments`)
  - `IsPublished` status and `ResultsPublished` toggle
- **Scheduled Start & Authoritative Server-Side End Rules:**
  1. Exam is not startable before `ScheduledStartUtc`.
  2. At `ScheduledStartUtc`, assigned students can start without manual intervention.
  3. Students cannot start after `ScheduledEndUtc`.
  4. Effective deadline for an attempt = `Min(AttemptStartedAtUtc + DurationMinutes, ScheduledEndUtc)` (or `ScheduledEndUtc` if no per-attempt duration is set).
  5. Backend server UTC clock (`DateTimeOffset.UtcNow`) is authoritative; client clock is never trusted.
  6. At deadline (`EffectiveEndUtc` / `ScheduledEndUtc`), all active attempts are **automatically finalized** on the server — both **lazily** (checked on any attempt/answer/submit/result request) and **proactively** via a background `IHostedService` timer so disconnected or closed tabs still finalize and evaluate on time.
  7. All timestamps are stored in **UTC** in PostgreSQL and converted to local timezone in the React UI.

### Feature 4: Student Examination Interface (Applicant Portal)
- Displays assigned published exams categorized clearly (`Upcoming`, `Active / Available`, `In Progress`, `Completed`).
- Pre-exam instruction screen showing schedule window, duration, total/passing marks, and monitoring rules.
- Exam Runner features:
  - Question palette with `Answered` / `Unanswered` / `Current` indicators.
  - Previous / Next / direct jump navigation.
  - Instant auto-save of selected option (`PUT /api/attempts/{attemptId}/answers`) before expiry.
  - Server-synced countdown timer (`RemainingSeconds` computed from server UTC time).
  - Manual Submit button with confirmation modal.
  - Full state preservation on page refresh or temporary disconnect (`GET /api/attempts/{attemptId}` returns current questions, saved option IDs, and remaining server seconds).

### Feature 5: Automatic Evaluation & Results
- When an attempt is manually submitted OR automatically finalized:
  - Grade every exam question:
    - Selected option matches the server-side `IsCorrect` option → award question marks.
    - Unanswered or incorrect → `0` marks (default rule for unanswered).
  - Compute `ObtainedMarks`, `TotalMarks`, `Percentage`, and `IsPassed` (`ObtainedMarks >= PassingMarks`).
  - Persist a single `ExamResults` record (enforced by unique index on `ExamAttemptId` + transactional status check to prevent duplicate submissions/results).
- Visibility rules:
  - **Student**: views own results only when `ResultsPublished == true` (or exam results are published).
  - **Examiner**: views results for examinations they created/manage.
  - **Administrator**: views all results.

### Feature 6: Browser Activity Monitoring & Anti-Copy Controls
- **Best-effort monitoring disclaimer:** Monitoring provides review signals for staff and deters casual copying; it does not claim OS-level cheat prevention.
- **Tracked Browser Events** (`ExamActivityLogs`):
  - `TabSwitch` — Page Visibility API (`document.visibilitychange` when `document.hidden`)
  - `FocusLoss` — Window `blur` event (catches `Alt+Tab`, second monitor clicks, OS screenshot tools stealing focus)
  - `FullscreenExit` — Fullscreen API (`fullscreenchange` when exiting fullscreen during an active exam)
  - `CopyAttempt` — `copy` / `cut` event interception
  - `PasteAttempt` — `paste` event interception
  - `ContextMenuAttempt` — `contextmenu` (right-click) interception
  - `PrintScreenAttempt` — `PrintScreen` key detection (best-effort)
- **Copy Scrambling & Applicant Alert Flow:**
  1. Exam content uses `user-select: none` and blocks right-click.
  2. On any `copy` or `cut` event, default copying is prevented and `clipboardData` is overwritten with **randomized gibberish characters** so nothing readable can be pasted elsewhere.
  3. An immediate visible **warning alert** is shown to the applicant.
  4. The frontend sends the event (`CopyAttempt` + timestamp + details) to `POST /api/attempts/{attemptId}/activity`, persisting it in PostgreSQL (`ExamActivityLogs`).
- **Dynamic Watermark:** Subtle non-blocking overlay displaying the student's email, attempt ID, and current timestamp.

### Feature 7: Admin & Examiner Dashboard
- Displays real-time database metrics (scoped globally for **Administrator**, scoped to owned exams for **Examiner**):
  - Total students and examiners count (Admin) / assigned student count (Examiner)
  - Total examinations count (`Upcoming`, `Active`, `Completed`)
  - Examination-wise student participation
  - Examination results and pass/fail summary
  - Student-wise activity logs with filter by exam/student
  - Aggregated counts of `TabSwitch`, `FullscreenExit`, `CopyAttempt` (plus `FocusLoss`/`PasteAttempt`)

---

## 5. High-Level Database Entities (PostgreSQL)

1. **`Users`**: `Id`, `FullName`, `Email` (unique), `PasswordHash`, `Role` (`Administrator` | `Examiner` | `Student`), `IsActive`, `CreatedAtUtc`
2. **`Subjects`**: `Id`, `Name`, `Code` (unique), `Description`, `CreatedByUserId`, `CreatedAtUtc`
3. **`Questions`**: `Id`, `SubjectId`, `QuestionText`, `Difficulty` (`Easy` | `Medium` | `Hard`), `Marks`, `CreatedByUserId`, `CreatedAtUtc`
4. **`QuestionOptions`**: `Id`, `QuestionId`, `OptionText`, `OptionOrder` (1..4), `IsCorrect`
5. **`Examinations`**: `Id`, `Title`, `Description`, `Instructions`, `SubjectId`, `CreatedByUserId`, `TotalMarks`, `PassingMarks`, `ScheduledStartUtc`, `ScheduledEndUtc`, `DurationMinutes`, `IsPublished`, `ResultsPublished`, `CreatedAtUtc`
6. **`ExamQuestions`**: `Id`, `ExaminationId`, `QuestionId`, `QuestionOrder`, `Marks` (unique on `(ExaminationId, QuestionId)`)
7. **`ExamAssignments`**: `Id`, `ExaminationId`, `StudentId`, `AssignedAtUtc` (unique on `(ExaminationId, StudentId)`)
8. **`ExamAttempts`**: `Id`, `ExaminationId`, `StudentId`, `StartedAtUtc`, `EffectiveEndUtc`, `SubmittedAtUtc`, `Status` (`InProgress` | `Submitted` | `AutoFinalized`) (unique active/single attempt rule per `(ExaminationId, StudentId)`)
9. **`StudentAnswers`**: `Id`, `ExamAttemptId`, `QuestionId`, `SelectedOptionId`, `UpdatedAtUtc` (unique on `(ExamAttemptId, QuestionId)`)
10. **`ExamResults`**: `Id`, `ExamAttemptId` (unique), `ExaminationId`, `StudentId`, `ObtainedMarks`, `TotalMarks`, `Percentage`, `IsPassed`, `EvaluatedAtUtc`
11. **`ExamActivityLogs`**: `Id`, `ExamAttemptId`, `ExaminationId`, `StudentId`, `EventType`, `Details`, `OccurredAtUtc`

---

## 6. API Endpoint Groups (9 Modules)

1. **Auth** (`/api/auth`): login, current user (`/me`)
2. **Users** (`/api/users`): Admin CRUD + activate/deactivate
3. **Subjects** (`/api/subjects`): CRUD
4. **Questions** (`/api/questions`): CRUD + filter by subject/difficulty
5. **Examinations** (`/api/examinations`): CRUD, attach/detach questions, assign students, publish/unpublish, publish results
6. **Attempts** (`/api/attempts`): student list assigned exams, start attempt, get attempt state (resume + server countdown), submit attempt
7. **Answers** (`/api/attempts/{attemptId}/answers`): save/update answer before deadline
8. **Results** (`/api/results`): student own published results, examiner managed exam results, admin all results
9. **Monitoring & Dashboard** (`/api/attempts/{attemptId}/activity`, `/api/monitoring/...`, `/api/dashboard`): log browser events, view student/exam activity logs, dashboard analytics

---

## 7. Non-Functional & Evaluation Requirements

- **Backend Architecture:** Clean separation of `Controllers` → `Services` → `Data/Repositories` + `DTOs` + `Middleware` (centralized error handling returning consistent JSON problem responses).
- **Validation:** DataAnnotations / fluent checks on DTOs + domain rules in Services.
- **Documentation Required in Repo:**
  - `README.md` (overview, stack, install steps, endpoints, screenshots, schema, demo credentials, future improvements)
  - `docs/API-DOCUMENTATION.md`
  - `docs/ER-DIAGRAM.md`
  - `docs/ARCHITECTURE.md`
  - `docs/HOW-TO-RUN.md`
  - `docs/backend-env-example.env` & `docs/frontend-env-example.env`
  - Postman collection + negative test cases (unauthorized, invalid input, outside window, submitting finalized attempt)

---

## 8. Post-Core Enhancement (Phase 9 — Optional Bonus)

Only **after** 100% of Sections 1–7, Postman tests, and documentation are complete and verified:
- **Webcam AI Proctoring** (opt-in browser camera during exam):
  - MediaPipe Face Landmarker for `NoFaceDetected`, `MultipleFaces`, `LookingAway`
  - TensorFlow.js (`coco-ssd`) for `PhoneDetected`
  - Logs directly into `ExamActivityLogs` without changing database schema.
