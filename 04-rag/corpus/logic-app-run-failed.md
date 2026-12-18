---
id: logic-app-run-failed
title: Logic App run failed
status: current
version: 2
owner: integration-platform-team
updated: 2026-04-11
url: https://runbooks.example.internal/logic-app-run-failed
---

# Logic App run failed

## Symptom

An alert reports a failed run for a Logic App (Standard) workflow, or the run history shows a run with status **Failed**.

## What to check first

1. Open the run in the run history and find the first action with status **Failed**. Later failed actions are usually a consequence of the first one.
2. Open that action's inputs and outputs. Note the HTTP status code and the error message.
3. Check whether the trigger fired more than once for the same input, by comparing the trigger's correlation id across runs.

## Common causes

- **401 or 403 from a connector:** the API connection's credentials expired or were revoked. See "API connection failing: expired certificate or secret".
- **429 from a downstream API:** throttling. The built-in retry policy usually recovers. If it does not, lower the concurrency of the trigger.
- **Timeout on an on-premises action:** see "Logic App cannot reach on-premises file share".

## Resubmitting a run

A failed run can be resubmitted from the run history. Resubmit only after the cause is fixed, and only if the workflow is safe to run twice for the same input.
