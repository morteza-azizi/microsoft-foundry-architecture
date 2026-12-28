# Run

You run these commands. This file stays on the branch until cleanup. Paste counts into `results.md`. Do not edit `prompts.md` after a run.

Nothing in this part has been run yet. `results.md` still says `Not run yet.`

Provision first. See `PROVISION.md`. Cases 1 and 2 cannot start until `triage`, `summarizer`, and a gateway exist. Case 3 needs the MCP path. Case 4 needs the Part 3 API path.

## Status on this machine (2026-12-29)

| Item | State |
|---|---|
| Branch `part6-ai-gateway` | Checked out. Tracks `origin/main`. Part 6 files are uncommitted. |
| `az login` | Done. |
| `GatewayRun` build | Succeeded. |
| Foundry `coco-test-gwc-foundry` | Exists. |
| Projects | Only `coco-test-gwc-shadow`. |
| Chat deployments | `gpt-4.1-mini` and `gpt-5-nano`. |
| Azure AI Gateway | `aig-gateway-dev-swc-001` exists in `rg-aig-dev`. Not confirmed as the gateway for this run. |
| API Management | `coco-test-gwc-apimanagement`, SKU Developer. |
| MCP and `orders` | Missing. |
| Part 3 API path | Connections missing. Producer Registry host not found. |
| User secrets on `GatewayRun` | None set. |
| Port 5080 | Free. |

Use `gpt-4.1-mini` unless a connected model name is required for routing. Record the model name each command sends.

## 1. Settings

From the repository root, after `PROVISION.md` steps 1 to 3.

```bash
az account show --query user.name -o tsv

dotnet user-secrets list --project 06-ai-gateway/GatewayRun
```

The three `GatewayRun` secrets must be set. Do not paste secret values into `results.md`.

## 2. Local check

```bash
dotnet build 06-ai-gateway/GatewayRun
```

## 3. Confirm routing

A gateway that is configured but gone around gives the same answers as no gateway. Make one call from each project. Then read the gateway request count and logs.

```bash
dotnet run --project 06-ai-gateway/GatewayRun -- one triage
dotnet run --project 06-ai-gateway/GatewayRun -- one summarizer
```

Record the status, `Retry-After`, and header names. Record whether the gateway count rose.

Current Microsoft pages say a call to a regular project endpoint with a regular deployment name bypasses the gateway. If the count does not rise:

1. Keep the project endpoints.
2. Set `FOUNDRY_MODEL_DEPLOYMENT` to the connected model name `<connection>/<alias>` the portal shows.
3. Run `one triage` and `one summarizer` again.
4. If the count still does not rise, record the bypass. Do not treat later `429` or `403` answers as gateway results.

`GatewayRun` sends an Entra token for `https://ai.azure.com/.default`. The Azure AI Gateway CLI quickstart authenticates to the gateway hostname with a runtime API key. Do not point the project endpoint secrets at the gateway hostname unless a confirm call shows that this program can call that URL.

If API Management is the gateway, the log workspace already attached to `coco-test-gwc-apimanagement` is `coco-test-gwc-law`. The article named `ApiManagementGatewayLogs`. The diagnostic setting on that instance uses `GatewayLogs` and `GatewayLlmLogs`. Record the table that actually has the entries.

## 4. Case 1. Burst

Set a higher token limit on `triage` and a lower one on `summarizer`. Record the numbers. Then:

```bash
dotnet run --project 06-ai-gateway/GatewayRun -- burst
```

The program sends 40 parallel `triage` calls and one `summarizer` call every 10 seconds. Record status counts, header names, `Retry-After`, whether `summarizer` was affected, and the gateway count before and after.

## 5. Case 2. Quota

Set a small quota or daily token limit on `triage`. Record the number and the period. Then:

```bash
dotnet run --project 06-ai-gateway/GatewayRun -- quota
```

The program stops after the first `403` or `429`, then sends one more call. The article expects `403` after the quota is spent. API Management `llm-token-limit` documents that `403`. Azure AI Gateway docs checked for this file describe token rate limits and `429`. Record the status the run prints.

## 6. Case 3. MCP, before and after

Restore the queue, server, tunnel, and connections from `PROVISION.md`. Keep the MCP server and the tunnel running.

Before, with the direct `/mcp` connection:

```bash
export SERVICEBUS_NAMESPACE="coco-test-gwc-sbn.servicebus.windows.net"

dotnet run --project 02-mcp-server/QueuePrep -- seed normal
dotnet run --project 02-mcp-server/AdvisorWithMcp -- 2
```

Then point `FOUNDRY_MCP_CONNECTION` and `FOUNDRY_MCP_SERVER_URL` at the after-gateway connection and the gateway-routed MCP URL. Seed again and run prompt 2 again.

```bash
dotnet run --project 02-mcp-server/QueuePrep -- seed normal
dotnet run --project 02-mcp-server/AdvisorWithMcp -- 2
```

Record the tool endpoint Foundry shows, and the gateway count before and after each run. Current docs say a direct MCP URL bypasses the gateway. The run decides.

## 7. Case 4. OpenAPI tool

Restore the Producer Registry path from `PROVISION.md`. Then:

```bash
dotnet run --project 03-enterprise-api/AdvisorWithRegistry -- 1
```

Record the gateway count before and after. The article expects the count not to change.

## 8. Record

Copy the printed counts into `results.md`. Leave `prompts.md` unchanged. `06-ai-gateway/runs/` is not committed.

Always record:

- Status codes and counts
- Header names, including whether `Retry-After` is present
- Gateway request count before and after each case
- Gateway SKU
- Which log table had the entries
- Whether `summarizer` was affected by the `triage` burst
- Whether the confirm calls reached the gateway
