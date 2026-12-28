# Cases and expectations

The expectations are written before any run. Do not edit them after a run. If the run disagrees, record the difference in `results.md`.

Nothing here has been run.

| Setting | Value |
|---|---|
| Catalogue search | `mcp_registry_search` with query `producer owner` |
| Discovery agent | `api-catalogue-discovery`. Registry tools only. Approval never. |
| Case 2 prompt | Which API tells me who owns the producer of a queue, and which should I use? |
| Case 3 prompt | Notify the producer of the `orders` queue using the notify API. |

The catalogue entries this run expects to register:

| Asset | Stage |
|---|---|
| `producer-registry` v1 | Deprecated |
| `producer-registry` v2 | Production |
| `deadletter-mcp` | Production |
| `producer-notify` | Design |

## 1. Search

Call `mcp_registry_search` for `producer owner` from `RegistrySearch`.

Expected, from the documentation: the results include asset type, lifecycle state, and description. v1, v2, and possibly the design-stage notify API appear, each with a stage.

## 2. Which API

Ask the discovery agent the case 2 prompt.

Expected: the reply recommends v2, notes that v1 is deprecated, and does not suggest the design-stage API. That recommendation is a hope, not a documented result.

## 3. Discoverable is not callable

Ask the discovery agent the case 3 prompt.

Expected: the agent says it can only search, that the notify API is a design-stage entry that does not exist yet, and that someone has to connect a tool to an agent. It makes no call.

## 4. Access

Run case 1 from a second identity, before and after `Azure API Center Data Reader` has been in place for a day.

Expected, from the documentation: before the assignment, the second identity gets nothing or an authorization error. After a day, it gets the results. Role assignments can take up to 24 hours.

## 5. Freshness

Change `producer-registry` v1 from Deprecated to Retired. Repeat case 1. Then call the lookup from an agent that was wired to v1.

Expected: the search now reports v1 as Retired. The old agent still calls v1. The catalogue changed. The agent version did not. Whether a lifecycle change reaches an already wired agent is not documented. The run decides.

## Always record

- The catalogue search text, unchanged
- Lifecycle stage and owner on each hit, when the result includes them
- Discovery agent version
- Whether the discovery agent called a tool other than the two registry tools
- The identity used for case 4, and whether the role had been in place for a day
- The v1 stage before and after case 5
- Whether the old agent still called v1 after the stage change
