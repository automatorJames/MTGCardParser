using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Search;

/// <summary>Plays that are plain waste as the position stands, which rollouts of a turn or two score as high as any other: what they use up is mana or a card, whose worth shows later.</summary>
public sealed partial class SearchAgent
{
    /// <summary>
    /// Whether the plan pays for putting an equipment on a creature that gets nothing by it as things stand: Chainsaw, +X/+0 for its counters, went for {3} onto a 1/1 with no counter
    /// on it, and with the two mana left the bot could cast Hand That Feeds or hold its trick, not both. Before combat it can wait for the second main phase, by when a creature may
    /// have died; then it is waste only if a spell that could be cast no longer can.
    /// </summary>
    static bool WornForNothing(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan)
    {
        var state = game.State;
        if (state.ActivePlayer != me || !state.IsMainPhase || !state.StackIsEmpty || actions[plan.Action] is not ActivateAbility action || state.Object(action.Source) is not { Zone: MTGEngine.Core.Zone.Battlefield } equipment)
            return false;
        var abilities = Characteristics.AbilitiesOf(state, equipment);
        if (abilities.ElementAtOrDefault(action.Index) is not ActivatedAbility { Effect: Attach { Attachment: Self } }
            // (One that watches its bearer, "whenever equipped creature attacks", gives it something.)
            || abilities.OfType<TriggeredAbility>().Any(x => x.Trigger is ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Attached } })
            || Settling(game, me, plan) is not { } settled || settled.State.Object(action.Source) is not { AttachedTo: { } on } || settled.State.Object(on) is not { } bearer || state.Object(on) is not { } before
            || Board(state) != Board(settled.State))
            return false;
        var (was, now) = (Characteristics.Of(state, before), Characteristics.Of(settled.State, bearer));
        if (was.Abilities.Count != now.Abilities.Count || was.Types.Count != now.Types.Count || new[] { "Attack", "Block", "BeBlocked" }.Any(x => was.Cant(x) != now.Cant(x)))
            return false;
        return state.Step == Step.Main1 || actions.OfType<CastSpell>().Select(x => Key(state, x)).Except(settled.Options.Select(x => Key(settled.State, x))).Any();
    }

    /// <summary>
    /// The permanents in hand that <paramref name="land"/> once played pays for, and that can't be cast yet: Gremlin Tamer, which makes a creature for each Aura, waited for its Plains
    /// while the Aura it would have seen was cast. (Not an Aura or what is turned away anyway: what they'd be cast at isn't asked here.)
    /// </summary>
    static IEnumerable<(string Key, Plan Plan, string Told)> PaidByTheLand(Game game, ChooseAction action, Plan land)
    {
        if (Settling(game, action.Player, land) is not { } settled)
            yield break;
        var now = action.Options.Select(x => Key(game.State, x)).ToHashSet();
        for (var i = 0; i < settled.Options.Count; i++)
            if (settled.Options[i] is CastSpell { Free: false } cast && Key(settled.State, cast) is var key && now.Add(key) && CastFace(settled.State, cast) is { IsPermanentCard: true, IsLand: false, IsAura: false } face
                && !face.Keywords.Contains("Flash") && !Restraint.DuplicateLegend(settled.State, action.Player, cast) && !Restraint.FindsNothing(settled.State, action.Player, cast) && !Restraint.ArrivesIdle(settled.State, action.Player, cast, true))
                yield return (key, new Plan(i), new Plan(i).Describe(settled.State, settled.Options));
    }
}
