# API Documentation — ExamSphere

**Primary Backend Base URL (Local):** `http://localhost:5000`  
**AI Proctoring Microservice Base URL (Local):** `http://localhost:8000`  
**Swagger / OpenAPI Explorer:** `http://localhost:5000/swagger`  
**Postman Collection (v2.1 JSON):** [docs/postman/ExamSphere.postman_collection.json](./postman/ExamSphere.postman_collection.json)  
**Postman Environment (v2.1 JSON):** [docs/postman/ExamSphere_Local.postman_environment.json](./postman/ExamSphere_Local.postman_environment.json)  
**Postman Workspace (v3 YAML Local Mode):** `postman/collections/ExamSphere API-1/` & `postman/environments/ExamSphere Local.environment.yaml`

---

## 1. Authentication Flow

ExamSphere uses stateless **HMAC-SHA256 JWT Bearer authentication** with Role-Based Access Control (`Administrator`, `Examiner`, `Student`).

```text
Client (Portal Login) ──POST /api/auth/login──► ASP.NET Core AuthService
                                                  │ 1. Lookup User by email (case-insensitive)
                                                  │ 2. Verify IsActive == true
                                                  │ 3. Verify PBKDF2 PasswordHash
Client ◄── 200 OK { token, expiresAtUtc, user } ──┘ 4. Sign JWT (NameIdentifier, Email, Name, Role)
   │
   └── All protected requests send: Authorization: Bearer <token>
       ──► [Authorize(Roles = "...")] + Service-layer ownership checks
```

### JWT Token Claims & Usage
Every signed token embeds:
- `ClaimTypes.NameIdentifier` (`User.Id`)
- `ClaimTypes.Email` (`User.Email`)
- `ClaimTypes.Name` (`User.FullName`)
- `ClaimTypes.Role` (`Administrator` | `Examiner` | `Student`)

Include the token header on all protected endpoints:
```http
Authorization: Bearer <jwt_token>
```

### Role Isolation Matrix
| Role | Allowed Capabilities | Blocked Actions (`403 Forbidden`) |
|---|---|---|
| **Administrator** | Full user management, all subjects, questions, exams, monitoring reports, JPEG snapshots, results, and platform dashboard | Student attempt execution (`/api/attempts/*`) |
| **Examiner** | Subjects, questions, exams (own exams for edit/delete/publish), monitoring reports & snapshots for own exams, dashboard | `/api/users/*`, another Examiner's exam/monitoring logs, student attempt execution |
| **Student** | View assigned exams, start/resume attempt, save answers, submit attempt, log activity, view own published results & review | All Staff endpoints (`/api/users/*`, `/api/questions/*`, `/api/examinations/*`, `/api/monitoring/*`, `/api/dashboard`), other students' attempts/reviews |

---

## 2. Error Handling Details

### Centralized Domain & Server Errors (`ExceptionHandlingMiddleware`)
All application exceptions (`BadRequestException`, `UnauthorizedException`, `ForbiddenException`, `NotFoundException`, `ConflictException`) and unhandled server exceptions are caught by [ExceptionHandlingMiddleware.cs](../backend/Middleware/ExceptionHandlingMiddleware.cs) and serialized in camelCase JSON with a `traceId` and UTC timestamp:

```json
{
  "statusCode": 409,
  "error": "Conflict",
  "message": "This examination attempt has already been finalized.",
  "traceId": "0HNQQI9GL6709:00000001",
  "timestampUtc": "2026-12-15T10:15:27.2031452+00:00"
}
```

### Model Validation Errors (ASP.NET Core `[ApiController]`)
DataAnnotation validation failures (`[Required]`, `[EmailAddress]`, `[Range]`, `[MaxLength]`) return `400 Bad Request` with `ProblemDetails`:
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Email": ["The Email field is not a valid e-mail address."],
    "PassingMarks": ["The field PassingMarks must be between 0 and 10000."]
  }
}
```

### HTTP Status Reference
| Status | Error Label | Common Triggers |
|---|---|---|
| `400` | `Bad Request` | Invalid email/range, MCQ != 4 options or != 1 correct option, `ScheduledEndUtc <= ScheduledStartUtc`, `PassingMarks > TotalMarks`, starting an exam before `ScheduledStartUtc` or after `ScheduledEndUtc`, invalid JPEG snapshot (`> 400 KB` or bad magic bytes), Admin self-deactivation |
| `401` | `Unauthorized` | Missing/expired/malformed Bearer token, invalid login email or password |
| `403` | `Forbidden` | Role mismatch (e.g., Student calling Admin/Examiner endpoints), deactivated user login, Examiner modifying another Examiner's exam/subject/question, Student viewing unpublished results or another student's attempt/review |
| `404` | `Not Found` | Unknown user, subject, question, examination, attempt, or missing snapshot log/file |
| `409` | `Conflict` | Duplicate email or subject code, saving/submitting/logging activity after attempt finalization/expiry, duplicate submit, deleting a subject/question in use or an exam with existing attempts, modifying questions after attempts start |
| `500` | `Internal Server Error` | Unhandled server exception (returns generic message without exposing stack traces) |

---

## 3. Core .NET 10 Endpoints (`http://localhost:5000`)

### 3.1 Health (`HealthController`)

#### `GET /api/health` *(Public)*
Checks API availability and PostgreSQL database connectivity.
**Response (`200 OK`):**
```json
{
  "status": "Healthy",
  "database": "Connected",
  "serverTimeUtc": "2026-12-15T11:45:10.421Z"
}
```

---

### 3.2 Authentication (`AuthController`)

#### `POST /api/auth/login` *(Public)*
Authenticates an active user and issues a JWT Bearer token.
**Request:**
```json
{
  "email": "examiner@examsphere.local",
  "password": "<password>"
}
```
**Response (`200 OK`):**
```json
{
  "token": "<jwt_token>",
  "expiresAtUtc": "2026-12-15T19:45:00+00:00",
  "user": {
    "id": 2,
    "fullName": "Dr. Priya Sharma",
    "email": "examiner@examsphere.local",
    "role": "Examiner",
    "isActive": true,
    "createdAtUtc": "2026-12-15T06:00:00+00:00"
  }
}
```

#### `GET /api/auth/me` *(`[Authorize]`)*
Returns the authenticated user's profile (`UserDto`, omits `PasswordHash`).
**Response (`200 OK`):**
```json
{
  "id": 3,
  "fullName": "Aarav Verma",
  "email": "student1@examsphere.local",
  "role": "Student",
  "isActive": true,
  "createdAtUtc": "2026-12-15T06:00:00+00:00"
}
```

---

### 3.3 User Management (`UsersController` — `Administrator` only)

| Method & Path | Description |
|---|---|
| `GET /api/users?role=&isActive=` | List users with optional `role` (`Administrator`, `Examiner`, `Student`) and `isActive` (`true`/`false`) filters |
| `GET /api/users/{id}` | Fetch single user by ID (`404` if missing) |
| `POST /api/users` | Create a user (`201 Created`, or `409` on duplicate email) |
| `PUT /api/users/{id}` | Update user details, role, active state, and optional password (blocks self-demotion/self-deactivation) |
| `PATCH /api/users/{id}/status` | Toggle active status (`{ "isActive": false }`; blocks self-deactivation with `400`) |

**Example Request (`POST /api/users`):**
```json
{
  "fullName": "Rohan Mehta",
  "email": "rohan@examsphere.local",
  "password": "<password>",
  "role": "Student",
  "isActive": true
}
```
**Response (`201 Created`):**
```json
{
  "id": 5,
  "fullName": "Rohan Mehta",
  "email": "rohan@examsphere.local",
  "role": "Student",
  "isActive": true,
  "createdAtUtc": "2026-12-15T10:05:12+00:00"
}
```

**Example Request (`PATCH /api/users/5/status`):**
```json
{ "isActive": false }
```

---

### 3.4 Subjects (`SubjectsController`)

| Method & Path | Access | Description |
|---|---|---|
| `GET /api/subjects` | `[Authorize]` | List all subjects with `questionCount` |
| `GET /api/subjects/{id}` | `[Authorize]` | Get subject details |
| `POST /api/subjects` | `Administrator, Examiner` | Create subject (code normalized uppercase; `409` on duplicate code) |
| `PUT /api/subjects/{id}` | `Administrator, Examiner` | Update subject (Examiner scoped to own subjects) |
| `DELETE /api/subjects/{id}` | `Administrator, Examiner` | Delete subject (`409` if referenced by questions or exams) |

**Example Request (`POST /api/subjects`):**
```json
{
  "name": "Distributed Systems",
  "code": "DIST301",
  "description": "Concurrency, consensus, and fault tolerance."
}
```
**Response (`201 Created`):**
```json
{
  "id": 4,
  "name": "Distributed Systems",
  "code": "DIST301",
  "description": "Concurrency, consensus, and fault tolerance.",
  "createdByUserId": 2,
  "createdByName": "Dr. Priya Sharma",
  "questionCount": 0,
  "createdAtUtc": "2026-12-15T10:08:00+00:00"
}
```

---

### 3.5 Question Bank (`QuestionsController` — `Administrator, Examiner`)

| Method & Path | Description |
|---|---|
| `GET /api/questions?subjectId=&difficulty=` | List 4-option MCQs optionally filtered by `subjectId` and `difficulty` (`Easy`, `Medium`, `Hard`) |
| `GET /api/questions/{id}` | Get MCQ including all 4 options and `isCorrect` |
| `POST /api/questions` | Create MCQ (enforces exactly **4 options** with orders `1..4` and **exactly 1** `isCorrect: true`, otherwise `400`) |
| `PUT /api/questions/{id}` | Update MCQ (Examiner scoped to own questions) |
| `DELETE /api/questions/{id}` | Delete MCQ (`409` if attached to any examination) |

**Example Request (`POST /api/questions`):**
```json
{
  "subjectId": 1,
  "questionText": "Which HTTP status code indicates a resource state conflict?",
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
**Response (`201 Created`):**
```json
{
  "id": 11,
  "subjectId": 1,
  "subjectName": ".NET Core & C# Fundamentals",
  "subjectCode": "DOTNET101",
  "questionText": "Which HTTP status code indicates a resource state conflict?",
  "difficulty": "Easy",
  "marks": 2,
  "createdByUserId": 2,
  "createdByName": "Dr. Priya Sharma",
  "createdAtUtc": "2026-12-15T10:10:00+00:00",
  "options": [
    { "id": 41, "optionText": "404 Not Found", "optionOrder": 1, "isCorrect": false },
    { "id": 42, "optionText": "409 Conflict", "optionOrder": 2, "isCorrect": true },
    { "id": 43, "optionText": "401 Unauthorized", "optionOrder": 3, "isCorrect": false },
    { "id": 44, "optionText": "500 Server Error", "optionOrder": 4, "isCorrect": false }
  ]
}
```

---

### 3.6 Examinations & Scheduling (`ExaminationsController` — `Administrator, Examiner`)

| Method & Path | Description |
|---|---|
| `GET /api/examinations` | List exams with `scheduleStatus` (`Upcoming`, `Active`, `Completed`), `requireAiProctoring`, and counts |
| `GET /api/examinations/{id}` | Full exam details with ordered `questions` and `assignedStudents` |
| `GET /api/examinations/students` | List all active `Student` users eligible for exam assignment |
| `POST /api/examinations` | Create exam accepting both existing bank `questionIds` and inline `newQuestions` (atomically saved into Question Bank); server computes `totalMarks` |
| `PUT /api/examinations/{id}` | Update schedule, instructions, `requireAiProctoring`, assignments, or questions (`409` if modifying questions after attempts start) |
| `PUT /api/examinations/{id}/questions` | Replace attached questions (`{ "questionIds": [1, 2, 3] }`) |
| `PUT /api/examinations/{id}/assignments` | Replace assigned student IDs (`{ "studentIds": [3, 4] }`) |
| `PATCH /api/examinations/{id}/publish` | Toggle publish state (`{ "isPublished": true, "resultsPublished": false }`; publishing requires `>= 1` question) |
| `DELETE /api/examinations/{id}` | Delete exam (`409` if student attempts already exist) |

**Example Request (`POST /api/examinations`):**
```json
{
  "title": "Cloud & API Readiness Check",
  "description": "Evaluates REST design and database fundamentals.",
  "instructions": "Keep camera and microphone enabled. Do not switch tabs.",
  "subjectId": 1,
  "passingMarks": 2,
  "scheduledStartUtc": "2026-12-15T11:30:00Z",
  "scheduledEndUtc": "2026-12-16T11:30:00Z",
  "durationMinutes": 20,
  "isPublished": true,
  "resultsPublished": false,
  "requireAiProctoring": true,
  "questionIds": [1],
  "newQuestions": [
    {
      "questionText": "Which protocol provides stateless bearer claims?",
      "difficulty": "Medium",
      "marks": 2,
      "options": [
        { "optionOrder": 1, "optionText": "JWT", "isCorrect": true },
        { "optionOrder": 2, "optionText": "FTP", "isCorrect": false },
        { "optionOrder": 3, "optionText": "ICMP", "isCorrect": false },
        { "optionOrder": 4, "optionText": "ARP", "isCorrect": false }
      ]
    }
  ],
  "studentIds": [3, 4]
}
```
**Response (`201 Created` — abbreviated `ExamDetailDto`):**
```json
{
  "id": 15,
  "title": "Cloud & API Readiness Check",
  "subjectId": 1,
  "subjectName": ".NET Core & C# Fundamentals",
  "subjectCode": "DOTNET101",
  "totalMarks": 4,
  "passingMarks": 2,
  "scheduledStartUtc": "2026-12-15T11:30:00+00:00",
  "scheduledEndUtc": "2026-12-16T11:30:00+00:00",
  "durationMinutes": 20,
  "isPublished": true,
  "resultsPublished": false,
  "requireAiProctoring": true,
  "scheduleStatus": "Active",
  "questionCount": 2,
  "assignedStudentCount": 2,
  "attemptCount": 0,
  "questions": [ ... ],
  "assignedStudents": [ ... ]
}
```

---

### 3.7 Student Attempts, Answers & Activity (`AttemptsController` — `Student` only)

#### `GET /api/attempts/assigned`
Returns all published examinations assigned to the logged-in student, lazily auto-finalizing any expired `InProgress` attempts first.
**Response (`200 OK`):**
```json
[
  {
    "examinationId": 3,
    "title": "PostgreSQL & EF Core Quiz",
    "description": "Covers migrations, indexing, and UTC scheduling",
    "subjectName": "Relational Databases & SQL",
    "subjectCode": "DBMS101",
    "totalMarks": 7,
    "passingMarks": 2,
    "scheduledStartUtc": "2026-12-15T07:00:00+00:00",
    "scheduledEndUtc": "2026-12-22T23:59:00+00:00",
    "durationMinutes": 15,
    "questionCount": 3,
    "resultsPublished": true,
    "requireAiProctoring": true,
    "studentExamStatus": "Available",
    "attemptId": null,
    "effectiveEndUtc": null,
    "remainingSeconds": null,
    "serverUtcNow": "2026-12-15T11:45:00+00:00"
  }
]
```

#### `POST /api/attempts/start/{examinationId}` & `GET /api/attempts/{attemptId}`
- `POST /start/{examinationId}` starts a new attempt inside `[ScheduledStartUtc, ScheduledEndUtc]` (or resumes an `InProgress` attempt; blocks with `400` if outside window or `409` if already submitted/expired).
- `GET /{attemptId}` restores an active attempt after browser refresh/reconnect.
- **Security:** `AttemptOptionDto` intentionally omits `IsCorrect`.

**Response (`200 OK`):**
```json
{
  "attemptId": 9,
  "examinationId": 15,
  "title": "Cloud & API Readiness Check",
  "instructions": "Keep camera and microphone enabled. Do not switch tabs.",
  "subjectName": ".NET Core & C# Fundamentals",
  "totalMarks": 4,
  "passingMarks": 2,
  "startedAtUtc": "2026-12-15T11:46:00+00:00",
  "effectiveEndUtc": "2026-12-15T12:06:00+00:00",
  "serverUtcNow": "2026-12-15T11:46:00+00:00",
  "remainingSeconds": 1200,
  "status": "InProgress",
  "requireAiProctoring": true,
  "questions": [
    {
      "questionId": 1,
      "questionOrder": 1,
      "questionText": "Which service lifetime creates a single instance per HTTP request in ASP.NET Core?",
      "difficulty": "Easy",
      "marks": 2,
      "selectedOptionId": null,
      "options": [
        { "id": 1, "optionText": "Singleton", "optionOrder": 1 },
        { "id": 2, "optionText": "Scoped", "optionOrder": 2 },
        { "id": 3, "optionText": "Transient", "optionOrder": 3 },
        { "id": 4, "optionText": "Static", "optionOrder": 4 }
      ]
    }
  ]
}
```

#### `PUT /api/attempts/{attemptId}/answers`
Upserts the student's selected option before `EffectiveEndUtc` (`409` if already finalized or expired).
**Request:**
```json
{
  "questionId": 1,
  "selectedOptionId": 2
}
```
**Response (`200 OK`):**
```json
{
  "attemptId": 9,
  "questionId": 1,
  "selectedOptionId": 2,
  "updatedAtUtc": "2026-12-15T11:46:20+00:00",
  "serverUtcNow": "2026-12-15T11:46:20+00:00",
  "remainingSeconds": 1180
}
```

#### `POST /api/attempts/{attemptId}/submit`
Manually finalizes (`Submitted`) and grades the attempt server-side (`409` on duplicate submit).
**Response (`200 OK`):**
```json
{
  "attemptId": 9,
  "examinationId": 15,
  "status": "Submitted",
  "submittedAtUtc": "2026-12-15T11:48:10+00:00",
  "resultsPublished": true,
  "result": {
    "id": 8,
    "examAttemptId": 9,
    "examinationId": 15,
    "examinationTitle": "Cloud & API Readiness Check",
    "subjectName": ".NET Core & C# Fundamentals",
    "studentId": 3,
    "studentName": "Aarav Verma",
    "studentEmail": "student1@examsphere.local",
    "obtainedMarks": 4,
    "totalMarks": 4,
    "passingMarks": 2,
    "percentage": 100.0,
    "isPassed": true,
    "attemptStatus": "Submitted",
    "startedAtUtc": "2026-12-15T11:46:00+00:00",
    "submittedAtUtc": "2026-12-15T11:48:10+00:00",
    "evaluatedAtUtc": "2026-12-15T11:48:10+00:00",
    "resultsPublished": true
  }
}
```

#### `POST /api/attempts/{attemptId}/activity`
Persists browser monitoring events or AI Camera/Microphone proctoring violations with an optional `<= 400 KB` JPEG evidence snapshot (`snapshotBase64`).  
Valid `eventType` values: `TabSwitch`, `FocusLoss`, `FullscreenExit`, `CopyAttempt`, `PasteAttempt`, `ContextMenuAttempt`, `PrintScreenAttempt`, `NoFaceDetected`, `MultipleFaces`, `LookingAway`, `PhoneDetected`, `VoiceDetected`, `CameraOrMicBlocked`.

**Request:**
```json
{
  "eventType": "PhoneDetected",
  "details": "Cell phone detected in frame (84% confidence).",
  "snapshotBase64": "/9j/4AAQSkZJRgABAQAAAQABAAD/..."
}
```
**Response (`201 Created`):**
```json
{
  "id": 31,
  "examAttemptId": 9,
  "examinationId": 15,
  "examinationTitle": "Cloud & API Readiness Check",
  "studentId": 3,
  "studentName": "Aarav Verma",
  "studentEmail": "student1@examsphere.local",
  "eventType": "PhoneDetected",
  "details": "Cell phone detected in frame (84% confidence).",
  "hasSnapshot": true,
  "snapshotUrl": "/api/monitoring/snapshots/31",
  "occurredAtUtc": "2026-12-15T11:47:05+00:00"
}
```

---

### 3.8 Results & Answer Review (`ResultsController` — `[Authorize]`)

| Method & Path | Access | Description |
|---|---|---|
| `GET /api/results?examinationId=` | Role-Scoped | Students see only own **published** results (`ResultsPublished == true`); Examiners see own exams; Admin sees all |
| `GET /api/results/attempt/{attemptId}` | Role-Scoped | Single evaluated `ExamResultDto` |
| `GET /api/results/attempt/{attemptId}/review` | Role-Scoped | Question-by-question review (`Correct`, `Incorrect`, `Unanswered`, selected vs correct options) |

**Example Response (`GET /api/results/attempt/9/review` — `200 OK`):**
```json
{
  "summary": {
    "id": 8,
    "examAttemptId": 9,
    "examinationId": 15,
    "examinationTitle": "Cloud & API Readiness Check",
    "obtainedMarks": 4,
    "totalMarks": 4,
    "percentage": 100.0,
    "isPassed": true
  },
  "questions": [
    {
      "questionId": 1,
      "questionOrder": 1,
      "questionText": "Which service lifetime creates a single instance per HTTP request in ASP.NET Core?",
      "difficulty": "Easy",
      "maxMarks": 2,
      "earnedMarks": 2,
      "status": "Correct",
      "options": [
        { "id": 1, "optionOrder": 1, "optionText": "Singleton", "isCorrect": false, "isSelected": false },
        { "id": 2, "optionOrder": 2, "optionText": "Scoped", "isCorrect": true, "isSelected": true }
      ]
    }
  ]
}
```

---

### 3.9 Monitoring & Evidence Snapshots (`MonitoringController` — `Administrator, Examiner`)

| Method & Path | Description |
|---|---|
| `GET /api/monitoring/exam/{examinationId}` | Returns student-wise summaries (`cameraViolationCount`, `audioViolationCount`, browser signals) and chronological `logs` |
| `GET /api/monitoring/attempt/{attemptId}` | Returns chronological `ActivityLogDto[]` for a specific attempt |
| `GET /api/monitoring/snapshots/{logId}` | Returns binary `image/jpeg` violation snapshot for staff review (Examiner scoped to own exams; `403` for Students) |

**Example Response (`GET /api/monitoring/exam/15` — `200 OK`):**
```json
{
  "examinationId": 15,
  "examinationTitle": "Cloud & API Readiness Check",
  "summaries": [
    {
      "studentId": 3,
      "studentName": "Aarav Verma",
      "studentEmail": "student1@examsphere.local",
      "attemptId": 9,
      "attemptStatus": "Submitted",
      "tabSwitchCount": 1,
      "focusLossCount": 0,
      "fullscreenExitCount": 0,
      "copyAttemptCount": 0,
      "pasteAttemptCount": 0,
      "contextMenuAttemptCount": 0,
      "printScreenAttemptCount": 0,
      "cameraViolationCount": 1,
      "audioViolationCount": 1,
      "otherCount": 0,
      "totalEvents": 3
    }
  ],
  "logs": [
    {
      "id": 31,
      "examAttemptId": 9,
      "examinationId": 15,
      "studentName": "Aarav Verma",
      "eventType": "PhoneDetected",
      "details": "Cell phone detected in frame (84% confidence).",
      "hasSnapshot": true,
      "snapshotUrl": "/api/monitoring/snapshots/31",
      "occurredAtUtc": "2026-12-15T11:47:05+00:00"
    }
  ]
}
```

---

### 3.10 Dashboard (`DashboardController` — `Administrator, Examiner`)

#### `GET /api/dashboard`
Returns top-level counts, exam-wise participation/pass-fail rows, total activity counts (`tabSwitch`, `cameraViolation`, `audioViolation`, etc.), and student-wise activity breakdown.
**Response (`200 OK` — abbreviated):**
```json
{
  "totalStudents": 3,
  "totalExaminers": 1,
  "totalExaminations": 4,
  "upcomingExaminations": 0,
  "activeExaminations": 4,
  "completedExaminations": 0,
  "examParticipation": [ ... ],
  "activityCounts": {
    "tabSwitch": 7,
    "focusLoss": 9,
    "fullscreenExit": 1,
    "copyAttempt": 0,
    "pasteAttempt": 0,
    "contextMenuAttempt": 2,
    "printScreenAttempt": 0,
    "cameraViolation": 3,
    "audioViolation": 2,
    "other": 0,
    "total": 24
  },
  "studentActivities": [ ... ]
}
```

---

## 4. Python AI Proctoring Microservice (`http://localhost:8000`)

### `GET /health`
Verifies FastAPI & MediaPipe model readiness.
```json
{ "status": "Healthy", "service": "ExamSphere AI Proctoring", "modelsLoaded": true }
```

### `POST /api/proctoring/check-hardware`
Stateless pre-exam check called by the Applicant Portal instructions modal.  
**Request (`multipart/form-data`):** `frame` (JPEG file), optional `audio` (16 kHz mono PCM WAV file).  
**Response (`200 OK`):**
```json
{
  "faceOk": true,
  "faceCount": 1,
  "cameraBlocked": false,
  "micOk": true,
  "micDb": -34.2,
  "message": "Camera & Microphone verified."
}
```

### `POST /api/proctoring/analyze`
Periodic proctoring frame + audio check (~1.6s cadence) with per-attempt temporal streak tracking and cooldowns.  
**Request (`multipart/form-data`):** `attemptId` (int), `frame` (JPEG file), optional `audio` (16 kHz mono WAV file).  
**Response (`200 OK`):**
```json
{
  "attemptId": 9,
  "telemetry": {
    "faceCount": 1,
    "lookingAway": false,
    "yawDeg": 2.4,
    "pitchDeg": -4.1,
    "phoneDetected": true,
    "cameraBlocked": false,
    "micDb": -23.0,
    "speechDetected": true
  },
  "violations": [
    {
      "eventType": "PhoneDetected",
      "details": "Cell phone detected in frame (84% confidence).",
      "snapshotBase64": "/9j/4AAQSkZJRgABAQAAAQABAAD/..."
    },
    {
      "eventType": "VoiceDetected",
      "details": "Human speech detected (0.51s voiced in 1.6s window, -23 dBFS)",
      "snapshotBase64": null
    }
  ]
}
```
