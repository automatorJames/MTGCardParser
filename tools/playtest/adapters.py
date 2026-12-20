"""Agent adapters for the playtest runner: each takes a Task (play or audit one game with the duel tools) and runs it on
one kind of agent, returning a Result with what it said and what it used. The runner doesn't know which agent it has.

Two ways to reach the tools, both the same protocol (PROTOCOL.md):
- MCP: the agent connects to the duel server's /mcp endpoint itself (Claude Code, Codex, Antigravity) or through this
  module's own loop (the OpenAI-compatible adapter, for DeepSeek and the like).
- CLI: the agent has a shell and runs `./duel TOOL ...` in its working folder (ClaudeApiHarness, which has bash only).

    adapter = make("claude-code")
    ok, why = adapter.available()
    result = adapter.run(task)
"""
import dataclasses
import glob
import json
import os
import shutil
import subprocess
import sys
import time
import urllib.error
import urllib.request

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mcp_client import Mcp, McpError  # noqa: E402


@dataclasses.dataclass
class Task:
    role: str                  # "play" or "audit"
    folder: str                # the agent's working folder (duel.env, duel, mcp.json are there)
    system: str                # the role's instructions
    prompt: str                # the first message
    mcp_base: str              # http://host:port/mcp
    match: str
    seat: int
    model: str = None
    effort: str = None
    max_turns: int = 400
    timeout: int = 3600        # seconds
    log: callable = print      # progress lines

    @property
    def headers(self):
        return {"X-Duel-Match": self.match, "X-Duel-Seat": str(self.seat), "X-Duel-Role": self.role}

    @property
    def mcp_url(self):
        """The endpoint with the match, seat and role in the query, for agents that can't send headers."""
        return f"{self.mcp_base}?match={self.match}&seat={self.seat}&role={self.role}"


@dataclasses.dataclass
class Result:
    status: str = "ok"         # ok, error, unavailable
    text: str = ""
    input_tokens: int = 0      # uncached input
    cache_read_tokens: int = 0
    cache_write_tokens: int = 0
    output_tokens: int = 0
    cost_usd: float = None     # what the platform said it cost (None: it didn't say; the dashboard estimates from the tokens)
    model: str = None          # the model the platform says it ran on, when it says (Claude Code's modelUsage)
    turns: int = 0
    seconds: float = 0
    error: str = None

    @property
    def total_input(self):
        return self.input_tokens + self.cache_read_tokens + self.cache_write_tokens


CLI_HINT = ("The duel tools are commands in your working folder: run `./duel help` once to list them, then e.g. `./duel next`, "
            "`./duel decide 12 index=3`, `./duel decide 14 picks=0,2`, `./duel note \"text\" logIndex=345`. One command per shell call; "
            "`./duel help TOOL` shows a tool's arguments.")

# DeepSeek's reasoning efforts (api-docs.deepseek.com/guides/thinking_mode, December 2026): the OpenAI format's
# reasoning_effort and the Anthropic format's output_config.effort both take low, high and max, and high is the default.
# Other names are accepted but mapped onto those three: minimal → low, medium → high, xhigh → high, ultra → max. So
# "medium" is left out on purpose: it would run exactly as "high".
DEEPSEEK_EFFORTS = ["low", "high", "max"]
DEEPSEEK_EFFORT_NOTE = "DeepSeek has three efforts: low, high (its default) and max. It takes medium and xhigh too, but runs them as high."


class Adapter:
    name = "?"
    uses_cli = False
    # What the dashboard suggests for this adapter (any model the platform takes can be typed in).
    models = []
    efforts = ["low", "medium", "high"]
    # A word on the efforts, shown beside the dashboard's effort choice (None: nothing to say).
    effort_note = None

    def available(self):
        return True, None

    @property
    def default_model(self):
        """The model a task without one runs on, when the adapter knows it (None: the platform's own default)."""
        return None

    def run(self, task):
        raise NotImplementedError

    def system_for(self, task):
        return task.system + ("\n\n" + CLI_HINT if self.uses_cli else "")


def _call(method, url, body=None, timeout=60):
    data = json.dumps(body).encode("utf-8") if body is not None else None
    request = urllib.request.Request(url, data=data, method=method, headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=timeout) as response:
            text = response.read().decode("utf-8")
            return json.loads(text) if text.strip() else None
    except urllib.error.HTTPError as e:
        raise RuntimeError(f"{method} {url}: {e.code} {e.read().decode('utf-8', 'replace')[:500]}")


class HarnessAdapter(Adapter):
    """ClaudeApiHarness (a local service running Claude API tasks with a bash tool): the agent plays through ./duel."""
    name = "harness"
    uses_cli = True
    models = ["claude-sonnet-5-5", "claude-opus-5-5", "claude-haiku-5-5", "claude-fable-5-2"]
    efforts = ["low", "medium", "high", "xhigh", "max"]

    def __init__(self, url=None):
        self.url = (url or os.environ.get("PLAYTEST_HARNESS_URL") or "http://127.0.0.1:5199").rstrip("/")

    def available(self):
        try:
            _call("GET", f"{self.url}/api/tasks?limit=1", timeout=5)
            return True, None
        except (urllib.error.URLError, OSError) as e:
            return False, f"ClaudeApiHarness isn't answering at {self.url} ({e})"

    def run(self, task):
        started = time.time()
        body = {"prompt": task.prompt, "system": self.system_for(task), "model": task.model or "claude-sonnet-5-5", "effort": task.effort or "medium",
                "workingDirectory": task.folder, "tools": ["bash"], "maxTurns": min(task.max_turns, 500), "caller": f"mtg-playtest-{task.role}"}
        submitted = _call("POST", f"{self.url}/api/tasks", body)
        task.log(f"harness task {submitted['id']}")
        while True:
            done = _call("GET", f"{self.url}/api/tasks/{submitted['id']}/wait?seconds=120", timeout=180)
            if done["status"] not in ("queued", "running"):
                break
            if time.time() - started > task.timeout:
                _call("POST", f"{self.url}/api/tasks/{submitted['id']}/cancel")
                return Result("error", error="timed out", seconds=time.time() - started)
        return Result("ok" if done["status"] == "succeeded" else "error", text=done.get("resultText") or "", input_tokens=done.get("inputTokens") or 0,
                      cache_read_tokens=done.get("cacheReadTokens") or 0, cache_write_tokens=done.get("cacheWriteTokens") or 0,
                      output_tokens=done.get("outputTokens") or 0, cost_usd=done.get("costUsd"), turns=done.get("turns") or 0,
                      seconds=time.time() - started, error=done.get("error"))


def _write_mcp_json(task, path, with_type=True):
    server = {"url": task.mcp_base, "headers": task.headers}
    if with_type:
        server = {"type": "http", **server}
    with open(path, "w", encoding="utf-8") as f:
        json.dump({"mcpServers": {"duel": server}}, f, indent=2)
    return path


def _run(command, task, stdin_text=None, env=None):
    """Runs a CLI agent in the task's folder, killed after the task's timeout; its stdout, stderr and exit code."""
    try:
        # No stdin unless there's a prompt to give on it (codex waits for stdin to close before it starts).
        done = subprocess.run(command, cwd=task.folder, input=stdin_text, stdin=None if stdin_text is not None else subprocess.DEVNULL,
                              capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=task.timeout, env=env)
        return done.stdout, done.stderr, done.returncode
    except subprocess.TimeoutExpired as e:
        return (e.stdout or "") if isinstance(e.stdout, str) else "", "timed out", -1


class ClaudeCodeAdapter(Adapter):
    """Claude Code headless (`claude -p`) with the duel server as its only MCP server and no built-in tools."""
    name = "claude-code"
    models = ["opus", "sonnet", "haiku", "fable"]
    efforts = ["low", "medium", "high", "xhigh", "max"]

    def __init__(self):
        self.exe = os.environ.get("PLAYTEST_CLAUDE") or shutil.which("claude")

    def available(self):
        return (True, None) if self.exe else (False, "the claude CLI isn't on the PATH (or set PLAYTEST_CLAUDE)")

    # Claude Code prices its usage as Anthropic's models; another provider's (DeepSeek's) cost isn't known.
    prices_known = True

    def environment(self):
        """The CLI's environment (None: this process's)."""
        return None

    def run(self, task):
        started = time.time()
        config = _write_mcp_json(task, os.path.join(task.folder, "mcp.json"))
        system = os.path.join(task.folder, f"{task.role}-system.md")
        with open(system, "w", encoding="utf-8") as f:
            f.write(self.system_for(task))
        command = [self.exe, "-p", "--output-format", "json", "--system-prompt-file", system, "--mcp-config", config, "--strict-mcp-config",
                   "--tools", "", "--allowedTools", "mcp__duel", "--permission-mode", "dontAsk", "--setting-sources", "", "--disable-slash-commands",
                   "--max-turns", str(task.max_turns)]
        if task.model:
            command += ["--model", task.model]
        if task.effort:
            command += ["--effort", task.effort]
        out, err, code = _run(command, task, stdin_text=task.prompt, env=self.environment())
        result = Result(seconds=time.time() - started)
        try:
            data = json.loads(out.strip().splitlines()[-1]) if out.strip() else {}
        except json.JSONDecodeError:
            data = {}
        usage = data.get("usage") or {}
        result.text = data.get("result") or ""
        result.input_tokens = usage.get("input_tokens") or 0
        result.cache_read_tokens = usage.get("cache_read_input_tokens") or 0
        result.cache_write_tokens = usage.get("cache_creation_input_tokens") or 0
        result.output_tokens = usage.get("output_tokens") or 0
        result.cost_usd = data.get("total_cost_usd") if self.prices_known else None
        # modelUsage: the models used, each with its tokens and cost; the main one is the one that cost (or wrote) most.
        used = data.get("modelUsage") or {}
        if isinstance(used, dict) and used:
            result.model = max(used, key=lambda m: ((used[m] or {}).get("costUSD") or 0, (used[m] or {}).get("outputTokens") or 0))
        result.turns = data.get("num_turns") or 0
        if code != 0 or data.get("is_error"):
            result.status, result.error = "error", (data.get("subtype") or "") + " " + (err.strip()[-500:] or out.strip()[-500:])
        return result


def find_codex():
    """
    The Codex CLI: PLAYTEST_CODEX, the PATH, the standalone CLI the Codex app keeps up to date (~/.codex/packages/standalone),
    or the copy inside the Codex desktop app (a WindowsApps package, whose folder can't be listed but can be asked for).
    """
    found = os.environ.get("PLAYTEST_CODEX") or shutil.which("codex")
    if found:
        return found
    packages = os.path.join(os.path.expanduser("~"), ".codex", "packages", "standalone")
    for candidate in [os.path.join(packages, "current", "bin", "codex.exe"), os.path.join(packages, "current", "bin", "codex")] + \
            sorted(glob.glob(os.path.join(packages, "releases", "*", "bin", "codex*")), reverse=True):
        if os.path.isfile(candidate):
            return candidate
    if sys.platform == "win32":
        try:
            where = subprocess.run(["powershell", "-NoProfile", "-Command", "(Get-AppxPackage OpenAI.Codex).InstallLocation"], capture_output=True, text=True, timeout=30)
            for folder in where.stdout.split():
                candidate = os.path.join(folder.strip(), "app", "resources", "codex.exe")
                if os.path.isfile(candidate):
                    return candidate
        except (OSError, subprocess.SubprocessError):
            pass
    return None


class CodexAdapter(Adapter):
    """OpenAI Codex CLI (`codex exec`), the duel server added as a streamable-HTTP MCP server for this run only (-c)."""
    name = "codex"
    models = []  # the one in ~/.codex/config.toml is offered (default_model)
    efforts = ["low", "medium", "high", "xhigh"]

    def __init__(self):
        self.exe = find_codex()

    def available(self):
        return (True, None) if self.exe else (False, "no codex CLI found (PATH, ~/.codex/packages/standalone, the Codex app; or set PLAYTEST_CODEX)")

    @property
    def default_model(self):
        """The model in ~/.codex/config.toml, which codex runs on when not told."""
        try:
            with open(os.path.join(os.path.expanduser("~"), ".codex", "config.toml"), encoding="utf-8") as f:
                for line in f:
                    if line.strip().startswith("model ") or line.strip().startswith("model="):
                        return line.split("=", 1)[1].strip().strip('"')
        except OSError:
            pass
        return None

    def run(self, task):
        started = time.time()
        # The URL carries the match, seat and role, so no headers are needed; the instructions go first in the prompt.
        # Nobody is there to approve anything: the duel tools are approved up front (codex asks before any tool not marked
        # read-only, and with approvals off it refuses them instead), and the desktop app's notifier is off.
        command = [self.exe, "exec", "--json", "--skip-git-repo-check", "--sandbox", "read-only", "-C", task.folder,
                   "-c", 'approval_policy="never"', "-c", "notify=[]",
                   "-c", f'mcp_servers.duel.url="{task.mcp_url}"', "-c", 'mcp_servers.duel.default_tools_approval_mode="approve"',
                   "-c", "mcp_servers.duel.tool_timeout_sec=240"]
        if task.model:
            command += ["-m", task.model]
        if task.effort:
            command += ["-c", f'model_reasoning_effort="{task.effort}"']
        command.append(self.system_for(task) + "\n\n" + task.prompt)
        out, err, code = _run(command, task)
        result = Result(seconds=time.time() - started)
        for line in out.splitlines():
            try:
                event = json.loads(line)
            except json.JSONDecodeError:
                continue
            if event.get("type") == "turn.completed" and isinstance(event.get("usage"), dict):
                usage = event["usage"]
                result.cache_read_tokens += usage.get("cached_input_tokens") or 0
                result.input_tokens += (usage.get("input_tokens") or 0) - (usage.get("cached_input_tokens") or 0)
                result.output_tokens += usage.get("output_tokens") or 0
                result.turns += 1
            if event.get("type") == "item.completed" and (event.get("item") or {}).get("type") == "agent_message":
                result.text = event["item"].get("text") or result.text
        if code != 0:
            result.status, result.error = "error", err.strip()[-500:]
        return result


class AntigravityAdapter(Adapter):
    """
    Google Antigravity's CLI (`agy -p`). Its MCP servers are only global settings (`agy mcp add`; --settings refuses
    mcpServers), which a game's match and seat can't go in, so it plays through ./duel in its shell instead.
    """
    name = "antigravity"
    uses_cli = True
    models = []

    def __init__(self):
        self.exe = os.environ.get("PLAYTEST_AGY") or shutil.which("agy")

    def available(self):
        return (True, None) if self.exe else (False, "the agy CLI isn't on the PATH (or set PLAYTEST_AGY)")

    def run(self, task):
        started = time.time()
        # -p takes the prompt as its value, so it comes last.
        command = [self.exe, "--output-format", "json", "--dangerously-skip-permissions", "--disable-slash-commands", "--add-dir", task.folder]
        if task.model:
            command += ["--model", task.model]
        if task.effort:
            command += ["--effort", task.effort]
        command += ["-p", self.system_for(task) + "\n\n" + task.prompt]
        out, err, code = _run(command, task)
        result = Result(seconds=time.time() - started)
        data = None
        for line in reversed(out.strip().splitlines()):
            try:
                data = json.loads(line)
                break
            except json.JSONDecodeError:
                continue
        if isinstance(data, dict):
            result.text = data.get("result") or data.get("response") or data.get("text") or ""
            usage = data.get("usage") or data.get("stats") or {}
            result.input_tokens = usage.get("input_tokens") or usage.get("inputTokens") or usage.get("prompt_tokens") or 0
            result.cache_read_tokens = usage.get("cache_read_tokens") or usage.get("cache_read_input_tokens") or 0
            # (agy reports input_tokens with the cached ones in them.)
            result.input_tokens = max(0, result.input_tokens - result.cache_read_tokens)
            result.output_tokens = (usage.get("output_tokens") or usage.get("completion_tokens") or 0) + (usage.get("thinking_tokens") or 0)
            result.turns = data.get("num_turns") or data.get("turns") or 0
        else:
            result.text = out.strip()[-2000:]
        if code != 0 or isinstance(data, dict) and data.get("status") not in (None, "SUCCESS"):
            result.status, result.error = "error", (err.strip() or out.strip())[-500:]
        return result


class OpenAiCompatibleAdapter(Adapter):
    """
    Any OpenAI-compatible chat API with tool calling (DeepSeek by default), driven by this module: the duel server's tools,
    listed over MCP for the task's role, offered as functions, and each call forwarded to the server. Older tool results
    are shortened as the game goes on, so the conversation stays within the model's context.
    """
    name = "openai"
    models = ["deepseek-flash", "deepseek-v4-pro"]
    efforts = DEEPSEEK_EFFORTS
    effort_note = DEEPSEEK_EFFORT_NOTE

    def __init__(self, base=None, key_env=None, default_model=None, name=None):
        self.name = name or self.name
        self.base = (base or os.environ.get("PLAYTEST_OPENAI_BASE") or "https://api.deepseek.com").rstrip("/")
        self.key_env = key_env or os.environ.get("PLAYTEST_OPENAI_KEY_ENV") or "DEEPSEEK_API_KEY"
        self._default_model = default_model or os.environ.get("PLAYTEST_OPENAI_MODEL") or "deepseek-flash"

    @property
    def default_model(self):
        return self._default_model

    def _key(self):
        """The API key: from its environment variable, or for DeepSeek from the settings file Claude Code uses with it."""
        if os.environ.get(self.key_env):
            return os.environ[self.key_env]
        if "deepseek" in self.base:
            return (deepseek_settings() or {}).get("env", {}).get("ANTHROPIC_AUTH_TOKEN")
        return None

    def available(self):
        return (True, None) if self._key() else (False, f"no API key in the {self.key_env} environment variable" + (f" or {deepseek_settings_path()}" if "deepseek" in self.base else ""))

    def _chat(self, model, messages, tools, effort):
        body = {"model": model, "messages": messages, "tools": tools, "tool_choice": "auto"}
        if effort:
            body["reasoning_effort"] = effort
        request = urllib.request.Request(f"{self.base}/chat/completions", data=json.dumps(body).encode("utf-8"), method="POST",
                                         headers={"Content-Type": "application/json", "Authorization": f"Bearer {self._key()}"})
        for attempt in range(6):
            try:
                with urllib.request.urlopen(request, timeout=600) as response:
                    return json.loads(response.read().decode("utf-8"))
            except urllib.error.HTTPError as e:
                # Throttled or overloaded: wait and try again (usage is limited upstream, not here).
                if e.code in (429, 500, 502, 503, 504) and attempt < 5:
                    time.sleep(10 * (attempt + 1))
                    continue
                raise RuntimeError(f"{e.code}: {e.read().decode('utf-8', 'replace')[:300]}")

    @staticmethod
    def _shorten(messages, keep=24, limit=300):
        """Tool results older than the last `keep` messages cut to their first `limit` characters (the board is re-sent as deltas)."""
        for message in messages[2:-keep]:
            if message.get("role") == "tool" and len(message.get("content") or "") > limit:
                message["content"] = message["content"][:limit] + " …(older output shortened)"

    def run(self, task):
        started = time.time()
        result = Result()
        client = Mcp(task.mcp_base, task.match, task.seat, task.role).start()
        listed = client.list_tools()
        tools = [{"type": "function", "function": {"name": t["name"], "description": t.get("description", ""),
                                                   "parameters": t.get("inputSchema") or {"type": "object", "properties": {}}}} for t in listed]
        messages = [{"role": "system", "content": self.system_for(task)}, {"role": "user", "content": task.prompt}]
        model = task.model or self.default_model
        nudges = 0
        try:
            for turn in range(task.max_turns):
                if time.time() - started > task.timeout:
                    result.status, result.error = "error", "timed out"
                    break
                reply = self._chat(model, messages, tools, task.effort)
                usage = reply.get("usage") or {}
                cached = usage.get("prompt_cache_hit_tokens") or (usage.get("prompt_tokens_details") or {}).get("cached_tokens") or 0
                result.cache_read_tokens += cached
                result.input_tokens += (usage.get("prompt_tokens") or 0) - cached
                result.output_tokens += usage.get("completion_tokens") or 0
                result.turns += 1
                message = reply["choices"][0]["message"]
                calls = message.get("tool_calls") or []
                messages.append({k: v for k, v in message.items() if k in ("role", "content", "tool_calls") and v is not None} | {"role": "assistant"})
                if not calls:
                    result.text = message.get("content") or ""
                    # A player that stops before the game ends is told to go on (a few times).
                    if task.role == "play" and nudges < 3 and not any(x in json.dumps(messages[-6:]) for x in ("GAME OVER", "STRETCH DONE")):
                        nudges += 1
                        messages.append({"role": "user", "content": "The game isn't over: call next_decision and keep playing until a tool says GAME OVER."})
                        continue
                    break
                for call in calls:
                    try:
                        arguments = json.loads(call["function"].get("arguments") or "{}")
                    except json.JSONDecodeError:
                        arguments = None
                    if arguments is None:
                        text = "Error: the arguments weren't valid JSON."
                    else:
                        text, _ = client.call(call["function"]["name"], arguments, timeout=240)
                    messages.append({"role": "tool", "tool_call_id": call["id"], "content": text})
                self._shorten(messages)
        except (RuntimeError, McpError, urllib.error.URLError, OSError) as e:
            result.status, result.error = "error", str(e)
        result.seconds = time.time() - started
        return result


def deepseek_settings_path():
    return os.environ.get("PLAYTEST_DEEPSEEK_SETTINGS") or os.path.join(os.path.expanduser("~"), ".claude", "deepseek.json")


def deepseek_settings():
    """
    The Claude Code settings that point it at DeepSeek's Anthropic-compatible API (what `claude-ds` launches with): its
    env (base URL, the API key as the auth token, the models) and model. Read when a task runs, never copied or printed.
    """
    try:
        with open(deepseek_settings_path(), encoding="utf-8") as f:
            settings = json.load(f)
        return settings if isinstance(settings, dict) else None
    except (OSError, json.JSONDecodeError):
        return None


class DeepSeekAdapter(ClaudeCodeAdapter):
    """
    DeepSeek through Claude Code: the same headless CLI and MCP tools as claude-code, with the environment from the DeepSeek
    settings file (~/.claude/deepseek.json, or PLAYTEST_DEEPSEEK_SETTINGS) pointing it at DeepSeek's Anthropic-compatible
    API. The file holds the key; it's read at run time and only passed to the CLI's environment.
    """
    name = "deepseek"
    models = ["deepseek-flash", "deepseek-v4-pro"]
    # Claude Code passes --effort on as the Anthropic format's output_config.effort, which DeepSeek maps the same way.
    efforts = DEEPSEEK_EFFORTS
    effort_note = DEEPSEEK_EFFORT_NOTE
    prices_known = False

    def available(self):
        ok, why = super().available()
        if not ok:
            return ok, why
        settings = deepseek_settings()
        if not settings or not isinstance(settings.get("env"), dict) or not settings["env"].get("ANTHROPIC_BASE_URL"):
            return False, f"no DeepSeek settings (env with ANTHROPIC_BASE_URL and the key) in {deepseek_settings_path()}"
        return True, None

    @property
    def default_model(self):
        settings = deepseek_settings() or {}
        return settings.get("model") or settings.get("env", {}).get("ANTHROPIC_MODEL")

    def environment(self):
        env = dict(os.environ)
        # The DeepSeek key is the auth token; an Anthropic key of the user's own mustn't go to DeepSeek or win over it.
        env.pop("ANTHROPIC_API_KEY", None)
        env.update({k: str(v) for k, v in ((deepseek_settings() or {}).get("env") or {}).items()})
        return env

    def run(self, task):
        if not task.model:
            task.model = self.default_model
        return super().run(task)


ADAPTERS = {
    "claude-code": ClaudeCodeAdapter,
    "codex": CodexAdapter,
    "deepseek": DeepSeekAdapter,
    "deepseek-api": lambda: OpenAiCompatibleAdapter(name="deepseek-api"),
    "harness": HarnessAdapter,
    "antigravity": AntigravityAdapter,
    "openai": OpenAiCompatibleAdapter,
}


def make(name):
    if name not in ADAPTERS:
        raise SystemExit(f"No adapter {name!r}: one of {', '.join(ADAPTERS)}.")
    return ADAPTERS[name]()
