---
id: api-connection-expired-credential
title: API connection failing - expired certificate or secret
status: current
version: 1
owner: integration-platform-team
updated: 2026-05-27
url: https://runbooks.example.internal/api-connection-expired-credential
---

# API connection failing: expired certificate or secret

## Symptom

Calls to a partner API fail with HTTP 401 or 403, or with a TLS handshake error, after a period in which they worked.

## What to check first

1. Check the expiry date of the client certificate or client secret in Key Vault.
2. Check the Key Vault access logs: is the integration still allowed to read the secret?
3. Ask the partner whether they rotated their certificate or changed their allowed IP range.

## Resolution

1. Create a new certificate or secret and store it in Key Vault as a new version.
2. Restart the Logic App or Function, or wait for the Key Vault reference to refresh.
3. Send the new public certificate to the partner if they pin it.

## Prevention

Every certificate and secret used by an integration has an expiry alert 30 days before it expires. If you find one without an alert, add it.
