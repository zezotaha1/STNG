# Usage permits and reservations

A paired child device posts requestId and minutes to /api/child/usage/permits with a fresh device proof. The server resolves the child and device from the authenticated session. Replaying the same live request on the original device returns the original permit and end time.

Issuance locks the child wallet inside the SQL transaction. A unique filtered index permits one active row per child. Available time, the configured per-permit maximum, family midnight, the end of the authorized usage window, and the expiry of allocated lots bound the whole-minute grant. The allocation and permit are persisted together. Parent adjustments exclude outstanding reservations.

An expired permit can be replaced using other available minutes. Its original lots stay reserved until settlement. The internal SettleVerifiedAsync operation accepts an already verified report, validates its family, child, device, permit and amount, records the actual debit in original allocation order, and releases the rest. Original lot expiry continues to control whether any released time can be spent. Replaying the accepted report is idempotent. A conflicting report is rejected.

## Report intake and reconciliation

POST /api/child/usage/permits/{permitId}/reports accepts reportId and usedMinutes with a fresh paired-device proof. A 202 response acknowledges receipt. The server records the report against the authenticated device and its permit. Matching retries succeed. A conflicting report does not replace the first. Receipt alone never confirms usage or releases time.

An authorized family Owner or Admin can read submitted, provisional and confirmed measurements at GET /api/families/{familyId}/children/{childId}/usage/permits/{permitId}/settlement. A confirmed value of zero is distinct from a measurement awaiting verification.

The optional Usage:ReconciliationExperiment settings are Grace and ChargeFullReservationProvisionally. Both must be explicitly enabled for the experiment. Each permit snapshots its deadline and schedules a durable SQL-backed job. Without those settings the existing reservation stays outstanding. The experiment provisionally debits the original reservation in its original lots. A later verified report records the unused difference against the same lots and expiry. An expired lot receives a historical correction but contributes no spendable balance.

The isolated SQL Server fixture simulates delayed delivery by advancing the server clock without delivering a device report. Its one-, two- and three-minute grace values and full-reservation provisional calculation are experimental. Real Flutter testing still needs loss of connectivity, app restart, queued offline measurements and reconnect, device-clock changes, duplicate delivery, and revocation while offline.

Production requires an approved source of trustworthy device measurements, including how evidence binds the measured interval and amount to the permit, how the server validates it, and how to resolve conflicting evidence. Only the internal verified-settlement operation may confirm a measurement. The final grace duration, provisional amount policy and R-15 remain deferred.

## Approved offline delivery contract

Persist one immutable report locally per permit before the first send. Store the originating pairing, permit ID, report ID and exact submitted minutes across process death and restart. Serialize sends per pairing because each signed request rotates the device challenge. Obtain a fresh proof on every attempt. Drain pending reports on connectivity recovery, on startup while online, or at the next suitable online request.

| Observed outcome | Local transition |
| --- | --- |
| HTTP 202 on the original permit route with a JSON reportId matching the queued ID | Atomically record receipt and retire this item. If the app crashes before recording receipt, repeat the identical request. |
| Disconnected, timeout, lost response, 429 or temporary server failure | Keep pending and retry with backoff. Honor Retry-After when supplied. |
| Missing or mismatched receipt body | Keep the original record unacknowledged. Surface persistent protocol failures for investigation. |
| 409 conflict or a permanently invalid payload | Preserve the failed item for review, flag it as blocked and stop automatic sends. Changing IDs or minutes would submit a different report. |
| 401 | Attempt normal credential recovery for the original pairing. If the server rejects that pairing permanently, mark the item blocked and preserve it. A transient refresh failure leaves it pending. A new pairing cannot submit the old device’s report. |

A blocked record stays unacknowledged. A matching receipt proves durable intake only. Permit expiry follows the original server endsAt through disconnection. Outstanding reservations protect their original lots. Provisional settlement remains explicitly uncertain. Verified settlement records actual consumption. Late verified corrections release only the unused difference still within the original expiry.
