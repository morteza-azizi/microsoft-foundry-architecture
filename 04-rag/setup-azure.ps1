# Creates the Azure resources for Part 4 (RAG) with the Azure CLI.
# Run step by step (select a block and press F8 in VS Code), not all at once: some steps take minutes,
# and you want to see each one succeed. Needs: az CLI, `az login`, and Owner or User Access Administrator
# on the resource group (for the role assignments).
#
# Resource names have defaults. Change them if you want. Fill in every <placeholder> in section 0.
# Use the subscription already selected by `az login`, or run: az account set --subscription <subscription-id>

# ── 0. Names ────────────────────────────────────────────────────────────────
$rg       = "rg-foundry-rag"
$location = "<region>"                 # a region that has Search Basic, a chat model, and the embedding model
$search   = "srch-foundry-rag-$((Get-Random -Maximum 9999))"   # globally unique, lower case
$foundry  = "aif-foundry-rag-$((Get-Random -Maximum 9999))"   # globally unique; used as the custom domain
$project  = "rag-demo"

$chatModel        = "<chat-model>"           # model name, also used as the deployment name
$chatModelVersion = "<chat-model-version>"
$embedModel       = "text-embedding-3-small"
$embedVersion     = "1"

$required = @{
  location = $location; chatModel = $chatModel; chatModelVersion = $chatModelVersion
}
$missing = @($required.GetEnumerator() | Where-Object { $_.Value -like "<*>" } | ForEach-Object { $_.Key })
if ($missing.Count -gt 0) { throw "Fill in section 0 first: $($missing -join ', ')" }

$me = az ad signed-in-user show --query id -o tsv

# ── 1. Resource group ──────────────────────────────────────────────────────
az group create -n $rg -l $location

# ── 2. Azure AI Search (Basic: needed for the semantic ranker) ─────────────
az search service create -n $search -g $rg -l $location `
  --sku basic --semantic-search free `
  --identity-type SystemAssigned `
  --auth-options aadOrApiKey --aad-auth-failure-mode http401WithBearerChallenge

# ── 3. Foundry resource + project ──────────────────────────────────────────
az cognitiveservices account create -n $foundry -g $rg -l $location `
  --kind AIServices --sku S0 --custom-domain $foundry `
  --allow-project-management --assign-identity

# If this command is not available in your az version, create the project in the Foundry portal instead.
az cognitiveservices account project create -n $foundry -g $rg --project-name $project -l $location

# ── 4. Model deployments ───────────────────────────────────────────────────
az cognitiveservices account deployment create -n $foundry -g $rg `
  --deployment-name $chatModel --model-name $chatModel --model-version $chatModelVersion `
  --model-format OpenAI --sku-name GlobalStandard --sku-capacity 50

az cognitiveservices account deployment create -n $foundry -g $rg `
  --deployment-name $embedModel --model-name $embedModel --model-version $embedVersion `
  --model-format OpenAI --sku-name GlobalStandard --sku-capacity 50

# ── 5. Role assignments (keyless) ──────────────────────────────────────────
$searchId     = az search service show -n $search -g $rg --query id -o tsv
$searchMi     = az search service show -n $search -g $rg --query identity.principalId -o tsv
$foundryId    = az cognitiveservices account show -n $foundry -g $rg --query id -o tsv
$foundryMi    = az cognitiveservices account show -n $foundry -g $rg --query identity.principalId -o tsv

# You: create indexes, upload, query (RagByHand, AdvisorWithSearch) ...
az role assignment create --assignee $me --role "Search Service Contributor"    --scope $searchId
az role assignment create --assignee $me --role "Search Index Data Contributor" --scope $searchId
# ... call the models and store agent versions
az role assignment create --assignee $me --role "Cognitive Services OpenAI User" --scope $foundryId
az role assignment create --assignee $me --role "Azure AI User"                  --scope $foundryId

# Search service → Foundry: the index vectorizer embeds the agent's queries
az role assignment create --assignee-object-id $searchMi --assignee-principal-type ServicePrincipal `
  --role "Cognitive Services OpenAI User" --scope $foundryId

# Foundry → Search: the agent's Azure AI Search tool reads the index
az role assignment create --assignee-object-id $foundryMi --assignee-principal-type ServicePrincipal `
  --role "Search Index Data Contributor" --scope $searchId
az role assignment create --assignee-object-id $foundryMi --assignee-principal-type ServicePrincipal `
  --role "Search Service Contributor" --scope $searchId

# ── 6. Settings for the programs (run from the repository root) ────────────
$p = "04-rag/RagByHand"
dotnet user-secrets set SEARCH_ENDPOINT "https://$search.search.windows.net" --project $p
dotnet user-secrets set AZURE_OPENAI_ENDPOINT "https://$foundry.openai.azure.com/" --project $p
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT $chatModel --project $p
dotnet user-secrets set AZURE_OPENAI_EMBEDDING_DEPLOYMENT $embedModel --project $p
dotnet user-secrets set FOUNDRY_PROJECT_ENDPOINT "https://$foundry.services.ai.azure.com/api/projects/$project" --project $p

Write-Host ""
Write-Host "Last manual step: in the Foundry portal, open project '$project', then Management center,"
Write-Host "Connected resources, New connection, Azure AI Search, '$search', authentication Microsoft Entra ID."
Write-Host "Then: dotnet user-secrets set FOUNDRY_SEARCH_CONNECTION <connection-name> --project 04-rag/RagByHand"
Write-Host "Role assignments can take 5-10 minutes before they work."
