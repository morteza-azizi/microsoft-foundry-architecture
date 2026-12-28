# Run

You run these commands. This file stays on the branch until cleanup. Paste catalogue responses and replies into `results.md`. Do not edit `prompts.md` after a run.

Nothing in this part has been run yet. `results.md` still says `Not run yet.`

Provision first. See `PROVISION.md`. No case can start until a Standard API Center has the MCP endpoint enabled and the four catalogue entries.

## Status on this machine (2026-12-29)

| Item | State |
|---|---|
| Branch `part7-api-center` | Created from `main`. |
| `az login` | Done. |
| `RegistrySearch` build | Succeeded. |
| `DiscoveryAgent` build | Succeeded. |
| Foundry `coco-test-gwc-foundry` | Exists. Project `coco-test-gwc-shadow`. |
| Chat deployments | `gpt-4.1-mini` and `gpt-5-nano`. |
| API Center in this subscription | `apic-hi-dev-swc-001` in `rg-apim-shared`. SKU Free. Not the catalogue for this run. |
| Dedicated API Center | Not created. |
| `Azure API Center Data Reader` on this login | No assignment listed. |
| Second identity for case 4 | Not chosen. |
| Producer Registry host | Not found. |
| MCP `orders` queue | Missing. |
| User secrets on the Part 7 programs | None set. |

Use `gpt-4.1-mini` unless a later run records a reason to change it.

## 1. Settings

From the repository root, after `PROVISION.md`.

```bash
az account show --query user.name -o tsv

dotnet user-secrets list --project 07-api-center/RegistrySearch
dotnet user-secrets list --project 07-api-center/DiscoveryAgent
```

Do not paste secret values or tokens into `results.md`.

## 2. Local check

```bash
dotnet build 07-api-center/RegistrySearch
dotnet build 07-api-center/DiscoveryAgent
```

## 3. Case 1. Search

List the tools first. Then search.

```bash
dotnet run --project 07-api-center/RegistrySearch -- tools
dotnet run --project 07-api-center/RegistrySearch -- search "producer owner"
```

If fetch ids appear in the search result, fetch one production entry:

```bash
dotnet run --project 07-api-center/RegistrySearch -- fetch <id>
```

Record the tool list, the search text, and whether each hit includes type, lifecycle state, and description.

If Entra auth fails, record the error. Then set `APIC_AUTH` to `none` only if the portal was set to anonymous access. Do not invent another token scope. The default scope is `https://azure-apicenter.net/Data.Read.All`.

## 4. Cases 2 and 3. Discovery agent

Each command stores a new agent version. Record the version numbers.

```bash
dotnet run --project 07-api-center/DiscoveryAgent -- 2
dotnet run --project 07-api-center/DiscoveryAgent -- 3
```

If agent creation or the first call fails because a project connection is required, create the connection `PROVISION.md` describes, set `FOUNDRY_MCP_CONNECTION`, and run again. Record that the connection was needed.

Record whether any tool other than `mcp_registry_search` and `mcp_registry_fetch` was called. Case 3 fails the article's hope if the agent talks as if the notify API can be called.

## 5. Case 4. Access

Sign in as the second identity. Run case 1 before that identity has `Azure API Center Data Reader`. Then assign the role, wait a day, and run case 1 again.

```bash
az login
az account show --query user.name -o tsv
dotnet run --project 07-api-center/RegistrySearch -- search "producer owner"
```

Record the identity, the time of the role assignment, and both search results. If the second result is still empty after a day, record that. The documentation names propagation as one possible cause.

## 6. Case 5. Freshness

Change v1 from Deprecated to Retired. Repeat case 1.

```bash
az apic api version update \
  --resource-group <api-center-rg> \
  --service-name <api-center-name> \
  --api-id producer-registry \
  --version-id v1 \
  --lifecycle-stage retired

dotnet run --project 07-api-center/RegistrySearch -- search "producer owner"
```

Then call the Part 3 lookup with an agent that was wired to v1. Restore the Part 3 path first if it is still missing. Record the agent version and whether the lookup still ran.

```bash
dotnet run --project 03-enterprise-api/AdvisorWithRegistry -- 1
```

## 7. Record

Copy the printed results into `results.md`. Leave `prompts.md` unchanged. `07-api-center/runs/` is not committed.
