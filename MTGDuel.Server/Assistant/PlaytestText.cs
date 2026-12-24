using System.Text;
using MTGDuel.Server.Views;

namespace MTGDuel.Server.Assistant;

/// <summary>
/// The game as the AI playtester reads it between moves: a compact board (life, hands, permanents with power and
/// toughness, the stack) and the decision in front of it, every option numbered the way <c>decide</c> takes it back.
/// </summary>
public static class PlaytestText
{
    public static string Board(SeatView view)
    {
        string Name(int id) => view.Objects.FirstOrDefault(x => x.Id == id) is { } o ? Short(o) : $"#{id}";
        var text = new StringBuilder();
        text.AppendLine($"Turn {view.Turn}, {view.Players.First(p => p.Id == view.ActivePlayer).Name}'s {view.Step}.");
        foreach (var p in view.Players)
        {
            var you = p.Id == view.Viewer;
            text.AppendLine($"{p.Name}{(you ? " (you)" : "")}: {p.Life} life{(p.Poison > 0 ? $", {p.Poison} poison" : "")}{(p.Energy > 0 ? $", {p.Energy} energy" : "")}{(p.Speed > 0 ? $", speed {p.Speed}{(p.Speed >= 4 ? " (max)" : "")}" : "")}{(p.CitysBlessing ? ", city's blessing" : "")}{(p.Monarch ? ", the monarch" : "")}{(p.Initiative ? ", has the initiative" : "")}{(p.Counters is { Count: > 0 } held ? string.Concat(held.Select(x => $", {x.Value} {x.Key.ToLowerInvariant()} counter{(x.Value == 1 ? "" : "s")}")) : "")}, library {p.LibraryCount}, " +
                (you ? $"hand: {string.Join("; ", p.Hand.Select(Name))}" : $"{p.Hand.Count} cards in hand") +
                (p.Graveyard.Count > 0 ? $"; graveyard: {string.Join(", ", p.Graveyard.Select(id => view.Objects.FirstOrDefault(x => x.Id == id)?.Name ?? "?"))}" : ""));
            var permanents = view.Objects.Where(x => x.Zone == "Battlefield" && x.Controller == p.Id).ToList();
            text.AppendLine($"  battlefield: {(permanents.Count == 0 ? "nothing" : string.Join("; ", permanents.Select(o => Permanent(view, o))))}");
        }
        if (view.Stack.Count > 0)
            // The view lists the stack top first already.
            text.AppendLine("Stack (top first): " + string.Join("; ", view.Stack.Select(s =>
                // The source's number, to tell which of two Basking Rootwallas the pump is on; sourceless triggers
                // (emblems, epic) fall back to their description instead of leaving the name blank.
                $"{s.SourceName ?? s.CardName ?? s.Text}{(s.Source is { } from ? $" #{from}" : "")} ({s.Kind}, {view.Players.First(p => p.Id == s.Controller).Name})" +
                (s.Targets is { Count: > 0 } t ? " targeting " + string.Join(", ", t.Select(x => Target(view, x))) : ""))));
        return text.ToString();
    }

    public static string Decision(SeatView view, PromptView prompt)
    {
        var text = new StringBuilder();
        text.AppendLine($"DECISION seq={prompt.Seq} ({prompt.Kind}): {prompt.Text}");
        switch (prompt.Kind)
        {
            case "action":
                foreach (var a in (prompt.Actions ?? []).Where(x => !x.ViaLand))
                    // Mana payment uses doesn't need listing; a mana ability it doesn't (Lion's Eye Diamond) is the player's to activate.
                    if (!a.Disabled && (a.Kind != "mana" || !a.Text.StartsWith("Add {", StringComparison.Ordinal)))
                        text.AppendLine($"  index {a.Index}: {a.Text}{From(view, a)}{(a.MaxX > 0 ? $" (X up to {a.MaxX}: you'll be asked)" : "")}{(a.Kind == "mana" ? (a.AutoPay ? " (a mana ability: payment uses it if needed)" : " (a mana ability: payment doesn't use it)") : "")}");
                text.AppendLine("  Answer with decide(seq, index). Mana is paid for you; pass is the 'pass' option.");
                break;
            case "targets" or "bottom":
                for (var i = 0; i < (prompt.Candidates?.Count ?? 0); i++)
                    text.AppendLine($"  pick {i}: {Target(view, prompt.Candidates[i])}");
                text.AppendLine($"  Choose {(prompt.Min == prompt.Max ? $"exactly {prompt.Min}" : $"{prompt.Min} to {prompt.Max}")}: decide(seq, picks=[…]){(prompt.Cancelable ? "; or cancel=true to back out of the spell" : "")}.");
                break;
            case "attackers":
                for (var i = 0; i < (prompt.Attackers?.Count ?? 0); i++)
                    text.AppendLine($"  pick {i}: {Name(view, prompt.Attackers[i])}");
                if (prompt.Defenders is { Count: > 1 } defenders)
                {
                    for (var i = 0; i < defenders.Count; i++)
                        text.AppendLine($"  at {i}: {Target(view, defenders[i])}");
                    text.AppendLine("  Choose which attack: decide(seq, picks=[…], at=[…]): at gives, for each pick in order, what it attacks (default: the player); picks=[] attacks with nothing.");
                }
                else
                    text.AppendLine("  Choose which attack: decide(seq, picks=[…]); picks=[] attacks with nothing.");
                break;
            case "blockers":
                var showAttackTarget = view?.Objects.Any(x => x.Zone == "Battlefield" && x.Types?.Any(t => t is "Planeswalker" or "Battle") == true) == true;
                for (var i = 0; i < (prompt.Blocks?.Count ?? 0); i++)
                {
                    var attacker = view?.Objects.FirstOrDefault(x => x.Id == prompt.Blocks[i].Attacker);
                    var atSuffix = attacker?.AttackTarget is { } at && (at.Object is not null || showAttackTarget) ? $" (attacking {Target(view, at)})" : "";
                    text.AppendLine($"  pick {i}: {Name(view, prompt.Blocks[i].Blocker)} blocks {Name(view, prompt.Blocks[i].Attacker)}{atSuffix}");
                }
                text.AppendLine("  Choose the blocks: decide(seq, picks=[…]); picks=[] blocks nothing.");
                break;
            case "choose":
                for (var i = 0; i < (prompt.Choices?.Count ?? 0); i++)
                    text.AppendLine($"  index {i}: {prompt.Choices[i]}");
                text.AppendLine(prompt.AnyName is null ? "  decide(seq, index)." : $"  decide(seq, index), or any {MTGEngine.Core.Choices.Describe(prompt.AnyName)}'s name: decide(seq, name=\"Card Name\"); the list is only the names you've seen.");
                break;
            case "number":
                text.AppendLine($"  decide(seq, number) with a number from {prompt.Min} to {prompt.Max}.");
                break;
            case "divide":
                for (var i = 0; i < (prompt.Shares?.Count ?? 0); i++)
                    text.AppendLine($"  {i}: {Name(view, prompt.Shares[i].Object)} ({prompt.Shares[i].Lethal} is lethal; {prompt.Shares[i].Suggested} suggested)");
                text.AppendLine($"  Divide the {prompt.Max} damage: decide(seq, amounts=[…]) with one amount for each, in this order; leave amounts out for the suggested ones.");
                break;
            case "mulligan":
                text.AppendLine("  decide(seq, yes=true) keeps the hand; yes=false mulligans.");
                break;
            default:
                text.AppendLine("  decide(seq, yes=true|false).");
                break;
        }
        return text.ToString();
    }

    /// <summary>The answer <c>decide</c>'s arguments make for this prompt.</summary>
    public static PromptAnswer Answer(PromptView prompt, int? index, IReadOnlyList<int> picks, bool? yes, int? number, bool cancel, string name = null, IReadOnlyList<int> at = null, string expect = null, IReadOnlyList<int> amounts = null)
    {
        picks ??= [];
        // The option's text, or its start, as the player read it: refused when the index now names something else (a land
        // played shifted the list, and index 2, meant for "{2}{r}, sacrifice this artifact", tapped a Plains for mana).
        if (!string.IsNullOrWhiteSpace(expect) && index is { } meant && prompt.Kind is "action" or "choose")
        {
            var listed = prompt.Kind == "action" ? prompt.Actions?.FirstOrDefault(x => x.Index == meant)?.Text : prompt.Choices is { } choices && meant >= 0 && meant < choices.Count ? choices[meant] : null;
            if (listed is null || !listed.StartsWith(expect.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"index {meant} is \"{listed ?? "nothing"}\", not \"{expect.Trim()}\": the options changed, so read them again");
        }
        // Only a choice that can be backed out of takes a cancel: elsewhere it would be an empty answer (a sacrifice cost unpaid).
        if (cancel && !prompt.Cancelable)
            throw new ArgumentException("this choice can't be cancelled: pick from the listed options");
        // An index where picks are asked for was read as no picks: a playtester's whole attack skipped on "index=0".
        if (index is not null && prompt.Kind is "targets" or "bottom" or "attackers" or "blockers")
            throw new ArgumentException($"this {prompt.Kind} decision takes picks=… (none for an empty choice), not index");
        T[] Picked<T>(IReadOnlyList<T> from) => from is null ? [] : picks.Select(i => i >= 0 && i < from.Count ? from[i] : throw new ArgumentException($"pick {i} isn't one of the {from.Count} listed")).ToArray();
        return prompt.Kind switch
        {
            "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: Picked(prompt.Candidates), Cancel: cancel),
            "attackers" => new PromptAnswer(prompt.Seq, Objects: Picked(prompt.Attackers),
                AttackAt: at?.Select(i => i >= 0 && i < (prompt.Defenders?.Count ?? 0) ? i : throw new ArgumentException($"at {i} isn't one of the {prompt.Defenders?.Count ?? 0} listed")).ToArray()),
            "blockers" => new PromptAnswer(prompt.Seq, Blocks: Picked(prompt.Blocks)),
            // Out of range is said, not clamped: X = 4 asked for and X = 1 cast cost two exiled cards for nothing (March of Wretched Sorrow).
            "number" when number is { } n && (n < prompt.Min || n > prompt.Max) => throw new ArgumentException($"number {n} is outside {prompt.Min} to {prompt.Max}"),
            "number" => new PromptAnswer(prompt.Seq, Number: number ?? prompt.Min),
            "divide" when amounts is null && (index ?? number) is null && picks.Count == 0 => new PromptAnswer(prompt.Seq, Amounts: prompt.Shares.Select(x => x.Suggested).ToList()),
            "divide" when amounts is null || amounts.Count != prompt.Shares.Count || amounts.Any(x => x < 0) || amounts.Sum(x => (long)x) != prompt.Max
                => throw new ArgumentException($"this decision takes amounts=[…]: one for each of the {prompt.Shares.Count} creatures, {prompt.Max} in all"),
            "divide" => new PromptAnswer(prompt.Seq, Amounts: amounts),
            "choose" when prompt.AnyName is not null && !string.IsNullOrWhiteSpace(name) => new PromptAnswer(prompt.Seq, Index: index ?? 0, Text: name),
            "action" or "choose" => new PromptAnswer(prompt.Seq, Index: index ?? throw new ArgumentException("This decision needs an index.")),
            _ => new PromptAnswer(prompt.Seq, Yes: yes ?? throw new ArgumentException("This decision needs yes=true or yes=false.")),
        };
    }

    internal static string Name(SeatView view, int id) => view.Objects.FirstOrDefault(x => x.Id == id) is { } o ? Short(o) : $"#{id}";

    internal static string Target(SeatView view, TargetView t) =>
        t.Player is { } p ? view.Players.FirstOrDefault(x => x.Id == p)?.Name ?? $"player {p}"
        // A target since gone from the game (a token): by the name it had.
        : t.Object is { } gone && t.Gone is { } had && view.Objects.All(x => x.Id != gone) ? $"{had} #{gone} (gone)"
        : t.Object is { } o ? Name(view, o) + (view.Objects.FirstOrDefault(x => x.Id == o) is { Zone: not "Battlefield" } obj ? $" (in {obj.Zone})" : "")
        // A spell or ability on the stack by what it is (Stifle's choice read "stack item 20").
        : t.Ability is { } a ? view.Stack?.FirstOrDefault(x => x.Id == a) is { } item ? $"{item.SourceName ?? item.CardName ?? item.Text}: {item.Text} (stack item {a})" : $"stack item {a}" : "?";

    /// <summary>
    /// The permanent an ability is of, by name and number as the board shows it: with four Mishra's Factories, which one's
    /// "{1}: becomes a 2/2 Assembly-Worker" this is.
    /// </summary>
    internal static string From(SeatView view, ActionOption action) =>
        action.Kind is "activate" or "mana" && action.Object is { } id
            ? view?.Objects.FirstOrDefault(x => x.Id == id) is { } source ? $" (of {source.Name ?? "a hidden card"} #{id})" : $" (of #{id})"
            : "";

    // A */N or N/* creature in hand (Tymaret, Chosen from Death: 2/*) has one stat null; show "*" instead of a blank.
    internal static string Short(ObjectView o) => $"{(o.FaceDown ? "face-down " : "")}{o.Name ?? "a hidden card"} #{o.Id}"
        + (o.Power is not null || o.Toughness is not null ? $" {(o.Power is { } p ? p.ToString() : "*")}/{(o.Toughness is { } t ? t.ToString() : "*")}" : "");

    static string Permanent(SeatView view, ObjectView o)
    {
        var parts = new List<string> { Short(o) };
        if (o.Keywords is { Count: > 0 } k)
            parts.Add($"[{string.Join(", ", k)}]");
        if (o.Counters is { Count: > 0 } c)
            parts.Add(string.Join(", ", c.Select(x => x.Key == ViewProjector.ClassLevel ? $"{x.Key} {x.Value}" : $"{x.Value} {x.Key}")));
        if (o.Damage > 0)
            parts.Add($"{o.Damage} damage");
        if (o.PhasedOut)
            parts.Add("phased out (as though it didn't exist)");
        if (o.Tapped)
            parts.Add("tapped");
        if (o.Sick)
            parts.Add("summoning sick");
        if (o.Attacking)
        {
            var hasWalkers = view.Objects.Any(x => x.Zone == "Battlefield" && x.Types?.Any(t => t is "Planeswalker" or "Battle") == true);
            parts.Add(o.AttackTarget is { } at && (at.Object is not null || hasWalkers) ? $"attacking {Target(view, at)}" : "attacking");
        }
        // Who blocks whom, on the blocker: "blocking #99".
        if (o.Blocking is { Count: > 0 } blocked)
            parts.Add("blocking " + string.Join(" and ", blocked.Select(x => $"#{x}")));
        if (o.AttachedTo is { } to)
            parts.Add($"on #{to}");
        return string.Join(", ", parts);
    }
}
