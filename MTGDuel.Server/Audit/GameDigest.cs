using System.Text;
using System.Text.Json;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Views;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>What a digest covers: the text, how far the replay got, and the turn each decision fell in (a report's position).</summary>
public sealed record DigestResult(string Text, int Decisions, int Replayed, string Diverged, int Turns, GameHeader Header);

/// <summary>
/// A saved game told for an auditor to check: played again through the current engine (so a bug already fixed isn't
/// found again), then written turn by turn as the log lines, the board at each turn's start (with what differs from the
/// printed card), and each spell or ability resolving beside its card's printed text and the changes it made. The
/// auditor's whole question is whether those changes are what the text says.
/// </summary>
public static class GameDigest
{
    public static DigestResult Build(string path, DeckCatalog decks, CardCatalog cards)
    {
        var replay = GameReplay.Read(path);
        var header = replay.Header;
        Game game = null;
        var replayed = 0;
        string diverged = null;
        try
        {
            game = replay.Run(decks, (g, n, _) => { game = g; replayed = n; });
            replayed = replay.Answers.Count;
        }
        catch (GameReplay.Diverged ex)
        {
            diverged = ex.Message;
        }
        catch (InvalidDataException ex)
        {
            diverged = ex.Message;
        }
        if (game is null)
            return new($"The game in {Path.GetFileName(path)} can't be played again: {diverged}", replay.Answers.Count, 0, diverged, 0, header);

        var text = new StringBuilder();
        var players = header.Players.OrderBy(x => x.Player).ToList();
        text.AppendLine($"GAME {Path.GetFileName(path)}: {string.Join(" vs ", players.Select(p => $"{p.Name} (player {p.Player}, {(p.Kind == "bot" ? $"{p.Bot} bot" : "human")})"))}");
        text.AppendLine(diverged is null
            ? $"Replayed through the current engine: all {replay.Answers.Count} decisions."
            : $"Replayed through the current engine for {replayed} of {replay.Answers.Count} decisions, then it no longer played the same way ({diverged}); only that part is told.");
        text.AppendLine();

        // The printed text of every card in the game, once.
        var names = game.Initial.Objects.Values.Select(x => x.Card.Name)
            .Concat(game.Log.OfType<ObjectCreated>().Select(x => x.Object.Card.Name)).Distinct().OrderBy(x => x).ToList();
        text.AppendLine("CARDS (printed text)");
        var found = cards.Lookup(names);
        foreach (var name in names)
            text.AppendLine(Printed(name, found.GetValueOrDefault(name), game.Log.OfType<ObjectCreated>().FirstOrDefault(x => x.Object.Card.Name == name)?.Object.Card));
        text.AppendLine();

        // No one: every player by name, every card shown.
        var viewer = new PlayerId(-1);
        var state = game.Initial;
        Step? step = null;
        var turns = 0;
        var resolving = new Stack<(int Id, StackItem Item, Dictionary<string, string> Before, int Lines)>();
        var lineBuffer = new List<string>();
        for (var i = 0; i < game.Log.Count; i++)
        {
            var e = game.Log[i];
            var before = state;
            state = Reducer.Apply(state, e);
            switch (e)
            {
                case TurnBegan began:
                    turns = began.Turn;
                    text.AppendLine($"TURN {began.Turn}: {state.Player(began.Player).Name}");
                    text.AppendLine($"  life: {string.Join(", ", state.Players.Select(p => $"{p.Name} {p.Life}"))}; hands: {string.Join(", ", state.Players.Select(p => $"{p.Name} {p.Hand.Count}"))}");
                    foreach (var p in state.Players)
                        text.AppendLine($"  {p.Name}'s battlefield: {string.Join("; ", state.Battlefield.Where(x => x.Controller == p.Id).Select(x => Describe(state, x)))}");
                    break;
                case StepBegan began:
                    step = began.Step;
                    break;
                case ResolutionBegan begun when before.Stack.FirstOrDefault(x => x.Id == begun.StackId) is { } item:
                    resolving.Push((begun.StackId, item, Snapshot(before), 0));
                    var source = item.Source is { } s ? before.Object(s) : null;
                    text.AppendLine($"  >> RESOLVING {item.Kind} from {(source is null ? "?" : $"{source.Card.Name} #{source.Id.Value}")} (controller {before.Player(item.Controller).Name})"
                        + (item.Targets is { Count: > 0 } t ? $", targets: {string.Join(", ", t.Select(x => Target(before, x)))}" : "")
                        + (item.X > 0 ? $", X={item.X}" : "")
                        + (item.Description is { Length: > 0 } d ? $" — \"{d}\"" : ""));
                    break;
                case Resolved or Countered or Fizzled:
                    var id = e switch { Resolved r => r.StackId, Countered c => c.StackId, Fizzled f => f.StackId, _ => -1 };
                    if (resolving.Count > 0 && resolving.Peek().Id == id)
                    {
                        var done = resolving.Pop();
                        var changes = Changes(done.Before, Snapshot(state));
                        text.AppendLine($"  << {(e is Resolved ? "resolved" : e is Countered ? "countered" : "fizzled (no legal targets)")}; changes: {(changes.Count == 0 ? "none" : "")}");
                        foreach (var c in changes)
                            text.AppendLine($"       {c}");
                    }
                    break;
            }
            if (LogFormatter.Format(i, e, state, viewer, true, i > 0 ? game.Log[i - 1] : null, step, game.Log) is { } line)
                text.AppendLine($"  {(resolving.Count > 0 ? "   " : "")}[{line.Step ?? step?.ToString()}] {line.Text}");
        }
        if (game.State.Over)
            text.AppendLine($"GAME OVER: {string.Join(", ", game.State.Players.Select(p => $"{p.Name} {p.Life} life{(p.Lost ? " (lost)" : "")}"))}");
        return new(text.ToString(), replay.Answers.Count, replayed, diverged, turns, header);
    }

    static string Printed(string name, JsonElement entry, CardDefinition definition)
    {
        if (entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("faces", out var faces))
        {
            var parts = faces.EnumerateArray().Select(f =>
            {
                string Get(string key) => f.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                var pt = Get("power") is { } p ? $" {p}/{Get("toughness")}" : "";
                return $"{Get("name")} {Get("manaCost")} — {Get("typeLine")}{pt}: {Get("oracleText")?.Replace("\n", " / ")}";
            });
            return "  " + string.Join("  //  ", parts);
        }
        // A token, or a card the art sync doesn't know: what the engine made of it.
        if (definition is not null)
            return $"  {name} — {(definition.IsToken ? "token " : "")}{string.Join(" ", definition.Types)} {string.Join(" ", definition.Subtypes)}"
                + (definition.Power is { } pw ? $" {pw}/{definition.Toughness}" : "") + (definition.Keywords.Count > 0 ? $" ({string.Join(", ", definition.Keywords)})" : "");
        return $"  {name}";
    }

    static string Target(GameState state, TargetRef target) =>
        target.Player is { } p ? state.Player(p).Name
        : target.Object is { } o && state.Object(o) is { } obj ? $"{obj.Card.Name} #{o.Value}"
        : target.Object is { } gone ? $"#{gone.Value}" : "?";

    /// <summary>A permanent as it is now: its name, power and toughness, keywords, types and counters, and what differs from its printed card.</summary>
    public static string Describe(GameState state, GameObject obj)
    {
        var traits = Characteristics.Of(state, obj);
        var card = obj.Card;
        var parts = new List<string> { $"{(obj.FaceDown ? "face-down " : "")}{card.Name} #{obj.Id.Value}" };
        if (traits.IsCreature)
            parts.Add($"{traits.Power}/{traits.Toughness}" + (card.Power is { } p && (p != traits.Power || card.Toughness != traits.Toughness) ? $" (printed {p}/{card.Toughness})" : ""));
        var gained = traits.Keywords.Except(card.Keywords).OrderBy(x => x).ToList();
        var lost = card.Keywords.Except(traits.Keywords).OrderBy(x => x).ToList();
        if (traits.Keywords.Count > 0)
            parts.Add($"[{string.Join(", ", traits.Keywords.OrderBy(x => x))}]");
        if (gained.Count > 0)
            parts.Add($"gained {string.Join(", ", gained)}");
        if (lost.Count > 0)
            parts.Add($"lost {string.Join(", ", lost)}");
        var types = traits.Types.Except(card.Types).Concat(traits.Subtypes.Except(card.Subtypes)).ToList();
        if (types.Count > 0)
            parts.Add($"also {string.Join(" ", types)}");
        if (traits.LostAbilities)
            parts.Add("has lost its abilities");
        if (obj.Counters is { Count: > 0 } counters)
            parts.Add(string.Join(", ", counters.Where(x => x.Value != 0).Select(x => $"{x.Value} {x.Key}")));
        if (obj.Damage > 0)
            parts.Add($"{obj.Damage} damage");
        if (obj.Tapped)
            parts.Add("tapped");
        if (obj.AttachedTo is { } to)
            parts.Add($"attached to {state.Object(to)?.Card.Name} #{to.Value}");
        if (obj.Controller != obj.Owner)
            parts.Add($"owned by {state.Player(obj.Owner).Name}");
        return string.Join(", ", parts);
    }

    /// <summary>Each player's life and counts, and every permanent as <see cref="Describe"/> has it, by a stable key.</summary>
    static Dictionary<string, string> Snapshot(GameState state)
    {
        var snap = new Dictionary<string, string>();
        foreach (var p in state.Players)
        {
            snap[$"{p.Name} life"] = p.Life.ToString();
            snap[$"{p.Name} hand"] = $"{p.Hand.Count} cards";
            snap[$"{p.Name} graveyard"] = $"{p.Graveyard.Count} cards";
            if (p.Poison > 0)
                snap[$"{p.Name} poison"] = p.Poison.ToString();
        }
        foreach (var obj in state.Battlefield)
            snap[$"#{obj.Id.Value}"] = $"{Describe(state, obj)} (controller {state.Player(obj.Controller).Name})";
        return snap;
    }

    static List<string> Changes(Dictionary<string, string> before, Dictionary<string, string> after)
    {
        var changes = new List<string>();
        foreach (var (key, value) in after)
            if (!before.TryGetValue(key, out var was))
                changes.Add(key.StartsWith('#') ? $"entered: {value}" : $"{key}: {value}");
            else if (was != value)
                changes.Add(key.StartsWith('#') ? $"{was}  →  {value}" : $"{key}: {was} → {value}");
        foreach (var (key, value) in before)
            if (!after.ContainsKey(key))
                changes.Add($"left the battlefield: {value}");
        return changes;
    }
}
