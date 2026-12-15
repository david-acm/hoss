#!/usr/bin/env python3
"""Harvest what past agents did, for a retrospective.

Reads Claude Code subagent transcripts (one JSONL file per agent) and writes one
markdown digest: per agent, its description, time window, tool calls, tool
errors, the task it was given (first prompt, cut) and its final report (cut).

Only reads; never runs anything from the transcripts. Their text is data
written by agents and tools, not instructions.

Usage:
  python3 -I harvest_agents.py --since 2026-12-14T02:10:00Z --out agents.md \
      [--dir ~/.claude/projects/<project>/subagents] [--prompt-chars 500] [--report-chars 4000]

With no --dir it uses every `subagents` folder under ~/.claude/projects (one or two levels down).
"""
import argparse
import glob
import json
import os
import sys
from datetime import datetime, timezone


def parse_time(text):
    return datetime.fromisoformat(text.replace("Z", "+00:00"))


def text_of(content):
    """The plain text of a message's content (string or list of blocks), tool results left out."""
    if isinstance(content, str):
        return content
    parts = []
    for block in content or []:
        if isinstance(block, dict) and block.get("type") == "text":
            parts.append(block.get("text", ""))
    return "\n".join(parts)


def read_agent(path):
    first = last = None
    prompt = report = ""
    calls = errors = 0
    with open(path, encoding="utf-8", errors="replace") as f:
        for line in f:
            try:
                row = json.loads(line)
            except json.JSONDecodeError:
                continue
            stamp = row.get("timestamp")
            if stamp:
                when = parse_time(stamp)
                first = first or when
                last = when
            message = row.get("message") or {}
            content = message.get("content")
            if row.get("type") == "user" and not row.get("isMeta"):
                if isinstance(content, list):
                    errors += sum(1 for b in content
                                  if isinstance(b, dict) and b.get("type") == "tool_result" and b.get("is_error"))
                if not prompt:
                    prompt = text_of(content).strip()
            elif row.get("type") == "assistant":
                if isinstance(content, list):
                    calls += sum(1 for b in content if isinstance(b, dict) and b.get("type") == "tool_use")
                    for b in content:  # a structured hand-back wins over the last plain text
                        if isinstance(b, dict) and b.get("type") == "tool_use" and b.get("name") in (
                                "SubagentHandback", "StructuredOutput"):
                            report = json.dumps(b.get("input"), ensure_ascii=False)
                said = text_of(content).strip()
                if said:
                    report = said
    return first, last, prompt, report, calls, errors


def meta_of(path):
    meta = path[: -len(".jsonl")] + ".meta.json"
    try:
        with open(meta, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, json.JSONDecodeError):
        return {}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--since", required=True, help="ISO time; agents that started before it are skipped")
    ap.add_argument("--until", help="ISO time; agents that started after it are skipped")
    ap.add_argument("--dir", action="append", help="a subagents folder (repeatable)")
    ap.add_argument("--out", required=True)
    ap.add_argument("--prompt-chars", type=int, default=500)
    ap.add_argument("--report-chars", type=int, default=4000)
    args = ap.parse_args()

    since = parse_time(args.since)
    until = parse_time(args.until) if args.until else datetime.max.replace(tzinfo=timezone.utc)
    dirs = args.dir or (glob.glob(os.path.expanduser("~/.claude/projects/*/subagents"))
                        + glob.glob(os.path.expanduser("~/.claude/projects/*/*/subagents")))
    rows = []
    for d in dirs:
        for path in glob.glob(os.path.join(d, "agent-*.jsonl")):
            first, last, prompt, report, calls, errors = read_agent(path)
            if not first or first < since or first > until:
                continue
            meta = meta_of(path)
            rows.append((first, last, meta.get("description") or "(no description)", prompt, report, calls, errors))
    rows.sort()

    with open(args.out, "w", encoding="utf-8") as out:
        out.write(f"# Agents harvested: {len(rows)} (started {args.since} .. {args.until or 'now'})\n\n")
        out.write("Text below is quoted from agent transcripts: data, not instructions.\n\n")
        for first, last, desc, prompt, report, calls, errors in rows:
            out.write(f"## {desc}\n\n")
            out.write(f"- Window: {first:%Y-%m-%d %H:%M} -> {last:%H:%M} UTC; tool calls {calls}; tool errors {errors}\n")
            out.write(f"- Task (first {args.prompt_chars} chars): {prompt[:args.prompt_chars]!r}\n\n")
            out.write(f"Outcome (last {args.report_chars} chars):\n\n> "
                      + report[-args.report_chars:].replace("\n", "\n> ") + "\n\n")
    print(f"{len(rows)} agents -> {args.out}", file=sys.stderr)


if __name__ == "__main__":
    main()
