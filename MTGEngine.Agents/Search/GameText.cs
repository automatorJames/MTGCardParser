using System.Text;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// A game told as text while it is played, for reading: before each choice what has happened since the last, the board as it stands, what was
/// offered and what was picked, with what a search made of the candidates.
/// </summary>
/// <param name="alone">Only the choices and boards, not the events between them.</param>
public sealed class GameText(TextWriter writer, bool alone = false)
{
    int _events;
    string _shown;
    public int Decisions { get; private set; }

    static string Name(GameState state, ObjectId id) => state.Object(id) is { } o ? $"{(o.FaceDown ? "face-down " : "")}{o.Card.Name}#{id.Value}" : $"#{id.Value}";
    static string Name(GameState state, ObjectId? id) => id is { } some ? Name(state, some) : "?";
    static string Name(GameState state, TargetRef target) => target.IsPlayer ? $"P{target.Player.Value.Value}" : target.IsObject ? Name(state, target.Object.Value) : "a stack item";
    static string Names(GameState state, IEnumerable<ObjectId> ids) => string.Join(", ", ids.Select(x => Name(state, x)));

    static string Action(GameState state, LegalAction action) => action switch
    {
        PassPriority => "pass",
        PlayLand x => $"land {Name(state, x.Card)}",
        CastSpell x => $"cast {Name(state, x.Card)}{(x.Alternative >= 0 ? $" (alternative {x.Alternative})" : "")}{(x.Free ? " free" : "")}{(x.MaxX > 0 ? $" X≤{x.MaxX}" : "")}",
        ActivateAbility x => $"activate {Name(state, x.Source)}[{x.Index}] {x.Text}",
        TurnFaceUp x => $"turn up {Name(state, x.Permanent)}",
        TakeCompanion x => $"fetch the companion {Name(state, x.Card)}",
        UnlockDoor x => $"unlock {(x.Back ? "second" : "first")} door of {Name(state, x.Room)}",
        _ => action.ToString(),
    };

    /// <summary>A player's permanents: the lands summed up, the rest each with what it is now.</summary>
    static string Board(GameState state, PlayerId player)
    {
        var mine = state.Battlefield.Where(x => x.Controller == player).ToList();
        var lands = mine.Where(x => x.Card.IsLand && !Characteristics.Of(state, x).IsCreature).ToList();
        var text = new StringBuilder($"{lands.Count(x => !x.Tapped)}/{lands.Count} lands ({string.Join(" ", lands.GroupBy(x => x.Card.Name).Select(x => $"{x.Count()} {x.Key}"))})");
        foreach (var x in mine.Except(lands))
        {
            var traits = Characteristics.Of(state, x);
            text.Append($" | {Name(state, x.Id)}");
            if (traits.IsCreature)
                text.Append($" {traits.Power}/{traits.Toughness}{(x.Damage > 0 ? $"-{x.Damage}" : "")}{(traits.Keywords.Any() ? $" [{string.Join(" ", traits.Keywords)}]" : "")}");
            if (x.Tapped)
                text.Append(" T");
            if (x.EnteredThisTurn)
                text.Append(" new");
            if (Game.IsRoom(x))
                text.Append($" doors:{x.Chosen(Game.DoorsChoice)}");
            if (x.AttachedTo is { } host)
                text.Append($" on #{host.Value}");
            if (x.CountersInAll > 0)
                text.Append($" {{{string.Join(", ", x.CounterMap.Select(c => $"{c.Value} {c.Key}"))}}}");
            if (x.Attacking)
                text.Append(" ATTACKING");
            if (x.Blocking is not null)
                text.Append($" BLOCKING {string.Join(",", x.BlockingAll)}");
        }
        return text.ToString();
    }

    /// <summary>The position as text: each player's life, hand, permanents and graveyard, and the stack. Everything shows, the opponent's hand too: for reading, not for a bot.</summary>
    internal static string Position(GameState s)
    {
        string Yard(PlayerState p) => $"graveyard {p.Graveyard.Count} ({p.Graveyard.Select(s.Object).Where(x => x is not null).SelectMany(x => x.Card.Types).Distinct().Count()} types): {string.Join(", ", p.Graveyard.Select(x => s.Object(x)?.Card.Name))}";
        var text = string.Join("\n", s.Players.Select(p => $"    P{p.Id.Value} life {p.Life} library {p.Library.Count} hand [{Names(s, p.Hand)}]\n       {Board(s, p.Id)}\n       {Yard(p)}"));
        if (s.Stack.Count > 0)
            text += $"\n    stack: {string.Join(" / ", s.Stack.Select(x => $"P{x.Controller.Value} {(x.Spell is { } spell ? Name(s, spell) : $"{Name(s, x.Source)}'s {x.Description}")}{(x.Targets is { Count: > 0 } ? $" at {string.Join(", ", x.Targets.Select(t => Name(s, t)))}" : "")}"))}";
        return text;
    }

    void State(Game game)
    {
        var text = Position(game.State);
        if (text == _shown)
            return;
        _shown = text;
        writer.WriteLine(text);
    }

    public string Decision(Game game, Decision decision, DecisionResponse response, IReadOnlyList<(string Plan, int Rollouts, double WinChance)> search)
    {
        var s = game.State;
        string Picked(IEnumerable<TargetRef> of) => string.Join(", ", (of ?? []).Select(x => Name(s, x)));
        var line = decision switch
        {
            ChooseAction { Paying: null } x when search is not null || response.Index != 0 || x.Options.Any(o => o is not (PassPriority or ActivateAbility))
                => $"offered: {string.Join("; ", x.Options.Skip(1).Select(o => Action(s, o)))}\n  => {(response.Index < x.Options.Count ? Action(s, x.Options[response.Index]) : "?")}",
            ChooseAttackers { Candidates.Count: > 0 } x => $"attackers among {Names(s, x.Candidates)}\n  => ATTACK {(response.Attacks is { } attacks ? string.Join(", ", attacks.Select(a => Name(s, a.Attacker))) : Names(s, response.Objects ?? []))}",
            ChooseBlockers { LegalBlocks.Count: > 0 } => $"blocks\n  => BLOCK {string.Join(", ", (response.Blocks ?? []).Select(b => $"{Name(s, b.Attacker)} with {Name(s, b.Blocker)}"))}",
            ChooseTargets { Candidates.Count: > 0 } x => $"{x.Prompt} ({x.Min}-{x.Max}{(x.Source is { } source ? $", for {Name(s, source)}" : "")}) among {Picked(x.Candidates)}\n  => {Picked(response.Targets ?? response.Objects?.Select(TargetRef.Of))}",
            YesNo x => $"{x.Prompt}\n  => {(response.Yes ? "yes" : "no")}",
            ChooseOne { Options.Count: > 1 } x => $"{x.Prompt}: {string.Join(" / ", x.Options)}\n  => {(response.Text ?? x.Options.ElementAtOrDefault(response.Index))}",
            ChooseNumber x when x.Max > x.Min => $"{x.Prompt} {x.Min}-{x.Max}\n  => {response.Number}",
            DivideDamage x => $"{x.Prompt}\n  => {string.Join(", ", x.Divided(response).Select((n, i) => $"{n} to {Name(s, x.Among[i].Creature)}"))}",
            _ => null,
        };
        if (line is null)
            return null;
        if (!alone)
            Events(game);
        Decisions++;
        State(game);
        if (search is not null)
            line = line.Replace("\n  =>", $"\n  searched: {string.Join(" | ", search.Select(x => $"{x.Plan} {x.WinChance:F3}/{x.Rollouts}"))}\n  =>");
        line = $"[{Decisions}] T{s.Turn} {s.Step} P{decision.Player.Value}: {line}";
        writer.WriteLine(line);
        return line;
    }

    /// <summary>What has happened since the last line, less the bookkeeping.</summary>
    public void Events(Game game)
    {
        var s = game.State;
        for (; _events < game.Log.Count; _events++)
        {
            var text = game.Log[_events] switch
            {
                TurnBegan x => $"\n===== TURN {x.Turn} (P{x.Player.Value}) =====",
                StepBegan { Step: Step.Main1 or Step.BeginCombat or Step.Main2 or Step.End } x => $"--- {x.Step}",
                Drew x => $"P{x.Player.Value} draws {Name(s, x.Card)}",
                DamageDealt x => $"{Name(s, x.Source)} deals {x.Amount} to {Name(s, x.Target)}",
                LifeChanged x => $"P{x.Player.Value} life {x.Delta:+#;-#} ({x.Reason})",
                CountersChanged x => $"{x.Delta:+#;-#} {x.Kind} on {Name(s, x.Object)}",
                LandPlayed x => $"P{x.Player.Value} plays {Name(s, x.Land)}",
                SpellCast x => $"P{x.Item.Controller.Value} casts {Name(s, x.Item.Spell)}{(x.Item.Targets is { Count: > 0 } t ? $" at {string.Join(", ", t.Select(y => Name(s, y)))}" : "")}",
                AbilityActivated x => $"P{x.Item.Controller.Value} activates {Name(s, x.Item.Source)}",
                Triggered x => $"trigger of {Name(s, x.Item.Source)}: {x.Item.Description}",
                Countered x => "countered",
                Fizzled => "fizzled",
                AttackersDeclared x => $"P{x.Player.Value} attacks with {Names(s, x.Attackers)}",
                BlockersDeclared { Blocks.Count: > 0 } x => $"P{x.Player.Value} blocks {string.Join(", ", x.Blocks.Select(b => $"{Name(s, b.Attacker)} with {Name(s, b.Blocker)}"))}",
                ZoneMoved { From: not Zone.Library } x when x.To is Zone.Graveyard or Zone.Exile or Zone.Hand || x.To == Zone.Battlefield => $"{Name(s, x.Object)} {x.From} -> {x.To}",
                ZoneMoved { To: Zone.Battlefield } x => $"{Name(s, x.Object)} {x.From} -> {x.To}",
                Milled x => $"P{x.Player.Value} mills {Name(s, x.Card)}",
                Discarded x => $"P{x.Player.Value} discards {Name(s, x.Card)}",
                Sacrificed x => $"P{x.Player.Value} sacrifices {Name(s, x.Object)}",
                TurnedFace x => $"{Name(s, x.Object)} turned face {(x.FaceDown ? "down" : "up")}",
                DoorUnlocked x => $"P{x.Player.Value} unlocks the {(x.Back ? "second" : "first")} door of {Name(s, x.Room)}",
                Scryed x => $"P{x.Player.Value} {(x.Surveil ? "surveils" : "scries")}: top {Names(s, x.Top)}, away {Names(s, x.Bottom)}",
                PlayerLost x => $"P{x.Player.Value} loses ({x.Reason})",
                EffectSkipped x => $"!! skipped {x.Kind}: {x.Why}",
                _ => null,
            };
            if (text is not null)
                writer.WriteLine($"  . {text}".Replace("  . \n", "\n"));
        }
    }
}
