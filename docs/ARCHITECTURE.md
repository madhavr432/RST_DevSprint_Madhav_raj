# System Architecture — ExamSphere

---

## 1. System Architecture Overview

ExamSphere uses a **three-tier decoupled architecture** separating **UI portals**, **authoritative exam API & persistence**, and **real-time AI proctoring**:

| Tier | Runtime | Port | Primary Responsibility |
|---|---|---|---|
| **Presentation Tier** | React 19 + Vite 6 | `:5173` | Portal Gateway (`/`), Staff Portal (`/staff/*`), Applicant Portal (`/student/*`), WebRTC + `16 kHz` WAV capture |
| **Application & Security Tier** | ASP.NET Core (.NET 10) | `:5000` | JWT Auth, RBAC, UTC schedule & deadline enforcement, auto-grading, 15s expiry worker, JPEG snapshot vault |
| **AI Proctoring Tier** | Python 3.12 + FastAPI | `:8000` | MediaPipe face count & 3D head-pose, `EfficientDet-Lite0` phone detection, SciPy vocal-band speech DSP |
| **Data Tier** | PostgreSQL 18 + Local FS | `:5432` | 11 relational tables (`examsphere`) + authenticated JPEG snapshot storage (`backend/Uploads/proctoring/`) |

```mermaid
flowchart TB
    subgraph Client["Presentation Tier — React 19 + Vite (:5173)"]
        direction LR
        GW["Portal Gateway (/)"]
        SP["Staff Portal (/staff/*)"]
        AP["Applicant Portal (/student/*)"]
        GW --> SP
        GW --> AP
    end

    subgraph Services["Service Tier"]
        direction LR
        subgraph DotNet["ASP.NET Core .NET 10 API (:5000)"]
            direction TB
            MW["Pipeline (ExceptionMiddleware + CORS + JWT)"]
            API["10 REST Controllers"]
            SVC["11 Domain Services"]
            BG["15s Auto-Finalization Worker"]
            EF["EF Core AppDbContext"]
            MW --> API --> SVC --> EF
            BG --> SVC
        end

        subgraph PyAI["Python 3.12 FastAPI AI Engine (:8000)"]
            direction TB
            FA["Proctoring Endpoints (/check-hardware, /analyze)"]
            CV["Camera Engine (FaceLandmarker + EfficientDet)"]
            AUD["Audio Engine (SciPy 300-3400Hz DSP)"]
            FA --> CV
            FA --> AUD
        end
    end

    subgraph Storage["Data & Evidence Tier"]
        direction LR
        DB[("PostgreSQL 18 (examsphere - 11 Tables)")]
        FS[("JPEG Snapshot Store (Uploads/proctoring)")]
    end

    SP -- "REST + JWT" --> MW
    AP -- "REST + JWT" --> MW
    AP -- "JPEG Frame + 16kHz WAV (1.6s)" --> FA
    EF -- "Parameterized SQL" --> DB
    SVC -- "Magic-Byte Validated JPEGs" --> FS
```

### Runtime Request & AI Proctoring Flow

```mermaid
sequenceDiagram
    actor Student
    participant UI as Applicant Portal (:5173)
    participant AI as Python FastAPI (:8000)
    participant API as .NET 10 API (:5000)
    participant DB as PostgreSQL 18

    Student->>UI: Click Start Exam (RequireAiProctoring = true)
    UI->>AI: POST /api/proctoring/check-hardware (frame + wav)
    AI-->>UI: { faceOk: true, micOk: true }
    UI->>API: POST /api/attempts/start/{examId} (Bearer JWT)
    API->>DB: Verify assignment & UTC window, create ExamAttempt
    API-->>UI: Questions (without IsCorrect) + serverUtcNow + effectiveEndUtc

    loop Every 1.6s during active exam
        UI->>AI: POST /api/proctoring/analyze (attemptId, frame, wav)
        AI-->>UI: Flagged violations + annotated 480px snapshotBase64
        opt Violation triggered after streak/cooldown
            UI->>API: POST /api/attempts/{attemptId}/activity (+ snapshotBase64)
            API->>DB: Persist ExamActivityLog + save .jpg snapshot to disk
        end
    end

    Student->>UI: Click Submit Exam
    UI->>API: POST /api/attempts/{attemptId}/submit
    API->>DB: Grade MCQs inside transaction & write ExamResult
    API-->>UI: Final AttemptStatus + Result (if ResultsPublished)
```

---

## 2. Design Patterns Used

| Layer | Pattern | Where Used | Why It Matters |
|---|---|---|---|
| **Backend** | Thin Controller → Interface Service | `Controllers/*` → `Services/I*Service.cs` | Separates HTTP routing/`[Authorize]` from business validation and EF transactions |
| **Backend** | DTO Boundary Projection | `DTOs/*` vs `Models/*` | Prevents leaking `PasswordHash` or `QuestionOption.IsCorrect` during attempts |
| **Backend** | Centralized Exception Middleware | `Middleware/ExceptionHandlingMiddleware.cs` | Maps typed exceptions (`400`, `401`, `403`, `404`, `409`) to uniform JSON with `traceId` |
| **Backend** | Scoped Worker Factory | `AttemptAutoFinalizationBackgroundService.cs` | Safely creates scoped `DbContext` + `IEvaluationService` every 15s inside a Singleton worker |
| **Backend** | Idempotent Concurrency Guard | `AttemptService.StartOrResumeAttemptAsync` | Catches unique `(ExaminationId, StudentId)` `DbUpdateException` on concurrent mounts/double-clicks |
| **Frontend** | Portal-Scoped Route Guard | `PortalRoute.jsx` + `AuthContext.jsx` | Isolates `/staff/*` (`Administrator`, `Examiner`) from `/student/*` (`Student`) |
| **Frontend** | Authorized Blob Image Loader | `AuthorizedSnapshot.jsx` | Fetches staff-only JPEG evidence with `Bearer` header and cleans up `ObjectURL`s |
| **Frontend** | Audio Ring Buffer | `utils/proctoringMedia.js` | Captures continuous `16 kHz` mono PCM WAV slices via Web Audio API with zero `ffmpeg` dependency |
| **AI Engine** | Temporal Streak + Cooldown | `proctoring/main.py` (`AttemptTracker`) | Requires sustained `~3s` streaks and applies `8–10s` cooldowns to eliminate noise spam |

---

## 3. Project Structure Explanation

```text
c:\rist\
├── backend/
│   ├── BackgroundServices/   # AttemptAutoFinalizationBackgroundService (15s expiry sweep)
│   ├── Controllers/          # 10 REST controllers (Health, Auth, Users, Subjects, Questions, Examinations, Attempts, Results, Monitoring, Dashboard)
│   ├── DTOs/                 # Validated input contracts & stripped output projections
│   ├── Data/                 # AppDbContext (Fluent schema/indexes) & DbSeeder (demo seed data)
│   ├── Middleware/           # AppException hierarchy & ExceptionHandlingMiddleware
│   ├── Migrations/           # InitialCreate + AddCameraMicProctoringAndSnapshots
│   ├── Models/               # 11 EF Core entities + Enums.cs (13 ActivityEventType values)
│   ├── Services/             # AuthService, JwtTokenService, UserService, SubjectService, QuestionService, ExaminationService, AttemptService, EvaluationService, ResultService, MonitoringService, DashboardService
│   ├── Uploads/proctoring/   # Captured .jpg violation thumbnails (gitignored)
│   └── Program.cs            # .env config loader, DI, JWT Bearer, CORS, Swagger & migration startup
├── frontend/
│   └── src/
│       ├── api/client.js     # REST client (:5000 + :8000), JWT injection, 401 auto-signout
│       ├── components/       # PortalGateway, PortalLogin, PortalRoute, AttemptReviewModal, AuthorizedSnapshot
│       ├── context/          # AuthContext (role validation & localStorage session persistence)
│       ├── portals/staff/    # StaffLayout, StaffDashboardPage, UsersPage, SubjectsPage, QuestionsPage, ExaminationsPage, MonitoringResultsPage
│       ├── portals/student/  # StudentLayout, StudentExamsPage, ExamRunnerPage, StudentResultsPage
│       └── utils/            # dateTime.js (UTC/local conversion), proctoringMedia.js (webcam JPEG + 16kHz WAV capture)
├── proctoring/
│   ├── main.py               # FastAPI service (:8000) + AttemptTracker streak/cooldown engine
│   ├── camera_analyzer.py    # Thread-safe MediaPipe FaceLandmarker (count/gaze) & EfficientDet-Lite0 (phone)
│   ├── audio_analyzer.py     # SciPy 4th-order Butterworth vocal bandpass (300-3400Hz) + mute guard
│   ├── models/               # face_landmarker.task & efficientdet_lite0.tflite (gitignored)
│   └── requirements.txt      # Python 3.12 pinned packages
├── postman/                  # Postman v3 YAML workspace (46 requests, 64 assertions)
└── docs/                     # PRD, Implementation Plan, Status Tracker, ER-DIAGRAM, ARCHITECTURE, API-DOCUMENTATION, HOW-TO-RUN, screenshots/
```

---

## 4. Technical Decisions and Justifications

### 4.1 Server-Authoritative UTC Timing & Dual Auto-Finalization
- **Decision**: Persist all timestamps in UTC (`DateTimeOffset` → PostgreSQL `timestamptz`) and compute `EffectiveEndUtc = Min(StartedAtUtc + DurationMinutes, ScheduledEndUtc)`. Enforce expiration **both lazily** in `AttemptService` and **proactively** every 15s in `AttemptAutoFinalizationBackgroundService`.
- **Justification**: Browser clocks can drift or be paused via DevTools, and students may close tabs before submitting. React computes `serverOffsetMs` strictly for countdown UX, while the backend remains authoritative for start windows, answer acceptance, and automatic grading.

### 4.2 Answer-Key Isolation & Idempotent Grading
- **Decision**: Omit `IsCorrect` from `AttemptOptionDto`, block answer review until `AttemptStatus != InProgress` AND `ResultsPublished == true`, and enforce unique indexes on `ExamAttempts(ExaminationId, StudentId)` and `ExamResults(ExamAttemptId)`.
- **Justification**: Prevents inspecting network responses for correct options mid-exam and guarantees concurrent submit calls or background auto-finalization cannot double-grade attempts (`409 Conflict`).

### 4.3 Two Separate Portals in One Vite Application
- **Decision**: Host Staff Portal (`/staff/*`) and Applicant Portal (`/student/*`) in a single React + Vite codebase with `PortalRoute` guard enforcement rather than splitting into two duplicate frontend repositories.
- **Justification**: Eliminates duplicated API client and utility maintenance while keeping distinct UI themes, navigation shells, and strict role boundaries (`Administrator`/`Examiner` vs `Student`).

### 4.4 Best-Effort Browser Signals & Anti-Copy Clipboard Scrambling
- **Decision**: Record `TabSwitch`, `FocusLoss`, `FullscreenExit`, `PasteAttempt`, `ContextMenuAttempt`, and `PrintScreenAttempt`; intercept `copy`/`cut` and `Ctrl/Cmd+C`/`X` to write `crypto.getRandomValues` gibberish to the clipboard, alert the candidate, and log `CopyAttempt`; apply CSS `user-select: none`, `@media print` hiding, and per-attempt watermarks.
- **Justification**: Browsers sandbox OS actions (`Alt+Tab`, external screen-capture tools). Treating browser signals transparently as **best-effort audit evidence** alongside active copy deterrence avoids fragile hacks while giving examiners clear visibility.

### 4.5 Dedicated Python 3.12 AI Proctoring Microservice (`proctoring/`)
- **Decision**: Run MediaPipe CV (`FaceLandmarker` + `EfficientDet-Lite0`) and SciPy audio filtering in a separate Python 3.12 FastAPI service (`:8000`) instead of native C++ bindings inside `.NET` or heavy WASM inference on client laptops.
- **Justification**: Keeps `.NET 10` focused on core domain state, transactions, and RBAC; leverages official Python 3.12 prebuilt wheels (`mediapipe`, `opencv-python-headless`, `scipy`) cleanly isolated from system Python 3.15; and keeps client browser CPU load low.

### 4.6 RBAC-Protected Local JPEG Snapshot Evidence
- **Decision**: Validate base64 JPEGs (`<= 400 KB`, `FF D8 FF` magic bytes) in `MonitoringService` before saving under `backend/Uploads/proctoring/{examId}/{attemptId}/`, and serve them exclusively through `GET /api/monitoring/snapshots/{logId}` (`Administrator, Examiner` + ownership check).
- **Justification**: Avoids bloating PostgreSQL rows with raw binary blobs while preventing unauthenticated static URL access or arbitrary file uploads.
