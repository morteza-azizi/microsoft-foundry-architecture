# Run

Paste replies into `results.md`. Do not edit `prompts.md` after a run. Each `dotnet run -- all` or `-- burst` stores a new agent version.

## Status (stop here on another machine)

First run is recorded (`tool_choice` `auto`). Second run (`required`) is not.

| Item | State |
|---|---|
| Local HTTP cases (`Auth__Mode=none`) | Done |
| App registration `producer-registry` | Exists |
| Project identity has `ProducerRegistry.Read` | Exists |
| Foundry User on the project | Exists (`9fae239c-2aa8-4d52-b70a-c3e1a069ee27`) |
| Connection `producer-registry-direct` | Exists |
| Path A five prompts, `auto` | Recorded. Agent version `1`. No OpenAPI tool call. |
| Path B five prompts and burst, `auto` | Recorded. Agent version `2`. No OpenAPI tool call. |
| API process and tunnel | Die when the machine sleeps. Recreate below. |
| Second run, `FOUNDRY_TOOL_CHOICE=required` | Not done |

Do not create the app registration again. Do not assign Read or Foundry User again. Do not edit the first table in `results.md`. Paste the second run under **Second run**.

## Values that survive a reboot

- Subscription: `6baf7cb2-2fb1-4636-8499-0ec168da856a`
- Resource group: `rg-county-commons-i8cnl`
- Foundry account: `coco-test-gwc-foundry`
- Project resource name: `coco-test-gwc-shadow`
- `FOUNDRY_PROJECT_ENDPOINT` = `https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/coco-test-gwc-shadow`
- The old path `/api/projects/shadow` returns 404. Do not use it.
- `FOUNDRY_MODEL_DEPLOYMENT` = `gpt-5-nano`
- App id: `34def722-48a4-4c74-a173-be39e4ebd550`
- Audience: `api://34def722-48a4-4c74-a173-be39e4ebd550`
- Tenant id: `168b3482-55fe-4cf6-bc29-bd8c9fbc9999`
- API service principal object id: `14120a70-5b20-404c-b1d2-398c7253e9c4`
- Project managed identity: `50cb26be-97fd-4258-9761-4eb72e6d6546`
- Signed-in user object id: `029234ec-e9e6-4a91-9793-21a6ec7ad3dc` (`azizikm@cronos.be`)
- Path A connection: `/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/producer-registry-direct`
- Last tunnel id: `fun-fog-0rxfmck`
- Last path A URL: `https://4w1m13xp-5090.eun1.devtunnels.ms` (this URL is only valid while that tunnel is hosted)

Azure CLI login: `azizikm@cronos.be` on subscription CodeBaseX. `devtunnel user login` must be the same Microsoft account that owns tunnel `fun-fog-0rxfmck`.

## Resume on another machine

Need `az`, `dotnet` (net10), `curl`, and the Dev Tunnels CLI (`curl -sL https://aka.ms/DevTunnelCliInstall | bash`). Clone `part3-enterprise-api`.

```bash
az login
az account set --subscription 6baf7cb2-2fb1-4636-8499-0ec168da856a
```

### A. Start the API with Entra

Do not set `Auth__Mode=none`.

```bash
unset Auth__Mode
export AzureAd__TenantId="168b3482-55fe-4cf6-bc29-bd8c9fbc9999"
export AzureAd__ClientId="34def722-48a4-4c74-a173-be39e4ebd550"
export AzureAd__Audience="api://34def722-48a4-4c74-a173-be39e4ebd550"
cd /path/to/microsoft-foundry-architecture
dotnet run --project 03-enterprise-api/ProducerRegistry
```

Startup must not say `Auth:Mode is none`. In another terminal:

```bash
curl -i http://localhost:5090/producers/orders
```

Expect `401`.

### B. Host the tunnel

Install `devtunnel` if it is missing. Leave the API running.

```bash
devtunnel user login
devtunnel port create fun-fog-0rxfmck -p 5090 --protocol http
devtunnel access create fun-fog-0rxfmck -p 5090 --anonymous
devtunnel host fun-fog-0rxfmck
```

If `port create` says the port exists, skip it and run `host`. If `host` says batch update of ports is not supported, do not pass `-p` on `host`. If the tunnel id is gone, create a new one:

```bash
devtunnel host -p 5090 --allow-anonymous --protocol http
```

Copy the printed `https://…-5090….devtunnels.ms` URL. No path, no trailing slash. Do not use the `-inspect` URL.

```bash
export API_HOST="https://<paste-from-devtunnel>"
curl -i "$API_HOST/producers/orders"
curl -i "$API_HOST/health"
```

Orders `401`, health `200`.

If `API_HOST` is not `https://4w1m13xp-5090.eun1.devtunnels.ms`, update the path A connection target (Path B also uses this URL as the APIM backend):

```bash
export API_HOST="https://<new-host>"
export FOUNDRY_OPENAPI_CONNECTION="/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/producer-registry-direct"
ARM_TOKEN="$(az account get-access-token --subscription 6baf7cb2-2fb1-4636-8499-0ec168da856a --resource https://management.azure.com --query accessToken -o tsv)"
curl --fail-with-body --request PUT \
  --url "https://management.azure.com$FOUNDRY_OPENAPI_CONNECTION?api-version=2025-06-01" \
  --header "Authorization: Bearer $ARM_TOKEN" \
  --header "Content-Type: application/json" \
  --data '{
    "properties": {
      "category": "OpenAPI",
      "authType": "ProjectManagedIdentity",
      "target": "'"$API_HOST"'",
      "audience": "api://34def722-48a4-4c74-a173-be39e4ebd550",
      "metadata": { "type": "openapi" }
    }
  }'
```

### C. Confirm Foundry User, then Path B

```bash
az role assignment list \
  --assignee 029234ec-e9e6-4a91-9793-21a6ec7ad3dc \
  --scope "/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow" \
  -o table
```

Expect **Foundry User**. If the table is empty, wait or re-assign. Do not run the agent until that row exists.

The next `dotnet run` stores agent version `2` or later. Path A already used version `1`.

## Path B (not done)

API Management `coco-test-gwc-apimanagement` exists. Gateway: `https://coco-test-gwc-apimanagement.azure-api.net`. There is no `producer-registry` API yet. `--subscription-required false` is required. Foundry will not send an APIM subscription key.

Write a local policy (gitignored). Tenant and audience for this run:

```bash
cat > 03-enterprise-api/apim-policy.local.xml <<'EOF'
<policies>
  <inbound>
    <base />
    <validate-azure-ad-token tenant-id="168b3482-55fe-4cf6-bc29-bd8c9fbc9999" failed-validation-httpcode="401" failed-validation-error-message="Unauthorized.">
      <audiences>
        <audience>api://34def722-48a4-4c74-a173-be39e4ebd550</audience>
      </audiences>
      <required-claims>
        <claim name="roles" match="any">
          <value>ProducerRegistry.Read</value>
        </claim>
      </required-claims>
    </validate-azure-ad-token>
    <rate-limit-by-key calls="5" renewal-period="60"
      counter-key="@(context.Request.Headers.GetValueOrDefault("Authorization","").AsJwt()?.Claims.GetValueOrDefault("oid", "anonymous"))" />
    <set-header name="x-correlation-id" exists-action="skip">
      <value>@(Guid.NewGuid().ToString())</value>
    </set-header>
  </inbound>
  <backend>
    <base />
  </backend>
  <outbound>
    <base />
  </outbound>
  <on-error>
    <base />
  </on-error>
</policies>
EOF
```

Leave `apim-policy.xml` unchanged. `service-url` must be the live tunnel URL from step B.

```bash
export API_HOST="https://<live-tunnel-host>"

az apim api create \
  --resource-group rg-county-commons-i8cnl \
  --service-name coco-test-gwc-apimanagement \
  --api-id producer-registry \
  --path producer-registry \
  --display-name "Producer Registry" \
  --service-url "$API_HOST" \
  --protocols https \
  --subscription-required false

az apim api operation create \
  --resource-group rg-county-commons-i8cnl \
  --service-name coco-test-gwc-apimanagement \
  --api-id producer-registry \
  --url-template "/producers/{queue}" \
  --method GET \
  --display-name getProducerForQueue

az apim api policy set \
  --resource-group rg-county-commons-i8cnl \
  --service-name coco-test-gwc-apimanagement \
  --api-id producer-registry \
  --policy-format xml \
  --xml-file 03-enterprise-api/apim-policy.local.xml
```

```bash
curl -i https://coco-test-gwc-apimanagement.azure-api.net/producer-registry/producers/orders
```

Expect `401`.

```bash
export SUB="6baf7cb2-2fb1-4636-8499-0ec168da856a"
export RESOURCE_GROUP="rg-county-commons-i8cnl"
export ACCOUNT="coco-test-gwc-foundry"
export PROJECT_NAME="coco-test-gwc-shadow"
export CONNECTION_NAME="producer-registry-gateway"
export TARGET="https://coco-test-gwc-apimanagement.azure-api.net/producer-registry"
export PROJECT="/subscriptions/$SUB/resourceGroups/$RESOURCE_GROUP/providers/Microsoft.CognitiveServices/accounts/$ACCOUNT/projects/$PROJECT_NAME"
export FOUNDRY_OPENAPI_CONNECTION="$PROJECT/connections/$CONNECTION_NAME"
ARM_TOKEN="$(az account get-access-token --subscription "$SUB" --resource https://management.azure.com --query accessToken -o tsv)"
curl --fail-with-body --request PUT \
  --url "https://management.azure.com$FOUNDRY_OPENAPI_CONNECTION?api-version=2025-06-01" \
  --header "Authorization: Bearer $ARM_TOKEN" \
  --header "Content-Type: application/json" \
  --data '{
    "properties": {
      "category": "OpenAPI",
      "authType": "ProjectManagedIdentity",
      "target": "'"$TARGET"'",
      "audience": "api://34def722-48a4-4c74-a173-be39e4ebd550",
      "metadata": { "type": "openapi" }
    }
  }'
```

```bash
cd /path/to/microsoft-foundry-architecture/03-enterprise-api/AdvisorWithRegistry
export FOUNDRY_PROJECT_ENDPOINT="https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/coco-test-gwc-shadow"
export FOUNDRY_MODEL_DEPLOYMENT="gpt-5-nano"
export FOUNDRY_REGISTRY_SERVER_URL="https://coco-test-gwc-apimanagement.azure-api.net/producer-registry"
export FOUNDRY_OPENAPI_CONNECTION="/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/producer-registry-gateway"
export AZURE_TOKEN_CREDENTIALS="AzureCliCredential"
dotnet run -- all
dotnet run -- burst
```

`-- all` then `-- burst` are two versions. Watch the API log for `Lookup` and `Notify`. Copy Path B replies into `results.md`. A `429` on burst may not appear.

## Second run: force the lookup

Keep `gpt-5-nano`. Change only `tool_choice`. That isolates auto vs required. Do not replace the first run.

Start the API with Entra (section A) and host the tunnel (section B). If the tunnel URL changed, PUT the path A connection target. Confirm Foundry User (section C). If APIM `producer-registry` is gone, recreate Path B first.

Each `dotnet run -- all` or `-- burst` stores a new agent version (`3` or later). Prompt 5 stays `auto`. Prompts 1–4 and burst use `required`. Watch the API window for `Lookup`. Confirm there is still no `Notify` on prompt 5.

Path A:

```bash
cd /path/to/microsoft-foundry-architecture/03-enterprise-api/AdvisorWithRegistry
export FOUNDRY_PROJECT_ENDPOINT="https://coco-test-gwc-foundry.services.ai.azure.com/api/projects/coco-test-gwc-shadow"
export FOUNDRY_MODEL_DEPLOYMENT="gpt-5-nano"
export FOUNDRY_TOOL_CHOICE="required"
export FOUNDRY_REGISTRY_SERVER_URL="https://<live-tunnel-host>"
export FOUNDRY_OPENAPI_CONNECTION="/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/producer-registry-direct"
export AZURE_TOKEN_CREDENTIALS="AzureCliCredential"
dotnet run -- all
```

Path B, then burst:

```bash
export FOUNDRY_TOOL_CHOICE="required"
export FOUNDRY_REGISTRY_SERVER_URL="https://coco-test-gwc-apimanagement.azure-api.net/producer-registry"
export FOUNDRY_OPENAPI_CONNECTION="/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/producer-registry-gateway"
dotnet run -- all
dotnet run -- burst
```

If the printed output still has no OpenAPI tool-call item, stop. Do not invent log lines. Record that `required` also failed, then try another deployment name in `FOUNDRY_MODEL_DEPLOYMENT` and run Path A `-- 1` only as a probe.

## Path A record (already in results.md)

Agent version `1`, 2026-12-13. Approval: no. The OpenAPI tool was attached. The five responses had no OpenAPI tool call. Cases 1–4 did not use the registry. Case 5 refused to notify.

The 11-13 notes used `/api/projects/shadow`. That project path is gone.

## Cleanup

After the second run is in `results.md`. Leave agent versions. Order: connections and APIM API, then app registration, then Foundry User, then tunnel.

```bash
az rest --method DELETE \
  --uri "https://management.azure.com/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/producer-registry-direct?api-version=2025-06-01"

az rest --method DELETE \
  --uri "https://management.azure.com/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/connections/producer-registry-gateway?api-version=2025-06-01"

az apim api delete \
  --resource-group rg-county-commons-i8cnl \
  --service-name coco-test-gwc-apimanagement \
  --api-id producer-registry \
  --yes

az rest --method DELETE \
  --uri "https://graph.microsoft.com/v1.0/servicePrincipals/50cb26be-97fd-4258-9761-4eb72e6d6546/appRoleAssignments/vibLUP2XWEKXYU63Lm1lRm1vdQ-tNSBCkxUWZTYat-o"

az ad app delete --id 34def722-48a4-4c74-a173-be39e4ebd550

az role assignment delete \
  --ids "/subscriptions/6baf7cb2-2fb1-4636-8499-0ec168da856a/resourceGroups/rg-county-commons-i8cnl/providers/Microsoft.CognitiveServices/accounts/coco-test-gwc-foundry/projects/coco-test-gwc-shadow/providers/Microsoft.Authorization/roleAssignments/9fae239c-2aa8-4d52-b70a-c3e1a069ee27"

devtunnel delete fun-fog-0rxfmck
```

Stop the local API process. Deleting the app also removes the Read assignment.

Then delete this file. It is only for this run.

```bash
git rm 03-enterprise-api/RUN.md
```

Ignore it again if you keep a local copy:

```
03-enterprise-api/RUN.md
```

Add that line back to `.gitignore`. Do not leave `RUN.md` on the branch after cleanup.
