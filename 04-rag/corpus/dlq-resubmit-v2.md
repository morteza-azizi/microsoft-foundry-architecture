---
id: dlq-resubmit-v2
title: Resubmitting messages from a dead-letter queue
status: current
version: 2
owner: integration-platform-team
updated: 2025-11-20
url: https://runbooks.example.internal/dlq-resubmit-v2
---

# Resubmitting messages from a dead-letter queue

## When to use this

Use this runbook when messages are in a dead-letter queue (DLQ), the cause was **transient**, and the cause has been fixed. This version replaces version 1 after the November 2025 incident, in which a bulk resubmit of the `orders` DLQ created duplicate orders.

## Before you resubmit

1. Confirm the root cause is fixed. Resubmitting before that only moves the messages back into the DLQ.
2. Check that the consumer is **idempotent** for this message type: processing the same message twice must not create a second order, invoice or payment. If you are not sure, ask the owning team before you continue.
3. Never bulk-resubmit an entire dead-letter queue. Resubmit selectively, by `CorrelationId` or by time window, so you know exactly what was sent again.

## Procedure

1. Peek the DLQ (do not receive) and export the messages you intend to resubmit, with their `MessageId` and `CorrelationId`.
2. Resubmit in small batches of at most 20 messages using the platform's resubmit tool, not the portal's "Re-send selected messages".
3. After each batch, check the consumer logs for errors before sending the next batch.
4. Record the resubmitted `MessageId` values in the incident ticket.

## When not to resubmit

Do not resubmit messages that failed validation or that were dead-lettered for a permanent reason. They will fail again.
