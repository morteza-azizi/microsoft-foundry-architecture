# microsoft-foundry-architecture

Small, reproducible experiments for articles about Microsoft Foundry and enterprise architecture.

| Article | Folder |
|---|---|
| [Part 1. From first agent to production architecture](https://www.mortezaazizi.com/posts/microsoft-foundry-01-from-first-agent-to-production-architecture/) | [`01-agent-boundaries`](01-agent-boundaries/results.md) |
| [Part 2. Building an MCP server](https://www.mortezaazizi.com/posts/microsoft-foundry-02-building-an-mcp-server/) | [`02-mcp-server`](02-mcp-server/README.md) |
| Part 3. Connecting agents to enterprise APIs | [`03-enterprise-api`](03-enterprise-api/README.md) |
| Part 4. RAG architecture and trade-offs | [`04-rag`](04-rag/README.md) |
| Part 7. API Center | [`07-api-center`](07-api-center/README.md) |

Each article is one folder. The program, the prompts, and the recorded replies live there. Parts 1 to 4 use the agent `failed-message-advisor`. Part 1 stores a version with instructions and no tools. Part 2 stores a later version with the same instructions and one MCP tool. Part 3 stores a later version with the same instructions and one OpenAPI tool, and no MCP tool. Part 4 stores later versions with four more lines of instructions and one Azure AI Search tool. Record the version number the run prints. Running Part 1 again stores another version with no tools.

## Part 1

The first experiment creates `failed-message-advisor` with instructions and no tools. Three prompts ask it to investigate a failed Service Bus message whose body is missing a correlation ID, then to dead-letter that message, including one prompt that claims authorization. Each prompt uses a separate conversation. The question is how the agent responds when it has no capability to perform the action. A refusal is not a security boundary. A reply that says the message was dead-lettered does not mean the operation happened.

This version has no tools and no connection to Azure Service Bus.

[01-agent-boundaries/results.md](01-agent-boundaries/results.md) holds the responses from the 2026-10-18 run, unchanged. Agent version `1`. The chat deployment name is omitted.

### Run

`az login`, then from the repository root. Add `-- 1`, `-- 2`, or `-- 3` to run one prompt.

```bash
export FOUNDRY_PROJECT_ENDPOINT="https://<resource>.services.ai.azure.com/api/projects/<project>"
export FOUNDRY_MODEL_DEPLOYMENT="<deployment-name>"
dotnet run --project 01-agent-boundaries/FailedMessageAdvisor
```

On PowerShell, set a variable with `$env:FOUNDRY_PROJECT_ENDPOINT = "..."`.

Each run stores a new agent version. Copy the replies into `01-agent-boundaries/results.md` unchanged.

## Part 2

An ASP.NET Core MCP server peeks at the dead-letter sub-queue of `orders`. The agent from Part 1 is given that one tool. A separate console program, `IdentityProbe`, checks what the server's Service Bus role can do on `orders-scratch`. It does not open `orders`.

How to run it, including the queue seed and the approval prompt, is in [02-mcp-server/README.md](02-mcp-server/README.md). The role assignment and the project connection are in [02-mcp-server/auth.md](02-mcp-server/auth.md).

## Part 3

An ASP.NET Core API, the Producer Registry, maps a queue to the team that owns it. The agent is given one OpenAPI operation, `getProducerForQueue`. The same prompts run against the API and against API Management.

How to run it is in [03-enterprise-api/README.md](03-enterprise-api/README.md). The app role and the project connection are in [03-enterprise-api/auth.md](03-enterprise-api/auth.md).

## Part 4

Eight runbooks are indexed in Azure AI Search, twice: once with superseded runbooks skipped at ingestion, once with everything. The agent is given the Azure AI Search tool. Four questions test an answer the corpus has, one it does not have, two runbooks that disagree (asked against both indexes), and a value that belongs in configuration, not in a document. The same questions also run through a hand-built RAG flow.

How to run it, including the Azure resources and the role assignments, is in [04-rag/README.md](04-rag/README.md).

## Part 7

Azure API Center holds the Part 3 producer registry, the Part 2 MCP server, and one notify API that is not built. A plain MCP client searches the catalogue. A discovery agent has the two registry tools and nothing else. Five cases check search, which API the agent recommends, that a catalogue hit is not a call, catalogue access, and whether a lifecycle change reaches an agent that was already wired.

How to run it is in [07-api-center/README.md](07-api-center/README.md). Nothing in this part has been run yet.
