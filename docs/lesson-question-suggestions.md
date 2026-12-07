# Lesson question suggestions

All routes below use ParentBearer under `/api/families/{familyId}/lessons/{lessonId}/question-generations`. Active family Owners and Admins can review family lessons. A Member also needs the GenerateQuestions permission and must own the lesson.

| Method and suffix | Behavior |
| --- | --- |
| POST | Submit request ID, current draft concurrency stamp, question type and count. HTTP 202 returns the operation ID. Reusing a request ID for the same lesson and parent returns the same operation. |
| GET /{id} | Read the operation. Suggestions are null until the worker saves the generated candidates. |
| POST /{id}/accept | Select candidate IDs explicitly. The first quiz requires a passing threshold. The server retains an existing quiz threshold when appending questions. |

The operation and background job are saved together. The worker receives the stored draft content and question parameters. Only the adult acceptance request updates the draft. An intervening edit makes the generation stale and returns HTTP 409. Publication is a separate operation.

The HTTP integration test uses a synthetic provider and a disposable SQL Server database. It exercises the hosted worker, member and family authorization, selection of one candidate, request replay, stale review and preservation of the published revision.
