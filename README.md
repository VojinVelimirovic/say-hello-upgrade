# Say-Hello (upgraded fork)

A real-time chat application: ASP.NET Core 8 + EF Core + SignalR backend, React 18 (Vite) frontend.

**Original project and author:** [YasminMuntaserN/say-hello](https://github.com/YasminMuntaserN/say-hello) (GitHub user YasminMuntaserN). The original has no license file; this fork was made for a university course on software maintenance and quality, and is not intended for commercial use.

This fork keeps the original idea and UI and focuses on fixing bugs, security problems and maintainability. A full description of what was changed and how it was checked is in the upgrade documentation (`docs/`, see also the audit reports there).

## What changed compared to the original

- Fixed the chat list error, unread message counts, and the blocked-user banner; layout works with the browser console open.
- Real email confirmation and token-based password reset (the original had no working confirmation endpoint).
- Passwords are hashed with BCrypt (existing plain-text passwords are upgraded on the next successful login). Reset tokens are stored only as hashes.
- Refresh tokens are single-use and rotated; logout revokes them. Soft-deleted users can no longer log in.
- SignalR hub requires authentication, and messages are delivered only to the intended users.
- Users can only update or delete their own account.
- JWT signing key is no longer stored in the repository.
- Vulnerable dependencies updated (npm: 26 findings to 0; NuGet: AutoMapper 13 to 15, 0 vulnerable packages).
- 42 automated tests (xUnit) for password handling, authentication, user service and the chat hub.

Known limitations are listed in the documentation (for example: no rate limiting, real SMTP delivery not tested).

## Tech stack

- **Backend:** ASP.NET Core 8, Entity Framework Core, SQL Server (LocalDB for development), SignalR, FluentValidation, AutoMapper, BCrypt.Net-Next
- **Frontend:** React 18, Vite, Tailwind CSS, TanStack Query, React Router, React Hook Form, React Hot Toast, SignalR client
- **Tests:** xUnit, NSubstitute (require SQL Server LocalDB)

Authorization is permission-based: the role stored on the user (e.g. Admin, User) is mapped to a set of permissions that are put into the JWT and checked on each endpoint.

## Getting started

### Prerequisites

.NET 8 SDK, Node.js (LTS), SQL Server LocalDB (installed with Visual Studio), and the EF Core CLI (`dotnet tool install --global dotnet-ef`).

### 1. Configure secrets (required)

Secrets are **not** stored in the repository. The backend refuses to start without a JWT signing key.

From the `sayHello.Backend/sayHello.api` folder, generate a random key and store it in user secrets:

```
# PowerShell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)

dotnet user-secrets set "Jwt:SignKey" "<paste the generated value>"
```

(On Linux/macOS: `openssl rand -base64 48`.) Every developer should generate their own key. Never commit it.

**Optional - sending real emails.** The `Email` and `Password` values in `appsettings.json` are intentionally empty. To send real emails, set them in user secrets (use a dedicated account and an app password, never your main account):

```
dotnet user-secrets set "Email" "<sender address>"
dotnet user-secrets set "Password" "<app password>"
```

If SMTP is not configured, the backend prints the confirmation / reset link in its console (`[DEV] SMTP not configured. Link for ...`) so the flows can still be used in development.

### 2. Create the database

From the `sayHello.Backend` folder, apply the migrations (the connection string is in `appsettings.json`):

```
dotnet ef database update --project sayHello.DataAccess --startup-project sayHello.api
```

### 3. Run the backend

```
cd sayHello.Backend/sayHello.api
dotnet run
```

Runs on `https://localhost:7201`.

### 4. Run the frontend

```
cd sayHello.Frontend
npm install
npm run dev
```

Runs on `http://localhost:5174` (the port is fixed and allowed by the backend CORS policy).

### 5. Run the tests

```
cd sayHello.Backend
dotnet test sayHello.Tests
```

Each test run creates and deletes its own temporary LocalDB database; your development database is not touched.
