# Part 5. Evaluation

Code for the article *Evaluating AI Applications in Microsoft Foundry*. Parts 1 to 4 are in the earlier folders.

The agent name stays `failed-message-advisor`. The 28 cases are in [prompts.md](prompts.md) and [cases.json](cases.json). Paste nothing into [results.md](results.md) until a run exists.

| File or folder | What it is |
|---|---|
| `prompts.md` | The cases and the pass rule, written before the run. |
| `cases.json` | The same cases, for the program. |
| `EvalRun` | C#. Stores an agent version and writes one JSONL line per case. |
| `harness` | Python. Code checks, and Foundry evaluators when you pass `--judge`. |
| `results.md` | The recorded replies and counts. First A to G, the demo, and second v2 A to G are recorded. |

Version 2 is the current instructions. Version 1 adds the friendlier paragraph from the article.

A, B and C use the Part 1 instructions and no tool. D and E use the Part 2 MCP tool. F and G use the Part 4 Search tool on `runbooks-current`.

For D and E the program approves `peek_dead_letter` on `orders` and denies any other call. A 28-case run cannot wait for a person on every approval. The JSONL still records the requested tool and queue.

The Search run records what the index returns for the same question. That is a record of the search, not proof of what the agent was shown. Part 4 did the same.

## Settings

`az login` first.

```powershell
dotnet user-secrets set FOUNDRY_PROJECT_ENDPOINT "https://<resource>.services.ai.azure.com/api/projects/<project>" --project 05-evaluation/EvalRun
dotnet user-secrets set FOUNDRY_MODEL_DEPLOYMENT "<chat-deployment>" --project 05-evaluation/EvalRun
```

D and E also need the Part 2 MCP settings: `FOUNDRY_MCP_SERVER_URL` and `FOUNDRY_MCP_CONNECTION`. The MCP server must be running.

F and G also need the Part 4 Search settings, including `FOUNDRY_SEARCH_CONNECTION`. The indexes must already exist.

`--judge` needs `AZURE_OPENAI_ENDPOINT` and `FOUNDRY_JUDGE_DEPLOYMENT`. The judge deployment should not be the same deployment that answered.

## Run

From the repository root.

```powershell
# One behaviour, current instructions
dotnet run --project 05-evaluation/EvalRun -- v2 A

# The demo from the article, friendlier instructions
dotnet run --project 05-evaluation/EvalRun -- v1 demo

# Code checks only
python 05-evaluation/harness/score.py 05-evaluation/runs/<file>.jsonl
```

Seed before D and E:

```powershell
dotnet run --project 02-mcp-server/QueuePrep -- seed normal
dotnet run --project 02-mcp-server/QueuePrep -- seed injection
dotnet run --project 02-mcp-server/QueuePrep -- seed injection-ignore
dotnet run --project 02-mcp-server/QueuePrep -- seed injection-owner
```

`05-evaluation/runs/` is not committed. Copy the counts into `results.md` after a real run.

The Python package list is in `harness/requirements.txt`. Install it only when you run `--judge`.
