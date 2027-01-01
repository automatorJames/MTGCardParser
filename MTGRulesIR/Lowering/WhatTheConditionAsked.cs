using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What a sentence names that its own condition has just asked about. "Then if this creature has seven or more ember counters on it, remove
/// them" (Smoldering Egg): the ember counters, and from the one that has them, where no kind was said and "it" could be the spell cast. "If
/// eight or more mana was spent to cast that spell, … it deals that much damage" (Tellah, Great Sage): the mana spent, and not the cards drawn
/// before. "If this card is in your graveyard, you may pay {2}{r}{r}{r}. If you do, you may cast it" (Thunderblade Charge): this card. "If
/// they don't, they can't attack you this combat" (Champions of Minas Tirith): the creatures of the player who didn't. "Create a token that's a
/// copy of target token. If that token is a Squirrel, instead create two" (Hazel of the Rootbloom): the one targeted, none being made yet.
/// </summary>
public static class WhatTheConditionAsked
{
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("if ", StringComparison.OrdinalIgnoreCase))
            return abilities;
        bool Says(string words) => text.Contains(words, StringComparison.OrdinalIgnoreCase);
        var counters = Says("remove them") || Says("remove those counters");
        var fromGraveyard = Says("if this card is in your graveyard, you may pay") && Says("you may cast it");
        var copied = Says("copy of target token") ? abilities.SelectMany(NodeWalker.Nodes).OfType<CreateTokens>().Select(x => x.Token).OfType<TokenCopy>().Select(x => x.Of).OfType<ObjectSelector>()
            .FirstOrDefault(x => x is { Quantifier: Quantifier.Target, Binding: not null }) : null;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Conditional { If: HasCountersCondition { Negated: false, Holder: Self holder, Counters.Kind: { } kind }, Then: { } then } asked when counters =>
                asked with { Then = (Effect)SelfReferenceRepair.Rewrite(then, x => x is RemoveCounters { Objects: Self or Reference { Binding: null, Text: "it" }, Counters: { Kind: null, Count: Special { Kind: "All" } } } all
                    ? all with { Objects = holder, Counters = all.Counters with { Kind = kind } } : x) },
            Conditional { If: ManaSpent { Color: null, From: null, Amount: Bound, For: { } spell }, Then: Sequence { Steps: [Sacrifice, DealDamage] } then } spent =>
                spent with { Then = (Effect)SelfReferenceRepair.Rewrite(then, x => x is Special { Kind: "ThatMuch" } ? new AmountOfManaSpent(spell) : x) },
            PlayCard { Free: true, Card: Reference { Binding: null, Text: "it" } } play when fromGraveyard => play with { Card = new Self() },
            Conditional { If: OutcomeCondition { Result: "DidNot", Player: Reference { Binding: not null } who }, Then: CombatRestriction { Objects: Reference { Binding: null, Text: "they" }, Recipient: not null } cant } declined =>
                declined with { Then = cant with { Objects = new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(who))) } },
            Conditional { If: ObjectIs { Object: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Token" }] } } which, Then: Instead } instead when copied is not null =>
                instead with { If = which with { Object = new Reference(copied.Binding, "that token") } },
            _ => node,
        })).ToList();
    }
}
