# ExamSphere — Project Progress, Tech Stack & Testing Tracker

> **Living Document:** Updated after every development phase so you always have an exact record of the tech stack, completed work, remaining work, and Postman API testing evidence (with screenshots).

**Last Updated:** 2026-12-15  
**Current Phase:** Phase 9 Complete (**All Core Requirements, Postman Suite, Docs & AI Camera/Microphone Proctoring Complete!**)

---

## 1. Tech Stack Overview

| Component | Technology & Version | Status | Notes |
|---|---|---|---|
| **Language** | C# (.NET 10) | Verified on machine (`10.0.405`) | Backend Web API |
| **Backend Framework** | ASP.NET Core Web API (.NET 10) | Complete (`backend/ExamSphere.Api.csproj`) | All 9 API modules, Services, Middleware, BackgroundService, Swagger on port 5000 |
| **ORM** | Entity Framework Core + Npgsql (`10.0.0`) | Configured & Migrated | `InitialCreate` + `AddCameraMicProctoringAndSnapshots` applied to PostgreSQL |
| **Database** | PostgreSQL 18 (`postgresql-x64-18`) | Running & Seeded | `examsphere` DB created with all 11 tables + seed data |
| **Authentication** | JWT Bearer + `PasswordHasher<User>` | Implemented & Verified | `AuthController`, `UsersController`, `JwtTokenService`, role claims (`Administrator`, `Examiner`, `Student`) |
| **API Docs** | Swagger / OpenAPI (`Swashbuckle.AspNetCore 10.1.0`) | Configured & Active | Includes Auth & Users endpoints with Bearer auth |
| **Frontend** | React 19 + Vite 6 (`react-router-dom`, `lucide-react`) | Complete (`frontend/package.json`) | Two separate portals: Staff Portal (`/staff/*`) & Applicant Portal (`/student/*`), Exam Runner, clipboard scrambler + alert + DB logging |
| **AI Proctoring** | Python 3.12 + FastAPI + MediaPipe + SciPy | Complete (`proctoring/`) | Live camera (`FaceLandmarker` + `EfficientDet-Lite0` phone detection), `16 kHz` vocal speech detection & JPEG snapshots |
| **API Testing** | Postman Collection v2.1 + Newman CLI | Complete & Verified (`46/46` requests, `64/64` assertions passed) | Collection & environment saved in `postman/` and `docs/postman/` |
| **Version Control** | Git (`2.55.0`) + GitHub | Active | Repository `RST_DevSprint_Madhav_raj` |

---

## 2. Work Done vs. Work Remaining

### Summary Progress
- **Completed:** Planning & Docs, Phases 0–9 (Full .NET 10 Backend, React Staff & Applicant Portals, Postman Suite + 45 Screenshots, `README.md` + `/docs/*`, and Python FastAPI Camera/Mic AI Proctoring + JPEG Snapshot Evidence)
- **Remaining:** None — all core features, deliverables, and Phase 9 AI Proctoring are implemented and verified.

### Phase Tracker

| Phase | Title | Status | What Is Done | What Is Left |
|---|---|---|---|---|
| **Planning** | Problem Analysis, PRD & Full Plan | **Done** | Read problem PDF, finalized 2-portal + anti-copy design, created `PRD.md`, `IMPLEMENTATION-PLAN.md`, `PROJECT-STATUS.md` | — |
| **Phase 0** | Git, `.gitignore`, PostgreSQL DB & Env Templates | **Done** | Verified Git remote, updated `.gitignore`, created `.env.example` templates, created `examsphere` DB | — |
| **Phase 1** | Backend Skeleton & EF Core Schema | **Done** | Created .NET 10 Web API, 11 entities, `AppDbContext`, `ExceptionHandlingMiddleware`, `InitialCreate` migration, `DbSeeder`, `/api/health` | — |
| **Phase 2** | Auth (JWT) & User Management | **Done** | Implemented `JwtTokenService`, `AuthService`, `UserService`, `AuthController`, `UsersController`, `.env` loader; verified 12 positive & negative auth/RBAC scenarios | — |
| **Phase 3** | Subjects & Question Bank APIs | **Done** | Implemented `SubjectService`, `QuestionService`, `SubjectsController`, `QuestionsController`; verified 13 CRUD, validation, and RBAC cases | — |
| **Phase 4** | Exam Scheduling & Auto-Finalization | **Done** | Implemented `ExaminationService`, `EvaluationService`, `ExaminationsController`, `AttemptAutoFinalizationBackgroundService`; verified all 12 scheduling, marks, publish, and background auto-finalization checks | — |
| **Phase 5** | Attempts, Evaluation, Results & Monitoring APIs | **Done** | Implemented `AttemptService`, `ResultService`, `MonitoringService`, `DashboardService` + 4 controllers; verified all 12 E2E student/monitoring/dashboard scenarios | — |
| **Phase 6** | React Frontend (2 Separate Portals) | **Done** | Built Vite + React Staff Portal (`/staff/*`) and Applicant Portal (`/student/*`) with Exam Runner, server-synced timer, clipboard scrambling + alert + DB log; `vite build` passed | — |
| **Phase 7** | Postman Collection & End-to-End Testing | **Done** | Created `ExamSphere.postman_collection.json` & `ExamSphere_Local.postman_environment.json`; verified all 46 requests & 64 assertions via Newman (`0` failures); saved 45 Postman screenshots | — |
| **Phase 8** | Final Documentation & README | **Done** | Completed `README.md`, `API-DOCUMENTATION.md`, `ER-DIAGRAM.md`, `ARCHITECTURE.md`, `HOW-TO-RUN.md` | — |
| **Phase 9** | *(Bonus)* Camera & Mic AI Proctoring | **Done** | Implemented Python FastAPI (`proctoring/`) with MediaPipe FaceLandmarker + EfficientDet phone detection + SciPy 16 kHz WAV speech detector, EF Core migration `AddCameraMicProctoringAndSnapshots`, JPEG snapshot storage & RBAC retrieval, and React pre-exam gate + live Exam Runner proctoring | — |

---

## 3. Feature Checklist (Aligned with PDF)

- [x] **Feature 1:** JWT Authentication & Admin User Management (Create/Update/Deactivate, hashed passwords, RBAC)
- [x] **Feature 2:** Subject & MCQ Question Bank CRUD (4 options, 1 correct, marks, difficulty, answers hidden from students)
- [x] **Feature 3:** Exam Creation, Scheduling (UTC), Student Assignment, Publish toggle & Server-Side Auto-End
- [x] **Feature 4:** Student Exam Interface (Assigned list, instructions, navigation, auto-save, server countdown, refresh recovery, submit confirm)
- [x] **Feature 5:** Automatic MCQ Evaluation & Role-Scoped Results (Duplicate submission/result prevention)
- [x] **Feature 6:** Browser Activity Monitoring (`TabSwitch`, `FocusLoss`, `FullscreenExit`, `CopyAttempt` with clipboard random-char scrambling + applicant alert + DB persistence, `PasteAttempt`, `ContextMenuAttempt`)
- [x] **Feature 7:** Admin & Examiner Dashboards (User/exam counts, upcoming/active/completed, participation, pass/fail summary, activity logs)
- [x] **Deliverables:** EF Migrations, Swagger/OpenAPI, Postman Collection, `README.md`, `/docs/*`, `.env.example` templates

---

## 4. Postman API Testing & Screenshot Evidence

> Screenshots will be saved under `docs/screenshots/postman/` and linked here as we test each module in Postman.

### Required Endpoint Groups

| # | Endpoint Group | Tested? | Result | Screenshot |
|---|---|---|---|---|
| 1 | Authentication (`/api/auth/*`) | **Passed (Postman + Newman)** | `200 OK`, `401` invalid creds / missing token | [02-login-admin.jpg](./screenshots/postman/02-login-admin.jpg), [06-neg-401.jpg](./screenshots/postman/06-neg-login-wrong-password-401.jpg) |
| 2 | User Management (`/api/users/*`) | **Passed (Postman + Newman)** | `200/201`, `409` duplicate, `403` Student RBAC & deactivated login | [09-neg-403.jpg](./screenshots/postman/09-neg-list-users-student-403.jpg), [11-create-201.jpg](./screenshots/postman/11-create-user-admin-201.jpg), [12-dup-409.jpg](./screenshots/postman/12-neg-create-user-duplicate-409.jpg) |
| 3 | Subjects (`/api/subjects/*`) | **Passed (Postman + Newman)** | `200/201`, `409` duplicate code, `403` Student write block | [16-subjects.jpg](./screenshots/postman/16-list-subjects.jpg), [18-create-201.jpg](./screenshots/postman/18-create-subject-examiner-201.jpg), [19-dup-409.jpg](./screenshots/postman/19-neg-duplicate-subject-code-409.jpg) |
| 4 | Questions (`/api/questions/*`) | **Passed (Postman + Newman)** | `200/201`, `400` 3-options/2-correct, `403` Student key block | [21-3opts-400.jpg](./screenshots/postman/21-neg-question-3-options-400.jpg), [22-2correct-400.jpg](./screenshots/postman/22-neg-question-2-correct-400.jpg), [23-mcq-201.jpg](./screenshots/postman/23-create-valid-mcq-201.jpg) |
| 5 | Examinations (`/api/examinations/*`) | **Passed (Postman + Newman)** | `200/201` (with inline questions), `400` invalid window | [26-window-400.jpg](./screenshots/postman/26-neg-exam-invalid-window-400.jpg), [28-inline-201.jpg](./screenshots/postman/28-create-active-exam-inline-201.jpg), [29-publish.jpg](./screenshots/postman/29-publish-exam-and-results.jpg) |
| 6 | Attempts (`/api/attempts/*`) | **Passed (Postman + Newman)** | `200`, `400` outside window, `409` finalized resubmit | [31-window-400.jpg](./screenshots/postman/31-neg-start-outside-window-400.jpg), [32-start-200.jpg](./screenshots/postman/32-start-active-exam.jpg), [40-resubmit-409.jpg](./screenshots/postman/40-neg-duplicate-submit-409.jpg) |
| 7 | Answers (`/api/attempts/{id}/answers`) | **Passed (Postman + Newman)** | `200` save/update, `409` save after finalize | [34-save.jpg](./screenshots/postman/34-save-answer-initial.jpg), [35-update.jpg](./screenshots/postman/35-update-saved-answer.jpg), [39-late-409.jpg](./screenshots/postman/39-neg-answer-after-finalized-409.jpg) |
| 8 | Results & Review (`/api/results/*`) | **Passed (Postman + Newman)** | `200` own results & breakdown, `403` cross-student review | [41-results.jpg](./screenshots/postman/41-student-published-results.jpg), [42-review.jpg](./screenshots/postman/42-student-answer-review.jpg), [43-cross-403.jpg](./screenshots/postman/43-neg-cross-student-review-403.jpg) |
| 9 | Monitoring & Dashboard (`/api/monitoring/*`, `/api/dashboard`) | **Passed (Postman + Newman)** | `201` activity log, `200` report & student-wise dashboard | [36-tabswitch.jpg](./screenshots/postman/36-log-activity-tabswitch-201.jpg), [44-exam-report.jpg](./screenshots/postman/44-examiner-monitoring-exam-report.jpg), [45-attempt-logs.jpg](./screenshots/postman/45-examiner-monitoring-attempt-logs.jpg) |

### Required Negative & Edge-Case Scenarios (PDF Page 7)

| # | Test Scenario | Expected Status | Tested? | Screenshot |
|---|---|---|---|---|
| 1 | Successful requests (full flow) | `200 OK` / `201 Created` | **Passed (Postman + Newman)** | [01-health-check.png](./screenshots/postman/01-health-check.png), [38-submit.jpg](./screenshots/postman/38-submit-attempt-manually.jpg) |
| 2 | Unauthorized access (no token / Student calling Admin API) | `401` / `403` | **Passed (Postman + Newman)** | [07-missing-token-401.png](./screenshots/postman/07-neg-auth-me-missing-token-401.png), [09-student-admin-403.jpg](./screenshots/postman/09-neg-list-users-student-403.jpg) |
| 3 | Invalid input (e.g. MCQ with 3 options or 2 correct answers) | `400 Bad Request` | **Passed (Postman + Newman)** | [21-3opts-400.jpg](./screenshots/postman/21-neg-question-3-options-400.jpg), [22-2correct-400.jpg](./screenshots/postman/22-neg-question-2-correct-400.jpg) |
| 4 | Starting exam outside scheduled window | `400` / `403` | **Passed (`400 Bad Request`)** | [31-outside-window-400.jpg](./screenshots/postman/31-neg-start-outside-window-400.jpg) |
| 5 | Submitting or modifying an already-finalized attempt | `409 Conflict` | **Passed (`409 Conflict`)** | [39-late-answer-409.jpg](./screenshots/postman/39-neg-answer-after-finalized-409.jpg), [40-duplicate-submit-409.jpg](./screenshots/postman/40-neg-duplicate-submit-409.jpg) |

---

## 5. UI Screenshots (`docs/screenshots/ui/`)

| # | Screen | File |
|---|---|---|
| 1 | Two-Portal Gateway (`/`) | [01-portal-gateway.png](./screenshots/ui/01-portal-gateway.png) |
| 2 | Staff Dashboard (Copy/Paste + Student-Wise Activity) | [02-staff-dashboard.png](./screenshots/ui/02-staff-dashboard.png) |
| 3 | Create Examination Modal (Inline Questions + Info Toggle) | [03-staff-create-exam.png](./screenshots/ui/03-staff-create-exam.png) |
| 4 | Student Assigned Examinations | [04-student-assigned-exams.png](./screenshots/ui/04-student-assigned-exams.png) |
| 5 | Student Answer Review Modal | [05-student-answer-review.png](./screenshots/ui/05-student-answer-review.png) |
| 6 | Exam Configuration (`Enable Camera & Mic Proctoring`) | [06-staff-exam-proctoring-setting.png](./screenshots/ui/06-staff-exam-proctoring-setting.png) |
| 7 | Monitoring Report & JPEG Violation Snapshots | [07-staff-monitoring-snapshots.png](./screenshots/ui/07-staff-monitoring-snapshots.png) |

---

## 6. Git Commit History Log

| Commit | Phase / Summary | Message | Branch |
|---|---|---|---|
| `d82ac25` | Initial Setup | `first commit` | `main` |
| `449fc7b` | Repository Layout | `file structure` | `main` |
| `7ffa266` | Phase 0 | `Add PRD, implementation plan, status tracker, gitignore, and env templates` | `main` |
| `83ddba2` | Phase 1 | `Add ASP.NET Core backend skeleton, EF Core PostgreSQL schema, and initial migration` | `main` |
| `b9103ae` | Phase 2 | `JWT Authentication & Admin User Management` | `main` |
| `0d0cec9` | Phase 3 | `Subjects & MCQ Question Bank APIs` | `main` |
| `0b3de2f` | Phase 4 | `Examination Creation, Scheduling & Server-Side Auto-Finalization` | `main` |
| `0230467` | Phase 5 | `Student Attempts, Answer Saving, Evaluation Results, Browser Activity Monitoring & Dashboards` | `main` |
| `61c7387` | Phase 6 | `Build React Staff and Applicant portals with inline exam questions, monitoring dashboard, and answer review` | `main` |
| `e4e01c6` | Phases 7–8 | `Add Postman suite, verification screenshots, README, and technical documentation` | `main` |
| `3b2ea34` | UI Redesign | `Complete ExamSphere backend, React portals, Postman suite, screenshots, and technical docs` | `main` |
| `d04caee` | Portal Polish | `add backend services and frontend portals for examination management` | `main` |
