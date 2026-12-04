# Child Core

ChildProfile is a host-scoped audited aggregate root. Each profile owns one immutable family reference and one unique ABP Identity reference. Archiving retains the row. The Parent who created it is recorded separately. Creation provisions a passwordless Identity and a profile in the same transactional unit of work. The internally generated email-shaped identifier uses the reserved .invalid domain to satisfy the Identity schema. Parents do not supply or receive account credentials.

## Parent API

All routes are under `/api/families/{familyId}/children` and require ParentBearer. The application resolves the caller's eligible Parent profile and checks active family membership on every operation.

| Method | Relative path | Behavior |
| --- | --- | --- |
| POST | collection | Owner/Admin creates a child with request ID, display name and required DOB. An already completed request returns the existing child. |
| GET | collection | Owner/Admin sees paged IDs, names and statuses. |
| GET | `{childId}` | Owner/Admin reads the family-scoped profile and current concurrency stamp. |
| PUT | `{childId}/date-of-birth` | Owner/Admin corrects DOB with the current stamp. Future and missing dates are rejected. |
| POST | `{childId}/suspend`, `{childId}/reactivate` | Owner/Admin suspends an active child or reactivates a suspended child. |
| POST | `{childId}/archive` | Owner archives an active or suspended child. Archive is terminal in V1. |

The migration introduces the profile table, restricted foreign keys, unique Identity and creation-request indexes, and a non-null SQL date. Child sign-in and device credentials are a separate dependent change. Store DOB only. Age bands can be derived when an authorized consumer needs them and the band boundaries are available.

## Verification

Run `dotnet test test/STNG.Domain.Tests --filter FullyQualifiedName~ChildProfileTests` and `dotnet test test/STNG.HttpApi.Host.Tests --filter FullyQualifiedName~ChildProfileApiTests`. The latter uses the existing WebApplicationFactory, Parent token flow, and a uniquely named disposable SQL Server LocalDB. The host fixture applies migrations to that database and removes it after the tests.

The Development workflow runs CI for pull requests to develop. A push to develop can also deploy after CI succeeds.
