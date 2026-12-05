# Child self-study and assessment

An active family Owner or Admin makes a published lesson revision available to a specific child with PUT on `/api/families/{familyId}/lessons/{lessonId}/revisions/{revisionId}/self-study/{childId}`. DELETE withdraws that grant. Publication alone grants no learner access. A new revision requires an explicit grant for discovery. Archiving ends self-study discovery and submission.

The child device signs each request using its existing session challenge and the HTTP method and route. The server resolves the child and family from this device session. The catalog and study responses expose learning content, prompts and options. The following routes cover self-study.

| Method | Route | Result |
| --- | --- | --- |
| GET | /api/child/families/{familyId}/lessons | Authorized current revisions, paginated |
| GET | /api/child/families/{familyId}/lessons/{lessonId}/study | Published content for the learner |
| POST | /api/child/families/{familyId}/lessons/{lessonId}/attempts | Attempt pinned to the published revision |
| POST | /api/child/attempts/{attemptId}/submit | Submit answers with a request ID. Repeating a successful request returns the same attempt |
| GET | /api/child/attempts/{attemptId} | Submission state and latest finalized result |

An essay submission and its ABP background job share a transaction. A provider exception leaves the stored answer pending. A successful retry records the evaluation and computes the result when every answer has a score. The job payload contains identifiers. Provider integration tests use synthetic answers and a mock grader.

An active Owner or Admin reviews an attempt under `/api/families/{familyId}/assessment/attempts/{attemptId}`. Posting answer scores, a reason and the expected result version to its `corrections` route records the actor and a new result. Earlier result versions and original AI percentages remain available. Stale corrections receive HTTP 409.

The self-study flow grants no reward. Mission eligibility and reward delivery belong to their respective feature branches.
