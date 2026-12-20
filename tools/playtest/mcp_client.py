"""A minimal MCP client over streamable HTTP (JSON-RPC POSTs, plain JSON or server-sent-event answers), standard library only.

The duel server's tools (its /mcp endpoint) are the single source of truth for the playtest protocol (PROTOCOL.md): the
`duel` command line and the API-loop adapters both go through this client, listing the tools from the server rather than
keeping their own copy.

    client = Mcp("http://localhost:5385/mcp", match="abc", seat=0, role="play")
    client.start()
    tools = client.list_tools()
    text, is_error = client.call("next_decision", {"waitSeconds": 60})
"""
import json
import os
import urllib.error
import urllib.parse
import urllib.request


class McpError(Exception):
    pass


class Mcp:
    def __init__(self, url, match=None, seat=None, role=None, timeout=180):
        self.url, self.session, self.next_id, self.timeout = url, None, 1, timeout
        self.headers = {"Content-Type": "application/json", "Accept": "application/json, text/event-stream"}
        if match:
            self.headers["X-Duel-Match"] = str(match)
        if seat is not None:
            self.headers["X-Duel-Seat"] = str(seat)
        if role:
            self.headers["X-Duel-Role"] = role

    def post(self, body, timeout=None):
        headers = dict(self.headers)
        if self.session:
            headers["Mcp-Session-Id"] = self.session
        request = urllib.request.Request(self.url, data=json.dumps(body).encode("utf-8"), headers=headers, method="POST")
        try:
            with urllib.request.urlopen(request, timeout=timeout or self.timeout) as response:
                self.session = response.headers.get("Mcp-Session-Id") or self.session
                text = response.read().decode("utf-8")
                kind = response.headers.get("Content-Type", "")
        except urllib.error.HTTPError as e:
            raise McpError(f"The server answered {e.code}: {e.read().decode('utf-8', 'replace')[:500]}")
        except urllib.error.URLError as e:
            raise McpError(f"Can't reach {self.url}: {e.reason}")
        if "id" not in body:
            return None
        # A streamed answer: the JSON-RPC response is the data of an event.
        if "text/event-stream" in kind:
            for line in text.splitlines():
                if line.startswith("data:"):
                    message = json.loads(line[5:].strip())
                    if message.get("id") == body["id"]:
                        return message
            raise McpError("The server's answer had no response in it.")
        return json.loads(text) if text.strip() else None

    def request(self, method, params, timeout=None):
        body = {"jsonrpc": "2.0", "id": self.next_id, "method": method, "params": params}
        self.next_id += 1
        answer = self.post(body, timeout)
        if answer is None:
            raise McpError("No answer from the server.")
        if "error" in answer:
            raise McpError(answer["error"].get("message", json.dumps(answer["error"])))
        return answer.get("result", {})

    def start(self):
        self.request("initialize", {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "playtest", "version": "2"}})
        self.post({"jsonrpc": "2.0", "method": "notifications/initialized"})
        return self

    def list_tools(self):
        return self.request("tools/list", {}).get("tools", [])

    def call(self, tool, arguments, timeout=None):
        """The tool's text and whether it's an error (a tool's own refusal, as the model should see it)."""
        try:
            result = self.request("tools/call", {"name": tool, "arguments": arguments}, timeout)
        except McpError as e:
            return f"Error: {e}", True
        text = "\n".join(x.get("text", "") for x in result.get("content", []) if x.get("type") == "text")
        return text, bool(result.get("isError"))


def read_env(folder="."):
    """KEY=value lines of duel.env in the folder (or the one named by DUEL_ENV), overridden by the environment."""
    values = {}
    path = os.environ.get("DUEL_ENV") or os.path.join(folder, "duel.env")
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            for line in f:
                if "=" in line and not line.lstrip().startswith("#"):
                    key, value = line.strip().split("=", 1)
                    values[key.strip()] = value.strip()
    for key in ("DUEL_URL", "DUEL_MATCH", "DUEL_SEAT", "DUEL_ROLE"):
        if os.environ.get(key):
            values[key] = os.environ[key]
    return values


def url_for(base, match, seat, role):
    """The MCP URL with the match, seat and role in its query, for clients that can't send headers."""
    query = urllib.parse.urlencode({k: v for k, v in (("match", match), ("seat", seat), ("role", role)) if v is not None})
    return f"{base.rstrip('/')}/mcp?{query}"
