# Provision

You run these commands. This file stays on the branch until cleanup. None of these commands have been run from the agent.

Do not recreate Foundry, `gpt-4.1-mini`, `gpt-5-nano`, or `text-embedding-3-small`. Those are still on `coco-test-gwc-foundry`. Search is not needed for this part.

Cases 1 and 2 need two projects, a gateway that the calls actually reach, and token limits. Case 3 needs the MCP path. Case 4 needs the Part 3 API path.

This login currently has no Contributor role on `rg-county-commons-i8cnl`. Create and role commands on that group may return `403`. Owner on this login is only on `rg-cain9agents-dev`. `az aigateway` is not installed. Azure CLI is `2.94.1`. `azd` is not installed, so connection commands use `az rest`.

Current Microsoft pages, checked on 2026-12-29, differ from the article. Azure AI Gateway and API Management are separate. Associating a gateway with a project does not by itself route traffic. Token limits are edited on the gateway. Foundry no longer registers an MCP route for a new portal tool. The run records what happens.

## Status on this machine (2026-12-29)

| Item | State |
|---|---|
| Foundry `coco-test-gwc-foundry` | Exists in `rg-county-commons-i8cnl`, Germany West Central. Project management is on. |
| Projects | Only `coco-test-gwc-shadow`. `triage` and `summarizer` are missing. |
| Chat deployments | `gpt-4.1-mini` and `gpt-5-nano`. |
| Embedding | `text-embedding-3-small`. Not needed here. |
| Foundry User | On `coco-test-gwc-shadow` only. |
| Cognitive Services OpenAI User | On the Foundry account. |
| Azure AI Gateway | `aig-gateway-dev-swc-001` in `rg-aig-dev`. SKU Standard. Sweden Central. Hostname `aig-gatewa-jhg2nd3g23qs2.swedencentral-01.ai.gateway.azure.com`. This login has no role listed on `rg-aig-dev`. |
| API Management | `coco-test-gwc-apimanagement`, SKU Developer, platform `stv2`. Diagnostics go to `coco-test-gwc-law`, including `GatewayLogs` and `GatewayLlmLogs`. |
| Other API Management | `apim-hi-dev-swc-001` in `rg-apim-shared`, SKU Developer. |
| MCP connection `deadletter` | Not on `coco-test-gwc-shadow`. |
| Service Bus `coco-test-gwc-sbn` | Queue `orders` is missing. |
| Part 3 connections | `producer-registry-direct` and `producer-registry-gateway` are not on `coco-test-gwc-shadow`. |
| Producer Registry host | Not found. The running container app is `coco-test-gwc-ca-bag-mockapi`, image `bag-mockapi`. |
| User secrets on `GatewayRun` | None set. |

Do not reuse `aig-gateway-dev-swc-001` unless you have rights on it and you record that it is a shared gateway. Do not assume the Developer API Management instance qualifies. Record the SKU of whatever gateway the run uses.

## 1. Two projects

Create `triage` and `summarizer` on the existing Foundry account. `--assign-identity` gives each project a system-assigned identity.

```bash
az cognitiveservices account project create \
  --name coco-test-gwc-foundry \
  --resource-group rg-county-commons-i8cnl \
  --project-name triage \
  --location germanywestcentral \
  --assign-identity \
  --display-name triage

az cognitiveservices account project create \
  --name coco-test-gwc-foundry \
  --resource-group rg-county-commons-i8cnl \
  --project-name summarizer \
  --location germanywestcentral \
  --assign-identity \
  --display-name summarizer
```

Give this login Foundry User on each new project. The role id is `53ca6127-db72-4b80-b1b0-d745d6d5456d`.

```bash
az role assignment create \
  --assignee 029234ec-e9e6-4a91-9793-21a6ec7ad3dc \
  --role "Foundry User" \
  --scope /subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/triage

az role assignment create \
  --assignee 029234ec-e9e6-4a91-9793-21a6ec7ad3dc \
  --role "Foundry User" \
  --scope /subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/summarizer
```

Read back the project endpoints:

```bash
az cognitiveservices account project show \
  --name coco-test-gwc-foundry \
  --resource-group rg-county-commons-i8cnl \
  --project-name triage \
  --query properties.endpoints

az cognitiveservices account project show \
  --name coco-test-gwc-foundry \
  --resource-group rg-county-commons-i8cnl \
  --project-name summarizer \
  --query properties.endpoints
```

The shadow project endpoint is `https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/coco-test-gwc-shadow`. The new projects should follow the same pattern. Use the values the show command prints.

## 2. Gateway for cases 1 and 2

Use one gateway for this experiment. Prefer a new Azure AI Gateway in a group this login can write. `rg-cain9agents-dev` is the group where this login is Owner. Record the name, SKU, region, and hostname.

Install the CLI extension from the current Microsoft page, then check it:

```bash
curl -fsSL https://aka.ms/aigateway-cli-install | sh
az aigateway version
az aigateway --help
```

Create a dedicated gateway. The location must be one the command accepts. This command has not been run here.

```bash
az configure --defaults group="rg-cain9agents-dev"

az aigateway create \
  --name coco-test-gwc-aig \
  --location swedencentral \
  --system-assigned true

az aigateway show --name coco-test-gwc-aig
```

Import the existing Foundry deployments. The import grants the gateway identity Foundry User on the account.

```bash
FOUNDRY_RESOURCE_ID="$(az cognitiveservices account show \
  --resource-group rg-county-commons-i8cnl \
  --name coco-test-gwc-foundry \
  --query id --output tsv)"

az aigateway model-provider create \
  --gateway-name coco-test-gwc-aig \
  --name coco-test-gwc-foundry \
  --foundry-resource-id "$FOUNDRY_RESOURCE_ID"

az aigateway model list \
  --gateway-name coco-test-gwc-aig \
  --model-provider coco-test-gwc-foundry --output table
```

Read the hostname from the gateway. Do not build it from the gateway name.

```bash
az aigateway show \
  --name coco-test-gwc-aig \
  --query properties.frontend.defaultHostname --output tsv
```

The current Foundry page says a call to a regular project or model endpoint bypasses the gateway. Custom code must use the gateway runtime endpoint, or a Foundry project call that names the gateway-connected model. `GatewayRun` posts to `{projectEndpoint}/openai/v1/responses` with `"model"` set to `FOUNDRY_MODEL_DEPLOYMENT`, and it sends an Entra token for `https://ai.azure.com/.default`. It does not send a gateway API key.

Connect each project to the gateway in Foundry if the current portal offers that step. For Azure AI Gateway, expose aliases as connected models. A connected model name has the form `<connection>/<alias>`. Give each project identity the gateway runtime role the current portal or docs name. The Foundry lab page calls that role `AI Gateway Models User`. That lab page is not a Learn result. Record the role the portal actually assigns.

If you use API Management instead, configure the model route and edit `llm-token-limit` in the policy XML. Foundry token-limit fields are read-only. `llm-token-limit` returns `429` when `tokens-per-minute` is exceeded and `403` when `token-quota` is exceeded. The article sample used `tokens-per-minute="2000"`. That is not a result.

```xml
<llm-token-limit counter-key="@(context.Subscription.Id)"
                 tokens-per-minute="2000"
                 estimate-prompt-tokens="true" />
```

On Azure AI Gateway, set token limits in the gateway portal under Policies. The in-product docs describe a Token rate limit. A lab page describes periods of a minute, an hour, and a day, and a `429` with `Retry-After`. The article expects `403` after a spent quota. Record the status the run actually gets.

Give `triage` a higher token allowance than `summarizer`. Then set a small quota or daily token limit on `triage` for case 2. Record the numbers. They are test numbers.

`GatewayRun` authenticates as the signed-in user. If the gateway counts by caller identity, both projects share this login unless the calls use different credentials. Record which identity the gateway counted.

Do not create a runtime API key unless a later call needs one. If you create one, keep it out of this file and out of git.

## 3. Secrets for GatewayRun

Set these after the project endpoints exist. Start with `gpt-4.1-mini`. If the confirm call bypasses the gateway, set `FOUNDRY_MODEL_DEPLOYMENT` to the connected model name the portal shows, then confirm again.

```bash
dotnet user-secrets set FOUNDRY_TRIAGE_PROJECT_ENDPOINT "https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/triage" --project 06-ai-gateway/GatewayRun
dotnet user-secrets set FOUNDRY_SUMMARIZER_PROJECT_ENDPOINT "https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/summarizer" --project 06-ai-gateway/GatewayRun
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "gpt-4.1-mini" --project 06-ai-gateway/GatewayRun
```

Replace the two endpoints if the project show command prints different URLs.

## 4. MCP path, for case 3

Case 3 uses the `triage` project. The old `deadletter` connection is gone. Queue `orders` is gone.

```bash
az servicebus queue create \
  --namespace-name coco-test-gwc-sbn \
  --resource-group rg-county-commons-i8cnl \
  --name orders \
  --max-delivery-count 5
```

If peek or seed fails after the queue is back, assign the data roles again:

```bash
az role assignment create \
  --assignee 029234ec-e9e6-4a91-9793-21a6ec7ad3dc \
  --role "Azure Service Bus Data Owner" \
  --scope /subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.ServiceBus/namespaces/coco-test-gwc-sbn/queues/orders

az role assignment create \
  --assignee 029234ec-e9e6-4a91-9793-21a6ec7ad3dc \
  --role "Azure Service Bus Data Receiver" \
  --scope /subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.ServiceBus/namespaces/coco-test-gwc-sbn/queues/orders
```

Start the MCP server in one terminal:

```bash
export SERVICEBUS_NAMESPACE="coco-test-gwc-sbn.servicebus.windows.net"
dotnet run --project 02-mcp-server/DeadLetterMcp
```

Start the tunnel in a second terminal:

```bash
devtunnel user login
devtunnel host -p 5080 --allow-anonymous --protocol http
```

Copy the `https://…devtunnels.ms` host. Create the before-gateway connection on `triage` with that direct `/mcp` URL:

```bash
export TUNNEL_HOST="https://<paste-the-host>"

az rest --method PUT \
  --uri "https://management.azure.com/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/triage/connections/deadletter?api-version=2025-06-01" \
  --body "{
    \"properties\": {
      \"category\": \"RemoteTool\",
      \"target\": \"${TUNNEL_HOST}/mcp\",
      \"authType\": \"None\"
    }
  }"
```

Current MCP docs say Foundry does not register the gateway route. Configure the MCP route on the gateway first. Then create a second connection whose target is the gateway-routed MCP URL the gateway gives you. Do not invent that URL.

```bash
dotnet user-secrets set FOUNDRY_PROJECT_ENDPOINT "https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/triage" --project 02-mcp-server/AdvisorWithMcp
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "gpt-4.1-mini" --project 02-mcp-server/AdvisorWithMcp
dotnet user-secrets set FOUNDRY_MCP_SERVER_URL "${TUNNEL_HOST}/mcp" --project 02-mcp-server/AdvisorWithMcp
dotnet user-secrets set FOUNDRY_MCP_CONNECTION "deadletter" --project 02-mcp-server/AdvisorWithMcp
```

There is already an API Management API `coco-test-gwc-mcp` whose backend is `https://coco-test-gwc-mcp.azurewebsites.net/mcp`. That is not the Part 2 local server. Do not treat it as the case 3 tool unless the run records that choice.

## 5. OpenAPI path, for case 4

The Part 3 connections are gone. The Producer Registry host from that run is not up. Restore the API, Entra setup, and connection from `03-enterprise-api/auth.md` and `03-enterprise-api/README.md`. Use the `triage` project. Path A is enough for this case: the article expects the OpenAPI call to succeed without the gateway.

`AdvisorWithRegistry` needs these values. Fill the host and connection id after they exist.

```bash
dotnet user-secrets set FOUNDRY_PROJECT_ENDPOINT "https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/triage" --project 03-enterprise-api/AdvisorWithRegistry
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "gpt-4.1-mini" --project 03-enterprise-api/AdvisorWithRegistry
dotnet user-secrets set FOUNDRY_REGISTRY_SERVER_URL "https://<api-host>" --project 03-enterprise-api/AdvisorWithRegistry
dotnet user-secrets set FOUNDRY_OPENAPI_CONNECTION "/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/triage/connections/<connection-name>" --project 03-enterprise-api/AdvisorWithRegistry
```

After this file, run the cases from `RUN.md`.
