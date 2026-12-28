# Cases and expectations

The expectations are written before any run. Do not edit them after a run. If the run disagrees, record the difference in `results.md`.

Nothing here has been run.

The model calls use raw HTTP, not the SDK. An SDK that retries on `429` would hide the status code.

| Setting | Value |
|---|---|
| Projects | `triage` (the assistant) and `summarizer` (the other workload) |
| Prompt | `Reply with the single word pong.` |
| `max_output_tokens` | 200 |
| Burst | 40 parallel calls from `triage`. One `summarizer` call every 10 seconds while that burst runs. |

Token limits are set low enough to hit in a short test. They are not production numbers. Record the numbers the run actually used.

## 1. Burst above the project limit

Expected: roughly the first calls succeed. The rest return `429`. `summarizer` is unaffected by the `triage` burst, and the reverse. The gateway log shows the rejected calls.

## 2. Quota exhausted

Set a small token quota on `triage`. Run calls until it is spent. Then make one more.

Expected: the call after the quota is spent returns `403`, not `429`.

## 3. MCP tools, before and after

Run the Part 2 MCP call through the tool that already exists, and through a tool created after the gateway is in place. Compare the tool endpoint shown in Foundry, and the gateway request count.

Expected, from the documentation: a newly created tool can be routed through the gateway. An existing tool keeps the direct server URL. Current Microsoft pages say Foundry no longer registers the MCP route for you. The run decides.

## 4. The OpenAPI tool

Run the Part 3 producer lookup and read the gateway request count.

Expected, from the documentation: the gateway count does not change. The call succeeds without the gateway.

## Always record

- Status codes and counts
- Header names on every response, including whether `Retry-After` is present
- Gateway request count before and after each case
- Gateway SKU
- Which log table had the entries
- Whether `summarizer` was affected by the `triage` burst
