# How to Run ExamSphere Locally

---

## 1. Prerequisites

Ensure the following tools are installed on your machine:
1. **.NET 10 SDK** (`dotnet --version` → `10.0.x`)
2. **Node.js & npm** (`node -v`, `npm -v`)
3. **PostgreSQL 18** (running on `localhost:5432`)
4. **EF Core CLI** (install once if needed):
   ```powershell
   dotnet tool install --global dotnet-ef
   ```

---

## 2. Database Setup (PostgreSQL)

1. Verify PostgreSQL service is running (`postgresql-x64-18`).
2. Create the database:
   ```sql
   CREATE DATABASE examsphere;
   ```
3. Configure local backend settings (do **not** commit real passwords):
   - Copy `backend/.env.example` to `backend/.env` and update:
     ```env
     DATABASE_CONNECTION_STRING=Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=YOUR_POSTGRES_PASSWORD
     JWT_SECRET=GENERATE_A_RANDOM_SECRET_AT_LEAST_32_CHARS
     JWT_ISSUER=ExamSphere.Api
     JWT_AUDIENCE=ExamSphere.Client
     API_PORT=5000
     CORS_ORIGINS=http://localhost:5173,http://localhost:5174
     ```
   - *(Tip: Generate a strong `JWT_SECRET` in PowerShell with:)*
     ```powershell
     $b = New-Object byte[] 48; [System.Security.Cryptography.RandomNumberGenerator]::Fill($b); [Convert]::ToBase64String($b)
     ```
4. Apply EF Core migrations:
   ```powershell
   cd backend
   dotnet ef database update
   ```

---

## 3. Running the Backend API

```powershell
cd backend
dotnet run
```
- **API Base URL:** `http://localhost:5000`
- **Health Check:** `http://localhost:5000/api/health`
- **Swagger UI:** `http://localhost:5000/swagger`
- On first startup in `Development` mode, `DbSeeder` automatically creates demo users (`admin@examsphere.local`, `examiner@examsphere.local`, `student1@examsphere.local`, `student2@examsphere.local`), sample subjects, MCQs, and a sample active exam.

---

## 4. Running the React Frontend

1. Copy `frontend/.env.example` to `frontend/.env`:
   ```env
   VITE_API_URL=http://localhost:5000
   VITE_APP_ENV=development
   ```
2. Install packages and start Vite:
   ```powershell
   cd frontend
   npm install
   npm run dev
   ```
3. Open **`http://localhost:5173`** in your browser:
   - **Staff Portal:** `http://localhost:5173/staff/login`
   - **Applicant Portal:** `http://localhost:5173/student/login`

---

## 5. Running the Postman API Test Suite

### Option A: Postman Desktop
1. Open Postman in Local Mode inside `c:\rist` (uses `postman/collections/ExamSphere API-1/` and `postman/environments/ExamSphere Local.environment.yaml`), **or** import the v2.1 JSON exports [docs/postman/ExamSphere.postman_collection.json](./postman/ExamSphere.postman_collection.json) and [docs/postman/ExamSphere_Local.postman_environment.json](./postman/ExamSphere_Local.postman_environment.json).
2. Select **`ExamSphere Local`** in the top-right environment dropdown.
3. Run requests in order (`01` → `07`) or use **Collection Runner** on `ExamSphere API`.

### Option B: Newman CLI (Automated Run)
With the backend running on `http://localhost:5000`:
```powershell
npx --yes newman run "docs/postman/ExamSphere.postman_collection.json" -e "docs/postman/ExamSphere_Local.postman_environment.json"
```
Expected result: **46 requests, 64 assertions passed, 0 failed**.

---

## 6. Troubleshooting

| Symptom | Cause & Solution |
|---|---|
| `MSB3027: Could not copy ... file is locked by ExamSphere.Api` | `dotnet run` is still running in another terminal. Press `Ctrl+C` there before rebuilding. |
| `415 Unsupported Media Type` in Postman | Request body was sent as `Text`. Switch **Body → raw → JSON** so `Content-Type: application/json` is sent. |
| `401 Unauthorized` when pasting JWT in Postman | Ensure no quotes `"..."` and no extra `Bearer ` prefix were pasted into Postman's **Bearer Token** field. |
| PostgreSQL connection failure | Confirm PostgreSQL service is running on port `5432` and `examsphere` database exists with matching password in `backend/.env` or `appsettings.Development.json`. |
| CORS error in browser | Ensure frontend runs on `http://localhost:5173` (or update `CORS_ORIGINS` in `backend/.env`). |
