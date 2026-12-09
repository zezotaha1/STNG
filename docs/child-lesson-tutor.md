# Child lesson Tutor

A paired device opens a session with POST /api/child/families/{familyId}/lessons/{lessonId}/tutor/sessions. The session pins the current published revision covered by the child’s self-study grant. Each POST to /api/child/tutor/sessions/{sessionId}/messages includes requestId and message and requires fresh device proof.

Outside a quiz the provider selects a passage from the learner-visible body of that revision. Its response is an index. The server returns the original passage. During an open quiz the server gives a general study hint and skips both passage retrieval and the provider call. This applies to repeat requests as well. Message records contain request identifiers, sequence and an optional passage index. Request text is excluded from ABP auditing.

SessionLifetime and MaximumMessagesPerSession under Tutor must be configured to enable the feature. The test supplies synthetic values and a recording provider. Production provider integration, retention cleanup and broader usage limits require separate verification.
