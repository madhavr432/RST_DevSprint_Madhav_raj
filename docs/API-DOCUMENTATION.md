# API Documentation — ExamSphere

**Base URL (Local):** `http://localhost:5000`  
**Swagger / OpenAPI Explorer:** `http://localhost:5000/swagger`  
**Postman Collection (v2.1 JSON for Import/Newman):** [docs/postman/ExamSphere.postman_collection.json](./postman/ExamSphere.postman_collection.json)  
**Postman Workspace (v3 YAML Local Mode):** `postman/collections/ExamSphere API-1/` & `postman/environments/ExamSphere Local.environment.yaml`

---

## 1. Authentication Flow

1. Client sends `POST /api/auth/login` with `{ email, password }`.
2. Backend verifies password against the salted PBKDF2 `PasswordHash` and checks `IsActive == true`.
3. Backend returns a signed HMAC-SHA256 **JWT Bearer token** containing:
   - `NameIdentifier` (`User.Id`)
   - `Email`
   - `Name` (`FullName`)
   - `Role` (`Administrator` | `Examiner` | `Student`)
4. Every protected request must send header:
   ```text
   Authorization: Bearer <token>
   ```

---

## 2. Centralized Error Handling Format

All domain and validation errors are formatted centrally by `ExceptionHandlingMiddleware` (`backend/Middleware/ExceptionHandlingMiddleware.cs`):

```json
{
  "statusCode": 409,
  "error": "Conflict",
  "message": "This attempt has already been finalized.",
  "traceId": "0HNQQI9GL6709:00000001",
  "timestampUtc": "2026-12-15T10:15:27.2031452+00:00"
}
```

| Status Code | Meaning | Common Causes |
|---|---|---|
| `400 Bad Request` | Validation / business rule error | Missing fields, MCQ != 4 options or != 1 correct answer, `ScheduledEndUtc <= ScheduledStartUtc`, starting outside window |
| `401 Unauthorized` | Missing or invalid JWT | No `Authorization` header, expired/tampered token, invalid login credentials |
| `403 Forbidden` | Insufficient role or ownership | Student calling Admin/Examiner endpoints, deactivated user login, Examiner accessing another Examiner's exam, viewing unpublished results |
| `404 Not Found` | Resource missing | Non-existent user, subject, question, exam, or attempt ID |
| `409 Conflict` | State / uniqueness conflict | Duplicate email/subject code, deleting a subject/question in use, saving answers or submitting a finalized attempt |
| `500 Internal Server Error` | Unhandled server exception | Generic safe JSON message returned without stack traces |

---

## 3. Endpoints by Module

### 3.1 Health (`HealthController`)
- `GET /api/health` *(Public)*  
  Returns `{ "status": "Healthy", "database": "Connected", "serverTimeUtc": "..." }`.

### 3.2 Authentication (`AuthController`)
- `POST /api/auth/login` *(Public)*  
  Request: `{ "email": "examiner@examsphere.local", "password": "<password>" }`  
  Response (`200 OK`): `{ "token": "...", "expiresAtUtc": "...", "user": { "id": 2, "fullName": "...", "email": "...", "role": "Examiner", "isActive": true } }`
- `GET /api/auth/me` *(`[Authorize]`)*  
  Response (`200 OK`): `UserDto` (omits `PasswordHash`).

### 3.3 User Management (`UsersController` — `Administrator` only)
- `GET /api/users?role=&isActive=` — List all users filtered optionally by role or active status.
- `GET /api/users/{id}` — Get user by ID.
- `POST /api/users` — Create user (`FullName`, `Email`, `Password`, `Role`, `IsActive`). Returns `201 Created` or `409 Conflict`.
- `PUT /api/users/{id}` — Update user details/role/status and optional password. Prevents self-demotion/self-deactivation.
- `PATCH /api/users/{id}/status` — Body `{ "isActive": false }`. Prevents self-deactivation (`400`).

### 3.4 Subjects (`SubjectsController`)
- `GET /api/subjects` & `GET /api/subjects/{id}` *(`[Authorize]`)* — List/get subjects with question counts.
- `POST /api/subjects` *(`Administrator, Examiner`)* — Request `{ "name": "...", "code": "DOTNET101", "description": "..." }`. Code is uppercased; duplicate returns `409`.
- `PUT /api/subjects/{id}` *(`Administrator, Examiner`)* — Update subject (Examiners scoped to own subjects).
- `DELETE /api/subjects/{id}` *(`Administrator, Examiner`)* — Blocked with `409` if subject has questions or exams.

### 3.5 Question Bank (`QuestionsController` — `Administrator, Examiner`)
- `GET /api/questions?subjectId=&difficulty=` — Filter MCQs (`Easy`, `Medium`, `Hard`).
- `GET /api/questions/{id}` — Get MCQ with 4 options including `isCorrect`.
- `POST /api/questions` & `PUT /api/questions/{id}` — Create/update 4-option MCQ:
  ```json
  {
    "subjectId": 1,
    "questionText": "Which HTTP status code indicates a conflict?",
    "difficulty": "Easy",
    "marks": 2,
    "options": [
      { "optionOrder": 1, "optionText": "404 Not Found", "isCorrect": false },
      { "optionOrder": 2, "optionText": "409 Conflict", "isCorrect": true },
      { "optionOrder": 3, "optionText": "401 Unauthorized", "isCorrect": false },
      { "optionOrder": 4, "optionText": "500 Server Error", "isCorrect": false }
    ]
  }
  ```
- `DELETE /api/questions/{id}` — Blocked with `409` if attached to an examination.

### 3.6 Examinations & Scheduling (`ExaminationsController` — `Administrator, Examiner`)
- `GET /api/examinations` & `GET /api/examinations/{id}` — List/detail exams (`Upcoming` / `Active` / `Completed`), scoped to creator for Examiners.
- `GET /api/examinations/students` — Active `Student` list (`id`, `fullName`, `email`) for assignment.
- `POST /api/examinations` & `PUT /api/examinations/{id}` — Create/update exam; accepts both existing `questionIds` and inline `newQuestions` (which are saved atomically into the Question Bank). Server calculates `TotalMarks`.
- `PUT /api/examinations/{id}/questions` — Replace exam questions (blocked with `409` once attempts start).
- `PUT /api/examinations/{id}/assignments` — Replace assigned student IDs.
- `PATCH /api/examinations/{id}/publish` — Body `{ "isPublished": true, "resultsPublished": true }`.
- `DELETE /api/examinations/{id}` — Blocked with `409` if attempts exist.

### 3.7 Student Attempts, Answers & Activity (`AttemptsController` — `Student` only)
- `GET /api/attempts/assigned` — Published exams assigned to current student with `studentExamStatus` (`Upcoming`, `Available`, `InProgress`, `Submitted`, `AutoFinalized`, `Missed`), `attemptId`, and `remainingSeconds`.
- `POST /api/attempts/start/{examinationId}` — Starts or resumes attempt within `[ScheduledStartUtc, ScheduledEndUtc]`. Returns `AttemptSessionDto` with questions & options (**omits `IsCorrect`**), saved answers, `serverUtcNow`, `effectiveEndUtc`, and `remainingSeconds`.
- `GET /api/attempts/{attemptId}` — Restores full attempt state after refresh/disconnect (lazily auto-finalizes if expired).
- `PUT /api/attempts/{attemptId}/answers` — Body `{ "questionId": 12, "selectedOptionId": 45 }`. Saves/updates answer before deadline (`409` if finalized/expired).
- `POST /api/attempts/{attemptId}/submit` — Manually finalizes (`Submitted`) and evaluates MCQs (`409` if already finalized).
- `POST /api/attempts/{attemptId}/activity` — Body `{ "eventType": "TabSwitch", "details": "..." }`. Saves browser monitoring signal (`TabSwitch`, `FocusLoss`, `FullscreenExit`, `CopyAttempt`, `PasteAttempt`, `ContextMenuAttempt`, `PrintScreenAttempt`) with server UTC timestamp (`201 Created`).

### 3.8 Results & Answer Review (`ResultsController` — `[Authorize]`)
- `GET /api/results?examinationId=` — Role-scoped: Students see own published results; Examiners see own exams; Admin sees all.
- `GET /api/results/attempt/{attemptId}` — Single result with role/ownership/published checks.
- `GET /api/results/attempt/{attemptId}/review` — Question-by-question breakdown (`Correct`, `Incorrect`, `Unanswered`, selected vs correct options). Blocked while `InProgress` or if `ResultsPublished == false` for Students.

### 3.9 Monitoring & Dashboard (`MonitoringController` & `DashboardController` — `Administrator, Examiner`)
- `GET /api/monitoring/exam/{examinationId}` — Student-wise violation summaries + chronological event logs for an exam.
- `GET /api/monitoring/attempt/{attemptId}` — Chronological event logs for a specific attempt.
- `GET /api/dashboard` — Returns user counts, exam counts (`Upcoming`/`Active`/`Completed`), exam-wise participation & pass/fail summary, total browser activity counts, and `studentActivities` breakdown.
