using System.Text;
using RunbookRag;

// RAG built by hand: every step is our own code.
//
//   dotnet run --project 04-rag/RagByHand -- chunk <runbook-id>      show how one runbook is cut
//   dotnet run --project 04-rag/RagByHand -- ingest                   build both indexes (current + all)
//   dotnet run --project 04-rag/RagByHand -- ask "<question>" [--all] [--filter "status eq 'current'"]
//   dotnet run --project 04-rag/RagByHand -- cases                    run the cases, save 04-rag/runs/

var settings = RagSettings.Load();
var clients = new Clients(settings);
var retriever = new Retriever(settings, clients);
var rag = new RawRag(retriever, clients);

var command = args.FirstOrDefault()?.ToLowerInvariant();
switch (command)
{
    case "chunk":
    {
        var id = args.ElementAtOrDefault(1) ?? "dlq-max-delivery-count-exceeded";
        var runbook = Runbook.Parse(Path.Combine(settings.CorpusPath, $"{id}.md"));
        foreach (var c in Chunker.SplitByHeading(runbook))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"── {c.Id}");
            Console.ResetColor();
            Console.WriteLine(c.Content);
            Console.WriteLine();
        }
        break;
    }

    case "ingest":
    {
        var ingestor = new Ingestor(settings, clients);
        await ingestor.RunAsync(settings.Search.CurrentIndex, includeSuperseded: false);
        await ingestor.RunAsync(settings.Search.AllIndex, includeSuperseded: true);
        break;
    }

    case "ask":
    {
        var question = args.ElementAtOrDefault(1) ?? throw new ArgumentException("Usage: ask \"<question>\" [--all] [--filter \"...\"]");
        var index = args.Contains("--all") ? settings.Search.AllIndex : settings.Search.CurrentIndex;
        var filterAt = Array.IndexOf(args, "--filter");
        var filter = filterAt > 0 ? args.ElementAtOrDefault(filterAt + 1) : null;

        Console.WriteLine($"Index: {index}{(filter is null ? "" : $"   filter: {filter}")}");
        var answer = await rag.AskAsync(index, question, filter);
        Report.PrintChunks(answer.Chunks);
        Report.PrintAnswer(answer.Answer);
        break;
    }

    case "cases":
    {
        var md = new StringBuilder($"# Cases, hand-built RAG, {DateTime.Now:yyyy-MM-dd HH:mm}\n\n");
        md.AppendLine($"Chat: `{settings.OpenAI.ChatDeployment}`, embeddings: `{settings.OpenAI.EmbeddingDeployment}`, top {settings.Search.TopK}, semantic ranker: {settings.Search.UseSemanticRanker}\n");
        foreach (var c in DemoCases.All)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"Case {c.Key}: {c.Name}");
            Console.ResetColor();
            Console.WriteLine($"Q: {c.Question}");
            var answer = await rag.AskAsync(DemoCases.IndexFor(c, settings), c.Question);
            Report.PrintChunks(answer.Chunks);
            Report.PrintAnswer(answer.Answer);
            md.Append(Report.ToMarkdown(c, answer, "hand-built"));
        }
        Console.WriteLine($"Saved: {Report.Save(settings, "raw-cases", md.ToString())}");
        break;
    }

    default:
        Console.WriteLine("Commands: chunk <runbook-id> | ingest | ask \"<question>\" [--all] [--filter \"...\"] | cases");
        break;
}
