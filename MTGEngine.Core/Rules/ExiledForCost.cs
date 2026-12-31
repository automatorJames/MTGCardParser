namespace MTGEngine.Core;

/// <summary>Cards exiled as a cost, where the cost says what they come to: "with total mana value 30 or greater" of them all, "with mana value X" of the one.</summary>
public sealed partial class Game
{
    /// <summary>"Any number of historic cards from your graveyard with total mana value 30 or greater" (The Capitoline Triad): the bound that all of them together must reach; null where a selector has none.</summary>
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
    internal ImmutableList<ObjectId> ChooseWorth(ObjectSelector objects, EffectContext ctx)
    {
        var bound = AtLeastInAll(objects);
        var (pool, need) = (CardsWorth(objects, ctx), Quantities.Evaluate(bound.Value, ctx) ?? 0);
        if (Worth(bound, pool) < need)
            return [];
        var offered = pool.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        var named = Decide(new ChooseTargets(ctx.Controller, $"Exile any number of cards worth {need} or more in all", offered, 1, offered.Count, ctx.Source)).Targets ?? [];
        var chosen = pool.Where(x => named.Contains(TargetRef.Of(x.Id))).ToList();
        foreach (var more in pool.Except(chosen).OrderByDescending(x => Worth(bound, [x])).ToList())
            if (Worth(bound, chosen) < need)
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
}
