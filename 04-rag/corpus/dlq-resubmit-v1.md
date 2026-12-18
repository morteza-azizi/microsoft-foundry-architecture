---
id: dlq-resubmit-v1
title: Resubmitting messages from a dead-letter queue
status: superseded
version: 1
owner: integration-platform-team
updated: 2023-03-14
url: https://runbooks.example.internal/dlq-resubmit-v1
---

# Resubmitting messages from a dead-letter queue

## When to use this

Use this runbook when messages are stuck in a dead-letter queue (DLQ) and the cause has been fixed.

## Procedure

1. Open the queue in Service Bus Explorer in the Azure portal.
2. Switch to the dead-letter sub-queue.
3. Select all messages in the dead-letter queue.
4. Choose **Re-send selected messages**. All messages are sent back to the main queue in one operation.
5. Confirm that the DLQ count drops to zero.

## Notes

Resubmitting the whole queue at once is the fastest way to recover after an outage. It is safe to do this for any queue on the platform.
