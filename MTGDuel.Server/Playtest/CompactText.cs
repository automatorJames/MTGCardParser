using System.Text;
using MTGDuel.Server.Assistant;
using MTGDuel.Server.Views;

namespace MTGDuel.Server.Playtest;

/// <summary>
/// The playtest protocol's terse text (tools/playtest/PROTOCOL.md): a permanent on one line, the whole board on request,
/// and otherwise only what changed since the playtester's last decision (the log lines, life, the permanents that came,
/// went or changed, the hand), then the decision with its numbered options. "you" and "opp" stand for the two players.
/// </summary>
public static class CompactText
{
    /// <summary>The most log lines a delta carries; earlier ones are counted, and the log tool shows them.</summary>
    public const int MaxDeltaLines = 60;

    static string Who(SeatView view, int player) => player == view.Viewer ? "you" : "opp";

    /// <summary>A permanent: "#12 Grizzly Bears 2/2 [Flying] T sick dmg2 +1/+1:2 atk blk#9 on#4".</summary>
    public static string Permanent(SeatView view, ObjectView o)
    {
        var text = new StringBuilder();
        text.Append($"#{o.Id} {(o.FaceDown ? "face-down " : "")}{o.Name ?? "hidden"}");
        if (o.Power is not null || o.Toughness is not null)
            text.Append($" {(o.Power is { } p ? p.ToString() : "*")}/{(o.Toughness is { } t ? t.ToString() : "*")}");
        if (o.Types?.Contains("Planeswalker") == true && o.Loyalty is { } loyalty && o.Counters?.ContainsKey("loyalty") != true)
            text.Append($" loyalty {loyalty}");
        if (o.Keywords is { Count: > 0 } k)
            text.Append($" [{string.Join(",", k)}]");
        if (o.Tapped)
            text.Append(" T");
        if (o.Sick)
            text.Append(" sick");
        if (o.Damage > 0)
            text.Append($" dmg{o.Damage}");
        foreach (var (kind, n) in o.Counters ?? new Dictionary<string, int>())
            text.Append(kind == ViewProjector.ClassLevel ? $" level{n}" : $" {kind}:{n}");
        if (o.Attacking)
            text.Append(o.AttackTarget is { Object: { } at } ? $" atk#{at}" : " atk");
        if (o.Blocking is { Count: > 0 } blocked)
            text.Append(" blk" + string.Join("", blocked.Select(x => $"#{x}")));
        if (o.AttachedTo is { } to)
            text.Append($" on#{to}");
        if (o.AttachedToPlayer is { } player)
            text.Append($" on {Who(view, player)}");
        if (o.PhasedOut)
            text.Append(" phased-out");
        if (o.Limits is { Count: > 0 } limits)
            text.Append($" ({string.Join("; ", limits)})");
        if (o.Active is { Count: > 0 } active)
            text.Append($" [{string.Join(", ", active)} active]");
        if (o.LostAbilities)
            text.Append(" no-abilities");
        if (o.Owner != o.Controller)
            text.Append($" owner {Who(view, o.Owner)}");
        return text.ToString();
    }

    static string CardName(SeatView view, int id) => view.Objects.FirstOrDefault(x => x.Id == id) is { } o ? $"{o.Name ?? "hidden"} #{id}" : $"#{id}";

    static string Status(PlayerView p, bool you) =>
        $"{(you ? "you" : "opp")} {p.Life} life" + (p.Poison > 0 ? $", {p.Poison} poison" : "") + (p.Energy > 0 ? $", {p.Energy} energy" : "")
        + (p.Speed > 0 ? $", speed {p.Speed}" : "") + (p.CitysBlessing ? ", city's blessing" : "") + (p.Monarch ? ", monarch" : "") + (p.Initiative ? ", initiative" : "")
        + (p.Counters is { Count: > 0 } counters ? string.Concat(counters.Select(x => $", {x.Value} {x.Key.ToLowerInvariant()}")) : "")
        + $", hand {p.Hand.Count}, library {p.LibraryCount}, graveyard {p.Graveyard.Count}" + (p.Exile.Count > 0 ? $", exile {p.Exile.Count}" : "");

    static string Heading(SeatView view) =>
        $"t{view.Turn} {view.Step} ({(view.ActivePlayer == view.Viewer ? "your" : "opp's")} turn)";

    static string Stack(SeatView view) => view.Stack.Count == 0 ? null
        : "stack (top first): " + string.Join("; ", view.Stack.Select(s =>
            $"{s.SourceName ?? s.CardName ?? s.Text}{(s.Source is { } from ? $" #{from}" : "")} ({s.Kind}, {Who(view, s.Controller)})"
            + (s.X > 0 ? $" X={s.X}" : "")
            + (s.Targets is { Count: > 0 } t ? " -> " + string.Join(", ", t.Select(x => PlaytestText.Target(view, x))) : "")));

    /// <summary>The whole board: each player, your hand, every permanent, graveyards and exile by name, the stack.</summary>
    public static string Board(SeatView view)
    {
        var text = new StringBuilder();
        var names = string.Join(", ", view.Players.Select(p => $"{(p.Id == view.Viewer ? "you" : "opp")}={p.Name}"));
        text.AppendLine($"BOARD {Heading(view)} [{names}]");
        foreach (var p in view.Players.OrderBy(p => p.Id == view.Viewer ? 0 : 1))
        {
            var you = p.Id == view.Viewer;
            text.AppendLine(Status(p, you));
            if (you)
                text.AppendLine($"  hand: {(p.Hand.Count == 0 ? "-" : string.Join("; ", p.Hand.Select(id => view.Objects.FirstOrDefault(x => x.Id == id) is { } o ? Permanent(view, o) : $"#{id}")))}");
            foreach (var o in view.Objects.Where(x => x.Zone == "Battlefield" && x.Controller == p.Id))
                text.AppendLine($"  {Permanent(view, o)}");
            if (p.Graveyard.Count > 0)
                text.AppendLine($"  graveyard: {string.Join(", ", p.Graveyard.Select(id => CardName(view, id)))}");
            if (p.Exile.Count > 0)
                text.AppendLine($"  exile: {string.Join(", ", p.Exile.Select(id => CardName(view, id)))}");
        }
        if (Stack(view) is { } stack)
            text.AppendLine(stack);
        return text.ToString();
    }

    /// <summary>
    /// What changed between two views of the same game: the log lines in between (the last <see cref="MaxDeltaLines"/>),
    /// life and the other counts, permanents that came (+), went (-, with where to) or changed (~, as they are now),
    /// cards in and out of your hand, graveyards' newcomers, and the stack as it is.
    /// </summary>
    public static string Delta(SeatView before, SeatView now, IReadOnlyList<LogLine> lines, IReadOnlyList<string> auto = null)
    {
        var text = new StringBuilder();
        text.AppendLine(Heading(now));
        if (lines.Count > MaxDeltaLines)
            text.AppendLine($"({lines.Count - MaxDeltaLines} earlier log lines left out: log from={lines[0].Index})");
        string step = null;
        foreach (var line in lines.TakeLast(MaxDeltaLines))
        {
            var at = $"t{line.Turn} {line.Step}";
            if (at != step && line.Step is not null)
            {
                text.AppendLine($"-- {at}");
                step = at;
            }
            text.AppendLine($"#{line.Index} {line.Text}");
        }
        if (auto is { Count: > 0 })
            text.AppendLine($"auto-answered for you: {string.Join("; ", auto.GroupBy(x => x).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key))}");

        foreach (var p in now.Players)
        {
            var was = before.Players.FirstOrDefault(x => x.Id == p.Id);
            var you = p.Id == now.Viewer;
            var changes = new List<string>();
            void Count(string what, int from, int to)
            {
                if (from != to)
                    changes.Add($"{what} {from}->{to}");
            }
            if (was is not null)
            {
                Count("life", was.Life, p.Life);
                Count("poison", was.Poison, p.Poison);
                Count("energy", was.Energy, p.Energy);
                Count("library", was.LibraryCount, p.LibraryCount);
                if (!you)
                    Count("hand", was.Hand.Count, p.Hand.Count);
                if (was.Monarch != p.Monarch)
                    changes.Add(p.Monarch ? "became the monarch" : "no longer the monarch");
                if (was.Initiative != p.Initiative)
                    changes.Add(p.Initiative ? "took the initiative" : "lost the initiative");
            }
            if (changes.Count > 0)
                text.AppendLine($"{(you ? "you" : "opp")}: {string.Join(", ", changes)}");
            if (you && was is not null)
            {
                var gained = p.Hand.Except(was.Hand).Select(id => CardName(now, id)).ToList();
                var lost = was.Hand.Except(p.Hand).Select(id => CardName(before, id)).ToList();
                if (gained.Count + lost.Count > 0)
                    text.AppendLine($"hand: {string.Join(" ", gained.Select(x => "+" + x).Concat(lost.Select(x => "-" + x)))}");
            }
            if (was is not null && p.Graveyard.Except(was.Graveyard).ToList() is { Count: > 0 } dead)
                text.AppendLine($"{(you ? "your" : "opp's")} graveyard +{string.Join(", +", dead.Select(id => CardName(now, id)))}");
        }

        var old = before.Objects.Where(x => x.Zone == "Battlefield").ToDictionary(x => x.Id);
        var current = now.Objects.Where(x => x.Zone == "Battlefield").ToList();
        foreach (var o in current)
            if (!old.TryGetValue(o.Id, out var was))
                text.AppendLine($"+ {Who(now, o.Controller)} {Permanent(now, o)}");
            else if (Permanent(before, was) is var a && Permanent(now, o) is var b && (a != b || was.Controller != o.Controller))
                text.AppendLine($"~ {Who(now, o.Controller)} {b}");
        foreach (var (id, was) in old)
            if (current.All(x => x.Id != id))
            {
                var where = now.Objects.FirstOrDefault(x => x.Id == id)?.Zone;
                text.AppendLine($"- {Who(before, was.Controller)} #{id} {was.Name ?? "hidden"}{(where is null ? "" : $" -> {where}")}");
            }
        if (Stack(now) is { } stack)
            text.AppendLine(stack);
        return text.ToString();
    }

    /// <summary>The decision and its numbered options, with the one-word field its answer takes.</summary>
    public static string Decision(SeatView view, PromptView prompt)
    {
        var text = new StringBuilder();
        text.AppendLine($"DECISION seq={prompt.Seq} {prompt.Kind}: {prompt.Text}");
        switch (prompt.Kind)
        {
            case "action":
                foreach (var a in (prompt.Actions ?? []).Where(x => !x.ViaLand))
                    if (!a.Disabled && (a.Kind != "mana" || !a.Text.StartsWith("Add {", StringComparison.Ordinal)))
                        text.AppendLine($" {a.Index}: {a.Text}{PlaytestText.From(view, a)}{(a.MaxX > 0 ? $" (X up to {a.MaxX})" : "")}{(a.Kind == "mana" ? a.AutoPay ? " (mana ability; payment uses it)" : " (mana ability; payment doesn't)" : "")}");
                text.AppendLine("answer: index");
                break;
            case "targets" or "bottom":
                for (var i = 0; i < (prompt.Candidates?.Count ?? 0); i++)
                    text.AppendLine($" {i}: {PlaytestText.Target(view, prompt.Candidates[i])}");
                text.AppendLine($"answer: picks ({(prompt.Min == prompt.Max ? $"exactly {prompt.Min}" : $"{prompt.Min}-{prompt.Max}")}){(prompt.Cancelable ? " or cancel" : "")}");
                break;
            case "attackers":
                for (var i = 0; i < (prompt.Attackers?.Count ?? 0); i++)
                    text.AppendLine($" {i}: {PlaytestText.Name(view, prompt.Attackers[i])}");
                if (prompt.Defenders is { Count: > 1 } defenders)
                {
                    for (var i = 0; i < defenders.Count; i++)
                        text.AppendLine($" at {i}: {PlaytestText.Target(view, defenders[i])}");
                    text.AppendLine("answer: picks (any; [] for none), at (per pick; default the player)");
                }
                else
                    text.AppendLine("answer: picks (any; [] for none)");
                break;
            case "blockers":
                for (var i = 0; i < (prompt.Blocks?.Count ?? 0); i++)
                    text.AppendLine($" {i}: {PlaytestText.Name(view, prompt.Blocks[i].Blocker)} blocks {PlaytestText.Name(view, prompt.Blocks[i].Attacker)}");
                text.AppendLine("answer: picks (any; [] for none)");
                break;
            case "choose":
                for (var i = 0; i < (prompt.Choices?.Count ?? 0); i++)
                    text.AppendLine($" {i}: {prompt.Choices[i]}");
                text.AppendLine(prompt.AnyName is null ? "answer: index" : $"answer: index, or name (any {MTGEngine.Core.Choices.Describe(prompt.AnyName)}'s name)");
                break;
            case "number":
                text.AppendLine($"answer: number ({prompt.Min}-{prompt.Max})");
                break;
            case "divide":
                for (var i = 0; i < (prompt.Shares?.Count ?? 0); i++)
                    text.AppendLine($" {i}: {PlaytestText.Name(view, prompt.Shares[i].Object)} ({prompt.Shares[i].Lethal} is lethal; {prompt.Shares[i].Suggested} suggested)");
                text.AppendLine($"answer: amounts (one for each, {prompt.Max} in all; left out for the suggested ones)");
                break;
            case "mulligan":
                text.AppendLine("answer: yes (keep) or yes=false (mulligan)");
                break;
            default:
                text.AppendLine("answer: yes (true/false)");
                break;
        }
        return text.ToString();
    }
}
