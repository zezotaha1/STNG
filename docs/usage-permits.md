# Usage permits and reservations

A paired child device posts requestId and minutes to /api/child/usage/permits with a fresh device proof. The server resolves the child and device from the authenticated session. Replaying the same live request on the original device returns the original permit and end time.

Issuance locks the child wallet inside the SQL transaction. A unique filtered index permits one active row per child. Available time, the configured per-permit maximum, family midnight, the end of the authorized usage window, and the expiry of allocated lots bound the whole-minute grant. The allocation and permit are persisted together. Parent adjustments exclude outstanding reservations.

An expired permit can be replaced using other available minutes. Its original lots stay reserved until settlement. The internal SettleVerifiedAsync operation accepts an already verified report, validates its family, child, device, permit and amount, records the actual debit in original allocation order, and releases the rest. Original lot expiry continues to control whether any released time can be spent. Replaying the accepted report is idempotent. A conflicting report is rejected.

Production report verification and missing-report reconciliation are pending. This increment exposes no endpoint that accepts an unverified usage measurement. The reconciliation grace duration and R-15 remain deferred.
