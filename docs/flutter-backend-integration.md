# Flutter integration order

Use the existing Parent login and family selector. Routes below use the local backend contracts. Child requests require the paired session bearer token and a fresh STNG-Device-Proof. Keep the device key and device code in private storage. See [device pairing](child-device-pairing.md) for the signing contract.

| Step | Requests | What Flutter should display or retain |
| --- | --- | --- |
| Pair | POST /connect/child/device, authorized adult POST /connect/child/verify, device POST /connect/token | Show the verification code. The original device proves possession and receives the child token. Resolve the child from that session. |
| Publish and share | Under /api/families/{familyId}/lessons, POST the lesson, PUT its /draft and /draft/quiz, then POST /publish | Carry the returned concurrencyStamp between edits. Store the published revision ID. For self-study, grant that revision to the child before listing it. |
| Assign | POST /api/families/{familyId}/children/{childId}/missions | For a quiz, send condition 1, lessonRevisionId, passingPercentage, fixedRewardMinutes, requiresParentRewardApproval and requestId. Retain the returned assignment id. |
| Take quiz | POST /api/child/missions/{assignmentId}/attempts, POST /api/child/attempts/{attemptId}/submit, GET /api/child/attempts/{attemptId} | Submit answers with a stable requestId. Show grading in progress until a result exists. A provider outage leaves essays pending for retry. An authorized adult correction creates a new result version. |
| Complete and grant time | POST /api/child/missions/{assignmentId}/complete with requestId, expectedVersion and attemptId. If approval is required, the adult posts expectedVersion to the assignment’s /reward/approve under the family route. | Completion checks the pinned assessment and mission threshold. A 409 calls for refreshing state. Reward delivery is asynchronous. Retain the same requestId when retrying an interrupted action. |
| Read balance and reserve | GET /api/child/wallet, POST /api/child/usage/permits with requestId and minutes | Show availableMinutes. Use the returned permit id and endsAt. The server may shorten a permit. Two devices share the balance and only one may hold an active permit. A conflicting request receives 409. |
| Report | POST /api/child/usage/permits/{permitId}/reports with reportId and usedMinutes | 202 acknowledges receipt. Retry with the original ID and amount. A conflicting replay receives 409. An authorized adult can read submittedMinutes and confirmedMinutes on the family settlement route. |

See [study and assessment](child-self-study.md), [rewards](mission-rewards.md) and [usage and reconciliation](usage-permits.md) for detailed contracts. The release test uses SQL Server LocalDB, a synthetic essay grader and an in-process HTTP host. Device connectivity, measurement trust, the production grace duration and R-15 enforcement require separate verification or decisions. A child report receipt is insufficient to present usage as confirmed.

## Verified release gate

The HTTP test publishes an essay quiz, pairs two synthetic devices, submits the assigned attempt, waits for the mock grader to recover, and applies an authorized correction. Repeating completion and approval increases the child wallet from 22 to 34 minutes exactly once. Cross-family reads return 404 and unauthorized member corrections return 403. Two simultaneous signed permit requests produce one success and one 409. Only the winning device owns that permit. The same test checks late corrections against original lot expiry using a controlled clock.

Run the gate locally with `dotnet test test/STNG.HttpApi.Host.Tests --filter FullyQualifiedName~AssessmentReviewTests`. The fixture creates a uniquely named SQL Server LocalDB database. This exercises the backend HTTP pipeline with simulated clients. Flutter screens, hardware key storage, offline delivery and device enforcement require device testing.
