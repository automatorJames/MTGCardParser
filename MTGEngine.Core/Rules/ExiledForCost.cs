namespace MTGEngine.Core;

/// <summary>
/// Cards exiled as a cost, where the cost says what they come to: "with total mana value 30 or greater" of them all, "with mana value X" of the one.
/// And what else settles X as a spell is cast.
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// "Any number of historic cards from your graveyard with total mana value 30 or greater" (The Capitoline Triad), "… creatures you control … with
    /// total power 10 or greater" (Mossbridge Troll): the bound that all of them together must reach; null where a selector has none.
    /// </summary>
    internal static CharacteristicBound AtLeastInAll(ObjectSelector objects) =>
        objects is { Count: Special { Kind: "AnyNumber" or "OneOrMore" }, Filter.With: { } with } ? with.OfType<CharacteristicBound>().FirstOrDefault(x => x is { Total: true, Comparison: Comparison.GreaterOrEqual }) : null;

    /// <summary>The objects such a selector chooses among, whatever each comes to.</summary>
    List<GameObject> CardsWorth(ObjectSelector objects, EffectContext ctx)
    {
        var filter = objects.Filter with { With = [.. objects.Filter.With.Where(x => !ReferenceEquals(x, AtLeastInAll(objects)))] };
        return [.. Resolver.Candidates(filter, ctx).Where(x => Filters.Matches(State, filter, x, ctx.Controller, ctx.Source, objects.Other ? ctx.Source : null, ctx: ctx))];
    }

    int Worth(CharacteristicBound bound, IEnumerable<GameObject> cards) =>
        cards.Sum(card => bound.Characteristics.Sum(x => Filters.CharacteristicValue(x, card, Characteristics.Of(State, card))));

    /// <summary>Those the player chooses of them. Too little chosen, the ones worth most are added until it's enough; none where all of them aren't.</summary>
    internal ImmutableList<ObjectId> ChooseWorth(ObjectSelector objects, EffectContext ctx, string asked = "Exile any number of cards worth")
    {
        var bound = AtLeastInAll(objects);
        var (pool, need) = (CardsWorth(objects, ctx), Quantities.Evaluate(bound.Value, ctx) ?? 0);
        if (Worth(bound, pool) < need)
            return [];
        var offered = pool.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        var named = Decide(new ChooseTargets(ctx.Controller, $"{asked} {need} or more in all", offered, 1, offered.Count, ctx.Source)).Targets ?? [];
        var chosen = pool.Where(x => named.Contains(TargetRef.Of(x.Id))).ToList();
        foreach (var more in pool.Except(chosen).OrderByDescending(x => Worth(bound, [x])).ToList())
            if (chosen.Count == 0 && objects.Count is Special { Kind: "OneOrMore" } || Worth(bound, chosen) < need)
                chosen.Add(more);
        return [.. chosen.Select(x => x.Id)];
    }

    /// <summary>"Exile an artifact card with mana value X from your graveyard" (Osgir, the Reconstructor): X is announced, as for a card discarded or a creature sacrificed.</summary>
    static bool XInFilter(Exile exile) =>
        exile.Objects is ObjectSelector { Count: not Variable, Filter: { With: { } with } filter } && XInFilter(filter) && !with.OfType<CharacteristicBound>().Any(x => x.Total);

    IEnumerable<GameObject> ExiledForX(Exile exile, PlayerId player, ObjectId source)
    {
        var objects = (ObjectSelector)exile.Objects;
        var ctx = new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        var filter = XUnbound(objects.Filter);
        return Resolver.Candidates(filter, ctx).Where(x => Filters.Matches(State, filter, x, player, source, objects.Other ? source : null, ctx: ctx));
    }

    /// <summary>"Exile a blue card with mana value X from your hand rather than pay this spell's mana cost" (the Shoals): that exile; null for any other cost.</summary>
    static Exile NamingX(AlternativeCost alternative) => alternative.Cost is ActionCost { Action: Exile exile } && XInFilter(exile) ? exile : null;

    /// <summary>The card the caster of <paramref name="spell"/> exiles so, which says what X is.</summary>
    GameObject ChooseForX(Exile exile, PlayerId player, ObjectId spell)
    {
        var cards = ExiledForX(exile, player, spell).Where(x => x.Id != spell).ToList();
        if (cards.Count == 0)
            return null;
        var offered = cards.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        var response = Decide(new ChooseTargets(player, "Choose a card to exile: X is its mana value", offered, 1, 1, spell) { Paying = new CostPayment(exile, spell, []) });
        return State.Object(response.FirstOffered(offered, offered[0]).Object.Value);
    }

    /// <summary>"You may cast this spell as though it had flash if X is 3 or less" (Silver Scrutiny), where only that lets <paramref name="card"/> be cast now: the Xs it may be cast for.</summary>
    Func<int, bool> FlashForX(GameObject card, PlayerId player)
    {
        if (SorceryTimingNow(player) || card.Card.IsInstant || card.Card.Keywords.Contains("Flash"))
            return null;
        static bool IfX(Ability ability) => ability is StaticAbility { Effect: CastAsThoughFlash { Spells: null or Self }, While: CompareCount { Count: Variable { Name: "X" or "x" } } };
        if (card.Card.Abilities.FirstOrDefault(IfX) is not StaticAbility { While: { } condition }
            || AsThoughFlash(player, card with { Card = card.Card with { Abilities = card.Card.Abilities.RemoveAll(x => IfX(x)) } }))
            return null;
        return x => Conditions.Evaluate(condition, new EffectContext(this, player, card.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), X: x)) == true;
    }
}
