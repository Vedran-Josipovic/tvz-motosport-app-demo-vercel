# Amateur Motorsport Competition Management Platform

A full-stack web application for managing amateur motorsport competitions — event creation, participant registration, results entry, and publishing.

## Stack

| Layer | Technology |
|-------|-----------|
| Frontend | Next.js 14, TypeScript, Tailwind CSS |
| Backend | ASP.NET Core 8, EF Core (modular monolith) |
| Database | PostgreSQL 16 |
| Auth | JWT (HttpOnly cookie) |

## Modules

- **Auth** — registration, email verification, login, password reset
- **Events** — create/publish events with competition classes and custom fields
- **Entries** — participant registration, status workflow (pending → confirmed/waitlisted/rejected), start number assignment
- **Results** — time/score entry per class, draft preview, publish with participant notification

---

## Local Development

### Prerequisites
- .NET 8 SDK
- Node.js 20+
- PostgreSQL 16

### Backend
```bash
cd backend
dotnet run --project src/MotorsportPlatform.Api
```
Schema is auto-created via EF migrations on first startup.

### Frontend
```bash
cd frontend
npm install
cp .env.local.example .env.local   # set NEXT_PUBLIC_API_URL=http://localhost:5000
npm run dev
```

### Docker Compose (full stack)
```bash
docker compose up
```
- Frontend: http://localhost:3000
- Backend API: http://localhost:5000

---

## Free Deployment (Vercel + Render + Neon)

### 1. Database — Neon (free, no credit card)
1. Sign up at [neon.tech](https://neon.tech)
2. Create a project, copy the **connection string** (e.g. `postgresql://user:pass@ep-xxx.neon.tech/neondb?sslmode=require`)

### 2. Backend — Render (free tier, Docker)
1. Sign up at [render.com](https://render.com)
2. New → Web Service → connect your GitHub repo
3. Render detects `render.yaml` automatically — confirm settings
4. Set these environment variables in the Render dashboard:

   | Key | Value |
   |-----|-------|
   | `ConnectionStrings__DefaultConnection` | Your Neon connection string |
   | `Jwt__Secret` | Random 64-char string (e.g. from `openssl rand -base64 48`) |
   | `App__FrontendUrl` | Your Vercel URL (set after step 3) |

5. Deploy — API will be live at `https://your-api.onrender.com`

> **Note:** Free tier spins down after 15 min inactivity; first request after sleep takes ~30s cold start.

### 3. Frontend — Vercel (free, optimised for Next.js)
1. Sign up at [vercel.com](https://vercel.com)
2. Import your GitHub repo → set **Root Directory** to `frontend`
3. Add environment variable:

   | Key | Value |
   |-----|-------|
   | `NEXT_PUBLIC_API_URL` | Your Render API URL (`https://your-api.onrender.com`) |

4. Deploy

### 4. Wire them together
- In Render: update `App__FrontendUrl` to your Vercel URL and redeploy
- Schema is created automatically on first API startup

---

## Project Structure

```
├── backend/
│   └── src/MotorsportPlatform.Api/
│       ├── Modules/Auth/
│       ├── Modules/Events/
│       ├── Modules/Entries/
│       ├── Modules/Results/
│       ├── Infrastructure/
│       └── Migrations/        # EF Core migrations (auto-applied on startup)
├── frontend/
│   └── src/
│       ├── app/               # Next.js App Router pages
│       ├── components/
│       └── lib/               # API client, auth context
├── docker-compose.yml
└── render.yaml                # One-click Render deployment config
```
