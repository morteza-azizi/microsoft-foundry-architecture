---
id: message-validation-failure
title: Message rejected - schema or contract validation failure
status: current
version: 2
owner: integration-platform-team
updated: 2026-03-30
url: https://runbooks.example.internal/message-validation-failure
---

# Message rejected: schema or contract validation failure

## Symptom

A message is dead-lettered or rejected with a validation error: a required field is missing, a value has the wrong format, or the message violates the agreed contract with the source system.

## Why retrying does not help

The message is not temporarily unavailable. It is wrong. Retrying it produces the same error every time and hides real problems in the noise.

## What to do

1. Do **not** correct the data yourself. The integration platform does not own the source data.
2. Do **not** silently drop the message. Downstream systems depend on it.
3. Route the message to the business exception workflow. It notifies the owning team of the source system with the validation errors.
4. When the source system sends a corrected message, it is processed as a new message.

## Ownership

The team that owns the source system owns the fix. The integration platform team owns making the failure visible and routing it to them.
