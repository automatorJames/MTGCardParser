using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A sentence, or the end of one, that goes on about what the step before it did, and had been left standing on its own or undone.
/// "Search your library for a basic land card …. When you search your library this way, put a +1/+1 counter on target creature"
/// (Prishe's Wanderings); "III — Choose a card name. Whenever a creature with the chosen name deals combat damage to a player this
/// turn, draw a card" (The Clone Saga), where the Saga is gone by then; "when you do, create a tapped and attacking token …. Sacrifice
/// the token at the beginning of the next end step" (Sandstorm Crasher); "return it to the battlefield under your control … at the
/// beginning of the next end step. That creature is a black Zombie" (Grave Betrayal), said of the card once it has returned; "you may
/// remove those counters" (Primal Amulet), which are the card's and not yours; "put that card onto the battlefield tapped and
/// attacking" (Fireflux Squad); "an opponent exiles a nonland card from among them" (Allure of the Unknown), who chooses it and may cast it;
/// "this creature escapes with two +1/+1 counters on it. When it enters this way, …" (Pharika's Spawn), when it enters having escaped.
/// </summary>
public static class LaterSentence
{
    static readonly Regex _attacking = new(@"\bonto the battlefield tapped and attacking\b", RegexOptions.IgnoreCase);
    static readonly Regex _thoseCounters = new(@"\bremove those counters\b", RegexOptions.IgnoreCase);
    static readonly Regex _theyExile = new(@"\ban opponent exiles\b[^.]*\bfrom among them\b", RegexOptions.IgnoreCase);
    static readonly Regex _whenever = new(@"^\s*(?:[ivx]+(?:, [ivx]+)* [—-] )?[^.]*\. whenever\b[^.]*\bthis turn\b", RegexOptions.IgnoreCase);

    /// <summary><paramref name="own"/> is how many abilities, from the first, may be joined to the one before them (the rest are reminder text).</summary>
    public static List<Ability> Restore(List<Ability> abilities, string text, int own)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        abilities = [.. abilities];
        for (var i = own - 1; i > 0; i--)
            if (abilities[i - 1] is ReplacementAbility { Effect: EntersBattlefield { Objects: Self, States: { } states } } && states.Contains("Escapes")
                && abilities[i] is TriggeredAbility { If: null, Trigger: ConditionEvent { Condition: WasAffectedThisWay { Object: Self, Action: "Enters" } } } entered)
                abilities[i] = entered with { Trigger = new ObjectEvent(new Self(), ["EntersTheBattlefield"]), If = new WasCastWith(new Self(), "Escaped") };
            else if (Joined(abilities[i - 1], abilities[i], text) is { } joined)
            {
                abilities[i - 1] = joined;
                abilities.RemoveAt(i);
            }
        var (attacking, counters, theyExile) = (_attacking.IsMatch(text), _thoseCounters.IsMatch(text), _theyExile.IsMatch(text));
        var opponent = new PlayerSelector(PlayerKind.AnyOpponent);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            ChangeZone { To.Zone: "Battlefield", Tapped: true, States: null or { Count: 0 }, Objects: ObjectSelector { Quantifier: Quantifier.Those } } move when attacking => move with { States = ["Attacking"] },
            RemoveCounters { Objects: PlayerSelector { Kind: PlayerKind.You }, Counters: { Kind: null, Count: Special { Kind: "All" } } } remove when counters => remove with { Objects = new Self() },
            Exile { Objects: ObjectSelector { Quantifier: Quantifier.Count, Filter.With: { } with } } exile when theyExile && with.Any(x => x is Related { Relation: Relation.Among }) => new PlayerDoes(opponent, exile),
            Reference { Binding: null, Text: "that opponent" } when theyExile => opponent,
            Sequence { Steps: { } steps } when steps.Count > 1 && Returned(steps) is { } returned => returned is [var only] ? only : new Sequence(returned),
            _ => node,
        })).ToList();
    }

    static Ability Joined(Ability before, Ability after, string text) => (before, after) switch
    {
        (SpellAbility spell, TriggeredAbility { If: null, Trigger: ConditionEvent { Condition: WasAffectedThisWay { Object: PlayerSelector { Kind: PlayerKind.You }, Action: "SearchesLibrary" } } } when)
            when NodeWalker.Nodes(spell).Any(x => x is SearchLibrary) => spell with { Effect = Then(spell.Effect, new WhenDone(new PlayerSelector(PlayerKind.You), when.Effect)) },
        (ChapterAbility { Effect: ChooseEffect } chapter, TriggeredAbility { If: null, Trigger: ObjectEvent { Only: "ThisTurn" } trigger } whenever) when _whenever.IsMatch(text) =>
            chapter with { Effect = Then(chapter.Effect, new Lasting(new Delayed(trigger with { Only = null }, whenever.Effect), new ThisTurn())) },
        (EffectLine { Effect: WhenDone reflexive } line, EffectLine { Effect: Delayed { When: PhaseEvent, Effect: { } later } delayed }) when NodeWalker.Nodes(later).Any(x => x is ObjectSelector { Quantifier: Quantifier.Those }) =>
            line with { Effect = reflexive with { Effect = Then(reflexive.Effect, delayed) } },
        _ => null,
    };

    static Effect Then(Effect first, Effect after) => new Sequence([.. first is Sequence { Steps: var done } ? done : [first], after]);

    /// <summary>What is said of a creature a delayed step returns, joined to that step; null where nothing is.</summary>
    static List<Effect> Returned(IReadOnlyList<Effect> steps)
    {
        List<Effect> result = null;
        for (var i = steps.Count - 1; i > 0; i--)
            if (steps[i] is BecomesAspect { Objects: Reference { Binding: { } said, Text: "that creature" or "it" }, Duration: null } becomes
                && steps[i - 1] is Delayed { Effect: ChangeZone { To.Zone: "Battlefield", Objects: Reference { Binding: { } moved } } back } delayed && said == moved)
            {
                result ??= [.. steps];
                result[i - 1] = delayed with { Effect = Then(back, becomes) };
                result.RemoveAt(i);
            }
        return result;
    }
}
