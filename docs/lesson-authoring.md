# Family lesson authoring

This slice covers content-only lessons. The Parent bearer API is rooted at `/api/families/{familyId}/lessons`. An active Owner or Admin can author lessons in that family. An active Member must have the relevant author or publish permission and can manage only lessons they created. Archival requires an Owner or Admin.

Create with POST and a request ID and title. Read the management view at `GET /{lessonId}`, save with `PUT /{lessonId}/draft`, and publish explicitly with `POST /{lessonId}/publish`. Both saves and publication check the current concurrency stamp. Retrying a completed publish with the same request ID returns the original revision. Active family members can read published content at `GET /{lessonId}/revisions/{revisionId}`. Archiving at `POST /{lessonId}/archive` stops draft changes and new publication and retains published revisions.

The migration adds lesson, draft and revision storage. The publication and current-revision update share one transaction. SQL enforces unique revision numbering and scoped request IDs. The application never exposes an operation that updates a published revision.

Run the `LessonPublicationTests` domain test and the `LessonAuthoringApiTests` disposable SQL Server HTTP test. These cover immutable publication, stale drafts, scoped reads and idempotent publication.

## Library delivery notes

The additive AddLibraryClassificationAndStudyRecords migration preserves existing lessons with nullable class and subject. A subject must belong to the selected class in the same family. This increment supports assigning existing classifications. Taxonomy administration has no public endpoint here.

The isolated upgrade from AddMissionAssignmentContent preserved a legacy lesson and created zero completion records. The authoring and assessment HTTP tests passed against disposable SQL Server. Two authenticated completion requests for the same child and publication returned the original receipt and timestamp, persisted one record, left the wallet balance unchanged and created zero reward requests. Coverage also includes access withdrawal by archive, cross-family denial, invalid classification and rejection of quiz completion through the reading endpoint.

## Local AI integration release notes

The integration worktree starts at Library commit 5b3d7bf. It includes PDF drafting and question suggestions from 8be1a0e and Tutor from c91fc33. Question suggestions from c7741ed are already in the PDF history. IntegrateReviewedLessonAI adds the combined schema after AddLibraryClassificationAndStudyRecords. This migration path was verified for the Library baseline. Databases carrying experimental AI branch migrations need their own migration-history review.

Four isolated SQL Server HTTP tests passed on the combined code (PdfDraftTests, QuestionSuggestionTests, AssessmentReviewTests and LessonAuthoringApiTests). Three focused domain tests passed for PDF proposals, question generation and lesson publication. EF reported no pending model changes. An isolated upgrade retained a legacy lesson and installed the PDF, question and Tutor tables alongside content-only study records.

Provider behavior was exercised with test doubles. Production provider and privacy decisions, Tutor retention cleanup and operational limits remain release dependencies for live AI. Physical Flutter offline behavior, report trust, the final reconciliation grace duration and R-15 remain deferred.

The PDF extraction checkpoint exercises numbered English and Arabic text pages through the hosted import worker with a test provider. A rejected extraction is recorded in the existing import extra properties and needs no schema migration. See the [PDF import contract](pdf-lesson-drafting.md) for coverage and unsupported files.
