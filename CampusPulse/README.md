# CampusPulse

CampusPulse is a learning project for an education-management API. It brings together attendance and learning activity so university staff can identify students who may need support. All initial data and examples are fictional; do not use real student or university account data. The API has received a limited defensive security review, but it has not had an independent penetration test and is not suitable for real student data.

## Current milestone

The .NET 10 API persists students, courses, enrolments, attendance, learning activities, engagement alerts, and adviser support cases in PostgreSQL through Entity Framework Core. Student numbers and course codes are trimmed and unique without regard to case. Attendance and activity records require a student to be enrolled in the course.

Attendance is recorded once per student, course, and session date, using one of `Present`, `Absent`, `Late`, or `Excused`. The simulated Canvas importer accepts batches of fictional activity events, skips event IDs already imported for that course, and rejects a batch containing an unenrolled student without partially importing it. It does not connect to Canvas.

Engagement evaluation applies two visible rules configured in `appsettings.json`: flag attendance below 75% when at least three non-excused sessions occurred in the last 30 days, and flag no recent activity when an enrolment is at least 14 days old and has no activity in that period. `Present` and `Late` count as attended; `Excused` sessions are excluded. Evaluation refreshes or resolves existing alerts rather than creating duplicate alerts. These alerts are support prompts for adviser review, not automated decisions about students.

The API also evaluates every course in the background on a configurable interval (`EngagementEvaluation:IntervalMinutes`, default 60 minutes). The first scheduled run occurs after one interval; the existing per-course endpoint remains available for staff-triggered evaluation. Each cycle processes courses sequentially, does not overlap itself, and logs per-course failures while continuing with other courses.

Health probes are available at `GET /health/live` and `GET /health/ready`; both are unauthenticated, and readiness checks database connectivity. Administrators can inspect `GET /api/operations/engagement-evaluation` for the latest run status, timestamps, and failure counts. This operational status is held in memory and resets when the API restarts; detailed exceptions remain in server logs and are not returned by the endpoint.

An adviser can open one support case for an active alert, append dated follow-up notes, and move the case through `Open`, `InProgress`, and `Closed`. Closed cases cannot be changed or reopened. Each follow-up action records the authenticated adviser's opaque token subject; the identity is taken from the validated bearer token, never from request data.

Existing follow-up actions from before adviser attribution was added are labeled `legacy-unattributed`. New follow-up actions require a `sub` claim in the validated bearer token.

The database model includes a many-to-many student/course relationship through `Enrollment`, with composite keys and foreign keys. Schema changes are tracked as EF Core migrations and applied explicitly; the API does not change the database schema automatically at startup.

The API uses an external OIDC/JWT issuer and authorizes `Staff` or `Administrator` roles from the configured role claim. Staff must be explicitly assigned to a course; unassigned staff cannot access that course. Global student management and course creation are administrator-only. Cognito access tokens must have `token_use=access`, the configured API audience, and the required API scope. It does not accept a Canvas browser session or use Canvas credentials. A real Canvas connector is still a future milestone. The API is not production-ready or suitable for real student data.

Request logs include only the HTTP method, response status, and duration; request bodies, headers, bearer tokens, and URL paths are not logged. Production exceptions use generic Problem Details responses while server-side exception details remain in ASP.NET Core logs.

## Run locally

From this directory, start the local PostgreSQL database:

```sh
docker compose up -d postgres
```

Apply the pending migrations and start the API:

```sh
export Authentication__Authority="https://your-identity-provider.example/issuer"
export Authentication__Audience="your-campus-pulse-api-audience"
export Authentication__RoleClaimType="cognito:groups"
export Authentication__RequiredTokenUse="access"
export Authentication__RequiredScope="https://campuspulse-api.example.com/api.access"
dotnet tool restore
dotnet tool run dotnet-ef database update \
  --project src/CampusPulse.Api \
  --startup-project src/CampusPulse.Api
dotnet restore
dotnet run --project src/CampusPulse.Api
```

In the Development environment, the OpenAPI document is available at `/openapi/v1.json`.

The local connection string is configured in `src/CampusPulse.Api/appsettings.json` to match Compose's development-only credentials. Set `ConnectionStrings__CampusPulse` to override it. Never use the sample credentials or real student information outside local development.

All controller routes except `/health/live` and `/health/ready` require a validated bearer token with `token_use=access`, the configured API scope, and a `Staff` or `Administrator` claim in `Authentication__RoleClaimType`. For Cognito, use the pool issuer as the authority and the resource-server identifier as the audience; request the API audience using OAuth resource binding. Production startup fails if the issuer, audience, required token use, or required scope is missing or the issuer is not HTTPS. Do not use the University Canvas sign-in URL as the API issuer unless your identity provider issues access tokens specifically for this API.

Administrators can grant or revoke course access with `PUT` or `DELETE /api/courses/{courseId}/staff-assignments/{staffSubject}`. The subject must match the staff member's validated `sub` claim. Course-specific reads and writes, including alerts and support cases, require an assignment. The `GET /api/students` and `GET /api/students/{id}` endpoints and student/course creation require an administrator.

For the provisioned Cognito user pool, add a trusted account to the `Administrator` group before using the assignment endpoints. Add adviser accounts to `Staff`, then assign their exact `sub` to each course they may access. Group membership alone does not grant access to course data.

The test suite uses an isolated SQLite database by default and does not require Docker or PostgreSQL. In CI, `CAMPUSPULSE_TEST_POSTGRES_CONNECTION_STRING` switches the same integration tests to PostgreSQL; each test host gets a temporary schema and applies the EF Core migrations. Run the default suite with:

```sh
dotnet test
```

## Container and CI

The Compose file starts PostgreSQL on loopback. To build and run the API container, first apply migrations using the host connection string and configure the JWT issuer/audience in your untracked `.env` file:

```sh
cp .env.example .env
# Set CAMPUSPULSE_AUTHORITY and CAMPUSPULSE_AUDIENCE in .env.
docker compose up -d postgres
export POSTGRES_PASSWORD=campuspulse_dev
ConnectionStrings__CampusPulse="Host=localhost;Port=5432;Database=campuspulse;Username=campuspulse;Password=${POSTGRES_PASSWORD}" \
  dotnet tool run dotnet-ef database update \
  --project src/CampusPulse.Api \
  --startup-project src/CampusPulse.Api
docker compose --profile api up --build
```

Set `CAMPUSPULSE_AUTHORITY`, `CAMPUSPULSE_AUDIENCE`, `CAMPUSPULSE_ROLE_CLAIM_TYPE`, `CAMPUSPULSE_REQUIRED_TOKEN_USE`, and `CAMPUSPULSE_REQUIRED_SCOPE` in `.env`. For the provisioned Cognito pool, use `access` and `https://campuspulse-api.example.com/api.access`; the audience must be `https://campuspulse-api.example.com`. If you change `POSTGRES_PASSWORD` in `.env`, export the same value before applying migrations from the host. The API and database ports bind to localhost for development only; production deployments need TLS termination and managed secrets. The API container runs as a non-root user. GitHub Actions runs tests, formatting checks, and a Docker build for CampusPulse changes.

## Optional Azure deployment

The manual workflow at `.github/workflows/campuspulse-deploy.yml` builds and tests the API, pushes an immutable commit-tagged image to Azure Container Registry (ACR), updates an existing Azure Container App, and checks its liveness and readiness endpoints. It uses GitHub Actions OIDC for Azure sign-in; it does not store an Azure publish profile or service-principal password. It does not create Azure resources, configure your identity provider, or apply database migrations.

Before using it:

1. Provision an Azure Container Registry, an Azure Container Apps environment and app, and Azure Database for PostgreSQL. Configure the Container App for external HTTPS ingress on port `8080`, enable its system-assigned managed identity, and allow at least one replica. The scheduled engagement evaluator runs inside the API process, so scale-to-zero would pause scheduled checks.
2. Grant the Container App identity `AcrPull` on the registry. Configure PostgreSQL network access from the Container App, TLS (prefer `SSL Mode=VerifyFull` in the connection string), a least-privilege application database user, and backups. Keep the database private where practical.
3. Configure a Microsoft Entra application/service principal with a GitHub OIDC federated credential for this repository's `production` GitHub Environment. Grant that identity `AcrPush` and `Reader` on ACR and `Container Apps Contributor` for the deployment scope.
4. Create a GitHub Environment named `production`, restrict deployments to the `main` branch, and optionally require reviewer approval. The workflow itself also refuses to deploy from a non-`main` ref. Add these environment variables: `AZURE_RESOURCE_GROUP`, `AZURE_CONTAINER_APP_NAME`, `AZURE_CONTAINER_REGISTRY` (the ACR resource name), and optionally `CAMPUSPULSE_ROLE_CLAIM_TYPE` (defaults to `cognito:groups`).
5. Add these environment secrets: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `CAMPUSPULSE_CONNECTION_STRING`, `CAMPUSPULSE_AUTHORITY`, and `CAMPUSPULSE_AUDIENCE`. The connection string must target the provisioned PostgreSQL database. The issuer and audience must match the identity provider; for Cognito, the audience must be the API resource identifier and the authorization request must use resource binding. Tokens must have `token_use=access`, the configured API scope, and the role claim used by the app.
6. Apply any pending EF Core migrations to the production database from a trusted environment that can reach it. This project intentionally does not auto-migrate a production database at application startup.
7. Run **Deploy CampusPulse to Azure Container Apps** from the repository's Actions tab using **Run workflow**. The workflow is manual-only; configure required reviewers on the `production` environment if you want an approval gate.

Deployment is not configured until these resources and GitHub settings exist. Keeping one replica running has an ongoing hosting cost. Validate the hosting cost, network rules, issuer/audience, token roles, monitoring, recovery, and backup restoration before exposing the app. CampusPulse is a learning project and must continue to use synthetic data; this workflow does not make it production-ready for real student information.

## Endpoints

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/students` | List students |
| `GET` | `/api/students/{id}` | Get a student by ID |
| `POST` | `/api/students` | Create a student |
| `GET` | `/api/courses` | List courses |
| `GET` | `/api/courses/{id}` | Get a course by ID |
| `POST` | `/api/courses` | Create a course |
| `GET` | `/api/courses/{id}/students` | List a course's enrolled students |
| `POST` | `/api/courses/{courseId}/students/{studentId}` | Enroll a student in a course |
| `PUT` | `/api/courses/{courseId}/staff-assignments/{staffSubject}` | Administrator: assign staff access to a course |
| `DELETE` | `/api/courses/{courseId}/staff-assignments/{staffSubject}` | Administrator: revoke staff access to a course |
| `GET` | `/api/courses/{courseId}/attendance` | List attendance records for a course |
| `POST` | `/api/courses/{courseId}/attendance` | Record a student's attendance |
| `GET` | `/api/courses/{courseId}/activities` | List imported learning activities |
| `POST` | `/api/courses/{courseId}/activities/import/simulated-canvas` | Import fictional Canvas-shaped activity events |
| `POST` | `/api/courses/{courseId}/engagement/evaluate` | Evaluate the configured engagement rules |
| `GET` | `/health/live` | Check whether the API process is responsive |
| `GET` | `/health/ready` | Check whether required dependencies are available |
| `GET` | `/api/operations/engagement-evaluation` | Administrator-only scheduled evaluator status |
| `GET` | `/api/courses/{courseId}/alerts` | Review a course's engagement alerts |
| `GET` | `/api/courses/{courseId}/alerts/summary` | Aggregate alert counts by rule and status only |
| `POST` | `/api/alerts/{alertId}/support-cases` | Open a support case for an active alert |
| `GET` | `/api/courses/{courseId}/support-cases` | List a course's support cases |
| `GET` | `/api/support-cases/{id}` | View a support case and its follow-up actions |
| `POST` | `/api/support-cases/{id}/actions` | Record a follow-up note |
| `PATCH` | `/api/support-cases/{id}/status` | Update a case status |

Student numbers and course codes must be unique (case-insensitive). Invalid request bodies return `400`; duplicate identifiers, attendance sessions, or enrolments return `409`; unknown IDs return `404`.

The engagement evaluation response reports created, reopened, resolved, and still-open alert counts. An alert is unique per student, course, and rule; if a resolved rule triggers again, the existing alert is reopened.

The course alert summary returns only rule/status counts; it does not include student identifiers, alert details, or support-case data.

Example student request:

```json
{
  "studentNumber": "SYN-001",
  "firstName": "Alex",
  "lastName": "Example"
}
```

Example attendance request:

```json
{
  "studentId": "00000000-0000-0000-0000-000000000001",
  "sessionDate": "2026-11-30",
  "status": "Present"
}
```

Example simulated activity import:

```json
{
  "events": [
    {
      "studentId": "00000000-0000-0000-0000-000000000001",
      "externalEventId": "synthetic-event-001",
      "activityType": "page_view",
      "resourceTitle": "Week 1 notes",
      "occurredAtUtc": "2026-11-28T10:00:00Z"
    }
  ]
}
```
