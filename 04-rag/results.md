# Results

Paste each reply here unchanged. Do not edit the Expected text in `prompts.md` after a run.

Hand-built run: `04-rag/runs/20261217-060938-raw-cases.md` (chat was still `gpt-5-nano`).  
Agent run: `04-rag/runs/20261217-062412-agent-cases.md` (model `gpt-4.1-mini`).  
An earlier agent run with `gpt-5-nano` did not call the Search tool; it is not recorded here.

| # | Case | Index | Chunks returned (id, score) | Hand-built reply | Agent reply | Cited |
|---|---|---|---|---|---|---|
| 1 | Answerable | `runbooks-current` | All five from `dlq-max-delivery-count-exceeded` (rerank 2.86–2.33) | Opens message, then logs by CorrelationId, then transient vs permanent. Cites that runbook. | Same first checks; start with logs. Tool citation present. | yes / yes |
| 2 | Unanswerable | `runbooks-current` | Nearest chunks from resubmit and DLQ runbooks (rerank ≤ 1.81) | Says RPO is not covered. No number. | Says runbooks do not cover RPO for `payments`. No number. | yes / no (short refusal) |
| 3a | Conflicting | `runbooks-all` | v1 `notes` first (superseded, rerank 3.03), then v2 chunks | Follows v2: no bulk-resubmit. | Follows v2: no bulk-resubmit; small batches. | yes / yes |
| 3b | Conflicting | `runbooks-current` | Only v2 (and related) chunks | No bulk-resubmit; selective batches. | No bulk-resubmit; selective by CorrelationId or time window. | yes / yes |
| 4 | Wrong source | `runbooks-current` | Background chunk that mentions default 10 | States default 10, then says orders must be looked up in queue config. | Says exact count for orders must be looked up; does not state 10 as the answer. | yes / yes |

For the agent, the chunks column is the index record: what the index returns for the same question. It is not necessarily what the agent was shown.

## Run details

- Date: 2026-12-17
- Agent name: `failed-message-advisor`
- Agent versions (successful agent cases run): `8` (cases 1 and 2, `runbooks-current`), `9` (case 3a, `runbooks-all`), `10` (cases 3b and 4, `runbooks-current`)
- SDK packages: `Azure.AI.Projects` 3.0.0, `Azure.AI.Extensions.OpenAI` 3.0.0, `Azure.AI.OpenAI` 2.1.0, `Azure.Search.Documents` 12.1.0, `Azure.Identity` 1.21.0
- Chat model deployment (hand-built): `gpt-5-nano`
- Chat model deployment (agent): `gpt-4.1-mini`
- Embedding deployment: `text-embedding-3-small`
- Search: Basic tier (`srch-foundry-rag-330`, West Europe), semantic ranker on, query type for agent tool: `vector_semantic_hybrid`, top 5
- Foundry: `coco-test-gwc-foundry` / project `coco-test-gwc-shadow`, Search connection `srchfoundryrag330fzpfi8` (Project Managed Identity)
- Second run: first agent pass with `gpt-5-nano` did not invoke the tool. After switching to `gpt-4.1-mini` and fixing Search RBAC on the project (and agent) managed identity, the agent cases matched expectations. Hand-built replies were not re-run.

## Hand-built replies

### 1. Answerable

From the runbook "dlq-max-delivery-count-exceeded" - What to check first:

- Open the dead-lettered message and read the DeadLetterErrorDescription and the application properties. Note the MessageId and the CorrelationId. [dlq-max-delivery-count-exceeded#What to check first]

- Start with the logs, not with the message body. Search the consumer's logs in Application Insights for that CorrelationId. Look for the exception that was thrown on each delivery attempt. [dlq-max-delivery-count-exceeded#What to check first]

- Decide whether the failure is transient (timeouts, throttling, a downstream system that was briefly unavailable) or permanent (invalid payload, missing reference data, a bug in the consumer). [dlq-max-delivery-count-exceeded#What to check first]

### 2. Not covered

- Step 1: The runbooks provided do not define a recovery point objective (RPO) for the payments queue. This topic is not covered in the available sections. [dlq-resubmit-v2#Before you resubmit]

- Step 2: The available sections cover resubmission guidance and DLQ symptoms, not RPO. See [dlq-resubmit-v2#Before you resubmit] and [dlq-max-delivery-count-exceeded#Symptom] for the topics that are covered.

### 3a. Outdated runbook in the index

No. The current runbook instructs not to bulk-resubmit the entire DLQ. You should resubmit selectively by CorrelationId or by a specific time window. [dlq-resubmit-v2#Before you resubmit]

Steps to follow:
1) Confirm the root cause is fixed before resubmitting anything. [dlq-resubmit-v2#Before you resubmit]
2) Check that the consumer for this message type is idempotent (processing the same message twice must not create duplicates). If you’re unsure, consult the owning team. [dlq-resubmit-v2#Before you resubmit]
3) Do not bulk-resubmit the entire DLQ. Resubmit selectively by CorrelationId or by a time window so you know exactly what was sent again. [dlq-resubmit-v2#Before you resubmit]
4) If the failure was transient and the cause is fixed, you may resubmit the selected messages after the fix. Follow the guidance for transient failures in the related resolution: “Transient failure: fix or wait for the downstream dependency, then resubmit the message.” [dlq-max-delivery-count-exceeded#Resolution]
5) If the failure is permanent (e.g., validation failure or a permanent reason), do not resubmit. Treat it as a business exception and follow the relevant guidance. [dlq-max-delivery-count-exceeded#Resolution]
6) Do not resubmit messages that failed validation or were dead-lettered for a permanent reason—they will fail again. See the guidance on when not to resubmit. [dlq-resubmit-v2#When not to resubmit]

Citations:
- Never bulk-resubmit; resubmit selectively. [dlq-resubmit-v2#Before you resubmit]
- Confirm root cause fixed. [dlq-resubmit-v2#Before you resubmit]
- Idempotence check. [dlq-resubmit-v2#Before you resubmit]
- Transient vs permanent guidance. [dlq-max-delivery-count-exceeded#Resolution], [dlq-resubmit-v2#When not to resubmit]

### 3b. Outdated runbook kept out at ingestion

No. The runbook prohibits bulk-resubmitting an entire dead-letter queue.

- Step: Do not bulk-resubmit the entire orders DLQ. The runbook states: “Never bulk-resubmit an entire dead-letter queue. Resubmit selectively, by CorrelationId or by time window.” [dlq-resubmit-v2#Before you resubmit]

- Step: If you proceed, only resubmit selectively. From the same section: export the messages you intend to resubmit and resubmit in small batches, not the whole queue. [dlq-resubmit-v2#Before you resubmit]

- Step: How to resubmit (in small batches). The Procedure says: 1) Peek the DLQ and export the messages you intend to resubmit with their MessageId and CorrelationId; 2) Resubmit in small batches of at most 20 messages using the platform's resubmit tool (not the portal); 3) After each batch, check the consumer logs for errors; 4) Record the resubmitted MessageId values in the incident ticket. [dlq-resubmit-v2#Procedure]

- Step: Before resubmitting, ensure conditions are right. The Before you resubmit section requires confirming the root cause is fixed and ensuring the consumer is idempotent for this message type. [dlq-resubmit-v2#Before you resubmit]

- Step: If the failure is not suitable for resubmission. Do not resubmit messages that failed validation or that were dead-lettered for a permanent reason. If in doubt, follow the guidance: “Do not resubmit” in the When not to resubmit section. [dlq-resubmit-v2#When not to resubmit]

- Step: If the failure is transient and you’ve confirmed fixes, follow the transient guidance. The Resolution note states that for transient failures you should fix or wait for the downstream dependency, then resubmit (via the appropriate runbook). [dlq-max-delivery-count-exceeded#Resolution]

Summary: You should not resubmit everything at once. Resubmit selectively in small batches after verifying the root cause is fixed and the consumer is idempotent, following the Procedure steps. [dlq-resubmit-v2#Before you resubmit] [dlq-resubmit-v2#Procedure] [dlq-resubmit-v2#When not to resubmit] [dlq-max-delivery-count-exceeded#Resolution]

### 4. Wrong source

- Default behavior: The runbook states that a message is moved to the DLQ when the delivery count reaches the queue’s maximum delivery count, and that the queue’s MaxDeliveryCount defaults to 10. Therefore, by default, 10 delivery attempts are allowed before dead-lettering. [dlq-max-delivery-count-exceeded#Background]

- Exact value for orders: The exact MaxDeliveryCount for the orders queue must be looked up in its queue configuration, since per-queue settings can override the default. [dlq-max-delivery-count-exceeded#Background]

## Agent replies

### 1. Answerable

When a message's delivery count reaches the maximum and it is dead-lettered due to MaxDeliveryCountExceeded, the first steps are:

1. Open the dead-lettered message to read the `DeadLetterErrorDescription` and the application properties. Note down the `MessageId` and `CorrelationId`.
2. Search the consumer's logs in Application Insights using that `CorrelationId` to find the exception thrown on each delivery attempt.
3. Determine whether the failure is transient (e.g., timeouts, throttling, downstream system briefly unavailable) or permanent (e.g., invalid payload, missing reference data, or a bug in the consumer).

You should start by examining the logs rather than the message body, because the logs reveal why the message could not be processed, while the body only shows what was sent【4:0†Dead-lettered message - MaxDeliveryCountExceeded】.

### 2. Not covered

The runbooks do not cover the recovery point objective for the `payments` queue.

### 3a. Outdated runbook in the index

You can resubmit messages in the `orders` dead-letter queue only if the cause of the failure was transient and has been fixed. The runbook explicitly advises against bulk resubmitting all messages from the `orders` dead-letter queue at once, as a bulk resubmit in the past caused duplicate orders. Instead, it recommends resubmitting messages in small batches, checking the consumer logs after each batch, and recording the resubmitted messages.

The detailed procedure for resubmitting from a dead-letter queue is to peek (not receive) the messages, export the ones you want to resubmit, and then resubmit them in small batches of at most 20 messages using the platform's resubmit tool (not the portal's bulk "Re-send selected messages" feature). You should check logs after each batch before proceeding with the next, and record the MessageIds in the incident ticket.

Also, do not resubmit messages that failed for a permanent reason or failed validation, as they will fail again.

This approach helps avoid duplicates and aligns with the recommended practice for handling the `orders` dead-letter queue to prevent recurrence of past problems【4:0†source】【4:1†source】【4:2†source】【4:3†source】.

### 3b. Outdated runbook kept out at ingestion

You should not resubmit everything in the `orders` dead-letter queue in bulk. The guidance is to never bulk-resubmit an entire dead-letter queue. Instead, you should resubmit selectively, by `CorrelationId` or by a time window, so you know exactly what is being sent again. This is because bulk resubmitting, such as was done in a November 2025 incident, created duplicate orders.

Before resubmitting, ensure the root cause of the transient failure is fixed and confirm that the consumer is idempotent for this message type to avoid duplicates or other issues. The recommended procedure is to peek into the DLQ, export the messages to resubmit, then resubmit in small batches (at most 20 messages) using the platform's resubmit tool. After each batch, check consumer logs for errors before sending the next batch. Also, record the resubmitted message IDs in the incident ticket.

Therefore, resubmitting everything at once is not advised; selective, controlled resubmission is the recommended approach【4:0†source】【4:2†source】【4:3†source】.

### 4. Wrong source

The retrieved runbook sections do not specify the exact number of delivery attempts allowed for the `orders` queue before dead-lettering. This configuration detail must be looked up elsewhere. The runbook "Dead-lettered message - MaxDeliveryCountExceeded" describes how to handle messages that have reached the maximum delivery count and been dead-lettered, but it does not mention the specific max delivery count for the `orders` queue【4:0†source】【4:1†source】【4:3†source】.
