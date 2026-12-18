---
id: service-bus-throttling
title: Service Bus throttling and ServerBusy errors
status: current
version: 2
owner: integration-platform-team
updated: 2026-02-19
url: https://runbooks.example.internal/service-bus-throttling
---

# Service Bus throttling and ServerBusy errors

## Symptom

Producers or consumers log `ServerBusyException` or the error code `50002`. Message throughput drops while the backlog grows.

## What to check first

1. In the namespace metrics, check **Throttled Requests** and **CPU** (Premium) or the number of operations per second (Standard).
2. Find out which entity and which client generate most of the load.
3. Check whether a consumer is in a tight retry loop, which multiplies the load.

## Resolution

- Make sure clients use the SDK's built-in retry with exponential back-off. Do not add a second retry loop on top of it.
- Reduce the prefetch count and the concurrency of the heaviest consumer.
- On Premium, scale up the messaging units if CPU stays above 70%.
- Move very chatty producers to batching.

## Escalation

If throttling continues for more than 30 minutes after the steps above, raise a P2 incident.
