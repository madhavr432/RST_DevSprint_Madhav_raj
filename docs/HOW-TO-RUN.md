# How to Run ExamSphere Locally

Complete step-by-step instructions to create the PostgreSQL database, configure environment files, start all three services (`.NET 10 API`, `Python 3.12 AI Proctoring`, `React + Vite Frontend`), run Postman tests, and troubleshoot common issues.

---

## 1. Prerequisites & Service Ports

| Component | Required Software | Default Port | Verification Command |
|---|---|---|---|
| **Backend API** | .NET 10 SDK (`10.0+`) | `5000` | `dotnet --version` |
| **EF Core Migrations** | EF Core CLI (`dotnet-ef`) | — | `dotnet ef --version` |
| **Database** | PostgreSQL 18 | `5432` | `Get-Service postgresql*` |
| **AI Proctoring Service** | Python **3.12** (`py -3.12`) | `8000` | `py -3.12 --version` |
| **Frontend Portals** | Node.js `v20+` & npm | `5173` | `node -v; npm -v` |
| **API Testing (Optional)** | Postman Desktop or Node `npx` (Newman) | — | `npx --yes newman -v` |

If `dotnet-ef` is not installed yet:
```powershell
dotnet tool install --global dotnet-ef
```

---

## 2. Database Creation Steps (PostgreSQL 18)

1. **Verify PostgreSQL is running** on Windows:
   ```powershell
   Get-Service postgresql*
   ```
   *(If `Stopped`, run `Start-Service postgresql-x64-18` from an Administrator PowerShell prompt.)*

2. **Create the `examsphere` database**:
   - **Option A — Using `psql` CLI:**
     ```powershell
     & "C:\Program Files\PostgreSQL\18\bin\psql.exe" -U postgres -h localhost -c "CREATE DATABASE examsphere;"
     ```
   - **Option B — Using pgAdmin 4:**
     1. Open **pgAdmin 4** → expand **Servers → PostgreSQL 18 → Databases**.
     2. Right-click **Databases → Create → Database...**
     3. Enter `examsphere` and click **Save**.

3. **Apply EF Core Migrations** *(after setting `backend/.env` in Section 3)*:
   ```powershell
   cd backend
   dotnet ef database update
   ```
   This applies both migrations (`InitialCreate` and `AddCameraMicProctoringAndSnapshots`) and creates all 11 relational tables plus `__EFMigrationsHistory`.

---

## 3. Configuration Requirements

> **Security Rule:** `.env` and `appsettings.Development.json` are excluded in `.gitignore`. Never commit real database passwords or JWT signing secrets.

### 3.1 Backend Environment (`backend/.env`)
Copy `backend/.env.example` to `backend/.env` and set the required values:

```env
DATABASE_CONNECTION_STRING=Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=YOUR_POSTGRES_PASSWORD
JWT_SECRET=GENERATE_A_RANDOM_SECRET_AT_LEAST_32_CHARS
JWT_ISSUER=ExamSphere.Api
JWT_AUDIENCE=ExamSphere.Client
API_PORT=5000
CORS_ORIGINS=http://localhost:5173,http://localhost:5174
```

| Key | Required | Precedence / Rules |
|---|---|---|
| `DATABASE_CONNECTION_STRING` | Yes | Overrides `appsettings.json` → `ConnectionStrings:DefaultConnection`. Must point to PostgreSQL `examsphere`. |
| `JWT_SECRET` | Yes | Overrides `Jwt:Secret`. **Minimum 32 characters** (`Program.cs` throws on startup if shorter). |
| `JWT_ISSUER` / `JWT_AUDIENCE` | No | Default to `ExamSphere.Api` and `ExamSphere.Client` (`ExpiryMinutes` defaults to `180`). |
| `API_PORT` | No | Local HTTP launch profile listens on `http://localhost:5000`. |
| `CORS_ORIGINS` | Yes | Comma-separated frontend origins allowed by ASP.NET Core CORS policy. |

Generate a strong 64-character random `JWT_SECRET` in PowerShell:
```powershell
$b = New-Object byte[] 48; [System.Security.Cryptography.RandomNumberGenerator]::Fill($b); [Convert]::ToBase64String($b)
```

### 3.2 Frontend Environment (`frontend/.env`)
Copy `frontend/.env.example` to `frontend/.env`:

```env
VITE_API_URL=http://localhost:5000
VITE_PROCTORING_URL=http://localhost:8000
VITE_APP_ENV=development
```

| Key | Default Fallback in Code | Purpose |
|---|---|---|
| `VITE_API_URL` | `http://localhost:5000` | Base URL for `.NET 10` REST API & snapshot binary downloads |
| `VITE_PROCTORING_URL` | `http://localhost:8000` | Base URL for Python AI Camera & Microphone proctoring service |
| `VITE_APP_ENV` | `development` | Environment label |

---

## 4. Detailed Setup & Running Instructions

Run all three services in **three separate terminals** from the repository root (`c:\rist`).

### Terminal 1 — ASP.NET Core Backend (`http://localhost:5000`)
```powershell
cd backend
dotnet restore
dotnet ef database update
dotnet run --launch-profile http
```
- **Verify Health:** Open `http://localhost:5000/api/health` → `{ "status": "Healthy", "database": "Connected" }`.
- **Swagger UI:** `http://localhost:5000/swagger`.
- **Auto-Seeding:** On first startup in `Development` mode, `DbSeeder` automatically creates 4 demo accounts, sample subjects, MCQs, and a sample active exam if `Users` is empty.

### Terminal 2 — Python 3.12 AI Proctoring Service (`http://localhost:8000`)
> Always use **Python 3.12** (`py -3.12`) so prebuilt wheels for `mediapipe`, `opencv-python-headless`, and `scipy` install cleanly.

```powershell
cd proctoring
py -3.12 -m venv .venv
.\.venv\Scripts\pip.exe install -r requirements.txt
.\.venv\Scripts\python.exe -m uvicorn main:app --host 127.0.0.1 --port 8000
```
- **Verify Health:** Open `http://localhost:8000/health` → `{ "status": "Healthy", "modelsLoaded": true }`.
- **Models:** `face_landmarker.task` and `efficientdet_lite0.tflite` are stored in `proctoring/models/` (gitignored and auto-downloaded on startup if missing).

### Terminal 3 — React + Vite Frontend (`http://localhost:5173`)
```powershell
cd frontend
npm install
npm run dev
```
- **Open Portal Gateway:** `http://localhost:5173/`
  - **Staff Portal:** `http://localhost:5173/staff/login`
  - **Applicant Portal:** `http://localhost:5173/student/login`

### Seeded Demo Accounts (Development Only)
| Role | Email | Password | Portal |
|---|---|---|---|
| **Administrator** | `admin@examsphere.local` | `Admin@123` | Staff Portal |
| **Examiner** | `examiner@examsphere.local` | `Examiner@123` | Staff Portal |
| **Student 1** | `student1@examsphere.local` | `Student@123` | Applicant Portal |
| **Student 2** | `student2@examsphere.local` | `Student@123` | Applicant Portal |

---

## 5. Running the Postman API Test Suite

### Option A: Postman Desktop
1. Open Postman in Local Mode inside `c:\rist` (uses `postman/collections/ExamSphere API-1/` and `postman/environments/ExamSphere Local.environment.yaml`), **or** import [docs/postman/ExamSphere.postman_collection.json](./postman/ExamSphere.postman_collection.json) and [docs/postman/ExamSphere_Local.postman_environment.json](./postman/ExamSphere_Local.postman_environment.json).
2. Select **`ExamSphere Local`** in the top-right environment selector.
3. Run folders `01` → `07` sequentially or via **Collection Runner**.

### Option B: Newman CLI (Automated Run)
With the backend running on `http://localhost:5000`:
```powershell
npx --yes newman run "docs/postman/ExamSphere.postman_collection.json" -e "docs/postman/ExamSphere_Local.postman_environment.json"
```
Expected result: **46 requests, 64 assertions passed, 0 failed**.

---

## 6. Troubleshooting Guide

| Area | Symptom / Error | Cause & Resolution |
|---|---|---|
| **.NET Build** | `MSB3027: Could not copy ... file is locked by ExamSphere.Api` | Backend is still running in another terminal. Stop it (`Ctrl+C`) or terminate `ExamSphere.Api` before rebuilding. |
| **.NET Startup** | `JWT Secret must be at least 32 characters long` | Set a 32+ char `JWT_SECRET` in `backend/.env` or `appsettings.Development.json`. |
| **Database** | PostgreSQL connection refused / auth failed | Confirm `postgresql-x64-18` is running on port `5432`, `examsphere` DB exists, and password matches `backend/.env`. |
| **Python AI** | `pip install` fails compiling `mediapipe` / `numpy` | You likely created `.venv` with Python 3.13/3.15 instead of **3.12**. Delete `proctoring\.venv` and recreate with `py -3.12 -m venv .venv`. |
| **Python AI** | `[WinError 10048]` or `Failed to bind to address 127.0.0.1:5000` | Another instance is already listening on port `8000` or `5000`. Inspect via `Get-NetTCPConnection -LocalPort 5000,8000 -State Listen`. |
| **Browser Proctoring** | `Start Exam` stays disabled in Applicant instructions modal | `RequireAiProctoring` is enabled and Chrome/Edge denied Camera or Microphone access. Allow permissions for `http://localhost:5173` and click **Re-Check Hardware** (or uncheck `Enable Camera & Mic Proctoring` when editing the exam for non-webcam testing). |
| **Browser Proctoring** | Exam Runner badge shows `AI Offline (:8000)` | Python FastAPI service (`:8000`) is not running or `VITE_PROCTORING_URL` is misconfigured. Start Terminal 2 (`uvicorn main:app --port 8000`). |
| **Snapshots** | Monitoring timeline shows `Unavailable` for a snapshot | Confirm you are logged in as **Administrator** or the **Examiner** who created that exam (`403` otherwise) and that `backend/Uploads/proctoring/` files weren't deleted. |
| **CORS** | Browser console blocks API calls with CORS error | Ensure frontend runs on `http://localhost:5173` (or add the active origin to `CORS_ORIGINS` in `backend/.env` and restart backend). |
| **Postman** | `415 Unsupported Media Type` or `401 Unauthorized` | Ensure Postman Body is **raw → JSON** (`application/json`) and Bearer Token contains only the raw JWT string (no quotes or extra `Bearer ` prefix). |
