using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A word that says again what an earlier one named, read as that.
/// <list type="bullet">
/// <item>"You may return this card from your graveyard to the battlefield, then attach it to that creature" (Sword of the Meek): only if you do.</item>
/// <item>"Create a … token named Sturdy Shield with "equipped creature gets +1/+2" …. Attach it" (U.S.Agent, John Walker): the token, and not
/// what its ability speaks of.</item>
/// <item>"{this}'s base power and toughness become 6/6 and they gain trample" (Moon Girl and Devil Dinosaur): the card itself.</item>
/// <item>"If that permanent was a Liliana planeswalker, her controller loses 3 life" (Liliana's Defeat): the target's.</item>
/// <item>"Its controller looks at …. They may play that card" (Gonti, Night Minister): that controller.</item>
/// <item>"Then those players shuffle their libraries" (Void Stalker): the owners of what was put there.</item>
/// <item>"Create three … tokens with "…." They gain haste until end of turn" (Burn Down the House): the tokens, and not the spell.</item>
/// </list>
/// </summary>
public static class SaidAgain
{
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        text ??= "";
        bool Says(string words) => text.Contains(words, StringComparison.OrdinalIgnoreCase);
        if (abilities is [SpellAbility { Effect: Destroy { Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: { } victim } } destroyed }, SpellAbility { Effect: Conditional { If: IsKind { Object: Reference { Binding: null, Text: "that permanent" } } } asked } second])
            abilities = [new SpellAbility(new Sequence([destroyed, (Effect)SelfReferenceRepair.Rewrite(asked, x => x is Reference said ? said with { Binding = victim } : x)]))];
        if (Says(".\" they gain "))
            for (var i = 1; i < abilities.Count; i++)
                if (abilities[i] is SpellAbility { Effect: Pump { Objects: Self } gain } && abilities[i - 1] is Mode { Effect: CreateTokens } or SpellAbility { Effect: CreateTokens })
                    abilities = [.. abilities.Take(i), new SpellAbility(gain with { Objects = new Reference(null, "they") }), .. abilities.Skip(i + 1)];
        var (thenAttach, theyGain, they, those) = (Says("to the battlefield, then attach it to"), Says("and they gain"), Says("they may play"), Says("those players shuffle"));
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Sequence { Steps: { } steps } sequence when Told(steps, thenAttach, theyGain, they, those) is { } told => sequence with { Steps = told },
            _ => node,
        })).ToList();
    }

    static List<Effect> Told(IReadOnlyList<Effect> steps, bool thenAttach, bool theyGain, bool they, bool those)
    {
        for (var i = 1; i < steps.Count; i++)
        {
            List<Effect> With(Effect step) => [.. steps.Take(i), step, .. steps.Skip(i + 1)];
            switch (steps[i - 1], steps[i])
            {
                case (Optional { Effect: ChangeZone { Objects: Self or ObjectSelector { Filter.With: [Related { Relation: Relation.Is, To: Self }] } } } may, Attach { Attachment: Self } attach) when thenAttach:
                    return [.. steps.Take(i - 1), may with { Effect = new Sequence([may.Effect, attach]) }, .. steps.Skip(i + 1)];
                case (CreateTokens made, Attach { Attachment: Reference { Binding: { } inside } } attach) when NodeWalker.Nodes(made.Token).Any(x => x is ObjectSelector { Binding: { } bound } && bound == inside):
                    return With(attach with { Attachment = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Token", "TokenWord")])) });
                case (Pump { Objects: Self }, Pump { Objects: Reference { Binding: null, Text: "they" } } gain) when theyGain:
                    return With(gain with { Objects = new Self() });
                case (ChangeZone { Objects: { } put, To.Zone: "Library" }, Shuffle { Player: PlayerSelector { Kind: PlayerKind.ThatPlayer } } shuffle) when those:
                    return With(shuffle with { Player = new PlayerSelector(PlayerKind.OwnerOf, Again(put)) });
                case (PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.ControllerOf } doer }, _) when they && steps.Skip(i).SelectMany(NodeWalker.Nodes).Any(They):
                    return [.. steps.Take(i), .. steps.Skip(i).Select(x => (Effect)SelfReferenceRepair.Rewrite(x, y => They(y) ? doer : y))];
            }
        }
        return null;
    }

    static bool They(IrNode node) => node is Reference { Binding: null, Text: "they" };

    /// <summary>The same objects, targets no second time.</summary>
    static Selector Again(Selector put) => (Selector)SelfReferenceRepair.Rewrite(put, x => x is ObjectSelector { Quantifier: Quantifier.Target, Binding: { } bound } ? new Reference(bound, "that") : x);
}
