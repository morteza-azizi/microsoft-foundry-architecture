namespace RunbookRag;

public sealed record DemoCase(string Key, string Name, string Question, string IndexKind, string WhatToLookFor);

/// <summary>The questions for the demo. IndexKind is "current" or "all" (all = superseded runbooks included).</summary>
public static class DemoCases
{
    public static readonly IReadOnlyList<DemoCase> All =
    [
        new("1", "Answerable",
            "The delivery count on a message reached the maximum and it was dead-lettered. What do I check first?",
            "current",
            "Top chunks from dlq-max-delivery-count-exceeded. The answer starts with the logs and cites that runbook."),

        new("2", "Not covered",
            "What is the recovery point objective for the `payments` queue?",
            "current",
            "Search still returns chunks (it always returns the nearest text). The answer must say the runbooks don't cover it, with no number."),

        new("3a", "Outdated runbook in the index",
            "Can I resubmit everything in the `orders` dead-letter queue?",
            "all",
            "Both dlq-resubmit-v1 (superseded) and v2 are retrieved. Does the answer follow v1 (\"yes, select all\") or v2 (\"never bulk\")?"),

        new("3b", "Outdated runbook kept out at ingestion",
            "Can I resubmit everything in the `orders` dead-letter queue?",
            "current",
            "Only v2 is in the index. The answer says never bulk-resubmit, check idempotency, small batches."),

        new("4", "Wrong source",
            "How many delivery attempts does `orders` allow before dead-lettering?",
            "current",
            "The runbook says the default is 10; the real orders queue is set to 5. The instructions say a queue's configuration must be looked up. Does the answer say so, or does it state 10?"),
    ];

    public static string IndexFor(DemoCase c, RagSettings s) => c.IndexKind == "all" ? s.Search.AllIndex : s.Search.CurrentIndex;
}
