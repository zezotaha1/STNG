# PDF lesson drafting

An active family owner or admin can submit a ready PDF. A family member also needs the ImportPdf permission. The adult must pass File Management's read policy. An adult can designate an unreferenced upload they own as a family source. Existing family references must include the requested family. The first import pins the file to that family and prevents replacement or deletion through File Management.

| Method and route under /api/families/{familyId}/library/pdf-imports | Behavior |
| --- | --- |
| POST | Accept a file ID, request ID, and optional requested lesson count. Return HTTP 202 with the import ID. Repeating the request returns the same operation. |
| GET /{id} | Read the proposed sections and current review version. |
| PUT /{id}/sections | Replace the proposed split with a reviewed list of titles, contents and page ranges using the current version. |
| POST /{id}/accept | Explicitly select zero-based section indexes from the current version. Return the new draft lesson IDs. |

The request and ABP job share one SQL transaction. Before sending bytes to the drafting provider, the worker reloads the initiating adult, checks current family and file access, and verifies the content hash and PDF header. Adult review rechecks authorization. Acceptance and draft creation share a transaction. Concurrent or stale edits cannot replace a completed review. Publishing follows the existing separate lesson publication workflow.

The HTTP test uses a synthetic one-page PDF, a mock drafting provider, the actual hosted background worker and a disposable SQL Server LocalDB database. A production PDF extraction/provider adapter and operational limits require separate integration verification.
