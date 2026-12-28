# Provision

You run these commands. This file stays on the branch until cleanup. None of these commands have been run from the agent.

Do not recreate Foundry, `gpt-4.1-mini`, or `gpt-5-nano`. Those are still on `coco-test-gwc-foundry`. Do not reuse `apic-hi-dev-swc-001`. That API Center is Free, lives in `rg-apim-shared`, and already holds other APIs and skills.

This login currently has no Contributor role on `rg-county-commons-i8cnl`. Create commands on that group may return `403`. Owner on this login is only on `rg-cain9agents-dev`. `az apic list` without `-g` returned Not Found. `az apic create` has no SKU argument. The Standard upgrade in the current FAQ is a portal step.

The MCP endpoint needs the Standard tier. Current docs enable it in the portal under Consumption, Data API settings. The endpoint form is `https://<service>.data.<region>.azure-apicenter.ms/mcp`.

## Status on this machine (2026-12-29)

| Item | State |
|---|---|
| Microsoft.ApiCenter | Registered. |
| `apic-hi-dev-swc-001` | Free. Sweden Central. Data host `apic-hi-dev-swc-001.data.swedencentral.azure-apicenter.ms`. |
| APIs on that centre | Swagger Petstore and a set of skills. None of the four Part 7 entries. |
| This login on `rg-apim-shared` | Foundry User. |
| Foundry project | Only `coco-test-gwc-shadow`. |
| Producer Registry | Host not found. Connections `producer-registry-direct` and `producer-registry-gateway` are not on the shadow project. |
| MCP path | Queue `orders` is missing. Connection `deadletter` is not on the shadow project. |
| `apic-extension` | `1.1.0` after `az apic --help`. |

## 1. Create a dedicated API Center

Create it in a group this login can write. `rg-cain9agents-dev` is the group where this login is Owner. Record the name, region, and SKU.

```bash
az apic create \
  --name coco-test-gwc-apic \
  --resource-group rg-cain9agents-dev \
  --location swedencentral \
  --identity '{type:systemassigned}'

az apic show \
  --name coco-test-gwc-apic \
  --resource-group rg-cain9agents-dev
```

If the SKU is Free, upgrade it in the portal: Overview, Manage plan, Standard. Then enable the portal and the MCP endpoint. Record whether portal access is anonymous or Microsoft Entra ID.

Read the data host:

```bash
az rest --method GET \
  --uri "https://management.azure.com/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-cain9agents-dev/providers/Microsoft.ApiCenter/services/coco-test-gwc-apic?api-version=2024-03-01" \
  --query properties.dataApiHostname -o tsv
```

The MCP URL is `https://<that-host>/mcp`. Use the host the command prints. Do not build a different host from the service name.

## 2. Catalogue entries

Create an environment, then register the REST entries from the files in `catalogue/`. Replace `<host>` in those files with the Producer Registry URL if that API is running. If it is not running, leave the placeholder and record that the deployment URL is not real.

```bash
az apic environment create \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --environment-id production \
  --title "Production" \
  --type production

az apic api create \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --title "Producer Registry" \
  --type rest \
  --description "Part 3 producer lookup. Owner: Order Fulfilment."

az apic api version create \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --version-id v1 \
  --title "v1" \
  --lifecycle-stage deprecated

az apic api version create \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --version-id v2 \
  --title "v2" \
  --lifecycle-stage production

az apic api definition create \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --version-id v1 \
  --definition-id openapi \
  --title "OpenAPI"

az apic api definition create \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --version-id v2 \
  --definition-id openapi \
  --title "OpenAPI"
```

Import each spec inline. The CLI import `--value` for inline is the file contents.

```bash
az apic api definition import-specification \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --version-id v1 \
  --definition-id openapi \
  --format inline \
  --value "$(cat 07-api-center/catalogue/producer-registry-v1.openapi.yaml)" \
  --specification '{"name":"openapi","version":"3.0.3"}'

az apic api definition import-specification \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --version-id v2 \
  --definition-id openapi \
  --format inline \
  --value "$(cat 07-api-center/catalogue/producer-registry-v2.openapi.yaml)" \
  --specification '{"name":"openapi","version":"3.0.3"}'
```

Register the design-stage notify API the same way, with `--api-id producer-notify`, version `v0`, lifecycle `design`, and `catalogue/producer-notify.openapi.yaml`.

`az apic api create --type` on this CLI accepts `graphql`, `grpc`, `rest`, `soap`, `webhook`, and `websocket`. It does not list `mcp`. Register `deadletter-mcp` in the portal as an MCP server, lifecycle production. The runtime URL is the Part 2 `/mcp` URL after that server is reachable. If the MCP server is still down, record that the catalogue entry has no live runtime.

Add a deployment when a real runtime URL exists:

```bash
az apic api deployment create \
  --resource-group rg-cain9agents-dev \
  --service-name coco-test-gwc-apic \
  --api-id producer-registry \
  --deployment-id v2-prod \
  --title "Producer Registry v2" \
  --environment-id "/workspaces/default/environments/production" \
  --definition-id "/workspaces/default/apis/producer-registry/versions/v2/definitions/openapi" \
  --server '{"runtimeUri":["https://<host>"]}'
```

## 3. Catalogue read access

Assign Data Reader to this login on the new API Center. The role id is `c7244dfb-f447-457d-b2ba-3999044d1706`.

```bash
az role assignment create \
  --assignee 029234ec-e9e6-4a91-9793-21a6ec7ad3dc \
  --role "Azure API Center Data Reader" \
  --scope /subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-cain9agents-dev/providers/Microsoft.ApiCenter/services/coco-test-gwc-apic
```

Case 4 needs a second identity. None was chosen on this machine. Assign the same role to that identity only after the "before" search. Wait a day before the "after" search.

## 4. Secrets

```bash
dotnet user-secrets set APIC_MCP_URL "https://<data-host>/mcp" --project 07-api-center/RegistrySearch
dotnet user-secrets set APIC_AUTH "entra" --project 07-api-center/RegistrySearch
dotnet user-secrets set APIC_TOKEN_SCOPE "https://azure-apicenter.net/Data.Read.All" --project 07-api-center/RegistrySearch
dotnet user-secrets set APIC_IDENTITY_LABEL "azizikm-or-the-label-you-choose" --project 07-api-center/RegistrySearch

dotnet user-secrets set FOUNDRY_PROJECT_ENDPOINT "https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/coco-test-gwc-shadow" --project 07-api-center/DiscoveryAgent
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "gpt-4.1-mini" --project 07-api-center/DiscoveryAgent
dotnet user-secrets set APIC_MCP_URL "https://<data-host>/mcp" --project 07-api-center/DiscoveryAgent
```

If the discovery agent needs a project connection, create it after the MCP URL exists. The article did not find the auth type. Start with no connection. If the run requires one, record the auth type that worked. Do not put a token in this file.

```bash
az rest --method PUT \
  --uri "https://management.azure.com/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/api-catalogue?api-version=2025-06-01" \
  --body '{
    "properties": {
      "category": "RemoteTool",
      "target": "https://<data-host>/mcp",
      "authType": "None"
    }
  }'
```

`authType: None` is a first try, not a result. Change it if the run shows the endpoint needs Entra.

## 5. Part 2 and Part 3 paths, for cases 5b and the MCP entry

Case 5b needs the Part 3 API, connection, and `AdvisorWithRegistry` secrets. Those were missing on 2026-12-29. Restore them from `03-enterprise-api/README.md` and `03-enterprise-api/auth.md`. Wire that agent to the v1 deployment URL if v1 and v2 are different hosts. If both catalogue versions point at the same running API, record that.

The MCP catalogue entry needs the Part 2 server. Restoring `orders` and the tunnel is the same path as Part 5 `PROVISION.md`. Search and the discovery agent can run without a live MCP server if the catalogue entry exists. Record that.

After this file, run the cases from `RUN.md`.
