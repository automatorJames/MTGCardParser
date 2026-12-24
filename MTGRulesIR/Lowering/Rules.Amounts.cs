namespace MTGRulesIR.Lowering;

/// <summary>Amounts, mostly said after "where x is": a player's speed, the moment something is counted, the colors of an object, what was paid.</summary>
public sealed partial class Lowerer
{
    /// <summary>"Exile the top card of your library for each present vote" (Fateful Tempest) is that many cards at once, which "the exiled cards"
    /// then names together; anything else is done once for each.</summary>
    static Effect TimesOf(Effect effect, Quantity times) =>
        effect is Exile { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 }, Filter: { Zone.Zone: "Library", Qualifiers: { Count: 1 } only } } top } exile && only[0] is { Quality: "Top" }
            ? exile with { Objects = top with { Count = times } }
            : new ForEachOf(effect, times);

    void RegisterAmounts()
    {
        Rule<G.YourSpeed>((g, ctx) => new Speed(new PlayerSelector(PlayerKind.You)));
        // (The amount is counted as the ability resolves. "As you activate this ability" is before that, and the difference is only one where
        // something changes in between.)
        Rule<G.AmountAsResolved>((g, ctx) => LowerAs<Quantity>(g.Amount, ctx));
        // A spell's colors are read off the spell; a permanent may be gone, and its colors are counted as it last was.
        Rule<G.ColorCountOf>((g, ctx) => g.Object.GetResolvedValue() is G.ThatStackObject
            ? new CharacteristicOf(new Reference(null, "ThatSpell"), "Colors")
            : new DistinctCount("Color", LowerAs<Selector>(g.Object, ctx)));
        Rule<G.AmassedArmyCharacteristic>((g, ctx) =>
            new CharacteristicOf(new ObjectSelector(Quantifier.Those, new ObjectFilter([new Term("Army", "CreatureType")])), g.Characteristic.ToString()));
        // Two players: one is attacked, or none where only planeswalkers and battles are.
        Rule<G.PlayersBeingAttacked>((g, ctx) => new Special("PlayersBeingAttacked"));
        Rule<G.TimesThisAbilityResolved>((g, ctx) => new Special("TimesResolvedThisTurn"));
        Rule<G.AllAffectedThisWay>((g, ctx) => LowerAs<Selector>(g.Affected, ctx));
        // "The amount of {e} paid this way" is what the payment before it paid.
        Rule<G.AmountThisWay>((g, ctx) => g.Kind == G.ThisWayAmount.EnergyPaid ? new Special(nameof(SpecialAmount.ThatMuch)) : new AmountThisWay(g.Kind.ToString()));
    }
}
