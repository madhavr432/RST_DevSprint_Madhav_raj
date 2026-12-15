# Entity-Relationship Diagram & Database Schema — ExamSphere

**Database Engine:** PostgreSQL 18 (`examsphere`)  
**ORM:** Entity Framework Core 10 (`Npgsql.EntityFrameworkCore.PostgreSQL`)  
**Migrations:** `backend/Migrations/` (`InitialCreate`)

---

## 1. Entity-Relationship Diagram

```mermaid
erDiagram
    Users ||--o{ Subjects : "creates"
    Users ||--o{ Questions : "creates"
    Users ||--o{ Examinations : "creates"
    Users ||--o{ ExamAssignments : "assigned to"
    Users ||--o{ ExamAttempts : "attempts"
    Users ||--o{ ExamResults : "receives"
    Users ||--o{ ExamActivityLogs : "triggers"

    Subjects ||--o{ Questions : "categorizes"
    Subjects ||--o{ Examinations : "scopes"

    Questions ||--|{ QuestionOptions : "has 4 options"
    Questions ||--o{ ExamQuestions : "included in"

    Examinations ||--o{ ExamQuestions : "contains"
    Examinations ||--o{ ExamAssignments : "assigns"
    Examinations ||--o{ ExamAttempts : "tracks"
    Examinations ||--o{ ExamActivityLogs : "logs"

    ExamAttempts ||--o{ StudentAnswers : "stores"
    ExamAttempts ||--o| ExamResults : "evaluates to"
    ExamAttempts ||--o{ ExamActivityLogs : "records"

    QuestionOptions ||--o{ StudentAnswers : "selected in"
```

---

## 2. Table Structures, Data Types & Constraints

### `Users`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `FullName` | `varchar(120)` | Not null |
| `Email` | `varchar(200)` | Not null, **Unique Index** (`IX_Users_Email`) |
| `PasswordHash` | `text` | Not null (salted PBKDF2 hash) |
| `Role` | `varchar(32)` | Enum string: `Administrator`, `Examiner`, `Student` |
| `IsActive` | `boolean` | Default `true` |
| `CreatedAtUtc` | `timestamptz` | UTC creation timestamp |

### `Subjects`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `Name` | `varchar(120)` | Not null |
| `Code` | `varchar(30)` | Not null, **Unique Index** (`IX_Subjects_Code`) |
| `Description` | `varchar(500)` | Nullable |
| `CreatedByUserId` | `integer` (FK → `Users.Id`) | `OnDelete(Restrict)` |
| `CreatedAtUtc` | `timestamptz` | UTC timestamp |

### `Questions`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `SubjectId` | `integer` (FK → `Subjects.Id`) | `OnDelete(Restrict)` |
| `QuestionText` | `varchar(2000)` | Not null |
| `Difficulty` | `varchar(16)` | Enum string: `Easy`, `Medium`, `Hard` |
| `Marks` | `integer` | Range `1..100` |
| `CreatedByUserId` | `integer` (FK → `Users.Id`) | `OnDelete(Restrict)` |
| `CreatedAtUtc` | `timestamptz` | UTC timestamp |

### `QuestionOptions`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `QuestionId` | `integer` (FK → `Questions.Id`) | `OnDelete(Cascade)` |
| `OptionText` | `varchar(1000)` | Not null |
| `OptionOrder` | `integer` | `1..4`, **Unique Index** on `(QuestionId, OptionOrder)` |
| `IsCorrect` | `boolean` | Exactly 1 `true` per question; never exposed in attempt APIs |

### `Examinations`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `Title` | `varchar(200)` | Not null |
| `Description` | `varchar(1500)` | Nullable |
| `Instructions` | `varchar(3000)` | Nullable |
| `SubjectId` | `integer` (FK → `Subjects.Id`) | `OnDelete(Restrict)` |
| `CreatedByUserId` | `integer` (FK → `Users.Id`) | `OnDelete(Restrict)` |
| `TotalMarks` | `integer` | Server-computed from attached `ExamQuestions` |
| `PassingMarks` | `integer` | `<= TotalMarks` |
| `ScheduledStartUtc` | `timestamptz` | UTC window start |
| `ScheduledEndUtc` | `timestamptz` | UTC window end (`> ScheduledStartUtc`) |
| `DurationMinutes` | `integer` | Nullable per-attempt limit |
| `IsPublished` | `boolean` | Controls student exam visibility |
| `ResultsPublished` | `boolean` | Controls student result & review visibility |
| `CreatedAtUtc` | `timestamptz` | UTC timestamp |

### `ExamQuestions`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `ExaminationId` | `integer` (FK → `Examinations.Id`) | `OnDelete(Cascade)` |
| `QuestionId` | `integer` (FK → `Questions.Id`) | `OnDelete(Restrict)`, **Unique Index** on `(ExaminationId, QuestionId)` |
| `QuestionOrder` | `integer` | Display sequence |
| `Marks` | `integer` | Marks snapshot for this examination |

### `ExamAssignments`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `ExaminationId` | `integer` (FK → `Examinations.Id`) | `OnDelete(Cascade)` |
| `StudentId` | `integer` (FK → `Users.Id`) | `OnDelete(Restrict)`, **Unique Index** on `(ExaminationId, StudentId)` |
| `AssignedAtUtc` | `timestamptz` | UTC timestamp |

### `ExamAttempts`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `ExaminationId` | `integer` (FK → `Examinations.Id`) | `OnDelete(Cascade)` |
| `StudentId` | `integer` (FK → `Users.Id`) | `OnDelete(Restrict)`, **Unique Index** on `(ExaminationId, StudentId)` |
| `StartedAtUtc` | `timestamptz` | Server UTC start timestamp |
| `EffectiveEndUtc` | `timestamptz` | `Min(StartedAtUtc + DurationMinutes, ScheduledEndUtc)` |
| `SubmittedAtUtc` | `timestamptz` | Nullable; set on submit/auto-finalize |
| `Status` | `varchar(24)` | Enum string: `InProgress`, `Submitted`, `AutoFinalized` |

### `StudentAnswers`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `ExamAttemptId` | `integer` (FK → `ExamAttempts.Id`) | `OnDelete(Cascade)` |
| `QuestionId` | `integer` (FK → `Questions.Id`) | `OnDelete(Restrict)`, **Unique Index** on `(ExamAttemptId, QuestionId)` |
| `SelectedOptionId` | `integer` (FK → `QuestionOptions.Id`) | `OnDelete(Restrict)` |
| `UpdatedAtUtc` | `timestamptz` | Server UTC timestamp |

### `ExamResults`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `ExamAttemptId` | `integer` (FK → `ExamAttempts.Id`) | `OnDelete(Cascade)`, **Unique Index** (`IX_ExamResults_ExamAttemptId`) |
| `ExaminationId` | `integer` (FK → `Examinations.Id`) | `OnDelete(Restrict)` |
| `StudentId` | `integer` (FK → `Users.Id`) | `OnDelete(Restrict)` |
| `ObtainedMarks` | `integer` | Sum of marks for matching `IsCorrect` options |
| `TotalMarks` | `integer` | Exam total marks |
| `Percentage` | `numeric(5,2)` | Precision 5, scale 2 |
| `IsPassed` | `boolean` | `ObtainedMarks >= PassingMarks` |
| `EvaluatedAtUtc` | `timestamptz` | Server UTC timestamp |

### `ExamActivityLogs`
| Column | PostgreSQL Type | Constraints / Notes |
|---|---|---|
| `Id` | `integer` (PK, Identity) | Primary key |
| `ExamAttemptId` | `integer` (FK → `ExamAttempts.Id`) | `OnDelete(Cascade)`, Indexed `(ExamAttemptId, OccurredAtUtc)` |
| `ExaminationId` | `integer` (FK → `Examinations.Id`) | `OnDelete(Restrict)`, Indexed `(ExaminationId, StudentId, OccurredAtUtc)` |
| `StudentId` | `integer` (FK → `Users.Id`) | `OnDelete(Restrict)` |
| `EventType` | `varchar(40)` | `TabSwitch`, `FocusLoss`, `FullscreenExit`, `CopyAttempt`, `PasteAttempt`, `ContextMenuAttempt`, `PrintScreenAttempt` |
| `Details` | `varchar(500)` | Nullable event metadata |
| `OccurredAtUtc` | `timestamptz` | Server UTC timestamp |
