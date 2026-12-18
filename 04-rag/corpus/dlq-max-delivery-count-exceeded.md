---
id: dlq-max-delivery-count-exceeded
title: Dead-lettered message - MaxDeliveryCountExceeded
status: current
version: 3
owner: integration-platform-team
updated: 2026-06-02
url: https://runbooks.example.internal/dlq-max-delivery-count-exceeded
---

# Dead-lettered message: MaxDeliveryCountExceeded

## Symptom

A message appears in the dead-letter queue (DLQ) of a Service Bus queue or subscription with the dead-letter reason `MaxDeliveryCountExceeded`. The consumer received the message several times and never completed it.

## What to check first

1. Open the dead-lettered message and read the `DeadLetterErrorDescription` and the application properties. Note the `MessageId` and the `CorrelationId`.
2. Search the consumer's logs in Application Insights for that `CorrelationId`. Look for the exception that was thrown on each delivery attempt.
3. Decide whether the failure is **transient** (timeouts, throttling, a downstream system that was briefly unavailable) or **permanent** (invalid payload, missing reference data, a bug in the consumer).

Start with the logs, not with the message body. The body tells you what was sent. The logs tell you why it could not be processed.

## Background

Every time a consumer abandons a message, or its lock expires, the delivery count goes up by one. When the delivery count reaches the queue's maximum delivery count, Service Bus moves the message to the DLQ. A queue's `MaxDeliveryCount` defaults to 10.

## Resolution

- **Transient failure:** fix or wait for the downstream dependency, then resubmit the message. Follow the runbook "Resubmitting messages from a dead-letter queue".
- **Permanent failure:** do not resubmit. A message that failed for a permanent reason will fail again. Treat it as a business exception and follow "Message rejected: schema or contract validation failure".

## Escalation

If more than 50 messages are dead-lettered within 15 minutes for the same reason, raise a P2 incident with the integration platform team.
