# Part 7. API Center

Code for the article *Microsoft Foundry and API Center: Discovering and Governing APIs*. Parts 1 to 4 are in the earlier folders.

The catalogue holds the Part 3 producer registry, the Part 2 MCP server, and one notify API that is not built. The cases and expectations are in [prompts.md](prompts.md). Paste nothing into [results.md](results.md) until a run exists.

| File or folder | What it is |
|---|---|
| `prompts.md` | The five cases and the pass rule, written before the run. |
| `catalogue/` | OpenAPI files used to register the REST entries. |
| `RegistrySearch` | C#. Plain MCP client for `mcp_registry_search` and `mcp_registry_fetch`. |
| `DiscoveryAgent` | C#. Stores `api-catalogue-discovery` with the two registry tools and nothing else. |
| `results.md` | Catalogue responses and replies. Still `Not run yet.` |

Case 5b reuses the Part 3 OpenAPI program. This folder does not store a new `failed-message-advisor` version.

## Documentation

The article relies on API Center MCP pages that describe `mcp_registry_search`, `mcp_registry_fetch`, and a Standard-tier endpoint. It also relies on the Foundry private tool catalogue page for `Azure API Center Data Reader`.

Current Microsoft pages, checked on 2026-12-29, still describe those tools and the Standard-tier MCP endpoint. The portal access method decides how a caller authenticates. The data-plane scope on the portal setup page is `https://azure-apicenter.net/Data.Read.All`. Whether a Foundry agent can call the API Center MCP endpoint, and how it authenticates, is still not on those pages. The run records what happens.

## Settings

`az login` first.

Create a Standard API Center, enable the MCP endpoint, and register the four catalogue entries. The commands are in `PROVISION.md` on this branch.

```powershell
dotnet user-secrets set APIC_MCP_URL "https://<service>.data.<region>.azure-apicenter.ms/mcp" --project 07-api-center/RegistrySearch
dotnet user-secrets set FOUNDRY_PROJECT_ENDPOINT "https://<resource>.services.ai.azure.com/api/projects/<project>" --project 07-api-center/DiscoveryAgent
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "<chat-deployment>" --project 07-api-center/DiscoveryAgent
dotnet user-secrets set APIC_MCP_URL "https://<service>.data.<region>.azure-apicenter.ms/mcp" --project 07-api-center/DiscoveryAgent
```

The search caller needs permission to read the catalogue. The discovery agent needs a project connection if the current Foundry MCP setup requires one. Record what the run needed.

## Run

From the repository root.

```powershell
# Case 1
dotnet run --project 07-api-center/RegistrySearch -- tools
dotnet run --project 07-api-center/RegistrySearch -- search "producer owner"

# Cases 2 and 3
dotnet run --project 07-api-center/DiscoveryAgent -- 2
dotnet run --project 07-api-center/DiscoveryAgent -- 3
```

Case 4 repeats case 1 as the second identity.

Case 5 changes v1 to Retired, repeats case 1, then runs the Part 3 lookup:

```powershell
dotnet run --project 03-enterprise-api/AdvisorWithRegistry -- 1
```

Copy the catalogue responses and replies into `results.md`. `07-api-center/runs/` is not committed.
