# Entity-Relationship Diagram & Database Schema — ExamSphere

**Database Engine:** PostgreSQL 18 (`examsphere`)  
**ORM:** Entity Framework Core 10 (`Npgsql.EntityFrameworkCore.PostgreSQL`)  
**Migrations (`backend/Migrations/`):**
1. `20261215063330_InitialCreate`
2. `20261215112747_AddCameraMicProctoringAndSnapshots`

---

## 1. Database Entity Relationships

ExamSphere models **11 relational tables** connected around users, subjects, MCQ banks, scheduled examinations, student attempts, graded results, and AI/browser activity logs.

```mermaid
erDiagram
    Users ||--o{ Subjects : "creates"
    Users ||--o{ Questions : "authors"
    Users ||--o{ Examinations : "creates"
    Users ||--o{ ExamAssignments : "assigned to"
    Users ||--o{ ExamAttempts : "takes"
    Users ||--o{ ExamResults : "receives"
    Users ||--o{ ExamActivityLogs : "triggers"

    Subjects ||--o{ Questions : "categorizes"
    Subjects ||--o{ Examinations : "scopes"

    Questions ||--|{ QuestionOptions : "has 4 options"
    Questions ||--o{ ExamQuestions : "linked via"
    Questions ||--o{ StudentAnswers : "answered in"

    Examinations ||--o{ ExamQuestions : "contains"
    Examinations ||--o{ ExamAssignments : "assigns"
    Examinations ||--o{ ExamAttempts : "tracks"
    Examinations ||--o{ ExamResults : "produces"
    Examinations ||--o{ ExamActivityLogs : "audits"

    ExamAttempts ||--o{ StudentAnswers : "stores"
    ExamAttempts ||--o| ExamResults : "evaluates to"
    ExamAttempts ||--o{ ExamActivityLogs : "records"

    QuestionOptions ||--o{ StudentAnswers : "selected in"
```

### Cardinality Summary
- **`Users` → `Subjects` / `Questions` / `Examinations`**: One-to-many ownership tracking (`CreatedByUserId`).
- **`Questions` ↔ `Examinations`**: Many-to-many resolved through `ExamQuestions` with per-exam `QuestionOrder` and `Marks` snapshot.
- **`Users` (`Student`) ↔ `Examinations`**: Many-to-many resolved through `ExamAssignments` (explicit assignment whitelist).
- **`Questions` → `QuestionOptions`**: Strictly 1-to-4 MCQs (`OptionOrder` `1..4`), exactly one marked `IsCorrect = true`.
- **`ExamAttempts` → `ExamResults`**: Strictly one-to-zero-or-one (`ExamAttemptId` unique index prevents duplicate grading).
- **`ExamAttempts` → `StudentAnswers` / `ExamActivityLogs`**: One-to-many per active attempt, indexed for fast timeline queries.

---

## 2. Foreign Key Relationships Matrix

All parent/audit lookups use `Restrict` to prevent accidental loss of shared bank items or historical student records, while attempt-scoped child tables use `Cascade` so deleting a parent draft cleans up dependent rows cleanly.

| Child Table | FK Column | Parent Table (`PK`) | Relationship | `ON DELETE` | Notes / Index |
|---|---|---|---|---|---|
| `Subjects` | `CreatedByUserId` | `Users.Id` | `N : 1` | `Restrict` | Indexed |
| `Questions` | `SubjectId` | `Subjects.Id` | `N : 1` | `Restrict` | Indexed |
| `Questions` | `CreatedByUserId` | `Users.Id` | `N : 1` | `Restrict` | Indexed |
| `QuestionOptions` | `QuestionId` | `Questions.Id` | `N : 1` | `Cascade` | Unique `(QuestionId, OptionOrder)` |
| `Examinations` | `SubjectId` | `Subjects.Id` | `N : 1` | `Restrict` | Indexed |
| `Examinations` | `CreatedByUserId` | `Users.Id` | `N : 1` | `Restrict` | Indexed |
| `ExamQuestions` | `ExaminationId` | `Examinations.Id` | `N : 1` | `Cascade` | Unique `(ExaminationId, QuestionId)` |
| `ExamQuestions` | `QuestionId` | `Questions.Id` | `N : 1` | `Restrict` | Prevents deleting in-use bank MCQs |
| `ExamAssignments` | `ExaminationId` | `Examinations.Id` | `N : 1` | `Cascade` | Unique `(ExaminationId, StudentId)` |
| `ExamAssignments` | `StudentId` | `Users.Id` | `N : 1` | `Restrict` | Indexed |
| `ExamAttempts` | `ExaminationId` | `Examinations.Id` | `N : 1` | `Cascade` | Unique `(ExaminationId, StudentId)` |
| `ExamAttempts` | `StudentId` | `Users.Id` | `N : 1` | `Restrict` | Enforces 1 attempt per student/exam |
| `StudentAnswers` | `ExamAttemptId` | `ExamAttempts.Id` | `N : 1` | `Cascade` | Unique `(ExamAttemptId, QuestionId)` |
| `StudentAnswers` | `QuestionId` | `Questions.Id` | `N : 1` | `Restrict` | Indexed |
| `StudentAnswers` | `SelectedOptionId` | `QuestionOptions.Id` | `N : 1` | `Restrict` | Indexed |
| `ExamResults` | `ExamAttemptId` | `ExamAttempts.Id` | `1 : 0..1` | `Cascade` | **Unique** (`IX_ExamResults_ExamAttemptId`) |
| `ExamResults` | `ExaminationId` | `Examinations.Id` | `N : 1` | `Restrict` | Indexed |
| `ExamResults` | `StudentId` | `Users.Id` | `N : 1` | `Restrict` | Indexed |
| `ExamActivityLogs` | `ExamAttemptId` | `ExamAttempts.Id` | `N : 1` | `Cascade` | Indexed `(ExamAttemptId, OccurredAtUtc)` |
| `ExamActivityLogs` | `ExaminationId` | `Examinations.Id` | `N : 1` | `Restrict` | Indexed `(ExaminationId, StudentId, OccurredAtUtc)` |
| `ExamActivityLogs` | `StudentId` | `Users.Id` | `N : 1` | `Restrict` | Indexed |

---

## 3. PostgreSQL Data Types Mapping

| C# / EF Core Type | PostgreSQL 18 Column Type | Usage in ExamSphere |
|---|---|---|
| `int` (`Key`, Identity) | `integer GENERATED BY DEFAULT AS IDENTITY` | Primary keys (`Id`) on all 11 tables |
| `int` / `int?` | `integer` (`NOT NULL` / `NULL`) | Foreign keys, marks, order, `DurationMinutes` |
| `string` (`[MaxLength(N)]`) | `character varying(N)` | Bounded titles, codes, emails, snapshot paths |
| `string` (unbounded) | `text` | Salted PBKDF2 `PasswordHash` |
| `Enum` (`HasConversion<string>()`) | `character varying(16..40)` | `Role`, `Difficulty`, `AttemptStatus`, `EventType` |
| `bool` | `boolean` | Flags (`IsActive`, `IsCorrect`, `IsPublished`, `RequireAiProctoring`, `IsPassed`) |
| `decimal` (`HasPrecision(5, 2)`) | `numeric(5,2)` | Exact result percentage (`0.00` to `100.00`) |
| `DateTimeOffset` / `DateTimeOffset?` | `timestamp with time zone` (`timestamptz`) | All schedule windows and audit timestamps stored in UTC |

---

## 4. Complete Table Structures

### `Users`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_Users`) |
| `FullName` | `character varying(120)` | No | Display name |
| `Email` | `character varying(200)` | No | **Unique Index** (`IX_Users_Email`) |
| `PasswordHash` | `text` | No | Salted PBKDF2 hash (`PasswordHasher<User>`) |
| `Role` | `character varying(32)` | No | Enum string: `Administrator`, `Examiner`, `Student` |
| `IsActive` | `boolean` | No | Inactive accounts blocked from login |
| `CreatedAtUtc` | `timestamp with time zone` | No | UTC creation timestamp |

### `Subjects`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_Subjects`) |
| `Name` | `character varying(120)` | No | Subject title |
| `Code` | `character varying(30)` | No | Uppercase code, **Unique Index** (`IX_Subjects_Code`) |
| `Description` | `character varying(500)` | Yes | Optional summary |
| `CreatedByUserId` | `integer` | No | FK → `Users.Id` (`Restrict`) |
| `CreatedAtUtc` | `timestamp with time zone` | No | UTC timestamp |

### `Questions`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_Questions`) |
| `SubjectId` | `integer` | No | FK → `Subjects.Id` (`Restrict`) |
| `QuestionText` | `character varying(2000)` | No | MCQ prompt text |
| `Difficulty` | `character varying(16)` | No | Enum string: `Easy`, `Medium`, `Hard` |
| `Marks` | `integer` | No | `1..100` |
| `CreatedByUserId` | `integer` | No | FK → `Users.Id` (`Restrict`) |
| `CreatedAtUtc` | `timestamp with time zone` | No | UTC timestamp |

### `QuestionOptions`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_QuestionOptions`) |
| `QuestionId` | `integer` | No | FK → `Questions.Id` (`Cascade`) |
| `OptionText` | `character varying(1000)` | No | Choice text |
| `OptionOrder` | `integer` | No | `1..4`, **Unique Index** on `(QuestionId, OptionOrder)` |
| `IsCorrect` | `boolean` | No | Server-enforced: exactly 1 `true` per question |

### `Examinations`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_Examinations`) |
| `Title` | `character varying(200)` | No | Exam title |
| `Description` | `character varying(1500)` | Yes | Optional description |
| `Instructions` | `character varying(3000)` | Yes | Rules shown before starting |
| `SubjectId` | `integer` | No | FK → `Subjects.Id` (`Restrict`) |
| `CreatedByUserId` | `integer` | No | FK → `Users.Id` (`Restrict`) |
| `TotalMarks` | `integer` | No | Server-computed sum of attached question marks |
| `PassingMarks` | `integer` | No | Required threshold (`0..TotalMarks`) |
| `ScheduledStartUtc` | `timestamp with time zone` | No | UTC window start |
| `ScheduledEndUtc` | `timestamp with time zone` | No | UTC window end (`> ScheduledStartUtc`) |
| `DurationMinutes` | `integer` | Yes | Optional per-student limit (`1..600`) |
| `IsPublished` | `boolean` | No | Exposes exam to assigned students |
| `ResultsPublished` | `boolean` | No | Exposes scores & answer review to students |
| `RequireAiProctoring` | `boolean` | No | Default `false` in migration, `true` in UI/DTOs; enforces Camera & Mic proctoring |
| `CreatedAtUtc` | `timestamp with time zone` | No | UTC timestamp |

### `ExamQuestions`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_ExamQuestions`) |
| `ExaminationId` | `integer` | No | FK → `Examinations.Id` (`Cascade`) |
| `QuestionId` | `integer` | No | FK → `Questions.Id` (`Restrict`), **Unique Index** `(ExaminationId, QuestionId)` |
| `QuestionOrder` | `integer` | No | Display sequence (`1..N`) |
| `Marks` | `integer` | No | Marks locked for this examination |

### `ExamAssignments`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_ExamAssignments`) |
| `ExaminationId` | `integer` | No | FK → `Examinations.Id` (`Cascade`) |
| `StudentId` | `integer` | No | FK → `Users.Id` (`Restrict`), **Unique Index** `(ExaminationId, StudentId)` |
| `AssignedAtUtc` | `timestamp with time zone` | No | UTC assignment timestamp |

### `ExamAttempts`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_ExamAttempts`) |
| `ExaminationId` | `integer` | No | FK → `Examinations.Id` (`Cascade`) |
| `StudentId` | `integer` | No | FK → `Users.Id` (`Restrict`), **Unique Index** `(ExaminationId, StudentId)` |
| `StartedAtUtc` | `timestamp with time zone` | No | Server UTC start time |
| `EffectiveEndUtc` | `timestamp with time zone` | No | `Min(StartedAtUtc + DurationMinutes, ScheduledEndUtc)` |
| `SubmittedAtUtc` | `timestamp with time zone` | Yes | Populated upon `Submitted` or `AutoFinalized` |
| `Status` | `character varying(24)` | No | Enum string: `InProgress`, `Submitted`, `AutoFinalized` |

### `StudentAnswers`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_StudentAnswers`) |
| `ExamAttemptId` | `integer` | No | FK → `ExamAttempts.Id` (`Cascade`) |
| `QuestionId` | `integer` | No | FK → `Questions.Id` (`Restrict`), **Unique Index** `(ExamAttemptId, QuestionId)` |
| `SelectedOptionId` | `integer` | No | FK → `QuestionOptions.Id` (`Restrict`) |
| `UpdatedAtUtc` | `timestamp with time zone` | No | Last save UTC timestamp |

### `ExamResults`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_ExamResults`) |
| `ExamAttemptId` | `integer` | No | FK → `ExamAttempts.Id` (`Cascade`), **Unique Index** (`IX_ExamResults_ExamAttemptId`) |
| `ExaminationId` | `integer` | No | FK → `Examinations.Id` (`Restrict`) |
| `StudentId` | `integer` | No | FK → `Users.Id` (`Restrict`) |
| `ObtainedMarks` | `integer` | No | Total marks earned across correct options |
| `TotalMarks` | `integer` | No | Examination total marks |
| `Percentage` | `numeric(5,2)` | No | Rounded `(ObtainedMarks / TotalMarks) * 100` |
| `IsPassed` | `boolean` | No | `ObtainedMarks >= Examination.PassingMarks` |
| `EvaluatedAtUtc` | `timestamp with time zone` | No | Server UTC evaluation timestamp |

### `ExamActivityLogs`
| Column | PostgreSQL Type | Nullable | Constraints / Notes |
|---|---|---|---|
| `Id` | `integer` (Identity) | No | Primary Key (`PK_ExamActivityLogs`) |
| `ExamAttemptId` | `integer` | No | FK → `ExamAttempts.Id` (`Cascade`), Indexed `(ExamAttemptId, OccurredAtUtc)` |
| `ExaminationId` | `integer` | No | FK → `Examinations.Id` (`Restrict`), Indexed `(ExaminationId, StudentId, OccurredAtUtc)` |
| `StudentId` | `integer` | No | FK → `Users.Id` (`Restrict`) |
| `EventType` | `character varying(40)` | No | Enum string: `TabSwitch`, `FocusLoss`, `FullscreenExit`, `CopyAttempt`, `PasteAttempt`, `ContextMenuAttempt`, `PrintScreenAttempt`, `NoFaceDetected`, `MultipleFaces`, `LookingAway`, `PhoneDetected`, `VoiceDetected`, `CameraOrMicBlocked` |
| `Details` | `character varying(500)` | Yes | Violation metadata (e.g., confidence score, yaw/pitch angles, dBFS) |
| `SnapshotPath` | `character varying(300)` | Yes | Relative path to stored `.jpg` evidence under `backend/Uploads/proctoring/{examId}/{attemptId}/` |
| `OccurredAtUtc` | `timestamp with time zone` | No | Server-assigned UTC timestamp |
