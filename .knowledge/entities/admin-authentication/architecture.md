---
type: entity-layer
layer: architecture
title: "Admin Authentication"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/Auth
  - src/MakeBoldSpark.Api/Infrastructure/Auth
last_verified: 2026-11-15
---

# Admin Authentication

## Behavior

- `POST /api/public/auth/login` is anonymous. It verifies an `Author`'s email and password and, only for accounts with `IsAdmin`, issues an HS256-signed JWT valid for 8 hours. The token carries `sub`, the `Admin` role and the display name. The signing key comes from `Jwt:SigningKey`; login fails if it is missing.
- Every rejection (unknown email, wrong password, non-admin account, a password longer than 256 characters, throttling) returns the identical generic 401 body. Throttling never returns 429.
- One password hash verification runs on every normal rejection path, using a placeholder author for unknown or non-admin emails, so response timing does not reveal account eligibility.
- Throttling is dual-layer: an IP-keyed `login-per-ip` rate-limit policy on the endpoint, plus an in-handler per-email fixed window of 5 attempts per minute.
- Logs record only the author id; request bodies and passwords are never logged.

## Authorization policies

`AdminOnly` requires the `Admin` role, and `Publisher` accepts `Admin` or `Publisher`. The Bold install-token scheme is separate and is not accepted by those policies (see the Bold API Gateway entity).
