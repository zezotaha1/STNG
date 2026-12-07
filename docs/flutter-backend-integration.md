# Flutter integration order

Use the existing Parent login and family selector. Routes below use the local backend contracts. Child requests require the paired session bearer token and a fresh STNG-Device-Proof. Keep the device key and device code in private storage. See [device pairing](child-device-pairing.md) for the signing contract.

| Step | Requests | What Flutter should display or retain |
| --- | --- | --- |
| Pair | POST /connect/child/device, authorized adult POST /connect/child/verify, device POST /connect/token | Show the verification code. The original device proves possession and receives the child token. Resolve the child from that session. |
| Publish and share | Under /api/families/{familyId}/lessons, POST the lesson, PUT its /draft and /draft/quiz, then POST /publish | Carry the returned concurrencyStamp between edits. Store the published revision ID. For self-study, grant that revision to the child before listing it. |
| Classify a lesson | Set optional classId and subjectId when creating a lesson, or PUT /api/families/{familyId}/lessons/{lessonId}/classification with both IDs and the current concurrencyStamp | A subject requires its own class. Both null clears classification. The child catalog includes the IDs. |
| Finish independent reading | POST /api/child/families/{familyId}/lessons/{lessonId}/completions with revisionId from the study response | An explicit completion of an accessible content-only publication returns id, revisionId and completedAt. Retry with the same revision. A stale publication or quiz returns 409 if the current revision is accessible. Missing access or archive returns 404. The receipt records study progress only. |
| Assign | POST /api/families/{familyId}/children/{childId}/missions | For a quiz, send condition 1, lessonRevisionId, passingPercentage, fixedRewardMinutes, requiresParentRewardApproval and requestId. Retain the returned assignment id. |
| Assign a simple mission | Use the same parent assignment route with condition 0, requestId, title and instructions. Read GET /api/child/missions on the paired device. | Send both text fields (trimmed limits 200 and 2000). Reuse the same requestId and content on retry. Changed content returns 409. Older assignments can have null text. |
| Take quiz | POST /api/child/missions/{assignmentId}/attempts, POST /api/child/attempts/{attemptId}/submit, GET /api/child/attempts/{attemptId} | Submit answers with a stable requestId. Show grading in progress until a result exists. A provider outage leaves essays pending for retry. An authorized adult correction creates a new result version. |
| Complete and grant time | POST /api/child/missions/{assignmentId}/complete with requestId, expectedVersion and attemptId. If approval is required, the adult posts expectedVersion to the assignment√¢‚Ç¨‚Ñ¢s /reward/approve under the family route. | Completion checks the pinned assessment and mission threshold. A 409 calls for refreshing state. Reward delivery is asynchronous. Retain the same requestId when retrying an interrupted action. |
| Pull usage settings | GET /api/child/usage/settings with paired-device proof on connection and before use | Read the current family day (startUtc, endUtc, dailyBaseMinutes) and child window (startUtc, endUtc, maximumPermitMinutes). Either object can be null. A pull gives the policy at server read time. Request a permit for authorization and use its actual expiry. |
| Read balance and reserve | GET /api/child/wallet, POST /api/child/usage/permits with requestId and minutes | Show availableMinutes. Use the returned permit id and endsAt. The server may shorten a permit. Two devices share the balance and only one may hold an active permit. A conflicting request receives 409. |
| Report | POST /api/child/usage/permits/{permitId}/reports with reportId and usedMinutes | 202 acknowledges receipt. Retry with the original ID and amount. A conflicting replay receives 409. An authorized adult can read submittedMinutes and confirmedMinutes on the family settlement route. |

See [study and assessment](child-self-study.md), [rewards](mission-rewards.md) and [usage and reconciliation](usage-permits.md) for detailed contracts. The release test uses SQL Server LocalDB, a synthetic essay grader and an in-process HTTP host. Device connectivity, measurement trust, the production grace duration and R-15 enforcement require separate verification or decisions. A child report receipt is insufficient to present usage as confirmed.

## Verified release gate

The HTTP test publishes an essay quiz, pairs two synthetic devices, submits the assigned attempt, waits for the mock grader to recover, and applies an authorized correction. Repeating completion and approval increases the child wallet from 22 to 34 minutes exactly once. Cross-family reads return 404 and unauthorized member corrections return 403. Two simultaneous signed permit requests produce one success and one 409. Only the winning device owns that permit. The same test checks late corrections against original lot expiry using a controlled clock.

Run the gate locally with `dotnet test test/STNG.HttpApi.Host.Tests --filter FullyQualifiedName~AssessmentReviewTests`. The fixture creates a uniquely named SQL Server LocalDB database. This exercises the backend HTTP pipeline with simulated clients. Flutter screens, hardware key storage, offline delivery and device enforcement require device testing.

## Offline delivery and physical-device acceptance

Persist the original pairing, permit ID, reportId and exact usedMinutes before sending. Resume on startup, reconnect or the next suitable online request. Retire the queued report only after recording HTTP 202 with its matching reportId. Retry transient failures using the same report and fresh device proof. Preserve conflicts and permanently revoked-pairing failures as blocked, unacknowledged items and stop automatic retries. The [usage implementation notes](usage-permits.md#approved-offline-delivery-contract) cover credential recovery and ambiguous receipts. Display receipt, provisional settlement and confirmed usage separately. The permit ends at its issued deadline even offline.

Physical Flutter checks pending:

- Disconnect during a permit, finish usage, kill the app and restart offline. Check that the original report survives and the permit expires on time.
- Reconnect and drop the response after server receipt. Restart and resend. Check the identical ID and amount, one matching receipt, and retirement only after the receipt is stored locally.
- Withhold the report past permit expiry. Check that its reserved time cannot be spent again. Check late verified correction against the original lot expiry.
- Move the device clock forward and backward offline. Check that restart or resend cannot extend the permit or change the saved report.
- Revoke the pairing while the device is offline, then reconnect. Check that credential recovery terminates, the original item remains blocked, and a later pairing cannot deliver it.

## Parent device management

For an active family Owner or Admin, GET /api/families/{familyId}/children/{childId}/devices returns the currently paired devices in slot order. Each row contains deviceId, displayName, platform, lastConnection and hasActiveUsageSession. Reserved and revoked devices stay outside this current-device list. Revocation retains the server history.

PUT /api/families/{familyId}/children/{childId}/devices/{deviceId}/name accepts a JSON displayName and returns 204. Refresh the list after success. Blank names, control characters and names over 128 characters are invalid. The server trims surrounding spaces. An ordinary member receives 403. A child outside the authorized family context yields 404.

The initiating client may supply device_platform during its device-code exchange at /connect/token. Platform is a self-reported display label. An absent name or platform is unknown. Last connection is the server timestamp of the most recent accepted signed child API authentication. It remains unknown until such activity is recorded. The usage flag follows an active, unexpired server permit for that device and child. It does not indicate network presence. Rename leaves pairing, permit deadlines and history intact.

## Ending usage

An Owner or Admin reads GET /api/families/{familyId}/children/{childId}/usage/permits/current. A 204 means there is no live permit. To request a stop, POST to the same collection at /{permitId}/request-termination using the ID just displayed. The 200 response carries permitId, endsAt, state, terminationRequestedAt and endedByDeviceAt. Show terminationRequested as awaiting the device. Repeating a request targets the original permit and preserves its first request time.

The paired device pulls GET /api/child/usage/permits/{permitId} on reconnect. If the child chooses to finish or a parent has requested a stop, stop local usage of that permit and persist its retirement across restart before sending POST /api/child/usage/permits/{permitId}/end with fresh device proof. Both actions are bound to the owning device. Retry the same permit after a lost response. A 200 with endedByDevice records surrender of the server permit. An expired permit returns expired, and a previously closed permit can return closed. A 404 indicates the permit is outside the caller's scope.

Offline, local usage still expires at endsAt. Until surrender, expiry or verified closure, a pending stop leaves the permit active and blocks competing devices. Surrender ends the server permit and keeps its outstanding reservation. Send the original usage report through the existing durable delivery flow. Only settlement determines the actual debit. Parents can read the original permit's usage state alongside its accounting fields on the settlement route. Server acknowledgements do not attest to OS enforcement or the accuracy of offline measurements.


## AI authoring and child Tutor

| Action | Flutter contract |
| --- | --- |
| PDF to drafts | With the parent bearer token and STNG.Files.Upload, POST multipart/form-data to /api/files (file part named file, PDF filename, application/pdf). A 200 returns the Ready asset. POST its id as fileId with a stable requestId to /api/families/{familyId}/library/pdf-imports. Retain the operation ID from 202 and GET the review. PUT reviewed sections with the current version. POST /accept with explicitly selected indexes. Returned lesson IDs open drafts for adult review and separate publication. [PDF contract](pdf-lesson-drafting.md) |
| Suggest quiz questions | POST to the family lessonís /question-generations, retain the operation ID and GET its candidates. POST /accept with selected IDs and the required passing threshold for a first quiz. On 409 reload the draft before requesting new suggestions. [Question contract](lesson-question-suggestions.md) |
| Coach a paired child | POST to the accessible lessonís /tutor/sessions, then POST requestId and message to /api/child/tutor/sessions/{sessionId}/messages with fresh device proof. Keep the request ID on retry. An open quiz receives general coaching. [Tutor contract](child-lesson-tutor.md) |

These routes use synthetic providers in local verification. Production provider selection, Tutor retention and real-device offline checks remain open.

PDF import polling ends when sections or extractionFailure arrive. For MissingTextLayer, prompt the adult to supply a PDF with selectable text. Other extraction failures are documented in the [PDF contract](pdf-lesson-drafting.md). Continue to require explicit review and separate publication.
