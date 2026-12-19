<p align="center">
  <img src="Project/Frontend/src/assets/images/logo/Logo.svg" alt="X-Trena logo" width="170" />
</p>

<h1 align="center">X-Trena</h1>
<h3 align="center">Warehouse Management System</h3>
<p align="center"><strong>Milestone 1 — Authentication &amp; User Management</strong></p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/ASP.NET_Core-Minimal_APIs-512BD4?logo=dotnet&logoColor=white" alt="ASP.NET Core Minimal APIs" />
  <img src="https://img.shields.io/badge/EF_Core-10-512BD4" alt="EF Core 10" />
  <img src="https://img.shields.io/badge/SQL_Server-2025-CC2927?logo=microsoftsqlserver&logoColor=white" alt="SQL Server 2025" />
  <img src="https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black" alt="React 19" />
  <img src="https://img.shields.io/badge/TypeScript-6-3178C6?logo=typescript&logoColor=white" alt="TypeScript 6" />
  <img src="https://img.shields.io/badge/Vite-8-646CFF?logo=vite&logoColor=white" alt="Vite 8" />
  <img src="https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?logo=tailwindcss&logoColor=white" alt="Tailwind CSS 4" />
  <img src="https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white" alt="Docker Compose" />
  <img src="https://img.shields.io/badge/Milestone-M1-16A34A" alt="Milestone M1" />
</p>

---

## Overview

**X-Trena** is a Warehouse Management System (WMS) designed to manage warehouse operations, from user access and master data through to inbound handling, inventory, order fulfilment, route optimisation, picking, and reporting.

This README covers **Milestone 1 (M1)** only. M1 establishes the identity and access foundation for the rest of the system:

- secure login and session handling;
- role-based access control;
- user administration;
- employee directory and availability management;
- the React web client needed to operate these features.

The repository contains later modules, but they are intentionally **not documented here**. This README is the M1 project introduction and setup guide.

---

## M1 at a glance

| Item | Details |
|---|---|
| Milestone | M1 — Authentication & User Management |
| Backend | .NET 10, ASP.NET Core Minimal APIs, EF Core 10 |
| Frontend | React 19, TypeScript, Vite, Tailwind CSS |
| Database | SQL Server 2025 |
| Authentication | JWT access token + HttpOnly refresh cookie |
| Authorization | Role-based permissions: `ADMIN`, `MANAGER`, `EMPLOYEE` |
| Runtime | Docker Compose |
| API documentation | Swagger / OpenAPI in Development |
| Tests | xUnit unit tests for M1 security rules |

---

## M1 features

### Authentication

- Username and password login.
- JWT access token with a **15-minute** lifetime.
- Refresh token stored in an **HttpOnly cookie** with a **7-day** lifetime.
- Refresh-token rotation on every refresh.
- Refresh-token reuse detection revokes the user's active refresh tokens.
- Logout revokes the stored refresh token.
- Change-password flow for authenticated users.
- Password hashing with **PBKDF2-HMAC-SHA256** and **210,000 iterations**.
- Account lockout after **5 failed login attempts** for **15 minutes**.
- Login rate limit of **10 requests per minute per IP**.
- General API rate limit of **60 requests per minute per user or IP**.
- Clear `401` responses for invalid credentials and `403` responses for locked accounts.

### Authorization

- Three fixed roles: `ADMIN`, `MANAGER`, `EMPLOYEE`.
- Permission claims are issued with the access token.
- The API enforces permissions independently of the UI.
- Admin-only user management.
- Role-aware navigation and route protection in the frontend.
- A read-only role/permission matrix for administrators and managers.

### User management

- List and view users.
- Create users.
- Update user profile details.
- Enable or disable accounts.
- Assign roles.
- Unlock locked accounts.
- Prevent removal of the last administrator.
- Revoke active sessions when an account is disabled or its roles change.

### Employee management

- List and view employees.
- Create and update employee records.
- Maintain employee availability.
- Store carrying capacity limits used by later warehouse workflows.
- Link a user account to an employee record.

### Frontend

- Login page with validation and clear error messages.
- Protected application routes.
- User management screen.
- Role and permission matrix screen.
- Employee management screen.
- Change-password dialog.
- Role-aware navigation.
- Centralised API client and problem-details error handling.
- Responsive UI built with Tailwind CSS.

### Data and platform

- EF Core migrations.
- Development seeding for roles, users, and employees.
- SQL Server row-version concurrency protection.
- Audit fields for created/updated records.
- Swagger UI for exploring the API.
- Health endpoint for container readiness.

---

## Technology stack

| Layer | Technology | Purpose |
|---|---|---|
| Backend | .NET 10 | Application runtime |
| Backend | ASP.NET Core Minimal APIs | HTTP API and endpoint composition |
| Backend | EF Core 10 | ORM, migrations, and SQL Server access |
| Backend | JWT Bearer authentication | Access-token validation |
| Backend | Swagger / OpenAPI | Interactive API documentation |
| Database | SQL Server 2025 | Relational data store |
| Frontend | React 19 | User interface |
| Frontend | TypeScript 6 | Type-safe frontend code |
| Frontend | Vite 8 | Development server and production build |
| Frontend | React Router 8 | Client-side routing and route guards |
| Frontend | TanStack Query 5 | Server-state fetching and caching |
| Frontend | Axios | HTTP client |
| Frontend | Tailwind CSS 4 | Styling and responsive layout |
| Security | PBKDF2-HMAC-SHA256 | Password hashing |
| Security | HttpOnly refresh cookie | Safer refresh-token storage |
| DevOps | Docker Compose | Local multi-service environment |
| Testing | xUnit + coverlet | Backend unit tests and coverage |

> The Python optimisation service belongs to a later project milestone and is intentionally excluded from this README.

---

## Architecture

```mermaid
flowchart LR
    Browser["React 19 + TypeScript<br/>Vite web client"]
    API["ASP.NET Core 10 API<br/>Minimal APIs + JWT"]
    DB[("SQL Server 2025")]
    Swagger["Swagger / OpenAPI"]

    Browser -->|"JSON over /api/v1"| API
    API -->|"EF Core 10"| DB
    API -->|"Development only"| Swagger
```

The backend follows a **vertical-slice** structure. Each M1 capability owns its endpoint, request/response contracts, validation, and data access:

```text
Features/
  Auth/        login, refresh, logout, me, change-password
  Users/       user CRUD, role assignment, activation, unlock
  Roles/       read-only role and permission matrix
  Employees/   employee CRUD and availability
```

Shared infrastructure lives in `SharedKernel/` and `Persistence/`.

---

## Project structure

```text
X-Trena/
├── Project/
│   ├── Backend/
│   │   ├── Xtrena.Api/
│   │   │   ├── Domain/              entities and constants
│   │   │   ├── Features/
│   │   │   │   ├── Auth/
│   │   │   │   ├── Users/
│   │   │   │   ├── Roles/
│   │   │   │   └── Employees/
│   │   │   ├── Persistence/         DbContext, configurations, migrations, seeders
│   │   │   └── SharedKernel/        identity, authorization, errors, persistence
│   │   └── tests/
│   │       └── Xtrena.UnitTests/
│   │           └── M1/
│   ├── Frontend/
│   │   └── src/
│   │       ├── pages/auth/          login
│   │       ├── pages/admin/         users, roles, employees
│   │       ├── components/          shared UI
│   │       ├── lib/                 API client and error handling
│   │       └── config/              routes, permissions, app constants
│   ├── docker-compose.yml
│   └── .env.example
├── docs/
│   └── Plans/                       M1 plans and reference documents
├── COMMANDS.md
└── README.md
```

---

## Quick start with Docker

### Prerequisites

- Docker Desktop
- Git

### 1. Prepare the environment

```powershell
cd Project
Copy-Item .env.example .env
```

Open `Project/.env` and set the required values:

- `MSSQL_SA_PASSWORD` — SQL Server SA password;
- `JWT_KEY` — a strong random signing key;
- `INTEGRATIONS_KEY_PEPPER` — a 64-character hexadecimal value.

> `.env` is ignored by Git. Never commit real secrets.

### 2. Start the stack

```powershell
docker compose up -d --build
```

The API applies EF Core migrations and runs the development seeders on first start.

### 3. Open the application

| Service | URL |
|---|---|
| Frontend | http://localhost:5173 |
| API | http://localhost:5080 |
| Swagger UI | http://localhost:5080/swagger |
| Health check | http://localhost:5080/health |
| SQL Server | `localhost,14330` |

### 4. Development accounts

The development seed creates these accounts:

| Username | Role |
|---|---|
| `admin` | `ADMIN` |
| `admin2` | `ADMIN` |
| `manager1` | `MANAGER` |
| `picker1` | `EMPLOYEE` |

Passwords are for local development only. See [`docs/Plans/17-DEV-CREDENTIALS.md`](docs/Plans/17-DEV-CREDENTIALS.md).

### 5. Stop the stack

```powershell
docker compose down
```

This keeps the SQL Server data volume. Do **not** use `docker compose down -v` unless you intend to delete the database.

---

## API surface — M1

All endpoints are under `/api/v1`.

### Authentication

| Method | Endpoint | Purpose |
|---|---|---|
| `POST` | `/auth/login` | Authenticate and receive an access token |
| `POST` | `/auth/refresh` | Rotate the refresh token and issue a new access token |
| `POST` | `/auth/logout` | Revoke the current refresh token |
| `GET` | `/auth/me` | Return the authenticated user profile and permissions |
| `POST` | `/auth/change-password` | Change the current user's password |

### Users

| Method | Endpoint | Purpose |
|---|---|---|
| `GET` | `/users` | List users |
| `GET` | `/users/{id}` | Get a user |
| `POST` | `/users` | Create a user |
| `PUT` | `/users/{id}` | Update a user |
| `PUT` | `/users/{id}/active` | Enable or disable a user |
| `PUT` | `/users/{id}/roles` | Assign roles |
| `POST` | `/users/{id}/unlock` | Clear a lockout |

### Roles and employees

| Method | Endpoint | Purpose |
|---|---|---|
| `GET` | `/roles` | Read the role/permission matrix |
| `GET` | `/employees` | List employees |
| `GET` | `/employees/{id}` | Get an employee |
| `POST` | `/employees` | Create an employee |
| `PUT` | `/employees/{id}` | Update an employee |
| `PUT` | `/employees/{id}/availability` | Update availability |

---

## Testing and checks

### Backend

```powershell
cd Project/Backend
dotnet test tests/Xtrena.UnitTests/Xtrena.UnitTests.csproj
```

### Frontend

```powershell
cd Project/Frontend
npm install
npm run lint
npm run build
```

M1 unit tests cover password hashing/verification and the role-permission definitions.

---

## Documentation

| Document | Contents |
|---|---|
| [`docs/Plans/14-M1-COMPLETE-CODE-PACK.md`](docs/Plans/14-M1-COMPLETE-CODE-PACK.md) | Complete M1 backend and frontend code pack |
| [`docs/Plans/12-M1-VSA-CODE.md`](docs/Plans/12-M1-VSA-CODE.md) | M1 vertical-slice backend reference |
| [`docs/Plans/13-M1-FRONTEND-CODE.md`](docs/Plans/13-M1-FRONTEND-CODE.md) | M1 frontend reference |
| [`docs/Plans/01-SECURITY-RBAC-ABAC-PLAN.md`](docs/Plans/01-SECURITY-RBAC-ABAC-PLAN.md) | Authentication, RBAC, ABAC, and permission design |
| [`docs/Plans/02-DATABASE-PLAN.md`](docs/Plans/02-DATABASE-PLAN.md) | Database entities, relationships, and seeding strategy |
| [`docs/Plans/17-DEV-CREDENTIALS.md`](docs/Plans/17-DEV-CREDENTIALS.md) | Development accounts and login examples |
| [`COMMANDS.md`](COMMANDS.md) | Common Windows development commands |

---

## Scope note

This README intentionally focuses on **M1 only**. It does not describe the inbound, inventory, order, optimisation, picking, reporting, or integration modules. Those capabilities are outside the scope of this milestone document.

**Current focus:** M1 — Authentication & User Management.
