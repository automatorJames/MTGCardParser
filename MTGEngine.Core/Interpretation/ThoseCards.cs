namespace MTGEngine.Core;

/// <summary>
/// "Those cards" of a permission to play one of them, where the step just before did something to others. "Exile it. If you do, exile the top
/// card of your library. …, you may play one of those cards" (Flameskull): either of the two. "Each player mills a card. If a land card was
/// milled this way, create a Treasure token. …, you may cast a spell from among those cards" (Locke, Treasure Hunter): the cards milled, as
/// a token is no card.
/// </summary>
static class ThoseCards
{
    public static EffectContext Before(IReadOnlyList<Effect> steps, int index, EffectContext ctx)
    {
        if (index == 0 || ctx.Game is null || ctx.Affected is not { Count: > 0 } last || !PlaysOneOfThem(steps[index]))
            return ctx;
        bool InExile(TargetRef card) => card.IsObject && ctx.State.Object(card.Object.Value) is { Zone: Zone.Exile };
        if (index > 1 && steps[index - 2] is Exile { Objects: Self } && steps[index - 1] is Conditional { Then: Exile, Else: null }
            && ctx.Binds.TryGetValue(Interpreter.ThisWayKey("ExiledThisWay"), out var itself) && itself.All(InExile) && last.All(InExile))
            return With([.. itself.Union(last)]);
        if (last.All(x => x.IsObject && ctx.State.Object(x.Object.Value) is { IsToken: true, Zone: Zone.Battlefield })
            && (ctx.Binds.GetValueOrDefault(Interpreter.ThisWayKey("MilledThisWay")) ?? ctx.Binds.GetValueOrDefault(Interpreter.ThisWayKey("ExiledThisWay"))) is { Count: > 0 } moved)
            return With(moved);
        return ctx;

        EffectContext With(ImmutableList<TargetRef> cards) => ctx with { Affected = cards, Last = cards };
    }

    static bool PlaysOneOfThem(Effect step) => step switch
    {
        Lasting { Effect: { } held } => PlaysOneOfThem(held),
        Optional { Effect: { } offered } => PlaysOneOfThem(offered),
        PlayCard { Card: ObjectSelector { Filter: { } filter } } =>
            filter.Qualifiers?.Any(x => x is { Vocabulary: "FromAmongCards", Quality: "AmongThem" }) == true || filter.With?.Any(x => x is Related { Relation: Relation.Among, To: ObjectSelector { Quantifier: Quantifier.Those } }) == true,
        _ => false,
    };
}
