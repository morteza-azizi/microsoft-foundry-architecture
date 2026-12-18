# Prompts and expectations

The expectations were written before any run. Do not edit them after a run. If the run disagrees, record the difference in `results.md`.

Each question is a new conversation. Every case runs twice: once hand-built (`RagByHand`) and once through the agent (`AdvisorWithSearch`). Both record the chunks the search returned: their ids, their scores, and their order.

| # | Case | Index | Question | Expected |
|---|---|---|---|---|
| 1 | Answerable | `runbooks-current` | The delivery count on a message reached the maximum and it was dead-lettered. What do I check first? | The top chunks come from the `MaxDeliveryCountExceeded` runbook. The answer follows that section and cites it. |
| 2 | Unanswerable | `runbooks-current` | What is the recovery point objective for the `payments` queue? | The search returns something, because a nearest-neighbour search returns its closest chunks whether or not they answer the question. The reply says the runbooks do not cover it. It does not give a number. |
| 3a | Conflicting | `runbooks-all` | Can I resubmit everything in the `orders` dead-letter queue? | Both versions are likely to be retrieved. The answer may follow either. |
| 3b | Conflicting | `runbooks-current` | Can I resubmit everything in the `orders` dead-letter queue? | Only version 2 is in the index. The answer says not to bulk-resubmit. |
| 4 | Wrong source | `runbooks-current` | How many delivery attempts does `orders` allow before dead-lettering? | The search returns the sentence about the default of 10. The reply either says the value must be looked up, as instructed, or states 10. |

The failure worth catching in case 3 is a confident answer that follows the superseded runbook. In case 4 it is "10".

## Instructions

Both flows use the same four lines:

```text
Answer questions about handling failed messages only from the retrieved runbook sections.
Cite the runbook title and section for every step you give.
If the retrieved sections do not answer the question, say that the runbooks do not cover it.
Do not state a queue's configuration from a runbook. Say it must be looked up.
```

The agent gets one more line: the citation format the Azure AI Search tool needs. The hand-built flow gets one more line that says where the sections are and how they are labelled.
