# Login HTTP 401 Diagnostic Report

## 1. Root Cause
In the Connector Login screen, the **Connector ID (Registered Email)** was entered with a typo:
`balaji@frinedssoftwaresolutions.in` (`frineds` instead of `friends`).

The registered user in `fss_connector_platform.users` is `balaji@friendssoftwaresolutions.in`. Because the misspelled email does not match any user record, `POST /v1/onboarding/login` returns `HTTP 401` (`INVALID_CREDENTIALS`), which the Desktop app displays as `Login rejected (HTTP 401).`.

## 2. Relevant API Endpoint
- `POST https://fssconnector.friendssoftwaresolutions.in/v1/onboarding/login`

## 3. Corrective Action
- Enter the exact registered email address: `balaji@friendssoftwaresolutions.in`.
- No backend, database, or installer changes are required.
