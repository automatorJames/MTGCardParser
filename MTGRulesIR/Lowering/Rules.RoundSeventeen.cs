namespace MTGRulesIR.Lowering;

/// <summary>
/// The seventeenth round: glyphs the grammar matches that had no rule, so each was an opaque node and the only thing
/// between its cards and the engine. Each lowers to nodes the model already has.
/// </summary>
public sealed partial class Lowerer
{
    static readonly string[] _basicLandTypes = ["Plains", "Island", "Swamp", "Mountain", "Forest"];

    void RegisterRoundSeventeen()
    {
        // "The number of opponents you have".
        Rule<G.OpponentCount>((g, ctx) => new CountOf(new PlayerSelector(PlayerKind.EachOpponent)));
        // "Your starting life total", "half your starting life total".
        Rule<G.StartingLifeTotal>((g, ctx) => g.Half ? new Scaled(new Special("StartingLifeTotal"), "Half", "RoundedUp") : new Special("StartingLifeTotal"));
        // "You have at least 7 life more than your starting life total".
        Rule<G.LifeAboveStarting>((g, ctx) =>
            new CompareCount(new LifeTotal(Player(g.Player)), Comparison.GreaterOrEqual, new Arithmetic(LowerAs<Quantity>(g.Starting, ctx), "Plus", QuantityOf(g.Margin))));
        // "You control exactly one creature".
        Rule<G.ControlsExactly>((g, ctx) =>
            new CompareCount(new CountOf(new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.Kind) with { Controller = new Controlled(Player(g.Controller)) })), Comparison.Equal, QuantityOf(g.Count)));
        // "Your library has no cards in it".
        Rule<G.LibraryHasNoCards>((g, ctx) =>
            new CompareCount(new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef("Library", PlayerOf(g.Whose))))), Comparison.Equal, new Fixed(0)));
        // "With a basic land type" is any of the five; "without a basic land type" is none of them.
        Rule<G.WithBasicLandType>((g, ctx) =>
            new QualifierChoice([.. _basicLandTypes.Select(x => Q(x, "LandType", g.Having == G.Having.Without))], g.Having == G.Having.Without ? Connective.And : Connective.Or));
        // "For each of its colors", "for each of that spell's colors": the number of colors the object has.
        Rule<G.ColorsOfObject>((g, ctx) => new DistinctCount("Color", LowerAs<Selector>(g.Object, ctx)));
        // "Defending player is poisoned", "an opponent is poisoned": one or more poison counters.
        Rule<G.PlayerIsPoisoned>((g, ctx) =>
            new CompareCount(
                new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("counter")], Qualifiers: [Q("poison", "CounterKind")], Controller: new Controlled(LowerAs<Selector>(g.Player, ctx), "Has")))),
                Comparison.GreaterOrEqual, new Fixed(1)));
        // "The cards milled this way", "the nonland cards exiled this way".
        Rule<G.CardsHandledThisWay>((g, ctx) =>
        {
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers);
            List<Qualifier> qualifiers = [.. filter.Qualifiers ?? [], Q(g.How + "ThisWay", nameof(AffectedThisWay))];
            if (g.Other == true)
                qualifiers.Add(Q(Distinction.Other));
            return new ObjectSelector(Quantifier.All, filter with { Kinds = [Kind("card")], Qualifiers = qualifiers });
        });
        // "The creature tapped this way", "the card returned this way".
        Rule<G.TheAffectedThisWay>((g, ctx) => LowerAs<Selector>(g.Affected, ctx));
        // "Instant and sorcery cards you own in exile and in your graveyard", "cards you own in exile".
        Rule<G.OwnedCardsInZones>((g, ctx) =>
        {
            var owner = g.Owner.GetResolvedValue() switch { G.WhichPlayer which => Player(which), Glyphotype.BackReferences.They => new Reference(null, "they"), _ => LowerAs<Selector>(g.Owner, ctx) };
            var zones = g.Zones.GetResolvedValue() switch
            {
                G.InZone one => [ZoneOf(one, ctx)],
                Glyph many => WrappedItems(many).Select(x => ZoneOf(x, ctx)).ToList(),
                _ => new List<ZoneRef>(),
            };
            if (zones.Count == 0 || zones.Any(x => x is null))
                return Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.OwnedCardsInZones));
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [g.With, g.Narrowed]) with { Kinds = [Kind("card")] };
            var members = zones.Select(zone => (Selector)new ObjectSelector(Quantifier.All, filter with { Zone = zone with { Owner = owner } })).ToList();
            return members.Count == 1 ? members[0] : new Union(members);
        });
        // "Shuffle the cards from your hand into your library", before "then draw that many cards".
        Rule<G.ShuffleHandIntoLibrary>((g, ctx) =>
            new ShuffleInto(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef("Hand", PlayerOf(g.Whose)))), new ZoneRef("Library", PlayerOf(g.LibraryOwner))));
        // "Draw three cards, then discard one of them": of the cards the step before drew.
        Rule<G.DiscardSomeOfThem>((g, ctx) => g.CardVerb == G.CardVerb.Discard
            ? new Discard(Actor(ctx), QuantityOf(g.Cards.Quantity), new ObjectFilter(With: [new Related(Relation.Among, new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")])))]))
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.DiscardSomeOfThem)));
        // "… and pay {2} for each creature chosen this way".
        Rule<G.PayPerEach>((g, ctx) => new PayCost(LowerAs<Cost>(g.Cost, ctx), ctx.Subject, PerEach: LowerAs<Quantity>(g.PerEach, ctx)));
        // "Creature spells can't be cast", "spells with the chosen name can't be cast": by anyone.
        Rule<G.SpellsCantBeCast>((g, ctx) =>
            new CantPlay(new PlayerSelector(PlayerKind.EachPlayer), "Cast", LowerAs<Selector>(g.Spells, ctx), Duration: g.ThisTurn ? new ThisTurn() : null));
        // "A creature card and/or a land card from among them": up to one of each.
        Rule<G.CardOfEachKindFromAmong>((g, ctx) =>
        {
            var among = new Related(Relation.Among, LowerAs<Selector>(g.Among, ctx));
            Selector One(G.SingleCardOfKind one) =>
                new ObjectSelector(Quantifier.Count, FilterOf(ctx, qualifiers: one.Kind) with { Kinds = [Kind("card")], With = [among] }, Count: new Fixed(1), UpTo: true);
            return new Union([One(g.First), One(g.Second)], Connective.AndOr);
        });
        // "Exchange life totals with target opponent", "two target players exchange life totals".
        Rule<G.ExchangeLifeTotals>((g, ctx) => new ExchangeLifeTotals(Actor(ctx), g.With is null ? null : LowerAs<Selector>(g.With.Player, ctx)));
    }
}
