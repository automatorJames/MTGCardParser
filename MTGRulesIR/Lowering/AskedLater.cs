using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Flip a coin at the beginning of the next end step. If you lose the flip, sacrifice that creature" (Goblin Kites), "at the
/// beginning of the next end step, sacrifice that creature. If you do, return this card to the battlefield" (Shifty Doppelganger):
/// what came of something that is only done later is asked then, as part of it. It had been asked at once, before there was an answer.
/// </summary>
public static class AskedLater
{
    static readonly Regex _targetsThen = new(@"\. at the beginning of [^,.]+, target\b", RegexOptions.IgnoreCase);
    static readonly Regex _theyCreate = new(@"\bif (the|that) player does, they create\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        var theyCreate = _theyCreate.IsMatch(text ?? "");
        if (text?.Contains("return that card", StringComparison.OrdinalIgnoreCase) == true)
            abilities = abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node is Sequence sequence ? ThatCard(sequence) : node)).ToList();
        // "…. At the beginning of the next end step, target land deals 3 damage to that creature" (Swooping Pteranodon): a trigger that has a target
        // of its own, chosen as it triggers (603.7c, 603.3d).
        if (_targetsThen.IsMatch(text ?? ""))
            abilities = abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node is Delayed { When: PhaseEvent, Effect: { } then } later
                && NodeWalker.Nodes(then).Any(n => n is ObjectSelector { Quantifier: Quantifier.Target }) ? later with { TargetsThen = true } : node)).ToList();
        var result = new List<Ability>();
        foreach (var ability in abilities)
        {
            // "• Doubt — At the beginning of your end step, you may return a nonland permanent you own to your hand. If you do, draw a card."
            if (ability is EffectLine { Effect: Conditional asked } && result.LastOrDefault() is Mode { Effect: { } chosen } mode && Joined(chosen, asked, theyCreate) is { } whole)
                result[^1] = mode with { Effect = whole };
            else
                result.Add((Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Joined(sequence, theyCreate) : node));
        }
        return result;
    }

    /// <summary>
    /// "Exile enchanted creature and all Auras attached to it. At the beginning of the next end step, return that card to the
    /// battlefield" (Flickerform): one card of all that was exiled, the one named before the rest.
    /// </summary>
    static Effect ThatCard(Sequence sequence)
    {
        if (sequence.Steps.OfType<Exile>().FirstOrDefault() is not { Objects: Union { Members: [ObjectSelector { Quantifier: not Quantifier.All, Count: null, Binding: { } named }, ObjectSelector { Quantifier: Quantifier.All }] } })
            return sequence;
        return new Sequence(sequence.Steps.Select(step => step is Delayed { Effect: ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null, Qualifiers: null, With: null } }, To.Zone: "Battlefield" } back } delayed
            ? delayed with { Effect = back with { Objects = new Reference(named, "that card") } } : step).ToList());
    }

    static Effect Joined(Sequence sequence, bool theyCreate)
    {
        var steps = new List<Effect>();
        foreach (var step in sequence.Steps.Select(FlippedBefore))
        {
            if (step is Conditional asked && steps.Count > 0 && Joined(steps[^1], asked, theyCreate) is { } whole)
                steps[^1] = whole;
            else
                steps.Add(step);
        }
        return steps.SequenceEqual(sequence.Steps, ReferenceEqualityComparer.Instance) ? sequence : steps.Count == 1 ? steps[0] : new Sequence(steps);
    }

    /// <summary>
    /// "Flip a coin. If you win the flip, exile this permanent and return it to the battlefield … at the beginning of the next end
    /// step" (Frenetic Sliver): the coin is asked about now and the permanent exiled now; only the return is later.
    /// </summary>
    static Effect FlippedBefore(Effect step)
    {
        if (step is not Delayed { Effect: Conditional { If: OutcomeCondition { Result: "WonFlip" or "LostFlip" }, Then: { } then, Else: null } asked } delayed)
            return step;
        return asked with { Then = then is Sequence { Steps: [Exile now, ChangeZone { To.Zone: "Battlefield" } back] } ? new Sequence([now, delayed with { Effect = back }]) : delayed with { Effect = then } };
    }

    /// <summary>The later step with the question in it, or null where the question isn't about it.</summary>
    static Effect Joined(Effect step, Conditional asked, bool theyCreate)
    {
        if (step is Lasting { Effect: Delayed held } lasting)
            return Joined(held, asked, theyCreate) is { } inner ? lasting with { Effect = inner } : null;
        if (step is not Delayed { Effect: { } done } delayed || asked.If is not OutcomeCondition { Result: { } result } outcome)
            return null;
        // "Flip a coin. If you win the flip, … at the beginning of the next end step. If you lose the flip, sacrifice it": of the flip before.
        if (result.Contains("Flip") ? !NodeWalker.Nodes(done).OfType<FlipCoin>().Any() : done is Conditional { If: OutcomeCondition })
            return null;
        // "That creature's controller sacrifices it at end of combat. If the player does, they create …" (Basalt Golem).
        if (done is Sacrifice { Player: PlayerSelector { Kind: PlayerKind.ControllerOf } who } && outcome.Player is Reference { Binding: null })
        {
            asked = asked with { If = outcome with { Player = who } };
            if (theyCreate && asked.Then is CreateTokens { Player: null } create)
                asked = asked with { Then = create with { Player = who } };
        }
        return delayed with { Effect = new Sequence([.. done is Sequence { Steps: var before } ? before : [done], asked]) };
    }
}
