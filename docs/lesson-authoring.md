# Family lesson authoring

This slice covers content-only lessons. The Parent bearer API is rooted at `/api/families/{familyId}/lessons`. An active Owner or Admin can author lessons in that family. An active Member must have the relevant author or publish permission and can manage only lessons they created. Archival requires an Owner or Admin.

Create with POST and a request ID and title. Read the management view at `GET /{lessonId}`, save with `PUT /{lessonId}/draft`, and publish explicitly with `POST /{lessonId}/publish`. Both saves and publication check the current concurrency stamp. Retrying a completed publish with the same request ID returns the original revision. Active family members can read published content at `GET /{lessonId}/revisions/{revisionId}`. Archiving at `POST /{lessonId}/archive` stops draft changes and new publication and retains published revisions.

The migration adds lesson, draft and revision storage. The publication and current-revision update share one transaction. SQL enforces unique revision numbering and scoped request IDs. The application never exposes an operation that updates a published revision.

Run the `LessonPublicationTests` domain test and the `LessonAuthoringApiTests` disposable SQL Server HTTP test. These cover immutable publication, stale drafts, scoped reads and idempotent publication.

## Library delivery notes

The additive AddLibraryClassificationAndStudyRecords migration preserves existing lessons with nullable class and subject. A subject must belong to the selected class in the same family. This increment supports assigning existing classifications. Taxonomy administration has no public endpoint here.

The isolated upgrade from AddMissionAssignmentContent preserved a legacy lesson and created zero completion records. The authoring and assessment HTTP tests passed against disposable SQL Server. Two authenticated completion requests for the same child and publication returned the original receipt and timestamp, persisted one record, left the wallet balance unchanged and created zero reward requests. Coverage also includes access withdrawal by archive, cross-family denial, invalid classification and rejection of quiz completion through the reading endpoint.
