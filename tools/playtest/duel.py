"""The duel server's playtest tools (its /mcp endpoint) as a command line, for agents with only a shell.

A thin generic MCP client: the commands are the server's tools, listed live from it, so this can't drift from the
protocol (PROTOCOL.md). The match, seat, role and server come from DUEL_URL, DUEL_MATCH, DUEL_SEAT and DUEL_ROLE, or
from duel.env (KEY=value lines) in the working folder, which tools/playtest/playtest.py writes.

    duel help                       the tools your role has, one line each
    duel help TOOL                  a tool's description and arguments
    duel TOOL [VALUE ...] [name=value ...]
        Bare values fill the tool's arguments in order (the last text argument takes the rest: `duel card Lightning Bolt`);
        name=value sets one by name. Lists are comma-separated (picks=0,2; picks= for none); a bare yes/no/cancel/full
        sets that switch; name=@FILE reads the value from a file.
    Short names: next (next_decision), bot (bot_decisions), report (file_report).

    duel next                       your next decision (what changed, then the options)
    duel decide 12 index=3          answer decision 12
    duel decide 14 picks=0,2        targets / attackers / blockers
    duel note "Bolt dealt 2, not 3" logIndex=345
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mcp_client import Mcp, McpError, read_env  # noqa: E402

ALIASES = {"next": "next_decision", "bot": "bot_decisions", "report": "file_report"}


def coerce(value, schema, name):
    kind = schema.get("type")
    if isinstance(kind, list):
        kind = next((k for k in kind if k != "null"), "string")
    if value.startswith("@") and kind == "string" and os.path.exists(value[1:]):
        with open(value[1:], encoding="utf-8") as f:
            return f.read().strip()
    if kind == "integer":
        try:
            return int(value)
        except ValueError:
            sys.exit(f"{name} takes a whole number, not {value!r}.")
    if kind == "number":
        return float(value)
    if kind == "boolean":
        if value.lower() in ("true", "yes", "1", "y"):
            return True
        if value.lower() in ("false", "no", "0", "n"):
            return False
        sys.exit(f"{name} takes true or false, not {value!r}.")
    if kind == "array":
        items = [x for x in value.replace(" ", "").strip("[]()").split(",") if x != ""]
        inner = schema.get("items", {}).get("type")
        return [int(x) for x in items] if inner == "integer" else items
    return value


def arguments_for(tool, words):
    properties = tool.get("inputSchema", {}).get("properties", {})
    required = tool.get("inputSchema", {}).get("required", [])
    order = required + [p for p in properties if p not in required]
    named, bare = {}, []
    for word in words:
        key = word.split("=", 1)[0] if "=" in word else None
        if key in properties:
            named[key] = word.split("=", 1)[1]
        elif word in ("yes", "no") and "yes" in properties and properties["yes"].get("type") != "string":
            named["yes"] = "true" if word == "yes" else "false"
        elif word in properties and _kind(properties[word]) == "boolean":
            named[word] = "true"
        else:
            bare.append(word)
    free = [p for p in order if p not in named]
    while bare and free:
        name = free.pop(0)
        # The last text argument takes the rest of the words (a card name, a note).
        if _kind(properties[name]) == "string" and not [p for p in free if p in required]:
            later = [p for p in free if _kind(properties[p]) != "string"]
            take = len(bare) - min(len(later), sum(1 for w in bare if w.lstrip("-").isdigit()))
            named[name] = " ".join(bare[:max(1, take)])
            bare = bare[max(1, take):]
        else:
            named[name] = bare.pop(0)
    if bare:
        sys.exit(f"{tool['name']}: don't know what {' '.join(bare)!r} is for. Run: duel help {tool['name']}")
    missing = [p for p in required if p not in named]
    if missing:
        sys.exit(f"{tool['name']} needs {', '.join(missing)}. Run: duel help {tool['name']}")
    return {k: coerce(v, properties[k], k) for k, v in named.items()}


def _kind(schema):
    kind = schema.get("type")
    return next((k for k in kind if k != "null"), "string") if isinstance(kind, list) else kind


def describe(tool):
    lines = [f"{tool['name']}: {tool.get('description', '')}"]
    properties = tool.get("inputSchema", {}).get("properties", {})
    required = tool.get("inputSchema", {}).get("required", [])
    for name, schema in properties.items():
        lines.append(f"  {name} ({_kind(schema)}{', required' if name in required else ''}): {schema.get('description', '')}")
    return "\n".join(lines)


def main(argv):
    env = read_env()
    url = (env.get("DUEL_URL") or "http://localhost:5385").rstrip("/") + "/mcp"
    if not env.get("DUEL_MATCH"):
        sys.exit("No match: set DUEL_MATCH or write it in duel.env.")
    client = Mcp(url, env.get("DUEL_MATCH"), env.get("DUEL_SEAT", "0"), env.get("DUEL_ROLE") or None)
    try:
        client.start()
        tools = {t["name"]: t for t in client.list_tools()}
    except McpError as e:
        sys.exit(str(e))
    if not argv or argv[0] in ("-h", "--help", "help"):
        if len(argv) > 1:
            name = ALIASES.get(argv[1], argv[1])
            print(describe(tools[name]) if name in tools else f"No tool {argv[1]}. Tools: {', '.join(tools)}")
            return 0
        print(__doc__.split("\n\n")[0])
        for tool in tools.values():
            print(f"  {tool['name']}: {tool.get('description', '').split('. ')[0].rstrip('.')}.")
        print("duel help TOOL for one tool's arguments.")
        return 0
    name, words = ALIASES.get(argv[0], argv[0]), argv[1:]
    if name not in tools:
        sys.exit(f"No tool {argv[0]} for this role. Tools: {', '.join(tools)}")
    # The old filing form: report CATEGORY "TITLE" [DESCRIPTION_FILE].
    if name == "file_report" and len(words) >= 2 and "=" not in words[0] and words[0] in ("engine", "bot", "interface"):
        words = [f"category={words[0]}", f"title={words[1]}"] + ([f"description=@{words[2]}"] if len(words) > 2 and "=" not in words[2] else []) + [w for w in words[2:] if "=" in w]
    arguments = arguments_for(tools[name], words)
    wait = 200 if name in ("next_decision", "decide") else 120
    text, failed = client.call(name, arguments, timeout=wait)
    print(text)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
