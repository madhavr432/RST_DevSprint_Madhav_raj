# ExamSphere — Project Progress, Tech Stack & Testing Tracker

> **Living Document:** Updated after every development phase so you always have an exact record of the tech stack, completed work, remaining work, and Postman API testing evidence (with screenshots).

**Last Updated:** 2026-12-15  
**Current Phase:** Phase 5 Complete (100% Backend APIs Done!) → Next: **Phase 6 (React Frontend — 2 Separate Portals)**

---

## 1. Tech Stack Overview

| Component | Technology & Version | Status | Notes |
|---|---|---|---|
| **Language** | C# (.NET 10) | Verified on machine (`10.0.405`) | Backend Web API |
| **Backend Framework** | ASP.NET Core Web API (.NET 10) | Complete (`backend/ExamSphere.Api.csproj`) | All 9 API modules, Services, Middleware, BackgroundService, Swagger on port 5000 |
| **ORM** | Entity Framework Core + Npgsql (`10.0.0`) | Configured & Migrated | `InitialCreate` migration applied to PostgreSQL |
| **Database** | PostgreSQL 18 (`postgresql-x64-18`) | Running & Seeded | `examsphere` DB created with all 11 tables + seed data |
| **Authentication** | JWT Bearer + `PasswordHasher<User>` | Implemented & Verified | `AuthController`, `UsersController`, `JwtTokenService`, role claims (`Administrator`, `Examiner`, `Student`) |
| **API Docs** | Swagger / OpenAPI (`Swashbuckle.AspNetCore 10.1.0`) | Configured & Active | Includes Auth & Users endpoints with Bearer auth |
| **Frontend** | React + Vite (Node `v26.13.1`, npm `11.20.0`) | Pending (Phase 6) | Two separate portals: Staff Portal (`/staff/*`) & Applicant Portal (`/student/*`) |
| **API Testing** | Postman | Workspace initialized | Collection + screenshots to be added in Phase 7 |
| **Version Control** | Git (`2.55.0`) + GitHub | Pending (Phase 0) | Public repo `RST_DevSprint_<YourName>`, collaborator `ricrbhopal` |

---

## 2. Work Done vs. Work Remaining

### Summary Progress
- **Completed:** Planning & Docs, Phase 0 (Git/Env/PostgreSQL DB), Phase 1 (EF Core Schema, Migrations, `DbSeeder`), Phase 2 (JWT Auth & User Management), Phase 3 (Subjects & Question Bank), Phase 4 (Scheduling, Assignments & Background Auto-Finalization), Phase 5 (Student Attempts, Answer Saving, Evaluation Results, Monitoring & Dashboard APIs — **Full Backend Complete**)
- **Remaining:** Phase 6 (React Frontend — Staff & Applicant Portals), Phase 7 (Postman Collection + Screenshots), Phase 8 (Final Docs & `README.md`), Phase 9 *(Optional Bonus: Webcam AI Proctoring)*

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
| **Phase 6** | React Frontend (2 Separate Portals) | **Next** | — | Staff Portal (`/staff/*`), Applicant Portal (`/student/*`), Exam Runner, clipboard scrambler + alert + DB logging |
| **Phase 7** | Postman Collection & End-to-End Testing | **Pending** | — | Postman collection (9 groups + 5 negative tests), live API & UI verification, Postman screenshots |
| **Phase 8** | Final Documentation & README | **Pending** | — | `README.md`, `API-DOCUMENTATION.md`, `ER-DIAGRAM.md`, `ARCHITECTURE.md`, `HOW-TO-RUN.md`, UI screenshots |
| **Phase 9** | *(Bonus)* Webcam AI Proctoring | **Pending** | — | MediaPipe gaze/face + TensorFlow.js phone detection (only after Phases 0–8 are 100% done) |

---

## 3. Feature Checklist (Aligned with PDF)

- [x] **Feature 1:** JWT Authentication & Admin User Management (Create/Update/Deactivate, hashed passwords, RBAC)
- [x] **Feature 2:** Subject & MCQ Question Bank CRUD (4 options, 1 correct, marks, difficulty, answers hidden from students)
- [x] **Feature 3:** Exam Creation, Scheduling (UTC), Student Assignment, Publish toggle & Server-Side Auto-End
- [ ] **Feature 4:** Student Exam Interface (Assigned list, instructions, navigation, auto-save, server countdown, refresh recovery, submit confirm)
- [x] **Feature 5:** Automatic MCQ Evaluation & Role-Scoped Results (Duplicate submission/result prevention)
- [ ] **Feature 6:** Browser Activity Monitoring (`TabSwitch`, `FocusLoss`, `FullscreenExit`, `CopyAttempt` with clipboard random-char scrambling + applicant alert + DB persistence, `PasteAttempt`, `ContextMenuAttempt`)
- [ ] **Feature 7:** Admin & Examiner Dashboards (User/exam counts, upcoming/active/completed, participation, pass/fail summary, activity logs)
- [ ] **Deliverables:** EF Migrations, Swagger/OpenAPI, Postman Collection, `README.md`, `/docs/*`, `.env.example` templates

---

## 4. Postman API Testing & Screenshot Evidence

> Screenshots will be saved under `docs/screenshots/postman/` and linked here as we test each module in Postman.

### Required Endpoint Groups

| # | Endpoint Group | Tested? | Result | Screenshot |
|---|---|---|---|---|
| 1 | Authentication (`/api/auth/*`) | Pending | — | *(to be added in Phase 7)* |
| 2 | User Management (`/api/users/*`) | Pending | — | *(to be added in Phase 7)* |
| 3 | Subjects (`/api/subjects/*`) | Pending | — | *(to be added in Phase 7)* |
| 4 | Questions (`/api/questions/*`) | Pending | — | *(to be added in Phase 7)* |
| 5 | Examinations (`/api/examinations/*`) | Pending | — | *(to be added in Phase 7)* |
| 6 | Attempts (`/api/attempts/*`) | Pending | — | *(to be added in Phase 7)* |
| 7 | Answers (`/api/attempts/{id}/answers`) | Pending | — | *(to be added in Phase 7)* |
| 8 | Results (`/api/results/*`) | Pending | — | *(to be added in Phase 7)* |
| 9 | Monitoring & Dashboard (`/api/monitoring/*`, `/api/dashboard`) | Pending | — | *(to be added in Phase 7)* |

### Required Negative & Edge-Case Scenarios (PDF Page 7)

| # | Test Scenario | Expected Status | Tested? | Screenshot |
|---|---|---|---|---|
| 1 | Successful requests (full flow) | `200 OK` / `201 Created` | Pending | *(to be added)* |
| 2 | Unauthorized access (no token / Student calling Admin API) | `401` / `403` | Pending | *(to be added)* |
| 3 | Invalid input (e.g. MCQ with 3 options or 2 correct answers) | `400 Bad Request` | Pending | *(to be added)* |
| 4 | Starting exam outside scheduled window | `400` / `403` | Pending | *(to be added)* |
| 5 | Submitting or modifying an already-finalized attempt | `409 Conflict` | Pending | *(to be added)* |

---

## 5. Git Commit History Log

| Commit # | Phase | Commit Message | Branch |
|---|---|---|---|
| 1 | Phase 0 | `Add PRD, implementation plan, status tracker, gitignore, and env templates` | `main` |
| 2 | Phase 1 | `Add ASP.NET Core backend skeleton, EF Core PostgreSQL schema, and initial migration` | `main` |
