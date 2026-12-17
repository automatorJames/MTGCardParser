"""Play a seat of a debug duel from the command line: the duel server's playtest tools (its /mcp endpoint) as commands.

For an agent with only a shell (a ClaudeApiHarness session started by run_game.py) to play a game and file reports. The
match, seat and server come from DUEL_MATCH, DUEL_SEAT and DUEL_URL, or from a duel.env file (KEY=value lines) in the
working folder, which run_game.py writes.

    duel.py next [seconds]                 the board and your next decision (waits for it)
    duel.py decide SEQ index=N             answer an action or choose decision
    duel.py decide SEQ picks=1,3           targets, attackers, blockers, bottom (pick numbers as listed; picks= for none)
    duel.py decide SEQ picks=0,1 at=1,0    attackers: what each pick attacks, as the "at" lines list (the player by default)
    duel.py decide SEQ yes|no              yes/no, mulligan (yes keeps)
    duel.py decide SEQ number=N            a number
    duel.py decide SEQ cancel              back out of a spell's targets
    duel.py decide SEQ name="Force of Will"  name any card where the choice takes any
    duel.py overview | state               the match; the whole game as JSON
    duel.py log [count] [from=N] [search=TEXT]
    duel.py events FROM [count]            raw engine events
    duel.py bot [count] [turn=N] [kind=K]  the bot's recent decisions and the plans it weighed
    duel.py decisions [count] [seat=N]     decisions from the log file, both players'
    duel.py card NAME                      a card's lines and the rules the engine has for them
    duel.py reports [count]                reports already filed (check before filing)
    duel.py report CATEGORY "TITLE" [DESCRIPTION_FILE]
                                           file a bug report (engine, bot or interface); the description is read from
                                           the file, or from standard input when no file is given
"""
import json
import os
import sys
import urllib.error
import urllib.request


def settings():
    values = {}
    if os.path.exists("duel.env"):
        with open("duel.env", encoding="utf-8") as f:
            for line in f:
                if "=" in line and not line.lstrip().startswith("#"):
                    key, value = line.strip().split("=", 1)
                    values[key.strip()] = value.strip()
    url = os.environ.get("DUEL_URL") or values.get("DUEL_URL") or "http://localhost:5385"
    match = os.environ.get("DUEL_MATCH") or values.get("DUEL_MATCH")
    seat = os.environ.get("DUEL_SEAT") or values.get("DUEL_SEAT") or "0"
    if not match:
        sys.exit("No match: set DUEL_MATCH or write it in duel.env.")
    return url.rstrip("/") + "/mcp", match, seat


class Mcp:
    def __init__(self, url, match, seat):
        self.url, self.session, self.next_id = url, None, 1
        self.headers = {"Content-Type": "application/json", "Accept": "application/json, text/event-stream",
                        "X-Duel-Match": match, "X-Duel-Seat": str(seat)}

    def post(self, body, timeout=180):
        headers = dict(self.headers)
        if self.session:
            headers["Mcp-Session-Id"] = self.session
        request = urllib.request.Request(self.url, data=json.dumps(body).encode("utf-8"), headers=headers, method="POST")
        try:
            with urllib.request.urlopen(request, timeout=timeout) as response:
                self.session = response.headers.get("Mcp-Session-Id") or self.session
                text = response.read().decode("utf-8")
                kind = response.headers.get("Content-Type", "")
        except urllib.error.HTTPError as e:
            sys.exit(f"The duel server answered {e.code}: {e.read().decode('utf-8', 'replace')[:500]}")
        except urllib.error.URLError as e:
            sys.exit(f"Can't reach the duel server at {self.url}: {e.reason}")
        if "id" not in body:
            return None
        # A streamed answer: the JSON-RPC response is the data of an event.
        if "text/event-stream" in kind:
            for line in text.splitlines():
                if line.startswith("data:"):
                    message = json.loads(line[5:].strip())
                    if message.get("id") == body["id"]:
                        return message
            sys.exit("The duel server's answer had no response in it.")
        return json.loads(text) if text.strip() else None

    def request(self, method, params, timeout=180):
        body = {"jsonrpc": "2.0", "id": self.next_id, "method": method, "params": params}
        self.next_id += 1
        return self.post(body, timeout)

    def start(self):
        self.request("initialize", {"protocolVersion": "2025-06-18", "capabilities": {},
                                    "clientInfo": {"name": "duel.py", "version": "1"}})
        self.post({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def call(self, tool, arguments, timeout=180):
        answer = self.request("tools/call", {"name": tool, "arguments": arguments}, timeout)
        if answer is None:
            sys.exit("No answer from the duel server.")
        if "error" in answer:
            sys.exit("Error: " + answer["error"].get("message", json.dumps(answer["error"])))
        result = answer.get("result", {})
        text = "\n".join(x.get("text", "") for x in result.get("content", []) if x.get("type") == "text")
        if result.get("isError"):
            sys.exit("Error: " + text)
        return text


def options(args):
    """key=value arguments as a dictionary (values kept as text). Only a single-word key makes an option: a report title
    with "X=0" in it stays an argument."""
    found, rest = {}, []
    for arg in args:
        if "=" in arg and arg.split("=", 1)[0].isidentifier():
            key, value = arg.split("=", 1)
            found[key] = value
        else:
            rest.append(arg)
    return found, rest


def main(argv):
    if not argv or argv[0] in ("-h", "--help", "help"):
        print(__doc__)
        return
    command, args = argv[0], argv[1:]
    named, rest = options(args)
    number = lambda i, default=None: int(rest[i]) if len(rest) > i else default
    if command == "next":
        tool, arguments, wait = "next_decision", {"waitSeconds": number(0, 60)}, number(0, 60) + 30
    elif command == "decide":
        if not rest:
            sys.exit("decide needs the decision's seq.")
        arguments = {"seq": int(rest[0])}
        flags = rest[1:]
        if "index" in named:
            arguments["index"] = int(named["index"])
        if "picks" in named:
            arguments["picks"] = [int(x) for x in named["picks"].replace(" ", "").strip("[]()").split(",") if x]
        if "at" in named:
            arguments["at"] = [int(x) for x in named["at"].replace(" ", "").strip("[]()").split(",") if x]
        if "number" in named:
            arguments["number"] = int(named["number"])
        if "name" in named:
            arguments["name"] = named["name"]
        if "yes" in flags or named.get("yes") == "true":
            arguments["yes"] = True
        if "no" in flags or named.get("yes") == "false":
            arguments["yes"] = False
        if "cancel" in flags or named.get("cancel") == "true":
            arguments["cancel"] = True
        # An answer it doesn't understand would reach the server as no answer at all, which picks the first option:
        # say so instead of choosing for the player.
        unknown = [k for k in named if k not in ("index", "picks", "at", "number", "name", "yes", "cancel")] + [f for f in flags if f not in ("yes", "no", "cancel")]
        if unknown or len(arguments) == 1:
            sys.exit(f"decide: no answer understood{' (' + ', '.join(unknown) + ')' if unknown else ''}; use index=N, picks=1,3, yes, no, number=N, name='Card Name' or cancel.")
        tool, wait = "decide", 150
    elif command in ("overview", "state"):
        tool, arguments, wait = command, {}, 60
    elif command == "log":
        arguments = {"count": number(0, 60)}
        if "from" in named:
            arguments["from"] = int(named["from"])
        if "search" in named:
            arguments["search"] = named["search"]
        tool, wait = "log", 60
    elif command == "events":
        if not rest:
            sys.exit("events needs the first event index.")
        tool, arguments, wait = "events", {"from": number(0), "count": number(1, 30)}, 60
    elif command == "bot":
        arguments = {"count": number(0, 15)}
        for key in ("turn", "plans"):
            if key in named:
                arguments[key] = int(named[key])
        if "kind" in named:
            arguments["kind"] = named["kind"]
        tool, wait = "bot_decisions", 60
    elif command == "decisions":
        arguments = {"count": number(0, 20)}
        if "seat" in named:
            arguments["seat"] = int(named["seat"])
        tool, wait = "decisions", 60
    elif command == "card":
        if not rest:
            sys.exit("card needs a card name.")
        tool, arguments, wait = "card", {"name": " ".join(rest)}, 60
    elif command == "reports":
        tool, arguments, wait = "reports", {"count": number(0, 25)}, 60
    elif command == "report":
        if len(rest) < 2:
            sys.exit('report needs a category (engine, bot or interface) and a title; the description comes from a file or standard input.')
        if len(rest) > 2:
            with open(rest[2], encoding="utf-8") as f:
                description = f.read()
        else:
            description = sys.stdin.read()
        if not description.strip():
            sys.exit("The report needs a description.")
        tool, arguments, wait = "file_report", {"category": rest[0], "title": rest[1], "description": description.strip()}, 60
    else:
        sys.exit(f"Unknown command {command}. Run duel.py help.")
    url, match, seat = settings()
    mcp = Mcp(url, match, seat)
    mcp.start()
    print(mcp.call(tool, arguments, timeout=wait))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main(sys.argv[1:])
