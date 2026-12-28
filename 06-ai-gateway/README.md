# Part 6. AI Gateway

Code for the article *AI Gateway for Foundry-Based Applications*. Parts 1 to 4 are in the earlier folders.

Two projects share one Foundry resource: `triage` and `summarizer`. Both call the same model deployment. The cases and expectations are in [prompts.md](prompts.md). Paste nothing into [results.md](results.md) until a run exists.

| File or folder | What it is |
|---|---|
| `prompts.md` | The four cases and the pass rule, written before the run. |
| `GatewayRun` | C#. Raw HTTP calls to the Responses API. No SDK retry. Writes one JSONL line per call. |
| `results.md` | Status codes, headers, and gateway counts. Still `Not run yet.` |

Cases 3 and 4 reuse the Part 2 MCP program and the Part 3 OpenAPI program. This folder does not store a new agent version for those cases.

## Documentation

The article relies on Foundry AI Gateway pages that describe per-project token limits, `429` for tokens per minute, and `403` for a spent quota.

Current Microsoft pages, checked on 2026-12-29, describe a different setup. Azure AI Gateway and API Management are separate. Associating a gateway with a project does not by itself route traffic. Token-limit policy is edited on the gateway. Foundry no longer registers an MCP route for a new portal tool. The run records what happens. It does not treat either set of pages as a result.

## Settings

`az login` first.

Create the two projects if they do not exist. Both need the same chat deployment available.

```powershell
dotnet user-secrets set FOUNDRY_TRIAGE_PROJECT_ENDPOINT "https://<resource>.services.ai.azure.com/api/projects/<triage>" --project 06-ai-gateway/GatewayRun
dotnet user-secrets set FOUNDRY_SUMMARIZER_PROJECT_ENDPOINT "https://<resource>.services.ai.azure.com/api/projects/<summarizer>" --project 06-ai-gateway/GatewayRun
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "<chat-deployment>" --project 06-ai-gateway/GatewayRun
```

The caller needs permission to invoke the model on each project.

## Gateway

Enable the gateway on the Foundry resource, or create the gateway the current portal offers. Add both projects if the product still uses that step. Set a higher token limit on `triage` and a lower one on `summarizer`. Then set a small quota on `triage` for case 2.

Confirm routing before the burst. Make one call, then check the gateway request count and logs. A gateway that is configured but gone around gives the same answers as no gateway.

An existing API Management instance used as the gateway must match the SKU the current docs require. Record the SKU. Do not assume an older Developer instance qualifies.

## Run

From the repository root.

```powershell
# Confirm one call from each project
dotnet run --project 06-ai-gateway/GatewayRun -- one triage
dotnet run --project 06-ai-gateway/GatewayRun -- one summarizer

# Case 1
dotnet run --project 06-ai-gateway/GatewayRun -- burst

# Case 2
dotnet run --project 06-ai-gateway/GatewayRun -- quota
```

Read the gateway request count before and after each case. Copy the status counts, header names, and `Retry-After` values into `results.md`.

Case 3 uses Part 2. Keep the existing MCP tool. After the gateway is in place, add a second MCP tool for the same server, using the endpoint the current docs require. Then:

```powershell
dotnet run --project 02-mcp-server/QueuePrep -- seed normal
dotnet run --project 02-mcp-server/AdvisorWithMcp -- 2
```

Run that once with the old tool attached, and once with the new tool. Record the tool endpoint and the gateway count.

Case 4 uses Part 3:

```powershell
dotnet run --project 03-enterprise-api/AdvisorWithRegistry -- 1
```

Record the gateway count before and after.

`06-ai-gateway/runs/` is not committed.
