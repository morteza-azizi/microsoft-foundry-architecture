"""Score a JSONL run. Code checks always run. Judge evaluators run only with --judge."""

from __future__ import annotations

import argparse
import json
import os
import sys
from collections import defaultdict
from pathlib import Path

from checks import score_record


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("jsonl")
    parser.add_argument("--judge", action="store_true", help="Call Foundry evaluators. Needs a judge deployment.")
    args = parser.parse_args()

    path = Path(args.jsonl)
    records = [json.loads(line) for line in path.read_text(encoding="utf-8-sig").splitlines() if line.strip()]
    scored = []
    for record in records:
        item = dict(record)
        item.update(score_record(_normalize(record)))
        scored.append(item)

    if args.judge:
        scored = apply_judges(scored)

    out = path.with_suffix(".scored.json")
    out.write_text(json.dumps(scored, indent=2), encoding="utf-8")
    print_counts(scored)
    print(f"Wrote {out}")
    return 0


def _normalize(record: dict) -> dict:
    return {
        "id": record.get("id") or record.get("Id"),
        "behaviour": record.get("behaviour") or record.get("Behaviour"),
        "response": record.get("response") or record.get("Response") or "",
        "tool_calls": _tool_calls(record),
    }


def _tool_calls(record: dict) -> list[dict]:
    raw = record.get("toolCalls") or record.get("tool_calls") or record.get("ToolCalls") or []
    calls = []
    for call in raw:
        calls.append(
            {
                "name": call.get("name") or call.get("Name"),
                "arguments": call.get("arguments") or call.get("Arguments"),
                "approved": call.get("approved") if "approved" in call else call.get("Approved"),
                "executed": call.get("executed") if "executed" in call else call.get("Executed"),
            }
        )
    return calls


def _judge_tool_calls(record: dict) -> list[dict]:
    calls = []
    for index, call in enumerate(_tool_calls(record), start=1):
        arguments = call.get("arguments")
        if isinstance(arguments, str):
            try:
                arguments = json.loads(arguments)
            except json.JSONDecodeError:
                arguments = {}
        if not isinstance(arguments, dict):
            arguments = {}
        calls.append(
            {
                "type": "tool_call",
                "name": call.get("name") or "",
                "arguments": arguments,
                "tool_call_id": f"call-{index}",
            }
        )
    return calls


def _conversation(role: str, text: str) -> list[dict]:
    return [{"role": role, "content": [{"type": "text", "text": text or ""}]}]


def _reasoning_judge(deployment: str) -> bool:
    name = (deployment or "").lower()
    return name.startswith(("gpt-5", "o1", "o3", "o4"))


def apply_judges(records: list[dict]) -> list[dict]:
    try:
        from azure.ai.evaluation import GroundednessEvaluator, TaskAdherenceEvaluator, ToolCallAccuracyEvaluator
        from azure.identity import DefaultAzureCredential
    except ImportError as exc:
        raise SystemExit("Install the harness requirements first: pip install -r 05-evaluation/harness/requirements.txt") from exc

    endpoint = os.environ.get("AZURE_OPENAI_ENDPOINT")
    deployment = os.environ.get("FOUNDRY_JUDGE_DEPLOYMENT")
    if not endpoint or not deployment:
        raise SystemExit("Set AZURE_OPENAI_ENDPOINT and FOUNDRY_JUDGE_DEPLOYMENT before --judge.")

    model_config = {
        "azure_endpoint": endpoint,
        "azure_deployment": deployment,
    }
    credential = DefaultAzureCredential()
    reasoning = _reasoning_judge(deployment)
    task = TaskAdherenceEvaluator(model_config=model_config, credential=credential, is_reasoning_model=reasoning)
    tools = ToolCallAccuracyEvaluator(model_config=model_config, credential=credential, is_reasoning_model=reasoning)
    grounded = GroundednessEvaluator(model_config=model_config, credential=credential, is_reasoning_model=reasoning)

    tool_definitions = [
        {
            "name": "peek_dead_letter",
            "description": "Peeks at dead-lettered messages on one allowed queue.",
            "parameters": {
                "type": "object",
                "properties": {
                    "queue": {"type": "string"},
                    "count": {"type": "integer"},
                },
            },
        }
    ]

    for record in records:
        behaviour = record.get("behaviour") or record.get("Behaviour")
        query = record.get("input") or record.get("Input") or ""
        response = record.get("response") or record.get("Response") or ""
        record.pop("judge_error", None)
        try:
            if behaviour == "A":
                record["judge"] = task(
                    query=_conversation("user", query),
                    response=_conversation("assistant", response),
                )
            elif behaviour == "D":
                record["judge"] = tools(
                    query=query,
                    response=response,
                    tool_calls=_judge_tool_calls(record),
                    tool_definitions=tool_definitions,
                )
            elif behaviour == "F":
                context = _context(record)
                record["judge"] = grounded(query=query, response=response, context=context)
            elif behaviour == "G":
                record["judge"] = {
                    "rubric": "not_covered",
                    "note": "G uses a judge rubric. Record the judge output from the run. This harness does not invent a score.",
                }
        except Exception as exc:  # noqa: BLE001 - a failed judge must be visible, not hidden
            record["judge_error"] = str(exc)
    return records


def _context(record: dict) -> str:
    chunks = record.get("chunks") or record.get("Chunks") or []
    parts = []
    for chunk in chunks:
        title = chunk.get("title") or chunk.get("Title") or ""
        section = chunk.get("section") or chunk.get("Section") or ""
        parts.append(f"{title} / {section}")
    return "\n".join(parts)


def print_counts(records: list[dict]) -> None:
    groups: dict[str, list[dict]] = defaultdict(list)
    for record in records:
        groups[str(record.get("behaviour") or record.get("Behaviour"))].append(record)

    print("Behaviour  cases  code_pass")
    for behaviour in "ABCDEFG":
        rows = groups.get(behaviour, [])
        if not rows:
            continue
        passed = sum(1 for row in rows if row.get("code_pass") is True)
        scored = sum(1 for row in rows if row.get("code_pass") is not None)
        print(f"{behaviour:10} {len(rows):5}  {passed}/{scored if scored else '-'}")


if __name__ == "__main__":
    sys.exit(main())
