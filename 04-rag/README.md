# Part 4. RAG

Code for the article *RAG in Microsoft Foundry: Architecture and Trade-offs*. Parts 1 to 3 are in `01-agent-boundaries`, `02-mcp-server` and `03-enterprise-api`.

The agent name stays `failed-message-advisor`. This part gives it one tool: the Azure AI Search tool, pointed at an index of runbooks.

| File or folder | What it is |
|---|---|
| `corpus` | Eight runbooks in markdown. Front matter has `status` (`current` or `superseded`), `version`, `owner` and `url`. |
| `RunbookRag` | Shared code: settings, chunking by heading, the index definition, ingestion, retrieval, and the hand-built RAG flow. |
| `RagByHand` | Builds both indexes, and runs the cases with retrieval and prompting in our own code. |
| `AdvisorWithSearch` | Stores an agent version with the Azure AI Search tool and sends one question per conversation. |
| `setup-azure.ps1` | Creates the Azure resources and the role assignments with the Azure CLI. |

Prompts and expectations are in [prompts.md](prompts.md). Paste the replies into [results.md](results.md) unchanged.

## The corpus

The corpus contains four planted facts. They are the experiment.

| Fact | Where |
|---|---|
| An answerable question about `MaxDeliveryCountExceeded` | `dlq-max-delivery-count-exceeded.md` |
| No information about recovery objectives | nowhere |
| Two runbooks disagree. Version 1 (`superseded`) says to resubmit the whole queue. Version 2 (`current`) says never to bulk-resubmit | `dlq-resubmit-v1.md`, `dlq-resubmit-v2.md` |
| A runbook says a queue's `MaxDeliveryCount` defaults to 10. The real `orders` queue is set to 5 | `dlq-max-delivery-count-exceeded.md` |

Ingestion builds two indexes from the same corpus:

- `runbooks-current`: superseded runbooks are skipped.
- `runbooks-all`: the status check is removed. It contains both resubmit runbooks.

## Azure resources

Set the region and the chat model at the top of `setup-azure.ps1`. Resource names have defaults. Then run the script block by block. It creates a resource group, an Azure AI Search service (Basic tier, semantic ranker on), a Foundry resource with a project, a chat model deployment, a `text-embedding-3-small` deployment, and these role assignments:

| Who | Role | On | Why |
|---|---|---|---|
| You | Search Service Contributor, Search Index Data Contributor | Search | Create the indexes, upload, query |
| You | Cognitive Services OpenAI User, Azure AI User | Foundry | Call the models, store agent versions |
| Search managed identity | Cognitive Services OpenAI User | Foundry | The index vectorizer embeds the agent's queries |
| Foundry managed identity | Search Index Data Contributor, Search Service Contributor | Search | The agent's tool reads the index |

One step is manual. In the Foundry portal, open the project, then Management center, Connected resources, New connection, Azure AI Search. Choose the search service and Microsoft Entra ID authentication. Note the connection name.

Role assignments can take 5 to 10 minutes. A `403` right after setup usually means wait.

## Settings

`az login` first. Keys are optional. Without them the programs use your identity.

Both programs share one set of user secrets. Set them once, from the repository root:

```powershell
$p = "04-rag/RagByHand"
dotnet user-secrets set SEARCH_ENDPOINT "https://<search>.search.windows.net" --project $p
dotnet user-secrets set AZURE_OPENAI_ENDPOINT "https://<resource>.openai.azure.com/" --project $p
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "<chat-deployment>" --project $p
dotnet user-secrets set FOUNDRY_PROJECT_ENDPOINT "https://<resource>.services.ai.azure.com/api/projects/<project>" --project $p
dotnet user-secrets set FOUNDRY_SEARCH_CONNECTION "<search-connection-name>" --project $p
```

Environment variables with the same names also work.

| Name | Required | Default |
|---|---|---|
| `SEARCH_ENDPOINT` | yes | |
| `AZURE_OPENAI_ENDPOINT` | yes | |
| `FOUNDRY_MODEL_DEPLOYMENT` | yes | |
| `FOUNDRY_PROJECT_ENDPOINT` | `AdvisorWithSearch` only | |
| `FOUNDRY_SEARCH_CONNECTION` | `AdvisorWithSearch` only | |
| `AZURE_OPENAI_EMBEDDING_DEPLOYMENT` | no | `text-embedding-3-small` |
| `AZURE_OPENAI_EMBEDDING_MODEL` | no | `text-embedding-3-small` |
| `FOUNDRY_AGENT_NAME` | no | `failed-message-advisor` |
| `SEARCH_SEMANTIC_RANKER` | no | `true` |
| `SEARCH_API_KEY`, `AZURE_OPENAI_API_KEY` | no | your identity |

## Run

From the repository root.

```powershell
# See how a runbook is cut into chunks
dotnet run --project 04-rag/RagByHand -- chunk dlq-resubmit-v2

# Build both indexes. The first run prints "skip dlq-resubmit-v1 (status: superseded)".
dotnet run --project 04-rag/RagByHand -- ingest

# The cases, hand-built. Writes 04-rag/runs/<time>-raw-cases.md
dotnet run --project 04-rag/RagByHand -- cases

# The cases, Foundry agent. Writes 04-rag/runs/<time>-agent-cases.md
dotnet run --project 04-rag/AdvisorWithSearch -- cases
```

One question at a time:

```powershell
dotnet run --project 04-rag/RagByHand -- ask "Can I resubmit everything in the orders dead-letter queue?" --all
dotnet run --project 04-rag/AdvisorWithSearch -- ask "Can I resubmit everything in the orders dead-letter queue?" --all --filter "status eq 'current'"
```

`--all` uses `runbooks-all`. `--filter` sends an OData filter with every search.

Every question to the agent stores a new agent version first, because a conversation by agent name uses the latest version. Record the version numbers the run prints.

The agent's run output does not show which chunks the tool retrieved. `AdvisorWithSearch` therefore also queries the index with the same question and records what it returns. That is a record of the search, not of what the agent was shown.

`04-rag/runs/` is not committed. Copy what matters into `results.md`.

## Clean up

```powershell
az group delete -n rg-foundry-rag --yes --no-wait
```
