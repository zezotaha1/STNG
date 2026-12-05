# Child device pairing

The child installation generates a P-256 signing key. The private key stays on the device. Use TLS and keep the grant responses, proofs and codes out of logs and analytics.

1. Send a form POST to `/connect/child/device` with `client_id=STNG_Child_Mobile`, scope `stng.child offline_access`, and `device_public_key` (base64-encoded DER SubjectPublicKeyInfo). Keep the device code and server challenge on the initiating device. The QR carries the temporary verification code and pairing ID.
2. After the Parent scans the code, selects the child and explicitly confirms, submit a form POST to `/connect/child/verify` using the Parent bearer credential. Supply `user_code`, `pairingId`, `familyId`, `childId` and `approved=true`. The server checks the current family and child. A pending approval reserves a device slot until exchange or expiry.
3. At `/connect/token`, send the device authorization grant, client ID, private device code and `device_proof`. The proof signs the decoded server challenge using ECDSA P-256/SHA-256 and a 64-byte IEEE P1363 signature, encoded in base64. Expiration requires starting a new grant.
4. The pairing ID also identifies the resulting session. Fetch its current challenge at `GET /api/child-device-enrollment/sessions/{id}/challenge`. The challenge alone grants no access. For `GET /api/child/me`, send the child bearer token and a matching `STNG-Device-Proof` header. For the refresh grant, send the proof as the `device_proof` form parameter. Store the newly issued refresh token after each successful exchange.
5. To unlink, the Owner or Admin sends `POST /api/families/{familyId}/children/{childId}/devices/{deviceId}/revoke`. The server checks family membership and child ownership and revokes the selected device, its sessions and their OAuth authorizations and tokens.

## Per-operation device proof

Sign the UTF-8 encoding of five fields separated by a single LF, with no trailing newline. In order, these are `STNG-child-v1`, the lowercase hyphenated session GUID, the current base64 challenge string, the operation (`GET /api/child/me` or `refresh`), and the standard base64 SHA-256 digest of the exact presented access or refresh token string. Use the same signature format as the initial exchange. Each successful use rotates the challenge. Concurrent operations must retry using the next challenge.

## Review

Child tokens use a dedicated audience. The protected context derives the child from its active device and session. The pairing lifetime starts at five minutes, access tokens at ten minutes, inactivity at seven days and absolute session duration at thirty days. These settings bind under `ChildDevices`. Device sign-in has no effect on usage permits or wallet balances.
