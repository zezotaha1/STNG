# Mission reward processing

The parent mission creation endpoint accepts fixedRewardMinutes and requiresParentRewardApproval. An omitted approval flag is false. For assignments created before reward terms were introduced, the original cap is zero.

A completion transaction saves the assignment, its versioned eligibility request and a SQL-backed ABP job for positive rewards. Processing loads the current assignment. The assignment records the credited version and original cap. Reopening immediately excludes its remaining minutes from spendable time. A later completion can release only the original cap minus minutes already spent, with the original expiration. Approval belongs to the current completion version.

POST /api/families/{familyId}/children/{childId}/missions/{id}/reward/approve takes expectedVersion. The server checks active family membership and Owner/Admin role, and updates the approval only for that family, child and current completed version.

The expiry resolver consumes precomputed family earning windows from Rewards:Expiry:Windows. Each record contains FamilyId, Start, End and ExpiresAt as timestamps with offsets. Start is inclusive and End exclusive. Missing or ambiguous historical terms leave the job pending for retry. The current increment requires the caller configuring the service to provide the approved schedule. Family timezone transitions and generation of these windows belong to wallet policy integration.

The reward amount here is specific to one assignment. Aggregate wallet reads, spending order, reservations, settlement and the single-active-permit database gate are separate increments.
