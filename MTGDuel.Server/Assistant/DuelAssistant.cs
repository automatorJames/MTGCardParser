using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;

namespace MTGDuel.Server.Assistant;

/// <summary>
/// One thing in the assistant's chat. <see cref="Kind"/>: person, agent, tool (a call it made: <see cref="Tool"/>, a few
/// words of what for in <see cref="Text"/>, and <see cref="Result"/> once answered), error, or note (the server's own).
/// </summary>
public sealed record AssistantEntry(string Kind, string Text, bool Streaming = false, string Tool = null, string ToolUseId = null, string Result = null, bool Failed = false);

/// <summary>The chat as the pane shows it. <see cref="Unavailable"/>: why there's no assistant to talk to (no Claude Code CLI, not signed in).</summary>
/// <remarks><see cref="Playtest"/>: off, playing (the assistant plays the seat), or paused. <see cref="Queued"/>: messages waiting for the playtester to stop.</remarks>
public sealed record AssistantState(bool Running, IReadOnlyList<AssistantEntry> Entries, double CostUsd, string Model, string Unavailable = null, string Playtest = "off", int Queued = 0, bool CheckIns = false);

/// <summary>
/// The debug assistant: a conversation with the local Claude Code CLI about one match, from one seat. It sees the match
/// through the tools at <c>/mcp</c> (<see cref="DuelAssistantTools"/>, told which match by the headers its MCP config
/// sends) and may read the repository's source; it files bug reports only when the player asks. Everything that changes
/// is sent to the seat's connections as "assistant".
/// </summary>
public sealed class DuelAssistant(Match match, int seat, LocalAgent agent, DuelSettings settings, string mcpUrl, string sourceRoot, Action<AssistantState> publish)
{
    readonly Lock _gate = new();
    readonly List<AssistantEntry> _entries = [];
    readonly Queue<string> _queued = new();
    LocalAgentSession _session;
    CancellationTokenSource _turn;
    double _cost;
    DateTime _published;
    string _model = settings.AssistantModel;
    bool _checkIns = settings.AssistantCheckIns;
    // Playtesting: the assistant plays the seat a stretch at a time (a round of turns), then stops for the player's
    // messages and is told to go on. Pausing makes its play tools refuse, so it stops at its next move.
    string _playtest = ModeOff;
    bool _external;
    bool _played;
    int _stretchFrom = -1;

    public const string ModeOff = "off", ModePlaying = "playing", ModePaused = "paused";

    /// <summary>The source written on reports the playtester files.</summary>
    public const string PlaytestSource = "ai-playtest";

    /// <summary>The models the pane offers; any other the CLI takes works too.</summary>
    public static readonly IReadOnlyList<string> Models = ["opus", "sonnet", "haiku"];

    public Match Match => match;
    public int Seat => seat;

    /// <summary>Whether the assistant may make the seat's moves now.</summary>
    public bool Playing => _playtest == ModePlaying;

    /// <summary>Whether a playtest is under way (playing or paused): reports it files are marked as the AI's.</summary>
    public bool Playtesting => _playtest != ModeOff;

    public AssistantState State()
    {
        lock (_gate)
            return new(_turn is not null, _entries.ToList(), _cost, _model, Playtest: _playtest, Queued: _queued.Count, CheckIns: _checkIns);
    }

    /// <summary>The model the conversation goes on with, from its next message.</summary>
    public void SetModel(string model)
    {
        if (string.IsNullOrWhiteSpace(model))
            return;
        lock (_gate)
        {
            _model = model.Trim();
            if (_session is not null)
                _session.Model = _model;
        }
        Publish(force: true);
    }

    /// <summary>Whether the playtester checks in at the end of a stretch that found nothing (told it from the next stretch).</summary>
    public bool CheckIns
    {
        get { lock (_gate) return _checkIns; }
    }

    public void SetCheckIns(bool on)
    {
        lock (_gate)
            _checkIns = on;
        Publish(force: true);
    }

    /// <summary>"play" starts or resumes playing the seat; "pause" stops at the next move (the player may play, ask, then resume); "stop" ends the playtest and the reply under way.</summary>
    public void Playtest(string mode)
    {
        bool start;
        lock (_gate)
        {
            start = false;
            switch (mode)
            {
                case "play":
                    _playtest = ModePlaying;
                    if (_turn is null)
                    {
                        _turn = new CancellationTokenSource();
                        start = true;
                    }
                    break;
                case "pause" when _playtest == ModePlaying:
                    _playtest = ModePaused;
                    break;
                // An agent outside the server plays the seat through the tools (tools/playtest: a harness session per
                // game): the tools answer, but no conversation is started here, and its game isn't cut into stretches.
                case "external":
                    _playtest = ModePlaying;
                    _external = true;
                    break;
                case "stop":
                    _playtest = ModeOff;
                    _external = false;
                    _queued.Clear();
                    _turn?.Cancel();
                    break;
            }
        }
        Publish(force: true);
        if (start)
            _ = Task.Run(Pump);
    }

    /// <summary>A move was made (the play tools call it).</summary>
    public void Decided() => Publish(force: true);

    /// <summary>Whether this stretch of play is over: a round of turns since it began (the play tools ask before each decision).</summary>
    public bool StretchDone(int turn)
    {
        lock (_gate)
        {
            if (_external)
                return false;
            if (_stretchFrom < 0)
                _stretchFrom = turn;
            return turn >= _stretchFrom + 2;
        }
    }

    /// <summary>The person's messages and the agent's answers, for a report filed from the chat.</summary>
    public IReadOnlyList<object> Transcript()
    {
        lock (_gate)
            return _entries.Where(x => x.Kind is "person" or "agent").Select(x => (object)new { who = x.Kind, text = x.Text }).ToList();
    }

    /// <summary>Sends the player's message, with what the screen attached to it (log lines, the card in view); false while the agent is still answering the last one.</summary>
    /// <remarks>While the agent is busy (playtesting, or answering) the message waits its turn: a playtester reads it when it next stops.</remarks>
    public bool Send(string text, IReadOnlyList<string> context)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;
        bool start;
        lock (_gate)
        {
            _entries.Add(new("person", text.Trim() + (context is { Count: > 0 } ? "\n\n" + string.Join("\n", context.Select(x => "> " + x)) : "")));
            _queued.Enqueue(Compose(text, context));
            start = _turn is null;
            if (start)
                _turn = new CancellationTokenSource();
            else if (Playing)
                _entries.Add(new("note", "The playtester reads this when it stops after the round of turns it's playing. Pause it to have it stop at its next move."));
        }
        Publish(force: true);
        if (start)
            _ = Task.Run(Pump);
        return true;
    }

    /// <summary>Stops the reply under way; a playtest is paused, and messages waiting are dropped.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _turn?.Cancel();
            _queued.Clear();
            if (_playtest == ModePlaying)
                _playtest = ModePaused;
        }
        Publish(force: true);
    }

    /// <summary>Forgets the conversation; the next message starts a new one.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _turn?.Cancel();
            _entries.Clear();
            _queued.Clear();
            _session = null;
            _cost = 0;
            _playtest = ModeOff;
            _played = false;
        }
        Publish(force: true);
    }

    string Compose(string text, IReadOnlyList<string> context)
    {
        var view = match.WholeView(seat);
        var lines = new List<string> { $"[From the duel screen: seat {seat}; game {match.Status().GameNumber}" + (view is null ? "" : $", turn {view.Turn}, {view.Step}") + "]" };
        if (context is { Count: > 0 })
        {
            lines.Add("The player points at:");
            lines.AddRange(context.Select(x => "- " + x));
        }
        lines.Add("");
        lines.Add(text.Trim());
        return string.Join("\n", lines);
    }

    /// <summary>
    /// Sends the agent one message after another until there's nothing to send: the player's messages first, then, while
    /// playtesting, "go on" for the next stretch of play. Owns <see cref="_turn"/> while it runs.
    /// </summary>
    async Task Pump()
    {
        while (true)
        {
            string message;
            CancellationToken token;
            lock (_gate)
            {
                if (_turn is null || _turn.IsCancellationRequested)
                {
                    _turn = null;
                    break;
                }
                if (_queued.Count > 0)
                    message = _queued.Dequeue();
                else if (Playing && match.Status().Phase == "playing")
                {
                    _entries.Add(new("note", _played ? "Playing on." : "Playtest started."));
                    message = _played ? PlaytestPrompt.GoOn(_checkIns) : PlaytestPrompt.Begin(match, seat, _checkIns);
                    _played = true;
                    _stretchFrom = -1;
                }
                else
                {
                    if (Playing)
                        _playtest = ModePaused;
                    _turn = null;
                    break;
                }
                token = _turn.Token;
            }
            Publish(force: true);
            if (!await Run(message, token))
            {
                lock (_gate)
                {
                    // Stopped, or the agent failed: don't go on playing into the same failure.
                    if (_playtest == ModePlaying)
                        _playtest = ModePaused;
                    _turn = null;
                }
                break;
            }
        }
        Publish(force: true);
    }

    async Task<bool> Run(string message, CancellationToken cancel)
    {
        var failed = false;
        try
        {
            var status = await agent.GetStatusAsync();
            if (!status.IsAvailable)
            {
                Add(new("error", status.Reason));
                return false;
            }
            LocalAgentSession session;
            lock (_gate)
                session = _session ??= CreateSession();
            await foreach (var e in session.SendAsync(message, cancel))
            {
                failed |= e is AgentTurnFailed;
                lock (_gate)
                    Apply(e);
                Publish(force: e is not AgentText);
            }
            if (cancel.IsCancellationRequested)
            {
                Add(new("note", "Stopped."));
                return false;
            }
            return !failed;
        }
        catch (Exception ex)
        {
            Add(new("error", ex.Message));
            return false;
        }
        finally
        {
            lock (_gate)
            {
                if (_entries is [.., { Streaming: true } last])
                    _entries[^1] = last with { Streaming = false };
                // A quiet stretch's "(nothing to report)" isn't worth the player's reading.
                if (_entries.FindLastIndex(x => x.Kind == "agent") is >= 0 and var said && IsNothingToReport(_entries[said].Text))
                    _entries.RemoveAt(said);
            }
            Publish(force: true);
        }
    }

    /// <summary>The marker a quiet stretch ends with, give or take brackets, a full stop or markdown.</summary>
    public static bool IsNothingToReport(string text) =>
        text is not null && text.Trim().Trim('(', ')', '.', '*', '`', '_', ' ').Equals(PlaytestPrompt.NothingToReport.Trim('(', ')'), StringComparison.OrdinalIgnoreCase);

    void Add(AssistantEntry entry)
    {
        lock (_gate)
            _entries.Add(entry);
        Publish(force: true);
    }

    void Apply(LocalAgentEvent e)
    {
        switch (e)
        {
            case AgentText text when !text.StartsMessage && _entries is [.., { Kind: "agent", Streaming: true } last]:
                _entries[^1] = last with { Text = last.Text + text.Text };
                break;
            case AgentText text:
                EndStreaming();
                _entries.Add(new("agent", text.Text, Streaming: true));
                break;
            case AgentToolCall call:
                EndStreaming();
                _entries.Add(new("tool", Summarize(call.Arguments), Tool: call.Tool, ToolUseId: call.ToolUseId));
                break;
            case AgentToolResult result when _entries.FindLastIndex(x => x.ToolUseId == result.ToolUseId) is var at and >= 0:
                _entries[at] = _entries[at] with { Result = result.Text.Length > 4000 ? result.Text[..4000] + "…" : result.Text, Failed = result.Failed };
                break;
            case AgentTurnFailed failed:
                EndStreaming();
                _entries.Add(new("error", failed.Message));
                break;
            case AgentTurnCompleted done:
                EndStreaming();
                _cost += done.CostUsd;
                break;
        }
    }

    void EndStreaming()
    {
        if (_entries is [.., { Streaming: true } last])
            _entries[^1] = last with { Streaming = false };
    }

    /// <summary>A few words on what a tool call is for: the argument that says the most about it.</summary>
    static string Summarize(JsonElement arguments)
    {
        if (arguments.ValueKind != JsonValueKind.Object)
            return "";
        var parts = arguments.EnumerateObject()
            .Where(x => x.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            .Select(x => x.Name is "pattern" or "file_path" or "title" or "name" or "search" ? x.Value.ToString() : $"{x.Name} {x.Value}");
        var summary = string.Join(", ", parts).ReplaceLineEndings(" ");
        return summary.Length > 120 ? summary[..120] + "…" : summary;
    }

    // Streamed text arrives a few words at a time; the pane needn't hear of each.
    void Publish(bool force)
    {
        var now = DateTime.UtcNow;
        if (!force && now - _published < TimeSpan.FromMilliseconds(100))
            return;
        _published = now;
        publish(State());
    }

    LocalAgentSession CreateSession()
    {
        var folder = settings.AssistantFolder;
        Directory.CreateDirectory(folder);
        var mcpConfig = Path.Combine(folder, $"mcp-{match.Id}-{seat}.json");
        var prompt = Path.Combine(folder, $"prompt-{match.Id}-{seat}.md");
        File.WriteAllText(mcpConfig, JsonSerializer.Serialize(new
        {
            mcpServers = new Dictionary<string, object>
            {
                ["duel"] = new
                {
                    type = "http",
                    url = mcpUrl,
                    headers = new Dictionary<string, string> { [DuelAssistantTools.MatchHeader] = match.Id, [DuelAssistantTools.SeatHeader] = seat.ToString() },
                },
            },
        }));
        File.WriteAllText(prompt, AssistantPrompt.For(match, seat, sourceRoot));
        List<string> arguments =
        [
            "--system-prompt-file", prompt,
            "--mcp-config", mcpConfig,
            "--strict-mcp-config",
            // The match's tools, and reading the source when a question is about why the engine or bot does something;
            // nothing that writes, runs or browses. The machine's own Claude Code settings, hooks and skills stay out of it.
            "--tools", sourceRoot is null ? "" : "Read,Grep,Glob",
            "--allowedTools", sourceRoot is null ? "mcp__duel" : "mcp__duel Read Grep Glob",
            "--permission-mode", "dontAsk",
            "--setting-sources", "",
            "--disable-slash-commands",
        ];
        if (sourceRoot is not null)
            arguments.AddRange(["--add-dir", sourceRoot]);
        return agent.CreateSession(folder, arguments, _model, settings.AssistantEffort);
    }
}

/// <summary>The assistants of debug matches, one per match and seat, made on the first message.</summary>
public sealed class AssistantRegistry(MatchRegistry matches, LocalAgent agent, DuelSettings settings, IServer server, IHubContext<DuelHub> hub)
{
    readonly ConcurrentDictionary<(string, int), DuelAssistant> _assistants = new();

    /// <summary>The seat's assistant; a match that isn't a debug one has none.</summary>
    public DuelAssistant For(string matchId, int seat)
    {
        var match = matches.Get(matchId);
        if (!match.Debug)
            throw new HubException("The assistant is only there in debug matches.");
        if (match.Human(seat) is null)
            throw new HubException($"Seat {seat} isn't a human's.");
        return _assistants.GetOrAdd((match.Id, seat), key => new DuelAssistant(match, seat, agent, settings, McpUrl(), settings.SourceRoot,
            state => _ = hub.Clients.Group($"{key.Item1}:{key.Item2}").SendAsync("assistant", state)));
    }

    /// <summary>The seat's assistant if it has been talked to.</summary>
    public DuelAssistant Existing(string matchId, int seat) => _assistants.TryGetValue((matchId, seat), out var assistant) ? assistant : null;

    public async Task<string> Unavailable()
    {
        var status = await agent.GetStatusAsync();
        return status.IsAvailable ? null : status.Reason;
    }

    /// <summary>Drops a finished match's assistants, stopping any still answering.</summary>
    public void Forget(string matchId)
    {
        foreach (var key in _assistants.Keys.Where(x => x.Item1 == matchId).ToList())
            if (_assistants.TryRemove(key, out var assistant))
                assistant.Stop();
    }

    /// <summary>Where this server serves the assistant's tools, as a local client reaches it: plain http where there's a choice, since the CLI doesn't trust the dev certificate.</summary>
    string McpUrl()
    {
        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var address = addresses.FirstOrDefault(x => x.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            ?? addresses.FirstOrDefault()
            ?? throw new InvalidOperationException("The server has no address for the assistant to reach its tools at.");
        foreach (var wildcard in (string[])["*", "+", "0.0.0.0", "[::]"])
            address = address.Replace("://" + wildcard, "://localhost");
        return address.TrimEnd('/') + "/mcp";
    }
}
